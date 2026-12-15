using System.Globalization;
using System.Runtime.CompilerServices;
using InventoryStore.Application.Localization;

namespace InventoryStore.Tests;

public class TextsTests
{
    // Other tests compare English messages, whatever the language of the computer.
    [ModuleInitializer]
    internal static void UseEnglish() => CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");

    private static TResult In<TResult>(string culture, Func<TResult> read)
    {
        var (before, beforeUi) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            return read();
        }
        finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (before, beforeUi); }
    }

    [Theory]
    [InlineData("en", "Password")]
    [InlineData("de", "Passwort")]
    [InlineData("de-AT", "Passwort")]
    [InlineData("fr", "Password")]
    public void TheLanguageDecides_AndEnglishIsTheFallback(string culture, string expected) =>
        Assert.Equal(expected, In(culture, () => T("Password")));

    [Fact]
    public void AMissingTranslation_ShowsTheEnglishText()
    {
        var text = "Not in any file: {0}";
        Assert.Equal("Not in any file: 3", In("de", () => T(text, 3)));
    }

    [Fact]
    public void TextWithoutValues_MayContainBraces()
    {
        var text = "Use {braces}";
        Assert.Equal(text, T(text));
    }

    [Theory]
    [InlineData("en", "Dec 31, 2026")]
    [InlineData("de", "31. Dez. 2026")]
    public void DatesFollowTheLanguage(string culture, string expected) =>
        Assert.Equal(expected, In(culture, () => Texts.ShortDate(new DateOnly(2026, 12, 31))));

    [Theory]
    [InlineData("2026-05-06")]
    [InlineData(" 06.05.2026 ")]
    [InlineData("6.5.26")]
    [InlineData("5/6/2026")]
    [InlineData("6 May 2026")]
    [InlineData("2026-05-06 00:00:00")]
    [InlineData("2026-05-06T00:00:00Z")]
    [InlineData("06.05.2026 00:00")]
    [InlineData("6. 5. 2026")]
    [InlineData("5/6/2026 12:00:00 AM")]
    public void DateInput_MeansTheSameInEveryLanguage(string text)
    {
        foreach (var culture in new[] { "en", "de", "en-GB" })
            Assert.Equal(new DateOnly(2026, 5, 6), In(culture, () => DateInput.Parse(text)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("soon")]
    [InlineData("1.2")]
    [InlineData("12.2026")]
    [InlineData("06-05-2026")]
    [InlineData("10:30")]
    public void DateInput_WithoutADate_IsEmpty(string? text) => Assert.Null(DateInput.Parse(text));
}
