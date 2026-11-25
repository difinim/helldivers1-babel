using System.Text.Json.Serialization;

namespace Babel.Core.Models;

public class RadialSlice
{
    public const int MaxMessageLength = 300;
    public const int MaxSliceNameLength = 30;

    private string _sliceName = string.Empty;
    private string _messageText = string.Empty;

    public RadialSliceDirection Direction { get; set; } = RadialSliceDirection.North;

    public string Shortcut { get; set; } = "NumPad8";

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

    public RadialSlice() { }

    public RadialSlice(RadialSliceDirection direction, string? sliceName = null, string? messageText = null, string? shortcut = null)
    {
        Direction = direction;
        Shortcut = shortcut ?? direction.GetDefaultShortcut();
        SliceName = sliceName ?? string.Empty;
        MessageText = messageText ?? string.Empty;
    }
}
