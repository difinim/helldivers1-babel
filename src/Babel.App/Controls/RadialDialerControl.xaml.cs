using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Babel.Core.Models;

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

    public static readonly DependencyProperty CenterInstructionTextProperty =
        DependencyProperty.Register(
            nameof(CenterInstructionText),
            typeof(string),
            typeof(RadialDialerControl),
            new PropertyMetadata(null, OnRenderPropertyChanged));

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

    public double BackgroundOpacity
    {
        get => (double)GetValue(BackgroundOpacityProperty);
        set => SetValue(BackgroundOpacityProperty, value);
    }

    public string? CenterInstructionText
    {
        get => (string?)GetValue(CenterInstructionTextProperty);
        set => SetValue(CenterInstructionTextProperty, value);
    }

    public event Action<RadialSlice>? SliceClicked;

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
    }

    public void Redraw()
    {
        DialCanvas.Children.Clear();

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

        // Center content: instruction text when specified (overlay mode), or empty
        if (!string.IsNullOrWhiteSpace(CenterInstructionText))
        {
            var centerText = new TextBlock
            {
                Text = CenterInstructionText,
                FontSize = 9.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromArgb(220, 220, 225, 235)),
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 13,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                MaxWidth = innerRadius * 1.75
            };
            centerText.Measure(new Size(innerRadius * 1.75, double.PositiveInfinity));
            Canvas.SetLeft(centerText, cx - centerText.DesiredSize.Width / 2.0);
            Canvas.SetTop(centerText, cy - centerText.DesiredSize.Height / 2.0);
            DialCanvas.Children.Add(centerText);
        }

        // 8 slices mapping
        var directions = new[]
        {
            (RadialSliceDirection.North, -90.0, "8"),
            (RadialSliceDirection.NorthEast, -45.0, "9"),
            (RadialSliceDirection.East, 0.0, "6"),
            (RadialSliceDirection.SouthEast, 45.0, "3"),
            (RadialSliceDirection.South, 90.0, "2"),
            (RadialSliceDirection.SouthWest, 135.0, "1"),
            (RadialSliceDirection.West, 180.0, "4"),
            (RadialSliceDirection.NorthWest, 225.0, "7")
        };

        const double halfAngleSpan = 21.0; // 42 degree slice with 3 degree gap

        foreach (var (dir, centerAngle, shortcutKey) in directions)
        {
            var slice = Layer.GetSlice(dir);
            double startAngle = centerAngle - halfAngleSpan;
            double endAngle = centerAngle + halfAngleSpan;

            var slicePath = CreateAnnularSector(cx, cy, innerRadius, outerRadius, startAngle, endAngle);

            byte alpha = IsInteractive ? (byte)220 : (byte)(255 * Math.Clamp(BackgroundOpacity, 0.01, 1.0));
            var fillBrush = new SolidColorBrush(Color.FromArgb(alpha, (byte)(layerColor.R * 0.15 + 20), (byte)(layerColor.G * 0.15 + 23), (byte)(layerColor.B * 0.15 + 30)));
            var borderBrush = new SolidColorBrush(Color.FromArgb(120, layerColor.R, layerColor.G, layerColor.B));

            var pathElement = new Path
            {
                Data = slicePath,
                Fill = fillBrush,
                Stroke = borderBrush,
                StrokeThickness = 1.2,
                Cursor = IsInteractive ? Cursors.Hand : Cursors.Arrow,
                Tag = slice
            };

            if (IsInteractive)
            {
                var capturedSlice = slice;
                var hoverBrush = new SolidColorBrush(Color.FromArgb(240, (byte)(layerColor.R * 0.35 + 30), (byte)(layerColor.G * 0.35 + 35), (byte)(layerColor.B * 0.35 + 45)));
                var hoverBorder = new SolidColorBrush(layerColor);

                pathElement.MouseEnter += (s, _) =>
                {
                    pathElement.Fill = hoverBrush;
                    pathElement.Stroke = hoverBorder;
                    pathElement.StrokeThickness = 2.0;
                };

                pathElement.MouseLeave += (s, _) =>
                {
                    pathElement.Fill = fillBrush;
                    pathElement.Stroke = borderBrush;
                    pathElement.StrokeThickness = 1.2;
                };

                pathElement.MouseLeftButtonUp += (s, _) =>
                {
                    SliceClicked?.Invoke(capturedSlice);
                };

                var tooltip = new ToolTip
                {
                    Content = $"{dir} [{capturedSlice.Shortcut}]\n" +
                              $"Name: {(string.IsNullOrWhiteSpace(capturedSlice.SliceName) ? "(None)" : capturedSlice.SliceName)}\n" +
                              $"Message: {(string.IsNullOrWhiteSpace(capturedSlice.MessageText) ? "(Empty)" : capturedSlice.MessageText)}"
                };
                pathElement.ToolTip = tooltip;
            }

            DialCanvas.Children.Add(pathElement);

            // Slice content: Shortcut badge and label
            double midRad = centerAngle * Math.PI / 180.0;
            double midX = cx + midRadius * Math.Cos(midRad);
            double midY = cy + midRadius * Math.Sin(midRad);

            var labelPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                MaxWidth = size * 0.24
            };

            // Shortcut badge
            var badgeText = new TextBlock
            {
                Text = $"[{shortcutKey}]",
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(layerColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 2)
            };
            labelPanel.Children.Add(badgeText);

            // Message / Display text
            string display = slice.DisplayName;
            var textBlock = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(display) ? "—" : display,
                FontSize = 10,
                FontWeight = string.IsNullOrWhiteSpace(slice.SliceName) ? FontWeights.Normal : FontWeights.SemiBold,
                Foreground = string.IsNullOrWhiteSpace(display)
                    ? new SolidColorBrush(Color.FromRgb(0x65, 0x6C, 0x7E))
                    : new SolidColorBrush(Colors.White),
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
