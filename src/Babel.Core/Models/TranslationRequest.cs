namespace Babel.Core.Models;

public class TranslationRequest
{
    public string Text { get; set; } = string.Empty;
    public string SourceLanguage { get; set; } = "auto";
    public string TargetLanguage { get; set; } = "Portuguese (PT-BR)";
    public int PlayerIndex { get; set; } = 1;
    public string PlayerName { get; set; } = string.Empty;
    public ColorDto PlayerColor { get; set; } = ColorDto.White;
    public bool IsOutgoing { get; set; }

    /// <summary>
    /// When true, signals the provider that a previous outgoing attempt failed validation
    /// and this retry should use a stricter, zero-temperature prompt.
    /// </summary>
    public bool StrictRetry { get; set; }
}
