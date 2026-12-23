using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Babel.Core.Models;
using Babel.Core.Utilities;

namespace Babel.App.Controls;

public partial class RadialDialerControl : UserControl
{
    public static readonly DependencyProperty LayerProperty =
        DependencyProperty.Register(
            nameof(Layer),
            typeof(QuickChatLayer),
            typeof(RadialDialerControl),
            new PropertyMetadata(null, OnLayerPropertyChanged));

    public static readonly DependencyProperty IsInteractiveProperty =
        DependencyProperty.Register(
            nameof(IsInteractive),
            typeof(bool),
            typeof(RadialDialerControl),
            new PropertyMetadata(true, OnRenderPropertyChanged));

    public static readonly DependencyProperty BackgroundOpacityProperty =
        DependencyProperty.Register(
            nameof(BackgroundOpacity),
            typeof(double),
            typeof(RadialDialerControl),
            new PropertyMetadata(1.0, OnRenderPropertyChanged));

    public static readonly DependencyProperty CenterTitleTextProperty =
        DependencyProperty.Register(
            nameof(CenterTitleText),
            typeof(string),
            typeof(RadialDialerControl),
            new PropertyMetadata(null, OnRenderPropertyChanged));

    public static readonly DependencyProperty CenterInstructionTextProperty =
        DependencyProperty.Register(
            nameof(CenterInstructionText),
            typeof(string),
            typeof(RadialDialerControl),
            new PropertyMetadata(null, OnRenderPropertyChanged));

    public static readonly DependencyProperty AllowSlotDragDropProperty =
        DependencyProperty.Register(
            nameof(AllowSlotDragDrop),
            typeof(bool),
            typeof(RadialDialerControl),
            new PropertyMetadata(false, OnRenderPropertyChanged));

    public QuickChatLayer? Layer
    {
        get => (QuickChatLayer?)GetValue(LayerProperty);
        set => SetValue(LayerProperty, value);
    }

    public bool IsInteractive
    {
        get => (bool)GetValue(IsInteractiveProperty);
        set => SetValue(IsInteractiveProperty, value);
    }

    public bool AllowSlotDragDrop
    {
        get => (bool)GetValue(AllowSlotDragDropProperty);
        set => SetValue(AllowSlotDragDropProperty, value);
    }

    public double BackgroundOpacity
    {
        get => (double)GetValue(BackgroundOpacityProperty);
        set => SetValue(BackgroundOpacityProperty, value);
    }

    public string? CenterTitleText
    {
        get => (string?)GetValue(CenterTitleTextProperty);
        set => SetValue(CenterTitleTextProperty, value);
    }

    public string? CenterInstructionText
    {
        get => (string?)GetValue(CenterInstructionTextProperty);
        set => SetValue(CenterInstructionTextProperty, value);
    }

    public Func<string, QuickChatLayer?>? LayerLookup { get; set; }
    public Func<IEnumerable<QuickChatLayer>>? AllLayersProvider { get; set; }
    public Func<RadialSliceDirection, string>? ShortcutLookup { get; set; }

    private string GetSliceFullShortcut(RadialSliceDirection direction)
    {
        var configured = ShortcutLookup?.Invoke(direction);
        return !string.IsNullOrWhiteSpace(configured) ? configured : direction.GetDefaultShortcut();
    }

    private string GetSliceShortLabel(RadialSliceDirection direction)
    {
        var full = GetSliceFullShortcut(direction);
        var defaultShort = direction.GetDefaultShortcut().Replace("NumPad", "");
        return InputBindingHelper.FormatShortLabel(full, defaultShort);
    }

    public event Action<RadialSlice>? SliceClicked;
    public event Action<RadialSlice, RadialSlice>? SlicesSwapped;
    public event Action? SlotModified;
    public event Action<RadialSlice>? OpenLayerRequested;

    public Func<RadialSlice, QuickChatLayer, RadialSlice, bool>? ConfirmOverwriteHandler { get; set; }

    private static RadialSlice? _slotClipboard;
    public static RadialSlice? ClipboardSlice => _slotClipboard;

    public static void CopySliceToClipboard(RadialSlice slice)
    {
        if (slice == null || slice.IsEmpty) return;
        _slotClipboard = new RadialSlice(slice.Direction);
        _slotClipboard.CopyContentFrom(slice);
    }

    public static void ClearClipboard() => _slotClipboard = null;

    public bool PasteSlot(RadialSlice targetSlice)
    {
        if (targetSlice == null || _slotClipboard == null) return false;
        targetSlice.CopyContentFrom(_slotClipboard);
        Redraw();
        SlotModified?.Invoke();
        return true;
    }

