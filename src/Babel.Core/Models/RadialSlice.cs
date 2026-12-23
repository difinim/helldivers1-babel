using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Babel.Core.Models;

public class RadialSlice
{
    public const int MaxMessageLength = 300;
    public const int MaxSliceNameLength = 30;

    private string _sliceName = string.Empty;
    private string _messageText = string.Empty;
    private RadialSlotType _slotType = RadialSlotType.Empty;

    public RadialSliceDirection Direction { get; set; } = RadialSliceDirection.North;

    public string Shortcut { get; set; } = "NumPad8";

    public bool DoNotTranslate { get; set; } = false;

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
        set => _slotType = value;
    }

    public string? TargetLayerId { get; set; }

    public string? TargetLayerName { get; set; }

    public string? TargetLayerColor { get; set; }

    public string SliceName
    {
        get => _sliceName;
        set => _sliceName = value != null && value.Length > MaxSliceNameLength
            ? value[..MaxSliceNameLength]
            : (value ?? string.Empty);
    }

    public string MessageText
    {
        get => _messageText;
        set
        {
            var sanitized = Utilities.QuickChatSanitizer.SanitizeInput(value);
            _messageText = sanitized.Length > MaxMessageLength
                ? sanitized[..MaxMessageLength]
                : sanitized;
        }
    }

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

    public void Clear()
    {
        _slotType = RadialSlotType.Empty;
        TargetLayerId = null;
        TargetLayerName = null;
        TargetLayerColor = null;
        _sliceName = string.Empty;
        _messageText = string.Empty;
        DoNotTranslate = false;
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
    }

    public void SetMessage(string messageText, string? sliceName = null, bool doNotTranslate = false)
    {
        _slotType = RadialSlotType.Message;
        TargetLayerId = null;
        TargetLayerName = null;
        TargetLayerColor = null;
        SliceName = sliceName ?? string.Empty;
        MessageText = messageText;
        DoNotTranslate = doNotTranslate;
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
}
