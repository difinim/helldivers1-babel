using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Babel.App.Services;
using Babel.Core.Models;

namespace Babel.App.Views;

public partial class RadialDialerOverlayWindow : Window
{
    private bool _isClosing;
    private string? _baseCenterInstructionText;

    public bool IsShowing => IsVisible && !_isClosing;
    public OverlayPosition Position { get; set; } = OverlayPosition.MiddleRight;
    public Rect? TargetWorkArea { get; set; }

    public RadialDialerOverlayWindow(double scale = 1.0, OverlayPosition position = OverlayPosition.MiddleRight, Rect? targetWorkArea = null)
    {
        InitializeComponent();
        Position = position;
        TargetWorkArea = targetWorkArea;
        SetScale(scale);

        Loaded += (_, _) => PositionWindow();
        SizeChanged += (_, _) => PositionWindow();
    }

    public void SetScale(double scale)
    {
        if (OverlayScaleTransform != null)
        {
            OverlayScaleTransform.ScaleX = scale;
            OverlayScaleTransform.ScaleY = scale;
            PositionWindow();
        }
    }

    public void SetPosition(OverlayPosition position, Rect? workArea = null)
    {
        Position = position;
        if (workArea.HasValue) TargetWorkArea = workArea.Value;
        PositionWindow();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = NativeWindowMethods.GetWindowLong(hwnd, NativeWindowMethods.GWL_EXSTYLE);
        NativeWindowMethods.SetWindowLong(
            hwnd,
            NativeWindowMethods.GWL_EXSTYLE,
            exStyle | NativeWindowMethods.WS_EX_NOACTIVATE | NativeWindowMethods.WS_EX_TOOLWINDOW | NativeWindowMethods.WS_EX_TOPMOST);
    }

    public void SetHighlightedDirection(RadialSliceDirection? direction)
    {
        DialerControl.SetHighlightedDirection(direction);
    }

    public void SetAutoDismissHint(bool active, bool openedByController)
    {
        if (active && openedByController)
        {
            DialerControl.UpdateCenterInstructionText("[B] Close");
        }
        else
        {
            DialerControl.UpdateCenterInstructionText(_baseCenterInstructionText);
        }
    }

    public void UpdateLayer(
        QuickChatLayer layer,
        int currentDepth,
        string? parentLayerName,
        int opacityPercent,
        Func<string, QuickChatLayer?>? layerLookup = null,
        bool openedByController = false,
        ControllerTriggerCombo controllerCombo = ControllerTriggerCombo.APlusL3,
        string? openBackShortcut = null,
        System.Collections.Generic.IReadOnlyDictionary<RadialSliceDirection, string>? sliceShortcuts = null)
    {
        DialerControl.LayerLookup = layerLookup;
        DialerControl.ShortcutLookup = sliceShortcuts != null
            ? dir => sliceShortcuts.TryGetValue(dir, out var s) && !string.IsNullOrWhiteSpace(s) ? s : dir.GetDefaultShortcut()
            : null;
        DialerControl.SetHighlightedDirection(null);

        string triggerHint = openedByController
            ? $"[{Babel.Core.Services.RadialDialerControllerLogic.GetComboLabel(controllerCombo)}]"
            : $"[{InputBindingHelper.FormatShortLabel(openBackShortcut)}]";

        if (currentDepth <= 1)
        {
            HeaderTitleText.Text = $"Quick Chat  •  {layer.Name}";
            DialerControl.CenterTitleText = layer.Name;
            _baseCenterInstructionText = $"{triggerHint} Close";
            DialerControl.CenterInstructionText = _baseCenterInstructionText;
        }
        else if (currentDepth == 2)
        {
            HeaderTitleText.Text = $"Quick Chat  •  {layer.Name}";
            DialerControl.CenterTitleText = layer.Name;
            _baseCenterInstructionText = $"{triggerHint} Back to {QuickChatLayer.RootLayerName}";
            DialerControl.CenterInstructionText = _baseCenterInstructionText;
        }
        else
        {
            string breadcrumb = string.IsNullOrWhiteSpace(parentLayerName) ? layer.Name : $"{parentLayerName} › {layer.Name}";
            HeaderTitleText.Text = $"Quick Chat  •  {breadcrumb}";
            DialerControl.CenterTitleText = layer.Name;
            _baseCenterInstructionText = $"{triggerHint} Back";
            DialerControl.CenterInstructionText = _baseCenterInstructionText;
        }

        Color layerColor = Color.FromRgb(255, 200, 0);
        try
        {
            if (!string.IsNullOrWhiteSpace(layer.Color))
            {
                var hex = layer.Color.StartsWith('#') ? layer.Color : "#" + layer.Color;
                layerColor = (Color)ColorConverter.ConvertFromString(hex);
            }
        }
        catch { }

        HeaderBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(160, layerColor.R, layerColor.G, layerColor.B));

