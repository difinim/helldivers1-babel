namespace Babel.Core.Models;

public class QuickChatMacro
{
    public const int MaxMessageLength = 300;

    private string _messageText = string.Empty;

    public int SlotId { get; set; } = 1;
    public string Keybinding { get; set; } = string.Empty;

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

    public bool IsEnabled { get; set; } = true;
    public bool DoNotTranslate { get; set; } = false;

    public QuickChatMacro() { }

    public QuickChatMacro(int slotId, string keybinding, string messageText, bool isEnabled = true, bool doNotTranslate = false)
    {
        SlotId = slotId;
        Keybinding = keybinding;
        MessageText = messageText;
        IsEnabled = isEnabled;
        DoNotTranslate = doNotTranslate;
    }
}