    public bool ResetSlot(RadialSlice slice)
    {
        if (slice == null || slice.IsEmpty) return false;
        slice.Clear();
        Redraw();
        SlotModified?.Invoke();
        return true;
    }

    public bool MoveSlot(RadialSlice sourceSlice, QuickChatLayer targetLayer, RadialSlice targetSlice)
    {
        if (sourceSlice == null || targetSlice == null || ReferenceEquals(sourceSlice, targetSlice))
            return false;

        if (sourceSlice.IsEmpty)
            return false;

        if (targetSlice.IsFilled)
        {
            if (!ConfirmOverwrite(sourceSlice, targetLayer, targetSlice))
            {
                return false;
            }
        }

        sourceSlice.MoveContentTo(targetSlice);

        Redraw();
        SlotModified?.Invoke();
        return true;
    }

    private bool ConfirmOverwrite(RadialSlice source, QuickChatLayer targetLayer, RadialSlice targetSlice)
    {
        if (ConfirmOverwriteHandler != null)
        {
            return ConfirmOverwriteHandler(source, targetLayer, targetSlice);
        }

        var owner = Window.GetWindow(this);
        string shortcut = GetSliceShortLabel(targetSlice.Direction);
        string preview = targetSlice.GetPreview(30);
        string prompt = $"The target slot [{shortcut}] {targetSlice.Direction} in '{targetLayer.Name}' is already filled with:\n\n" +
                        $"\"{preview}\"\n\n" +
                        "Do you want to overwrite it?";

        var result = owner != null
            ? MessageBox.Show(owner, prompt, "Confirm Overwrite", MessageBoxButton.YesNo, MessageBoxImage.Warning)
            : MessageBox.Show(prompt, "Confirm Overwrite", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        return result == MessageBoxResult.Yes;
    }

    private Point _dragStartPos;
    private RadialSlice? _potentialDragSlice;
    private Path? _potentialDragSourceElement;
    private bool _isDragging;
    private const string DataFormatSlice = "Babel.RadialSlice";

    private const double SnapOutDistancePx = 7.0;

    private sealed record SliceVisual(
        Path Path,
        UIElement LabelPanel,
        TranslateTransform PathTransform,
        TranslateTransform LabelTransform,
        double UnitX,
        double UnitY,
        double IndicatorAngleDeg,
        SolidColorBrush NormalFill,
        SolidColorBrush NormalStroke,
        SolidColorBrush HighlightFill,
        SolidColorBrush HighlightStroke);

    private readonly Dictionary<RadialSliceDirection, SliceVisual> _sliceVisuals = new();
    private RadialSliceDirection? _highlightedDirection;
    private Path? _snapIndicatorPath;
    private RotateTransform? _snapIndicatorTransform;
    private StackPanel? _centerPanel;
    private TextBlock? _centerInstructionBlock;
    private double _lastCx;
    private double _lastCy;
    private double _lastInnerRadius;

    public RadialSliceDirection? HighlightedDirection => _highlightedDirection;

    public void UpdateCenterInstructionText(string? text)
    {
        if (_centerInstructionBlock != null && _centerPanel != null)
        {
            _centerInstructionBlock.Text = text ?? string.Empty;
            _centerPanel.Measure(new Size(_lastInnerRadius * 1.8, double.PositiveInfinity));
            Canvas.SetLeft(_centerPanel, _lastCx - _centerPanel.DesiredSize.Width / 2.0);
            Canvas.SetTop(_centerPanel, _lastCy - _centerPanel.DesiredSize.Height / 2.0);
        }
        else
        {
            CenterInstructionText = text;
        }
    }

    public void SetHighlightedDirection(RadialSliceDirection? direction)
    {
        if (_highlightedDirection == direction) return;

        var previousDirection = _highlightedDirection;
        if (previousDirection.HasValue && _sliceVisuals.TryGetValue(previousDirection.Value, out var prev))
        {
            prev.Path.Fill = prev.NormalFill;
            prev.Path.Stroke = prev.NormalStroke;
            prev.Path.StrokeThickness = 1.2;
            Canvas.SetZIndex(prev.Path, 0);
            Canvas.SetZIndex(prev.LabelPanel, 1);
            AnimateSliceOffset(prev, 0.0, 0.0, isSnappingOut: false);
        }

        _highlightedDirection = direction;

        if (_highlightedDirection.HasValue && _sliceVisuals.TryGetValue(_highlightedDirection.Value, out var next))
        {
            next.Path.Fill = next.HighlightFill;
            next.Path.Stroke = next.HighlightStroke;
            next.Path.StrokeThickness = 2.5;
            Canvas.SetZIndex(next.Path, 10);
            Canvas.SetZIndex(next.LabelPanel, 11);
            AnimateSliceOffset(next, next.UnitX * SnapOutDistancePx, next.UnitY * SnapOutDistancePx, isSnappingOut: true);
            UpdateSnapIndicator(next.IndicatorAngleDeg, next.HighlightStroke, wasHidden: !previousDirection.HasValue);
        }
        else
        {
            HideSnapIndicator();
        }
    }

    private static void AnimateSliceOffset(SliceVisual visual, double targetX, double targetY, bool isSnappingOut)
    {
        var duration = TimeSpan.FromMilliseconds(isSnappingOut ? 90 : 75);
        IEasingFunction easing = isSnappingOut
            ? new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut }
            : new CubicEase { EasingMode = EasingMode.EaseOut };

        var animX = new DoubleAnimation(targetX, duration) { EasingFunction = easing };
        var animY = new DoubleAnimation(targetY, duration) { EasingFunction = easing };

        visual.PathTransform.BeginAnimation(TranslateTransform.XProperty, animX);
        visual.PathTransform.BeginAnimation(TranslateTransform.YProperty, animY);
        visual.LabelTransform.BeginAnimation(TranslateTransform.XProperty, animX);
        visual.LabelTransform.BeginAnimation(TranslateTransform.YProperty, animY);
    }

