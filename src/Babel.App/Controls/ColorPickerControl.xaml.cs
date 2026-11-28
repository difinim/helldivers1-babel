using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Babel.Core.Utilities;

namespace Babel.App.Controls;

public partial class ColorPickerControl : UserControl
{
    public static readonly DependencyProperty SelectedColorHexProperty =
        DependencyProperty.Register(
            nameof(SelectedColorHex),
            typeof(string),
            typeof(ColorPickerControl),
            new FrameworkPropertyMetadata(ColorHelper.DefaultColorHex, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedColorHexChanged));

    public static readonly DependencyProperty OriginalColorHexProperty =
        DependencyProperty.Register(
            nameof(OriginalColorHex),
            typeof(string),
            typeof(ColorPickerControl),
            new PropertyMetadata(ColorHelper.DefaultColorHex, OnOriginalColorHexChanged));

    public string SelectedColorHex
    {
        get => (string)GetValue(SelectedColorHexProperty);
        set => SetValue(SelectedColorHexProperty, value);
    }

    public string OriginalColorHex
    {
        get => (string)GetValue(OriginalColorHexProperty);
        set => SetValue(OriginalColorHexProperty, value);
    }

    public event EventHandler<string>? ColorChanged;

    private bool _isUpdating;
    private bool _isDraggingSpectrum;
    private bool _isDraggingHue;

    private double _currentHue = 47.0; // Default gold-ish hue
    private double _currentSaturation = 1.0;
    private double _currentValue = 1.0;

    public ColorPickerControl()
    {
        _isUpdating = true;
        InitializeComponent();
        _isUpdating = false;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateVisualsFromColor(SelectedColorHex);
        UpdateOriginalVisuals(OriginalColorHex);
    }

