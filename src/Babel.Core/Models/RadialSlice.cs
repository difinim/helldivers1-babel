using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Babel.Core.Models;

public class RadialSlice : INotifyPropertyChanged
{
    public const int MaxMessageLength = 300;
    public const int MaxSliceNameLength = 30;

    private string _sliceName = string.Empty;
    private string _messageText = string.Empty;
    private RadialSliceDirection _direction = RadialSliceDirection.North;
    private string _shortcut = "NumPad8";
    private RadialSlotType _slotType = RadialSlotType.Empty;
    private bool _doNotTranslate = false;

    public RadialSliceDirection Direction
    {
        get => _direction;
        set
        {
            if (_direction != value)
            {
                _direction = value;
                OnPropertyChanged();
            }
        }
    }

    public string Shortcut
    {
        get => _shortcut;
        set
        {
            if (_shortcut != value)
            {
                _shortcut = value;
                OnPropertyChanged();
            }
        }
    }

    public bool DoNotTranslate
    {
        get => _doNotTranslate;
        set
        {
            if (_doNotTranslate != value)
            {
                _doNotTranslate = value;
                OnPropertyChanged();
            }
        }
    }

    public RadialSlotType SlotType
    {
        get
        {
            if (_slotType == RadialSlotType.Empty)
            {
                if (!string.IsNullOrWhiteSpace(TargetLayerId))
                {
                    return RadialSlotType.Layer;
                }
                if (!string.IsNullOrWhiteSpace(_messageText) || !string.IsNullOrWhiteSpace(_sliceName))
                {
                    return RadialSlotType.Message;
                }
            }
            return _slotType;
        }
        set
        {
            if (_slotType != value)
            {
                _slotType = value;
                OnPropertyChanged();
            }
        }
    }

    public string? TargetLayerId { get; set; }

    public string? TargetLayerName { get; set; }

    public string? TargetLayerColor { get; set; }

