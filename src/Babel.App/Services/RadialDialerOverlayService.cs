using System;
using System.Collections.Generic;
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
    private static int _activeLayerIndex = 0;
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

    public static QuickChatLayer? CurrentLayer
    {
        get
        {
            lock (_lock)
            {
                if (_layers.Count == 0) return null;
                if (_activeLayerIndex < 0 || _activeLayerIndex >= _layers.Count) _activeLayerIndex = 0;
                return _layers[_activeLayerIndex];
            }
        }
    }

    public static void SetLayers(IEnumerable<QuickChatLayer> layers)
    {
        lock (_lock)
        {
            _layers = new List<QuickChatLayer>(layers);
            if (_activeLayerIndex >= _layers.Count)
            {
                _activeLayerIndex = 0;
            }
        }
    }

    public static void ShowOrNextLayer(IEnumerable<QuickChatLayer> layers)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            ShowOrNextLayerInternal(layers);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => ShowOrNextLayerInternal(layers));
        }
    }

    public static void Show(IEnumerable<QuickChatLayer> layers)
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            ShowInternal(layers);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => ShowInternal(layers));
        }
    }

    public static void CycleNextLayer()
    {
        var app = Application.Current;
        if (app == null) return;

        if (app.Dispatcher.CheckAccess())
        {
            CycleNextLayerInternal();
        }
        else
        {
            app.Dispatcher.BeginInvoke(CycleNextLayerInternal);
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

    private static void ShowOrNextLayerInternal(IEnumerable<QuickChatLayer> layers)
    {
        lock (_lock)
        {
            SetLayers(layers);

            if (_currentOverlay != null && _currentOverlay.IsShowing)
            {
                // Already open, cycle to next layer
                CycleNextLayerInternal();
            }
            else
            {
                // Open at current active layer
                ShowInternal(layers);
            }
        }
    }

    private static void ShowInternal(IEnumerable<QuickChatLayer> layers)
    {
        lock (_lock)
        {
            SetLayers(layers);
            if (_layers.Count == 0) return;

            CancelAutoDismissInternal();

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

            var layer = _layers[_activeLayerIndex];
            _currentOverlay.UpdateLayer(layer, _activeLayerIndex + 1, _layers.Count, BackgroundOpacityPercent);
            _currentOverlay.Show();
            RestartIdleTimeoutTimer();
        }
    }

    private static void CycleNextLayerInternal()
    {
        lock (_lock)
        {
            if (_layers.Count == 0) return;

            CancelAutoDismissInternal();

            _activeLayerIndex = (_activeLayerIndex + 1) % _layers.Count;
            var layer = _layers[_activeLayerIndex];

            if (_currentOverlay != null && _currentOverlay.IsShowing)
            {
                _currentOverlay.UpdateLayer(layer, _activeLayerIndex + 1, _layers.Count, BackgroundOpacityPercent);
                RestartIdleTimeoutTimer();
            }
        }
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
            if (ResetOnDismiss)
            {
                _activeLayerIndex = 0;
            }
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