        // Background opacity range: 1% to 100%
        double opacityFactor = Math.Clamp(opacityPercent / 100.0, 0.01, 1.0);
        byte bgAlpha = (byte)(255 * opacityFactor);
        HeaderBorder.Background = new SolidColorBrush(Color.FromArgb(bgAlpha, 16, 19, 24));

        DialerControl.BackgroundOpacity = opacityFactor;
        DialerControl.Layer = layer;
        DialerControl.Redraw();

        PositionWindow();

        // If not already visible, play fade-in to appear cleanly; layer switching while open is instant without replaying fade-in
        if (!IsVisible)
        {
            PlayFadeIn();
        }
    }

    private void PositionWindow()
    {
        var workArea = TargetWorkArea ?? SystemParameters.WorkArea;
        const double marginX = 20;
        const double marginY = 24;

        double currentWidth = ActualWidth;
        double currentHeight = ActualHeight;

        if (currentWidth <= 0 || currentHeight <= 0)
        {
            if (Content is UIElement root)
            {
                root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (currentWidth <= 0) currentWidth = root.DesiredSize.Width;
                if (currentHeight <= 0) currentHeight = root.DesiredSize.Height;
            }
        }

        double scale = OverlayScaleTransform?.ScaleX ?? 1.0;
        if (currentWidth <= 0) currentWidth = 384 * scale;
        if (currentHeight <= 0) currentHeight = 420 * scale;

        double x = Position switch
        {
            OverlayPosition.TopLeft or OverlayPosition.MiddleLeft or OverlayPosition.BottomLeft =>
                workArea.Left + marginX,
            OverlayPosition.TopCenter or OverlayPosition.Center or OverlayPosition.BottomCenter =>
                workArea.Left + (workArea.Width - currentWidth) / 2.0,
            _ => // TopRight, MiddleRight, BottomRight
                workArea.Right - currentWidth - marginX
        };

        double y = Position switch
        {
            OverlayPosition.TopLeft or OverlayPosition.TopCenter or OverlayPosition.TopRight =>
                workArea.Top + marginY,
            OverlayPosition.MiddleLeft or OverlayPosition.Center or OverlayPosition.MiddleRight =>
                workArea.Top + (workArea.Height - currentHeight) / 2.0,
            _ => // BottomLeft, BottomCenter, BottomRight
                workArea.Bottom - currentHeight - marginY
        };

        Left = Math.Clamp(x, workArea.Left, Math.Max(workArea.Left, workArea.Right - currentWidth));
        Top = Math.Clamp(y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - currentHeight));
    }

    private void PlayFadeIn()
    {
        _isClosing = false;
        if (Resources["FadeInStoryboard"] is Storyboard sb)
        {
            sb.Begin(this);
        }
        else
        {
            Opacity = 1.0;
        }
    }

    public void Dismiss(bool instant = false, Action? onClosed = null)
    {
        if (instant)
        {
            if (Resources["FadeInStoryboard"] is Storyboard fadeIn) fadeIn.Stop(this);
            if (Resources["FadeOutStoryboard"] is Storyboard fadeOut) fadeOut.Stop(this);
            DialerControl.SetHighlightedDirection(null);
            Hide();
            _isClosing = false;
            onClosed?.Invoke();
            return;
        }

        if (_isClosing) return;
        _isClosing = true;
        DialerControl.SetHighlightedDirection(null);

        if (Resources["FadeOutStoryboard"] is Storyboard sb)
        {
            EventHandler? handler = null;
            handler = (s, e) =>
            {
                sb.Completed -= handler;
                Hide();
                _isClosing = false;
                onClosed?.Invoke();
            };
            sb.Completed += handler;
            sb.Begin(this);
        }
        else
        {
            Hide();
            _isClosing = false;
            onClosed?.Invoke();
        }
    }
}