    public string SliceName
    {
        get => _sliceName;
        set
        {
            var clamped = value != null && value.Length > MaxSliceNameLength
                ? value[..MaxSliceNameLength]
                : (value ?? string.Empty);

            if (_sliceName != clamped)
            {
                _sliceName = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayName));
            }
        }
    }

    public string MessageText
    {
        get => _messageText;
        set
        {
            var sanitized = Utilities.QuickChatSanitizer.SanitizeInput(value);
            var clamped = sanitized.Length > MaxMessageLength
                ? sanitized[..MaxMessageLength]
                : sanitized;

            if (_messageText != clamped)
            {
                _messageText = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayName));
            }
        }
    }

    [JsonIgnore]
    public bool IsEmpty => SlotType == RadialSlotType.Empty;

    [JsonIgnore]
    public bool IsFilled => SlotType != RadialSlotType.Empty;

    [JsonIgnore]
    public string DisplayName
    {
        get
        {
            if (SlotType == RadialSlotType.Layer)
            {
                var name = !string.IsNullOrWhiteSpace(TargetLayerName)
                    ? TargetLayerName
                    : (!string.IsNullOrWhiteSpace(_sliceName) ? _sliceName : "Layer");
                return $"[+] {name}";
            }

            if (SlotType == RadialSlotType.Empty)
            {
                return string.Empty;
            }

            if (!string.IsNullOrWhiteSpace(_sliceName))
            {
                return _sliceName;
            }

            if (string.IsNullOrWhiteSpace(_messageText))
            {
                return string.Empty;
            }

            var firstLine = _messageText
                .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
                .FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? string.Empty;

            var text = firstLine.TrimEnd();
            return text.Length > 20
                ? text[..17] + "..."
                : text;
        }
    }

    public string GetPreview(int maxLength = 24)
    {
        if (IsEmpty)
        {
            return "<Empty>";
        }

        if (SlotType == RadialSlotType.Layer)
        {
            var targetName = !string.IsNullOrWhiteSpace(TargetLayerName) ? TargetLayerName : "Layer";
            return TruncatePreview($"[+] {targetName}", maxLength);
        }

        if (!string.IsNullOrWhiteSpace(_sliceName))
        {
            if (!string.IsNullOrWhiteSpace(_messageText) && !string.Equals(_sliceName.Trim(), _messageText.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                var singleLine = _messageText.Replace("\r", " ").Replace("\n", " ").Trim();
                var combined = $"{_sliceName} ({singleLine})";
                return TruncatePreview(combined, maxLength);
            }
            return TruncatePreview(_sliceName, maxLength);
        }

        if (!string.IsNullOrWhiteSpace(_messageText))
        {
            var singleLine = _messageText.Replace("\r", " ").Replace("\n", " ").Trim();
            return TruncatePreview(singleLine, maxLength);
        }

        return "<Empty>";
    }

    private static string TruncatePreview(string text, int max)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= max) return text;
        return max > 3 ? text[..(max - 3)] + "..." : text[..max];
    }

    public void Clear()
    {
        _slotType = RadialSlotType.Empty;
        TargetLayerId = null;
        TargetLayerName = null;
        TargetLayerColor = null;
        _sliceName = string.Empty;
        _messageText = string.Empty;
        DoNotTranslate = false;
        NotifyContentChanged();
    }

    public void CopyContentFrom(RadialSlice source)
    {
        if (source == null || ReferenceEquals(this, source)) return;

        _slotType = source._slotType;
        TargetLayerId = source.TargetLayerId;
        TargetLayerName = source.TargetLayerName;
        TargetLayerColor = source.TargetLayerColor;
        _sliceName = source._sliceName;
        _messageText = source._messageText;
        _doNotTranslate = source._doNotTranslate;

        NotifyContentChanged();
    }

    public void MoveContentTo(RadialSlice target)
    {
        if (target == null || ReferenceEquals(this, target)) return;
        target.CopyContentFrom(this);
        Clear();
    }

    public void SwapContentWith(RadialSlice other)
    {
        if (other == null || ReferenceEquals(this, other)) return;

        var tempSlotType = _slotType;
        var tempTargetLayerId = TargetLayerId;
        var tempTargetLayerName = TargetLayerName;
        var tempTargetLayerColor = TargetLayerColor;
        var tempSliceName = _sliceName;
        var tempMessageText = _messageText;
        var tempDoNotTranslate = _doNotTranslate;

        _slotType = other._slotType;
        TargetLayerId = other.TargetLayerId;
        TargetLayerName = other.TargetLayerName;
        TargetLayerColor = other.TargetLayerColor;
        _sliceName = other._sliceName;
        _messageText = other._messageText;
        _doNotTranslate = other._doNotTranslate;

        other._slotType = tempSlotType;
        other.TargetLayerId = tempTargetLayerId;
        other.TargetLayerName = tempTargetLayerName;
        other.TargetLayerColor = tempTargetLayerColor;
        other._sliceName = tempSliceName;
        other._messageText = tempMessageText;
        other._doNotTranslate = tempDoNotTranslate;

        NotifyContentChanged();
        other.NotifyContentChanged();
    }

    private void NotifyContentChanged()
    {
        OnPropertyChanged(nameof(SlotType));
        OnPropertyChanged(nameof(TargetLayerId));
        OnPropertyChanged(nameof(TargetLayerName));
        OnPropertyChanged(nameof(TargetLayerColor));
        OnPropertyChanged(nameof(SliceName));
        OnPropertyChanged(nameof(MessageText));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(DoNotTranslate));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsFilled));
    }

    public void SetLayer(string targetLayerId, string targetLayerName, string? targetLayerColor = null)
    {
        _slotType = RadialSlotType.Layer;
        TargetLayerId = targetLayerId;
        TargetLayerName = targetLayerName;
        TargetLayerColor = targetLayerColor;
        _sliceName = string.Empty;
        _messageText = string.Empty;
        DoNotTranslate = false;
        NotifyContentChanged();
    }

    public void SetMessage(string messageText, string? sliceName = null, bool doNotTranslate = false)
    {
        _slotType = RadialSlotType.Message;
        TargetLayerId = null;
        TargetLayerName = null;
        TargetLayerColor = null;
        _sliceName = sliceName ?? string.Empty;
        _messageText = messageText;
        _doNotTranslate = doNotTranslate;
        NotifyContentChanged();
    }

    public RadialSlice() { }

    public RadialSlice(RadialSliceDirection direction, string? sliceName = null, string? messageText = null, string? shortcut = null)
    {
        Direction = direction;
        Shortcut = shortcut ?? direction.GetDefaultShortcut();
        SliceName = sliceName ?? string.Empty;
        MessageText = messageText ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(sliceName) || !string.IsNullOrWhiteSpace(messageText))
        {
            _slotType = RadialSlotType.Message;
        }
        else
        {
            _slotType = RadialSlotType.Empty;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