    private void UpdateSnapIndicator(double targetAngleDeg, Brush accentBrush, bool wasHidden)
    {
        if (_snapIndicatorPath == null || _snapIndicatorTransform == null) return;

        _snapIndicatorPath.Fill = accentBrush;

        if (wasHidden)
        {
            _snapIndicatorTransform.BeginAnimation(RotateTransform.AngleProperty, null);
            _snapIndicatorTransform.Angle = targetAngleDeg;

            var fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(60))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            _snapIndicatorPath.BeginAnimation(OpacityProperty, fadeIn);
        }
        else
        {
            double currentAngle = _snapIndicatorTransform.Angle;
            double delta = ((targetAngleDeg - currentAngle + 540.0) % 360.0) - 180.0;
            double destAngle = currentAngle + delta;

            var rotateAnim = new DoubleAnimation(destAngle, TimeSpan.FromMilliseconds(80))
            {
                EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut }
            };
            _snapIndicatorTransform.BeginAnimation(RotateTransform.AngleProperty, rotateAnim);

            if (_snapIndicatorPath.Opacity < 0.99)
            {
                var fadeIn = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(50));
                _snapIndicatorPath.BeginAnimation(OpacityProperty, fadeIn);
            }
        }
    }

    private void HideSnapIndicator()
    {
        if (_snapIndicatorPath == null) return;

        var fadeOut = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(70))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        _snapIndicatorPath.BeginAnimation(OpacityProperty, fadeOut);
    }

    private static void OnLayerPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is RadialDialerControl control)
        {
            control.Redraw();
        }
    }

    private static void OnRenderPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is RadialDialerControl control)
        {
            control.Redraw();
        }
    }

    public RadialDialerControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Redraw();
        SizeChanged += (_, _) => Redraw();

        AllowDrop = true;
        DragOver += (_, e) =>
        {
            if (!e.Handled)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
            }
        };
        Drop += (_, e) =>
        {
            if (!e.Handled)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
            }
        };
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);

        if (!AllowSlotDragDrop || _isDragging || _potentialDragSourceElement == null || _potentialDragSlice == null)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _potentialDragSlice = null;
            _potentialDragSourceElement = null;
            return;
        }

        var currentPos = e.GetPosition(this);
        var diff = currentPos - _dragStartPos;

        if (Math.Abs(diff.X) >= SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(diff.Y) >= SystemParameters.MinimumVerticalDragDistance)
        {
            var sliceToDrag = _potentialDragSlice;
            var sourceElement = _potentialDragSourceElement;
            _potentialDragSlice = null;
            _potentialDragSourceElement = null;

            StartSlotDrag(sourceElement, sliceToDrag);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _potentialDragSlice = null;
        _potentialDragSourceElement = null;
    }

    private void StartSlotDrag(Path sourceElement, RadialSlice sliceToDrag)
    {
        _isDragging = true;
        sourceElement.Opacity = 0.5;

        try
        {
            var data = new DataObject(DataFormatSlice, sliceToDrag);
            DragDrop.DoDragDrop(sourceElement, data, DragDropEffects.Move);
        }
        catch
        {
            // Ignore drag-drop cancellation or interop issues
        }
        finally
        {
            _isDragging = false;
            sourceElement.Opacity = 1.0;
        }
    }

    public void Redraw()
    {
        DialCanvas.Children.Clear();
        _sliceVisuals.Clear();
        _snapIndicatorPath = null;
        _snapIndicatorTransform = null;
        _centerPanel = null;
        _centerInstructionBlock = null;

        if (Layer == null) return;

        double size = Math.Min(ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height);
        if (double.IsNaN(size) || size <= 0) size = 360;

        DialCanvas.Width = size;
        DialCanvas.Height = size;

        double cx = size / 2.0;
        double cy = size / 2.0;
        double outerRadius = size * 0.46;
        double innerRadius = size * 0.18;
        double midRadius = (innerRadius + outerRadius) / 2.0;
        _lastCx = cx;
        _lastCy = cy;
        _lastInnerRadius = innerRadius;

        Color layerColor = Color.FromRgb(255, 200, 0); // Gold
        try
        {
            if (!string.IsNullOrWhiteSpace(Layer.Color))
            {
                var hex = Layer.Color.StartsWith('#') ? Layer.Color : "#" + Layer.Color;
                layerColor = (Color)ColorConverter.ConvertFromString(hex);
            }
        }
        catch { }

        // Background of center empty circle
        var centerHole = new Ellipse
        {
            Width = innerRadius * 2,
            Height = innerRadius * 2,
            Fill = new SolidColorBrush(Color.FromArgb(IsInteractive ? (byte)240 : (byte)(255 * Math.Clamp(BackgroundOpacity * 0.7, 0.05, 0.95)), 18, 20, 26)),
            Stroke = new SolidColorBrush(Color.FromArgb(160, layerColor.R, layerColor.G, layerColor.B)),
            StrokeThickness = 1.5
        };
        Canvas.SetLeft(centerHole, cx - innerRadius);
        Canvas.SetTop(centerHole, cy - innerRadius);
        DialCanvas.Children.Add(centerHole);

        // Center content: Title and/or instruction text
        if (!string.IsNullOrWhiteSpace(CenterTitleText) || !string.IsNullOrWhiteSpace(CenterInstructionText))
        {
            var centerPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                MaxWidth = innerRadius * 1.8
            };

            if (!string.IsNullOrWhiteSpace(CenterTitleText))
            {
                var titleBlock = new TextBlock
                {
                    Text = CenterTitleText,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(layerColor),
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = innerRadius * 1.8,
                    Margin = new Thickness(0, 0, 0, 2)
                };
                centerPanel.Children.Add(titleBlock);
            }

            if (!string.IsNullOrWhiteSpace(CenterInstructionText))
            {
                var instructionBlock = new TextBlock
                {
                    Text = CenterInstructionText,
                    FontSize = 9.0,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(Color.FromArgb(215, 220, 225, 235)),
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 12,
                    LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                    MaxWidth = innerRadius * 1.8
                };
                centerPanel.Children.Add(instructionBlock);
                _centerInstructionBlock = instructionBlock;
            }

            _centerPanel = centerPanel;
            centerPanel.Measure(new Size(innerRadius * 1.8, double.PositiveInfinity));
            Canvas.SetLeft(centerPanel, cx - centerPanel.DesiredSize.Width / 2.0);
            Canvas.SetTop(centerPanel, cy - centerPanel.DesiredSize.Height / 2.0);
            Canvas.SetZIndex(centerPanel, 15);
            DialCanvas.Children.Add(centerPanel);
        }

        // Center-ring directional snap chevron (points North at Angle=0, rotates around wheel center)
        var chevronGeom = new StreamGeometry();
        using (var ctx = chevronGeom.Open())
        {
            ctx.BeginFigure(new Point(cx, cy - innerRadius - 8.5), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(cx + 6.0, cy - innerRadius + 0.5), isStroked: false, isSmoothJoin: false);
            ctx.LineTo(new Point(cx, cy - innerRadius - 2.0), isStroked: false, isSmoothJoin: false);
            ctx.LineTo(new Point(cx - 6.0, cy - innerRadius + 0.5), isStroked: false, isSmoothJoin: false);
        }
        chevronGeom.Freeze();

        _snapIndicatorTransform = new RotateTransform(0, cx, cy);
        _snapIndicatorPath = new Path
        {
            Data = chevronGeom,
            Fill = new SolidColorBrush(layerColor),
            Opacity = 0.0,
            IsHitTestVisible = false,
            RenderTransform = _snapIndicatorTransform
        };
        Canvas.SetZIndex(_snapIndicatorPath, 20);
        DialCanvas.Children.Add(_snapIndicatorPath);

        // 8 slices mapping (clockwise from North)
        var directions = new[]
        {
            (RadialSliceDirection.North, -90.0),
            (RadialSliceDirection.NorthEast, -45.0),
            (RadialSliceDirection.East, 0.0),
            (RadialSliceDirection.SouthEast, 45.0),
            (RadialSliceDirection.South, 90.0),
            (RadialSliceDirection.SouthWest, 135.0),
            (RadialSliceDirection.West, 180.0),
            (RadialSliceDirection.NorthWest, 225.0)
        };

        const double halfAngleSpan = 21.0; // 42 degree slice with 3 degree gap

        foreach (var (dir, centerAngle) in directions)
        {
            var shortcutKey = GetSliceShortLabel(dir);
            var fullShortcut = GetSliceFullShortcut(dir);
            var slice = Layer.GetSlice(dir);
            double startAngle = centerAngle - halfAngleSpan;
            double endAngle = centerAngle + halfAngleSpan;

            var slicePath = CreateAnnularSector(cx, cy, innerRadius, outerRadius, startAngle, endAngle);

            bool isEmpty = slice.SlotType == RadialSlotType.Empty;
            Color sliceColor = layerColor;
            string displayLabel = slice.DisplayName;

            if (slice.SlotType == RadialSlotType.Layer)
            {
                QuickChatLayer? targetLayer = null;
                if (!string.IsNullOrWhiteSpace(slice.TargetLayerId))
                {
                    targetLayer = LayerLookup?.Invoke(slice.TargetLayerId);
                }

                if (targetLayer != null)
                {
                    if (ColorHelper.TryParseHex(targetLayer.Color, out byte tr, out byte tg, out byte tb))
                    {
                        sliceColor = Color.FromRgb(tr, tg, tb);
                    }
                    displayLabel = $"[+] {targetLayer.Name}";
                }
                else if (!string.IsNullOrWhiteSpace(slice.TargetLayerColor) &&
                         ColorHelper.TryParseHex(slice.TargetLayerColor, out byte tr, out byte tg, out byte tb))
                {
                    sliceColor = Color.FromRgb(tr, tg, tb);
                }
            }

            byte alpha = IsInteractive ? (byte)220 : (byte)(255 * Math.Clamp(BackgroundOpacity, 0.01, 1.0));

            SolidColorBrush fillBrush;
            SolidColorBrush borderBrush;
            SolidColorBrush hoverBrush;
            SolidColorBrush hoverBorder;

            if (isEmpty)
            {
                fillBrush = new SolidColorBrush(Color.FromArgb(alpha, 20, 22, 28));
                borderBrush = new SolidColorBrush(Color.FromArgb(50, 90, 95, 110));
                hoverBrush = new SolidColorBrush(Color.FromArgb(220, 32, 35, 45));
                hoverBorder = new SolidColorBrush(Color.FromArgb(140, 140, 150, 170));
            }
            else
            {
                fillBrush = new SolidColorBrush(Color.FromArgb(alpha, (byte)(sliceColor.R * 0.15 + 20), (byte)(sliceColor.G * 0.15 + 23), (byte)(sliceColor.B * 0.15 + 30)));
                borderBrush = new SolidColorBrush(Color.FromArgb(130, sliceColor.R, sliceColor.G, sliceColor.B));
                hoverBrush = new SolidColorBrush(Color.FromArgb(240, (byte)(sliceColor.R * 0.35 + 30), (byte)(sliceColor.G * 0.35 + 35), (byte)(sliceColor.B * 0.35 + 45)));
                hoverBorder = new SolidColorBrush(sliceColor);
            }

            double midRad = centerAngle * Math.PI / 180.0;
            double unitX = Math.Cos(midRad);
            double unitY = Math.Sin(midRad);
            double indicatorAngleDeg = (centerAngle + 90.0 + 360.0) % 360.0;

            bool isHighlighted = _highlightedDirection == dir;
            var pathTransform = new TranslateTransform(
                isHighlighted ? unitX * SnapOutDistancePx : 0.0,
                isHighlighted ? unitY * SnapOutDistancePx : 0.0);
            var labelTransform = new TranslateTransform(
                isHighlighted ? unitX * SnapOutDistancePx : 0.0,
                isHighlighted ? unitY * SnapOutDistancePx : 0.0);

            var pathElement = new Path
            {
                Data = slicePath,
                Fill = isHighlighted ? hoverBrush : fillBrush,
                Stroke = isHighlighted ? hoverBorder : borderBrush,
                StrokeThickness = isHighlighted ? 2.5 : 1.2,
                Cursor = IsInteractive ? Cursors.Hand : Cursors.Arrow,
                RenderTransform = pathTransform,
                Tag = slice
            };
            Canvas.SetZIndex(pathElement, isHighlighted ? 10 : 0);

            if (isHighlighted && _snapIndicatorPath != null && _snapIndicatorTransform != null)
            {
                _snapIndicatorTransform.Angle = indicatorAngleDeg;
                _snapIndicatorPath.Fill = hoverBorder;
                _snapIndicatorPath.Opacity = 1.0;
            }

            if (IsInteractive)
            {
                var capturedSlice = slice;

                pathElement.MouseEnter += (s, _) =>
                {
                    if (_isDragging) return;
                    pathElement.Fill = hoverBrush;
                    pathElement.Stroke = hoverBorder;
                    pathElement.StrokeThickness = 2.0;
                };

                pathElement.MouseLeave += (s, _) =>
                {
                    if (_isDragging) return;
                    pathElement.Fill = fillBrush;
                    pathElement.Stroke = borderBrush;
                    pathElement.StrokeThickness = 1.2;
                };

                if (AllowSlotDragDrop)
                {
                    pathElement.MouseLeftButtonDown += (s, e) =>
                    {
                        if (capturedSlice.SlotType != RadialSlotType.Empty)
                        {
                            _potentialDragSlice = capturedSlice;
                            _potentialDragSourceElement = pathElement;
                            _dragStartPos = e.GetPosition(this);
                        }
                        else
                        {
                            _potentialDragSlice = capturedSlice;
                            _potentialDragSourceElement = null;
                        }
                        e.Handled = true;
                    };

                    pathElement.MouseLeftButtonUp += (s, e) =>
                    {
                        if (_potentialDragSlice == capturedSlice)
                        {
                            _potentialDragSlice = null;
                            _potentialDragSourceElement = null;
                            SliceClicked?.Invoke(capturedSlice);
                            e.Handled = true;
                        }
                    };

                    pathElement.AllowDrop = true;

                    var dropHighlightBrush = new SolidColorBrush(Color.FromArgb(220, 60, 55, 20));
                    var dropHighlightBorder = new SolidColorBrush(Color.FromRgb(255, 230, 0)); // Helldivers yellow

                    pathElement.DragEnter += (s, e) =>
                    {
                        if (e.Data.GetDataPresent(DataFormatSlice) &&
                            e.Data.GetData(DataFormatSlice) is RadialSlice sourceSlice &&
                            sourceSlice != capturedSlice)
                        {
                            e.Effects = DragDropEffects.Move;
                            pathElement.Fill = dropHighlightBrush;
                            pathElement.Stroke = dropHighlightBorder;
                            pathElement.StrokeThickness = 2.5;
                        }
                        else
                        {
                            e.Effects = DragDropEffects.None;
                        }
                        e.Handled = true;
                    };

                    pathElement.DragOver += (s, e) =>
                    {
                        if (e.Data.GetDataPresent(DataFormatSlice) &&
                            e.Data.GetData(DataFormatSlice) is RadialSlice sourceSlice &&
                            sourceSlice != capturedSlice)
                        {
                            e.Effects = DragDropEffects.Move;
                        }
                        else
                        {
                            e.Effects = DragDropEffects.None;
                        }
                        e.Handled = true;
                    };

                    pathElement.DragLeave += (s, e) =>
                    {
                        pathElement.Fill = fillBrush;
                        pathElement.Stroke = borderBrush;
                        pathElement.StrokeThickness = 1.2;
                        e.Handled = true;
                    };

                    pathElement.Drop += (s, e) =>
                    {
                        pathElement.Fill = fillBrush;
                        pathElement.Stroke = borderBrush;
                        pathElement.StrokeThickness = 1.2;

                        if (e.Data.GetDataPresent(DataFormatSlice) &&
                            e.Data.GetData(DataFormatSlice) is RadialSlice sourceSlice &&
                            sourceSlice != capturedSlice)
                        {
                            e.Effects = DragDropEffects.Move;
                            e.Handled = true;

                            Dispatcher.BeginInvoke(() =>
                            {
                                sourceSlice.SwapContentWith(capturedSlice);
                                Redraw();
                                SlicesSwapped?.Invoke(sourceSlice, capturedSlice);
                                SlotModified?.Invoke();
                            });
                        }
                        else
                        {
                            e.Effects = DragDropEffects.None;
                            e.Handled = true;
                        }
                    };
                }
                else
                {
                    pathElement.MouseLeftButtonUp += (s, _) =>
                    {
                        SliceClicked?.Invoke(capturedSlice);
                    };
                }

                SetupSlotContextMenu(pathElement, capturedSlice);

                string tooltipText;
                string dragHint = (AllowSlotDragDrop && slice.SlotType != RadialSlotType.Empty) ? "\n(Drag to swap, right-click for menu, click to edit)" : "\n(Right-click for menu, click to edit)";
                if (slice.SlotType == RadialSlotType.Layer)
                {
                    tooltipText = $"{dir} [{fullShortcut}]\n" +
                                  $"Opens Layer: {(string.IsNullOrWhiteSpace(slice.TargetLayerName) ? "(Layer)" : slice.TargetLayerName)}" +
                                  dragHint;
                }
                else if (slice.SlotType == RadialSlotType.Message)
                {
                    tooltipText = $"{dir} [{fullShortcut}]\n" +
                                  $"Name: {(string.IsNullOrWhiteSpace(capturedSlice.SliceName) ? "(None)" : capturedSlice.SliceName)}\n" +
                                  $"Message: {(string.IsNullOrWhiteSpace(capturedSlice.MessageText) ? "(Empty)" : capturedSlice.MessageText)}" +
                                  dragHint;
                }
                else
                {
                    tooltipText = $"{dir} [{fullShortcut}]\n(Empty slot - click to configure)";
                }

                pathElement.ToolTip = new ToolTip { Content = tooltipText };
            }

            DialCanvas.Children.Add(pathElement);

            // Slice content: Shortcut badge and label
            double midX = cx + midRadius * unitX;
            double midY = cy + midRadius * unitY;

            var labelPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                RenderTransform = labelTransform,
                MaxWidth = size * 0.24
            };
            Canvas.SetZIndex(labelPanel, isHighlighted ? 11 : 1);

            _sliceVisuals[dir] = new SliceVisual(
                pathElement,
                labelPanel,
                pathTransform,
                labelTransform,
                unitX,
                unitY,
                indicatorAngleDeg,
                fillBrush,
                borderBrush,
                hoverBrush,
                hoverBorder);

            // Shortcut badge
            var badgeText = new TextBlock
            {
                Text = $"[{shortcutKey}]",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = isEmpty
                    ? new SolidColorBrush(Color.FromRgb(0x65, 0x6C, 0x7E))
                    : new SolidColorBrush(sliceColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 2)
            };
            labelPanel.Children.Add(badgeText);

            // Message / Display text
            var textBlock = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(displayLabel) ? "—" : displayLabel,
                FontSize = 10,
                FontWeight = slice.SlotType == RadialSlotType.Layer ? FontWeights.Bold : (string.IsNullOrWhiteSpace(slice.SliceName) ? FontWeights.Normal : FontWeights.SemiBold),
                Foreground = isEmpty
                    ? new SolidColorBrush(Color.FromRgb(0x55, 0x5C, 0x6E))
                    : (slice.SlotType == RadialSlotType.Layer
                        ? new SolidColorBrush(sliceColor)
                        : new SolidColorBrush(Colors.White)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                MaxWidth = size * 0.22
            };
            labelPanel.Children.Add(textBlock);

            labelPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(labelPanel, midX - labelPanel.DesiredSize.Width / 2.0);
            Canvas.SetTop(labelPanel, midY - labelPanel.DesiredSize.Height / 2.0);
            DialCanvas.Children.Add(labelPanel);
        }
    }

    private void SetupSlotContextMenu(Path pathElement, RadialSlice slice)
    {
        var menu = new ContextMenu();
        if (TryFindResource("SlotContextMenuStyle") is Style ctxStyle)
        {
            menu.Style = ctxStyle;
        }
        if (TryFindResource("SlotMenuItemStyle") is Style itemStyle)
        {
            menu.Resources[typeof(MenuItem)] = itemStyle;
        }
        if (TryFindResource("SlotSeparatorStyle") is Style sepStyle)
        {
            menu.Resources[typeof(Separator)] = sepStyle;
        }

        pathElement.ContextMenu = menu;
        pathElement.ContextMenuOpening += (s, e) =>
        {
            if (!IsInteractive)
            {
                e.Handled = true;
                return;
            }

            PopulateSlotContextMenu(menu, slice);
        };
    }

    private void PopulateSlotContextMenu(ContextMenu menu, RadialSlice capturedSlice)
    {
        menu.Items.Clear();

        var itemStyle = TryFindResource("SlotMenuItemStyle") as Style;
        var sepStyle = TryFindResource("SlotSeparatorStyle") as Style;

        // Open Layer (only for slots filled with a reference to open another layer)
        if (capturedSlice.SlotType == RadialSlotType.Layer && !string.IsNullOrWhiteSpace(capturedSlice.TargetLayerId))
        {
            var openLayerItem = new MenuItem
            {
                Header = "Open Layer",
                FontWeight = FontWeights.SemiBold,
                Style = itemStyle
            };
            openLayerItem.Click += (_, _) => OpenLayerRequested?.Invoke(capturedSlice);
            menu.Items.Add(openLayerItem);
        }

        // Edit
        var editItem = new MenuItem
        {
            Header = "Edit",
            Style = itemStyle
        };
        editItem.Click += (_, _) => SliceClicked?.Invoke(capturedSlice);
        menu.Items.Add(editItem);

        var topSeparator = new Separator();
        if (sepStyle != null)
        {
            topSeparator.Style = sepStyle;
        }
        menu.Items.Add(topSeparator);

        // Copy
        var copyItem = new MenuItem
        {
            Header = "Copy",
            InputGestureText = "Ctrl+C",
            IsEnabled = capturedSlice.IsFilled,
            Style = itemStyle
        };
        copyItem.Click += (_, _) => CopySliceToClipboard(capturedSlice);
        menu.Items.Add(copyItem);

        // Paste
        var pasteItem = new MenuItem
        {
            Header = "Paste",
            InputGestureText = "Ctrl+V",
            IsEnabled = ClipboardSlice != null,
            Style = itemStyle
        };
        pasteItem.Click += (_, _) => PasteSlot(capturedSlice);
        menu.Items.Add(pasteItem);

        // Reset
        var resetItem = new MenuItem
        {
            Header = "Reset",
            InputGestureText = "Del",
            IsEnabled = capturedSlice.IsFilled,
            Style = itemStyle
        };
        resetItem.Click += (_, _) => ResetSlot(capturedSlice);
        menu.Items.Add(resetItem);

        var separator = new Separator();
        if (sepStyle != null)
        {
            separator.Style = sepStyle;
        }
        menu.Items.Add(separator);

        // Move
        var moveItem = new MenuItem
        {
            Header = "Move",
            IsEnabled = capturedSlice.IsFilled,
            Style = itemStyle
        };

        var allLayers = AllLayersProvider?.Invoke() ?? (Layer != null ? new[] { Layer } : Array.Empty<QuickChatLayer>());
        var directions = new[]
        {
            RadialSliceDirection.SouthWest,
            RadialSliceDirection.South,
            RadialSliceDirection.SouthEast,
            RadialSliceDirection.West,
            RadialSliceDirection.East,
            RadialSliceDirection.NorthWest,
            RadialSliceDirection.North,
            RadialSliceDirection.NorthEast
        };

        foreach (var layer in allLayers)
        {
            var layerItem = new MenuItem { Style = itemStyle };
            var layerHeaderPanel = new StackPanel { Orientation = Orientation.Horizontal };
            if (ColorHelper.TryParseHex(layer.Color, out byte lr, out byte lg, out byte lb))
            {
                var colorSquare = new Rectangle
                {
                    Width = 10,
                    Height = 10,
                    RadiusX = 2,
                    RadiusY = 2,
                    Fill = new SolidColorBrush(Color.FromRgb(lr, lg, lb)),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                layerHeaderPanel.Children.Add(colorSquare);
            }
            layerHeaderPanel.Children.Add(new TextBlock { Text = layer.Name, VerticalAlignment = VerticalAlignment.Center });
            if (layer.IsRoot)
            {
                var rootBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x32, 0x45)),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(4, 1, 4, 1),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                rootBadge.Child = new TextBlock
                {
                    Text = "ROOT",
                    FontSize = 9,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x00))
                };
                layerHeaderPanel.Children.Add(rootBadge);
            }
            layerItem.Header = layerHeaderPanel;

            foreach (var dir in directions)
            {
                var targetSlice = layer.GetSlice(dir);
                string shortcutKey = GetSliceShortLabel(dir);
                string preview = targetSlice.GetPreview(24);
                bool isSameSlot = (Layer != null && layer.Id == Layer.Id && dir == capturedSlice.Direction);

                var slotItem = new MenuItem
                {
                    Header = $"[{shortcutKey}] {preview}",
                    IsEnabled = !isSameSlot,
                    Style = itemStyle
                };

                slotItem.Click += (_, _) => MoveSlot(capturedSlice, layer, targetSlice);
                layerItem.Items.Add(slotItem);
            }

            moveItem.Items.Add(layerItem);
        }

        menu.Items.Add(moveItem);
    }

    private static PathGeometry CreateAnnularSector(double cx, double cy, double rInner, double rOuter, double startDeg, double endDeg)
    {
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = endDeg * Math.PI / 180.0;

        Point p1 = new(cx + rInner * Math.Cos(startRad), cy + rInner * Math.Sin(startRad));
        Point p2 = new(cx + rOuter * Math.Cos(startRad), cy + rOuter * Math.Sin(startRad));
        Point p3 = new(cx + rOuter * Math.Cos(endRad), cy + rOuter * Math.Sin(endRad));
        Point p4 = new(cx + rInner * Math.Cos(endRad), cy + rInner * Math.Sin(endRad));

        var figure = new PathFigure { StartPoint = p1, IsClosed = true, IsFilled = true };
        figure.Segments.Add(new LineSegment(p2, true));
        figure.Segments.Add(new ArcSegment(p3, new Size(rOuter, rOuter), 0, false, SweepDirection.Clockwise, true));
        figure.Segments.Add(new LineSegment(p4, true));
        figure.Segments.Add(new ArcSegment(p1, new Size(rInner, rInner), 0, false, SweepDirection.Counterclockwise, true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
