using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Babel.App.Views;
using Babel.Core.Models;

namespace Babel.App.Services;

public static class RadialDialerOverlayService
{
    private static RadialDialerOverlayWindow? _currentOverlay;
    private static readonly object _lock = new();

    private static List<QuickChatLayer> _layers = new();
    private static readonly List<string> _navStack = new();
    private static DispatcherTimer? _autoDismissTimer;
    private static DispatcherTimer? _idleTimeoutTimer;
    private static volatile bool _isShowing;
    private static volatile bool _isAutoDismissPending;
    private static volatile bool _isPreviewMode;
    private static bool _suppressControllerBActive;
    private static bool _suppressRightStickActive;
    private static bool _openedByController;
    private static ControllerTriggerCombo _controllerCombo = ControllerTriggerCombo.APlusL3;
    private const double InactivityTimeoutSeconds = 10.0;

    public static double ScaleFactor { get; set; } = 1.0;
    public static OverlayPosition CurrentPosition { get; set; } = OverlayPosition.MiddleRight;
    public static string TargetDisplay { get; set; } = "Primary";
    public static int BackgroundOpacityPercent { get; set; } = 30;
    public static double AutoDismissSeconds { get; set; } = 1.5;
    public static bool ResetOnDismiss { get; set; } = true;
    public static string OpenBackShortcut { get; set; } = "NumPad5";
    public static IReadOnlyDictionary<RadialSliceDirection, string>? SliceShortcuts { get; set; }
    public static Func<IntPtr?>? GetGameWindowHandle { get; set; }

    public static event Action? StateResetRequired;
    public static event Action<bool, bool>? ControllerInputSuppressionChanged;

    public static bool IsVisible => _isShowing;
    public static bool IsAutoDismissPending => _isAutoDismissPending;
    public static bool IsPreviewOpen => _isShowing && _isPreviewMode;

    public static int CurrentDepth
    {
        get
        {
            lock (_lock)
            {
                return _navStack.Count;
            }
        }
    }

    public static QuickChatLayer? CurrentLayer
    {
        get
        {
            lock (_lock)
            {
                if (_layers.Count == 0) return null;
                if (_navStack.Count == 0)
                {
                    return _layers.FirstOrDefault(l => l.IsRoot) ?? _layers[0];
                }
                string currentId = _navStack[^1];
                return _layers.FirstOrDefault(l => l.Id == currentId) ?? _layers.FirstOrDefault(l => l.IsRoot) ?? _layers[0];
            }
        }
    }

    public static QuickChatLayer? ParentLayer
    {
        get
        {
            lock (_lock)
            {
                if (_navStack.Count < 2) return null;
                string parentId = _navStack[^2];
                return _layers.FirstOrDefault(l => l.Id == parentId);
            }
        }
    }

    public static QuickChatLayer? FindLayer(string id)
    {
        lock (_lock)
        {
            return _layers.FirstOrDefault(l => l.Id == id);
        }
    }

    public static void SetLayers(IEnumerable<QuickChatLayer> layers)
    {
        lock (_lock)
        {
            _layers = new List<QuickChatLayer>(layers);
            BabelConfig.EnsureRootLayerMigrated(_layers);
        }
    }

