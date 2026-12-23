using Babel.Core.Utilities;

namespace Babel.Core.Tests;

public class OutgoingTranslationValidatorTests
{
    [Theory]
    [InlineData("Chinese", "essa galera usando esse mod de camera atrapalha demais", "эes galera usando esse mod de camera atrapalha demais")]
    [InlineData("Chinese", "pode ser", "can")]
    [InlineData("Chinese", "com vcs dois é muito fácil, casal foda pra caralho", "com vcs dois é muito fácil, casal foda pra caralho")]
    [InlineData("chinese", "meu chinês está melhorando", "wǒ de zhōng wén yǒu bù shǎo jìn bù le")]
    [InlineData("chinese", "o amarelo podia ter te dado cobertura e te levantado", "yellow podia ter te dado cobertura e te levantado")]
    [InlineData("chinese simplified", "vou dormir agora, até a próxima", "ehr, tcl")]
    [InlineData("chinese", "nem vi o que me matou", "didn't see what killed me")]
    [InlineData("mandarin", "não me mata do coração ficando parado na frente da nave, amigo", "bro, quase morri do coração com vc parado na frente do pelican")]
    [InlineData("Chinese", "o problema não foram as minas, foram os misseis e o campo de estática desenecessários", "o problema não foram as minas, foram os misseis e o campo de estática desenecessários")]
    [InlineData("chinese", "o hellbox está fazendo o maior sucesso ein", "hellbox tá bombando dms mano")]
    public void Validate_ChineseFailuresFromRealLogs_ReturnsHardFailure(string target, string original, string badTranslation)
    {
        var result = OutgoingTranslationValidator.Validate(original, badTranslation, target, "Portuguese (PT-BR)");

        Assert.False(result.IsValid);
        Assert.True(result.IsHardFailure);
        Assert.Equal("MissingExpectedScript:Cjk", result.Reason);
    }

    [Theory]
    [InlineData("chinese", "pq meu tradutor falha tanto em escrever chinês", "为什么我的翻译写中文总是这么烂")]
    [InlineData("Chinese", "era só ter pulado", "按跳就行了呗")]
    [InlineData("chinese", "use o SOS logo no início", "一开始用SOS把它从菜单里去掉")]
    [InlineData("Japanese", "bom jogo", "いい試合だった")]
    [InlineData("Korean", "bom jogo", "좋은 게임이었어")]
    [InlineData("Russian", "há dias bons e dias ruins", "бывают дни лучше, бывают хуже")]
    [InlineData("Thai", "aconteceu", "โดนแล้ว")]
    [InlineData("English", "tbm vou fazer uma pausa", "taking a break too")]
    [InlineData("Spanish", "já vou indo", "ya me voy")]
    public void Validate_ValidTranslations_ReturnsValid(string target, string original, string translated)
    {
        var result = OutgoingTranslationValidator.Validate(original, translated, target, "Portuguese (PT-BR)");

        Assert.True(result.IsValid);
        Assert.False(result.IsHardFailure);
    }

    [Theory]
    [InlineData("es", "um modder de respeito pensa no coletivo", "um modder de respeito pensa no coletivo")]
    [InlineData("Spanish", "sou brasileiro", "sou brasileiro")]
    [InlineData("English", "hard spawn tho", "hard spawn tho")]
    public void Validate_NonTrivialVerbatimEchoToForeignLanguage_ReturnsSoftFailure(string target, string original, string echoed)
    {
        var result = OutgoingTranslationValidator.Validate(original, echoed, target, "Portuguese (PT-BR)");

        Assert.False(result.IsValid);
        Assert.False(result.IsHardFailure);
        Assert.Equal("VerbatimEcho", result.Reason);
    }

    [Theory]
    [InlineData("Chinese", "gg", "gg")]
    [InlineData("English", "o7", "o7")]
    [InlineData("Russian", ":)", ":)")]
    public void Validate_UniversalAcronymOrEmoticon_ReturnsValidWithoutRetry(string target, string original, string translated)
    {
        var result = OutgoingTranslationValidator.Validate(original, translated, target, "Portuguese (PT-BR)");

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_EnglishTargetWithRetainedPortugueseDiacritics_ReturnsSoftFailure()
    {
        var result = OutgoingTranslationValidator.Validate(
            "não sei o que aconteceu",
            "não know what happened",
            "English",
            "Portuguese (PT-BR)");

        Assert.False(result.IsValid);
        Assert.False(result.IsHardFailure);
        Assert.Equal("UntranslatedNonEnglishDiacritics", result.Reason);
    }
}
