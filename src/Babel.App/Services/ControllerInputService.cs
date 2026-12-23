using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Babel.Core.Models;
using Babel.Core.Services;

namespace Babel.App.Services;

public class ControllerInputService : IDisposable
{
    private const int ActivePollIntervalMs = 16;
    private const int BackgroundPollIntervalMs = 250;
    private const int IdlePollIntervalMs = 500;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    private readonly RadialDialerControllerLogic _logic = new();
    private CancellationTokenSource? _cts;
    private Task? _pollingTask;
    private IntPtr _windowHandle;
    private int _activeUserIndex = -1;
    private bool _wasForeground;

    public volatile bool UseLayers;
    public volatile bool IsEnabled = true;
    public Func<bool>? IsPipeConnected { get; set; }
    public Func<int?>? GetTargetGameProcessId { get; set; }
    public Func<bool>? IsDialerPreviewOpen { get; set; }

    private volatile int _triggerCombo = (int)ControllerTriggerCombo.APlusL3;
    public ControllerTriggerCombo TriggerCombo
    {
        get => (ControllerTriggerCombo)_triggerCombo;
        set => _triggerCombo = (int)value;
    }

    public event Action? RadialDialerToggleRequested;
    public event Action? RadialDialerInstantDismissRequested;
    public event Action<RadialSliceDirection?>? RadialSliceHighlightChanged;
    public event Action<RadialSliceDirection>? RadialSliceSelected;

    public void Initialize(IntPtr windowHandle)
    {
        _windowHandle = windowHandle;
        if (_pollingTask != null) return;

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _pollingTask = Task.Run(() => PollLoopAsync(token), token);
        BabelLog.Info("ControllerInputService", "XInput controller polling service started.");
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();

        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!UseLayers || !IsEnabled)
                {
                    ResetLogicAndClearHighlightIfNeeded();
                    await Task.Delay(IdlePollIntervalMs, token);
                    continue;
                }

                bool canIntercept = ShouldInterceptControllerInput();
                if (!canIntercept)
                {
                    if (_wasForeground)
                    {
                        _wasForeground = false;
                        ResetLogicAndClearHighlightIfNeeded();
                    }

                    await Task.Delay(BackgroundPollIntervalMs, token);
                    continue;
                }

                _wasForeground = true;

                if (!TryReadActiveController(out var state))
                {
                    ResetLogicAndClearHighlightIfNeeded();
                    await Task.Delay(IdlePollIntervalMs, token);
                    continue;
                }

                bool isDialerVisible = RadialDialerOverlayService.IsVisible;
                bool isAutoDismissPending = RadialDialerOverlayService.IsAutoDismissPending;
                long nowMs = stopwatch.ElapsedMilliseconds;
                var currentCombo = TriggerCombo;
                if (_logic.TriggerCombo != currentCombo)
                {
                    _logic.TriggerCombo = currentCombo;
                    ResetLogicAndClearHighlightIfNeeded();
                }

                var action = _logic.ProcessSample(
                    state.Gamepad.wButtons,
                    state.Gamepad.sThumbRX,
                    state.Gamepad.sThumbRY,
                    isDialerVisible,
                    nowMs,
                    isAutoDismissPending);

                if (action.ToggleOrBack)
                {
                    if (action.HighlightChanged)
                    {
                        RadialSliceHighlightChanged?.Invoke(action.HighlightedDirection);
                    }
                    RadialDialerToggleRequested?.Invoke();
                }
                else if (action.InstantDismiss)
                {
                    if (action.HighlightChanged)
                    {
                        RadialSliceHighlightChanged?.Invoke(action.HighlightedDirection);
                    }
                    RadialDialerInstantDismissRequested?.Invoke();
                }
                else
                {
                    if (action.HighlightChanged)
                    {
                        RadialSliceHighlightChanged?.Invoke(action.HighlightedDirection);
                    }

                    if (action.SelectedDirection.HasValue)
                    {
                        RadialSliceSelected?.Invoke(action.SelectedDirection.Value);
                    }
                }

                await Task.Delay(ActivePollIntervalMs, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                BabelLog.Warn("ControllerInputService", $"Controller poll error: {ex.Message}");
                try
                {
                    await Task.Delay(IdlePollIntervalMs, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private bool TryReadActiveController(out XInputNative.XINPUT_STATE state)
    {
        if (_activeUserIndex >= 0 && _activeUserIndex < XInputNative.MaxUserCount)
        {
            if (XInputNative.TryGetState((uint)_activeUserIndex, out state))
            {
                return true;
            }

            BabelLog.Info("ControllerInputService", $"Controller index {_activeUserIndex} disconnected.");
            _activeUserIndex = -1;
        }

        for (uint i = 0; i < XInputNative.MaxUserCount; i++)
        {
            if (XInputNative.TryGetState(i, out state))
            {
                _activeUserIndex = (int)i;
                BabelLog.Info("ControllerInputService", $"Connected XInput controller detected at index {i}.");
                return true;
            }
        }

        state = default;
        return false;
    }

    private void ResetLogicAndClearHighlightIfNeeded()
    {
        bool hadHighlight = _logic.CurrentHighlightedDirection.HasValue;
        _logic.Reset();
        if (hadHighlight)
        {
            RadialSliceHighlightChanged?.Invoke(null);
        }
    }

    private bool ShouldInterceptControllerInput()
    {
        if (IsDialerPreviewOpen?.Invoke() == true) return true;
        if (IsPipeConnected?.Invoke() != true) return false;
        return ShortcutInterceptionGate.ShouldIntercept(
            isPipeConnected: true,
            isGameFocused: IsHelldiversForeground(),
            isDialerPreviewOpen: false);
    }

    private bool IsHelldiversForeground()
    {
        IntPtr fgHwnd = GetForegroundWindow();
        if (fgHwnd == IntPtr.Zero) return false;

        GetWindowThreadProcessId(fgHwnd, out uint pid);
        return ShortcutInterceptionGate.IsForegroundProcessGame(
            pid,
            GetTargetGameProcessId?.Invoke(),
            IsProcessNameHelldivers);
    }

    private static bool IsProcessNameHelldivers(uint pid)
    {
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName.Contains("helldivers", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }
        _pollingTask = null;
    }
}