    public static void OpenOrNavigateBack(
        IEnumerable<QuickChatLayer> layers,
        bool openedByController = false,
        ControllerTriggerCombo controllerCombo = ControllerTriggerCombo.APlusL3,
        bool isPreview = false)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            OpenOrNavigateBackInternal(layers, openedByController, controllerCombo, isPreview);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => OpenOrNavigateBackInternal(layers, openedByController, controllerCombo, isPreview));
        }
    }

    public static void SetHighlightedDirection(RadialSliceDirection? direction)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            SetHighlightedDirectionInternal(direction);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => SetHighlightedDirectionInternal(direction));
        }
    }

    public static void Show(IEnumerable<QuickChatLayer> layers)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            ShowRootInternal(layers);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => ShowRootInternal(layers));
        }
    }

    public static void NavigateToLayer(string targetLayerId)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            NavigateToLayerInternal(targetLayerId);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => NavigateToLayerInternal(targetLayerId));
        }
    }

    public static void Dismiss()
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            DismissInternal(instant: false);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => DismissInternal(instant: false));
        }
    }

    public static void DismissInstant()
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            DismissInternal(instant: true);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => DismissInternal(instant: true));
        }
    }

    public static void StartAutoDismiss()
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            StartAutoDismissInternal();
        }
        else
        {
            app.Dispatcher.BeginInvoke(StartAutoDismissInternal);
        }
    }

    public static void CancelAutoDismiss()
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            CancelAutoDismissInternal();
        }
        else
        {
            app.Dispatcher.BeginInvoke(CancelAutoDismissInternal);
        }
    }

    private static void OpenOrNavigateBackInternal(
        IEnumerable<QuickChatLayer> layers,
        bool openedByController,
        ControllerTriggerCombo controllerCombo,
        bool isPreview)
    {
        lock (_lock)
        {
            SetLayers(layers);
            _openedByController = openedByController;
            _controllerCombo = controllerCombo;

            if (_currentOverlay != null && _currentOverlay.IsShowing)
            {
                // Already open: Navigate back one level or close if on Root
                if (_navStack.Count <= 1)
                {
                    // Root level -> close
                    DismissInternal();
                }
                else
                {
                    // Pop stack one level (preserve _isPreviewMode while navigating within an open preview)
                    _navStack.RemoveAt(_navStack.Count - 1);
                    StateResetRequired?.Invoke();
                    RedrawCurrentLayerInternal();
                    RestartIdleTimeoutTimer();
                }
            }
            else
            {
                // Closed: Open at Root
                _isPreviewMode = isPreview;
                ShowRootInternal(layers);
            }
        }
    }

    private static void SetHighlightedDirectionInternal(RadialSliceDirection? direction)
    {
        lock (_lock)
        {
            if (_currentOverlay == null || !_currentOverlay.IsShowing) return;

            _currentOverlay.SetHighlightedDirection(direction);
            if (direction.HasValue)
            {
                CancelAutoDismissInternal();
                RestartIdleTimeoutTimer();
            }
        }
    }

    private static void ShowRootInternal(IEnumerable<QuickChatLayer> layers)
    {
        lock (_lock)
        {
            SetLayers(layers);
            if (_layers.Count == 0) return;

            CancelAutoDismissInternal();

            var rootLayer = _layers.FirstOrDefault(l => l.IsRoot) ?? _layers[0];
            _navStack.Clear();
            _navStack.Add(rootLayer.Id);

            StateResetRequired?.Invoke();
            EnsureOverlayWindowCreated();
            RedrawCurrentLayerInternal();
            RestartIdleTimeoutTimer();
        }
    }

    private static void NavigateToLayerInternal(string targetLayerId)
    {
        lock (_lock)
        {
            if (_layers.Count == 0) return;

            var target = _layers.FirstOrDefault(l => l.Id == targetLayerId);
            if (target == null) return;

            // Prevent cyclic navigation into a layer already in the active navigation path
            if (_navStack.Contains(target.Id, StringComparer.OrdinalIgnoreCase)) return;

            CancelAutoDismissInternal();

            _navStack.Add(target.Id);
            StateResetRequired?.Invoke();
            RedrawCurrentLayerInternal();
            RestartIdleTimeoutTimer();
        }
    }

    private static void EnsureOverlayWindowCreated()
    {
        if (_currentOverlay == null)
        {
            var workArea = DisplayMonitorService.GetTargetWorkArea(TargetDisplay, GetGameWindowHandle?.Invoke());
            _currentOverlay = new RadialDialerOverlayWindow(ScaleFactor, CurrentPosition, workArea);
        }
        else
        {
            var workArea = DisplayMonitorService.GetTargetWorkArea(TargetDisplay, GetGameWindowHandle?.Invoke());
            _currentOverlay.SetPosition(CurrentPosition, workArea);
            _currentOverlay.SetScale(ScaleFactor);
        }
    }

    private static void RedrawCurrentLayerInternal()
    {
        if (_currentOverlay == null)
        {
            EnsureOverlayWindowCreated();
        }

        var current = CurrentLayer;
        if (current == null) return;

        int depth = _navStack.Count;
        string? parentName = ParentLayer?.Name;

        _currentOverlay!.UpdateLayer(current, depth, parentName, BackgroundOpacityPercent, FindLayer, _openedByController, _controllerCombo, OpenBackShortcut, SliceShortcuts);
        _currentOverlay.Show();
        _isShowing = true;
        SyncControllerSuppression();
    }

    private static void SyncControllerSuppression()
    {
        bool suppressB = _isShowing && _isAutoDismissPending;
        bool suppressRightStick = _isShowing;
        if (_suppressControllerBActive == suppressB && _suppressRightStickActive == suppressRightStick)
        {
            return;
        }
        _suppressControllerBActive = suppressB;
        _suppressRightStickActive = suppressRightStick;
        ControllerInputSuppressionChanged?.Invoke(suppressB, suppressRightStick);
    }

    private static void StartAutoDismissInternal()
    {
        CancelAutoDismissInternal();
        CancelIdleTimeoutTimer();

        if (AutoDismissSeconds <= 0.0)
        {
            DismissInternal();
            return;
        }

        _isAutoDismissPending = true;
        SyncControllerSuppression();
        _currentOverlay?.SetAutoDismissHint(true, _openedByController);

        _autoDismissTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(AutoDismissSeconds)
        };
        _autoDismissTimer.Tick += (s, e) =>
        {
            CancelAutoDismissInternal();
            DismissInternal();
        };
        _autoDismissTimer.Start();
    }

    private static void CancelAutoDismissInternal()
    {
        if (_autoDismissTimer != null)
        {
            _autoDismissTimer.Stop();
            _autoDismissTimer = null;
        }

        if (_isAutoDismissPending)
        {
            _isAutoDismissPending = false;
            _currentOverlay?.SetAutoDismissHint(false, _openedByController);
        }

        SyncControllerSuppression();
    }

    private static void RestartIdleTimeoutTimer()
    {
        CancelIdleTimeoutTimer();

        _idleTimeoutTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(InactivityTimeoutSeconds)
        };
        _idleTimeoutTimer.Tick += (s, e) =>
        {
            CancelIdleTimeoutTimer();
            DismissInternal();
        };
        _idleTimeoutTimer.Start();
    }

    private static void CancelIdleTimeoutTimer()
    {
        if (_idleTimeoutTimer != null)
        {
            _idleTimeoutTimer.Stop();
            _idleTimeoutTimer = null;
        }
    }

    private static void DismissInternal(bool instant = false)
    {
        lock (_lock)
        {
            _isShowing = false;
            _isPreviewMode = false;
            CancelAutoDismissInternal();
            CancelIdleTimeoutTimer();
            _navStack.Clear();
            StateResetRequired?.Invoke();

            if (_currentOverlay != null && _currentOverlay.IsShowing)
            {
                _currentOverlay.Dismiss(instant);
            }
        }
    }

    public static void UpdateScale(double scale)
    {
        ScaleFactor = scale;
        _currentOverlay?.SetScale(scale);
    }

    public static void UpdatePosition(OverlayPosition position, string? targetDisplay = null)
    {
        CurrentPosition = position;
        if (!string.IsNullOrWhiteSpace(targetDisplay)) TargetDisplay = targetDisplay;

        if (_currentOverlay != null && _currentOverlay.IsShowing)
        {
            var workArea = DisplayMonitorService.GetTargetWorkArea(TargetDisplay, GetGameWindowHandle?.Invoke());
            _currentOverlay.SetPosition(position, workArea);
        }
    }
}