    private static void OnSelectedColorHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorPickerControl control && !control._isUpdating)
        {
            var newHex = e.NewValue as string;
            control.UpdateVisualsFromColor(newHex);
        }
    }

    private static void OnOriginalColorHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorPickerControl control)
        {
            var hex = e.NewValue as string;
            control.UpdateOriginalVisuals(hex);
        }
    }

    private void UpdateOriginalVisuals(string? hex)
    {
        var norm = ColorHelper.NormalizeHex(hex);
        if (OriginalHexText != null) OriginalHexText.Text = norm;
        if (OriginalPreviewBox != null && ColorHelper.TryParseHex(norm, out byte r, out byte g, out byte b))
        {
            OriginalPreviewBox.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
        }
    }

    public void SetColor(string hex)
    {
        SelectedColorHex = ColorHelper.NormalizeHex(hex);
    }

    private void UpdateVisualsFromColor(string? hex)
    {
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            var normalized = ColorHelper.NormalizeHex(hex);
            if (!ColorHelper.TryParseHex(normalized, out byte r, out byte g, out byte b))
            {
                r = 255;
                g = 200;
                b = 0;
                normalized = ColorHelper.DefaultColorHex;
            }

            ColorHelper.RgbToHsv(r, g, b, out _currentHue, out _currentSaturation, out _currentValue);

            if (RedSlider != null) RedSlider.Value = r;
            if (GreenSlider != null) GreenSlider.Value = g;
            if (BlueSlider != null) BlueSlider.Value = b;

            if (RedTextBox != null) RedTextBox.Text = r.ToString();
            if (GreenTextBox != null) GreenTextBox.Text = g.ToString();
            if (BlueTextBox != null) BlueTextBox.Text = b.ToString();

            if (HexInputTextBox != null) HexInputTextBox.Text = normalized;
            if (CurrentHexText != null) CurrentHexText.Text = normalized;
            if (CurrentPreviewBox != null) CurrentPreviewBox.Background = new SolidColorBrush(Color.FromRgb(r, g, b));

            UpdateHueBarThumbAndSpectrum();
            UpdateSpectrumThumb();
            UpdateSwatchHighlights(normalized);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void UpdateColorFromHsv()
    {
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            ColorHelper.HsvToRgb(_currentHue, _currentSaturation, _currentValue, out byte r, out byte g, out byte b);
            var hex = ColorHelper.RgbToHex(r, g, b);

            if (RedSlider != null) RedSlider.Value = r;
            if (GreenSlider != null) GreenSlider.Value = g;
            if (BlueSlider != null) BlueSlider.Value = b;

            if (RedTextBox != null) RedTextBox.Text = r.ToString();
            if (GreenTextBox != null) GreenTextBox.Text = g.ToString();
            if (BlueTextBox != null) BlueTextBox.Text = b.ToString();

            if (HexInputTextBox != null) HexInputTextBox.Text = hex;
            if (CurrentHexText != null) CurrentHexText.Text = hex;
            if (CurrentPreviewBox != null) CurrentPreviewBox.Background = new SolidColorBrush(Color.FromRgb(r, g, b));

            SelectedColorHex = hex;
            ColorChanged?.Invoke(this, hex);

            UpdateHueBarThumbAndSpectrum();
            UpdateSpectrumThumb();
            UpdateSwatchHighlights(hex);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void UpdateColorFromRgb(byte r, byte g, byte b)
    {
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            ColorHelper.RgbToHsv(r, g, b, out _currentHue, out _currentSaturation, out _currentValue);
            var hex = ColorHelper.RgbToHex(r, g, b);

            if (RedSlider != null) RedSlider.Value = r;
            if (GreenSlider != null) GreenSlider.Value = g;
            if (BlueSlider != null) BlueSlider.Value = b;

            if (RedTextBox != null) RedTextBox.Text = r.ToString();
            if (GreenTextBox != null) GreenTextBox.Text = g.ToString();
            if (BlueTextBox != null) BlueTextBox.Text = b.ToString();

            if (HexInputTextBox != null) HexInputTextBox.Text = hex;
            if (CurrentHexText != null) CurrentHexText.Text = hex;
            if (CurrentPreviewBox != null) CurrentPreviewBox.Background = new SolidColorBrush(Color.FromRgb(r, g, b));

            SelectedColorHex = hex;
            ColorChanged?.Invoke(this, hex);

            UpdateHueBarThumbAndSpectrum();
            UpdateSpectrumThumb();
            UpdateSwatchHighlights(hex);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void UpdateHueBarThumbAndSpectrum()
    {
        if (HueRectangle != null)
        {
            ColorHelper.HsvToRgb(_currentHue, 1.0, 1.0, out byte hr, out byte hg, out byte hb);
            HueRectangle.Fill = new SolidColorBrush(Color.FromRgb(hr, hg, hb));
        }

        if (HueBar != null && HueThumb != null)
        {
            double barHeight = HueBar.ActualHeight > 0 ? HueBar.ActualHeight : 140.0;
            double y = (_currentHue / 360.0) * barHeight;
            Canvas.SetTop(HueThumb, Math.Clamp(y, 0, barHeight));
        }
    }

    private void UpdateSpectrumThumb()
    {
        if (SpectrumGrid != null && SpectrumThumb != null)
        {
            double width = SpectrumGrid.ActualWidth > 0 ? SpectrumGrid.ActualWidth : 170.0;
            double height = SpectrumGrid.ActualHeight > 0 ? SpectrumGrid.ActualHeight : 140.0;

            double x = _currentSaturation * width;
            double y = (1.0 - _currentValue) * height;

            Canvas.SetLeft(SpectrumThumb, Math.Clamp(x, 0, width));
            Canvas.SetTop(SpectrumThumb, Math.Clamp(y, 0, height));
        }
    }

    private void UpdateSwatchHighlights(string hex)
    {
        var norm = ColorHelper.NormalizeHex(hex);
        // We can highlight active swatch buttons that match
        HighlightMatchingSwatches(this, norm);
    }

    private static void HighlightMatchingSwatches(DependencyObject parent, string normHex)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button btn && btn.Tag is string tag)
            {
                var btnHex = ColorHelper.NormalizeHex(tag);
                bool isMatch = string.Equals(btnHex, normHex, StringComparison.OrdinalIgnoreCase);
                btn.BorderThickness = new Thickness(isMatch ? 2.5 : 1.0);
                btn.BorderBrush = isMatch ? new SolidColorBrush(Color.FromRgb(0xFF, 0xE6, 0x00)) : new SolidColorBrush(Color.FromRgb(0x4C, 0x56, 0x6A));
            }
            else
            {
                HighlightMatchingSwatches(child, normHex);
            }
        }
    }

    // 2D Spectrum Mouse Dragging
    private void OnSpectrumMouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSpectrum = true;
        SpectrumGrid.CaptureMouse();
        UpdateSpectrumFromPoint(e.GetPosition(SpectrumGrid));
    }

    private void OnSpectrumMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDraggingSpectrum)
        {
            UpdateSpectrumFromPoint(e.GetPosition(SpectrumGrid));
        }
    }

    private void OnSpectrumMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingSpectrum)
        {
            _isDraggingSpectrum = false;
            SpectrumGrid.ReleaseMouseCapture();
        }
    }

    private void UpdateSpectrumFromPoint(Point p)
    {
        double width = SpectrumGrid.ActualWidth > 0 ? SpectrumGrid.ActualWidth : 170.0;
        double height = SpectrumGrid.ActualHeight > 0 ? SpectrumGrid.ActualHeight : 140.0;

        _currentSaturation = Math.Clamp(p.X / width, 0.0, 1.0);
        _currentValue = Math.Clamp(1.0 - (p.Y / height), 0.0, 1.0);

        UpdateColorFromHsv();
    }

    // Hue Bar Mouse Dragging
    private void OnHueBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingHue = true;
        HueBar.CaptureMouse();
        UpdateHueFromPoint(e.GetPosition(HueBar));
    }

    private void OnHueBarMouseMove(object sender, MouseEventArgs e)
    {
        if (_isDraggingHue)
        {
            UpdateHueFromPoint(e.GetPosition(HueBar));
        }
    }

    private void OnHueBarMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingHue)
        {
            _isDraggingHue = false;
            HueBar.ReleaseMouseCapture();
        }
    }

    private void UpdateHueFromPoint(Point p)
    {
        double height = HueBar.ActualHeight > 0 ? HueBar.ActualHeight : 140.0;
        double normalizedY = Math.Clamp(p.Y / height, 0.0, 1.0);
        _currentHue = normalizedY * 360.0;
        if (_currentHue >= 360.0) _currentHue = 0.0;

        UpdateColorFromHsv();
    }

    // RGB Sliders & Text Boxes
    private void OnRgbSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUpdating) return;
        byte r = (byte)Math.Clamp((int)Math.Round(RedSlider.Value), 0, 255);
        byte g = (byte)Math.Clamp((int)Math.Round(GreenSlider.Value), 0, 255);
        byte b = (byte)Math.Clamp((int)Math.Round(BlueSlider.Value), 0, 255);

        RedTextBox.Text = r.ToString();
        GreenTextBox.Text = g.ToString();
        BlueTextBox.Text = b.ToString();

        UpdateColorFromRgb(r, g, b);
    }

    private void OnRgbTextBoxLostFocus(object sender, RoutedEventArgs e)
    {
        ApplyRgbTextBoxValues();
    }

    private void OnRgbTextBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyRgbTextBoxValues();
        }
    }

    private void ApplyRgbTextBoxValues()
    {
        if (_isUpdating) return;
        byte.TryParse(RedTextBox.Text, out byte r);
        byte.TryParse(GreenTextBox.Text, out byte g);
        byte.TryParse(BlueTextBox.Text, out byte b);

        RedSlider.Value = r;
        GreenSlider.Value = g;
        BlueSlider.Value = b;

        UpdateColorFromRgb(r, g, b);
    }

    // Hex Text Input
    private void OnHexInputTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdating || HexInputTextBox == null) return;
        var text = HexInputTextBox.Text;
        if (ColorHelper.TryParseHex(text, out byte r, out byte g, out byte b))
        {
            UpdateColorFromRgb(r, g, b);
        }
    }

    // Swatches
    private void OnSwatchClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
        {
            UpdateVisualsFromColor(tag);
            var normalized = ColorHelper.NormalizeHex(tag);
            SelectedColorHex = normalized;
            ColorChanged?.Invoke(this, normalized);
        }
    }

    // Copy Hex to Clipboard
    private void OnCopyHexClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(HexInputTextBox.Text);
        }
        catch { }
    }

    // Original Preview Clicked (Revert)
    private void OnOriginalPreviewClicked(object sender, MouseButtonEventArgs e)
    {
        UpdateVisualsFromColor(OriginalColorHex);
        var norm = ColorHelper.NormalizeHex(OriginalColorHex);
        SelectedColorHex = norm;
        ColorChanged?.Invoke(this, norm);
    }
}
