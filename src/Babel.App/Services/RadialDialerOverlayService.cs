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
    private const double InactivityTimeoutSeconds = 10.0;

    public static double ScaleFactor { get; set; } = 1.0;
    public static OverlayPosition CurrentPosition { get; set; } = OverlayPosition.MiddleRight;
    public static string TargetDisplay { get; set; } = "Primary";
    public static int BackgroundOpacityPercent { get; set; } = 30;
    public static double AutoDismissSeconds { get; set; } = 1.5;
    public static bool ResetOnDismiss { get; set; } = true;
    public static Func<IntPtr?>? GetGameWindowHandle { get; set; }

    public static bool IsVisible
    {
        get
        {
            lock (_lock)
            {
                return _currentOverlay != null && _currentOverlay.IsShowing;
            }
        }
    }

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

    public static void OpenOrNavigateBack(IEnumerable<QuickChatLayer> layers)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            OpenOrNavigateBackInternal(layers);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => OpenOrNavigateBackInternal(layers));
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
            DismissInternal();
        }
        else
        {
            app.Dispatcher.BeginInvoke(DismissInternal);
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

    private static void OpenOrNavigateBackInternal(IEnumerable<QuickChatLayer> layers)
    {
        lock (_lock)
        {
            SetLayers(layers);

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
                    // Pop stack one level
                    _navStack.RemoveAt(_navStack.Count - 1);
                    RedrawCurrentLayerInternal();
                }
            }
            else
            {
                // Closed: Open at Root
                ShowRootInternal(layers);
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

        _currentOverlay!.UpdateLayer(current, depth, parentName, BackgroundOpacityPercent, FindLayer);
        _currentOverlay.Show();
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

    private static void DismissInternal()
    {
        lock (_lock)
        {
            CancelAutoDismissInternal();
            CancelIdleTimeoutTimer();
            _navStack.Clear();

            if (_currentOverlay != null && _currentOverlay.IsShowing)
            {
                _currentOverlay.Dismiss();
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
