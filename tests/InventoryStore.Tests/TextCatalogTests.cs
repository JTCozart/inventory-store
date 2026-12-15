using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using InventoryStore.Application.Localization;

namespace InventoryStore.Tests;

/// <summary>Compares the texts used in pages, scripts and services with the translation files.</summary>
public partial class TextCatalogTests
{
    private const string Literal = """(?:"((?:[^"\\\r\n]|\\.)*)"|'((?:[^'\\\r\n]|\\.)*)')""";

    public static TheoryData<string> Translations => new(Texts.Languages.Select(l => l.Code).Where(c => c != "en"));

    [Theory, MemberData(nameof(Translations))]
    public void EveryTextIsTranslated(string language)
    {
        var catalog = Texts.Catalog(language);
        Assert.Empty(UsedTexts.Value.Where(t => !catalog.ContainsKey(t.Key)).Select(t => $"{t.Value}: {t.Key}"));
    }

    [Theory, MemberData(nameof(Translations))]
    public void NoTranslationIsLeftOver(string language) =>
        Assert.Equal([], Texts.Catalog(language).Keys.Except(UsedTexts.Value.Keys));

    [Theory, MemberData(nameof(Translations))]
    public void PlaceholdersAndMarkupMatch(string language) =>
        Assert.Empty(Texts.Catalog(language).Where(t => t.Value.Trim() == "" || Parts(t.Key) != Parts(t.Value)).Select(t => t.Key));

    [Fact]
    public void TextsAreWholeLiterals() => Assert.Empty(SourceFiles().SelectMany(file =>
        JoinedText().Matches(File.ReadAllText(file)).Select(m => $"{Path.GetFileName(file)}: {m.Value}")));

    private static string Parts(string text) =>
        string.Join(' ', Part().Matches(text).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal));

    private static readonly Lazy<Dictionary<string, string>> UsedTexts = new(() =>
    {
        var texts = new Dictionary<string, string>();
        foreach (var file in SourceFiles())
        {
            var source = DocComment().Replace(File.ReadAllText(file), "");
            foreach (var match in UsedText().Matches(source).Concat(UsedPlural().Matches(source)).Concat(Validation().Matches(source)))
                foreach (var group in match.Groups.Values.Skip(1).Where(g => g.Success))
                    texts.TryAdd(Unescape(group.Value), Path.GetFileName(file));
        }
        return texts;
    });

    private static IEnumerable<string> SourceFiles([CallerFilePath] string here = "")
    {
        var src = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src"));
        return Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).Where(f =>
            Path.GetExtension(f) is ".cs" or ".cshtml" or ".js"
            && !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj|lib)/|/HtmlTexts\\.cs$|/i18n\\.js$"));
    }

    private static string Unescape(string literal) => Regex.Replace(literal, @"\\(u([0-9a-fA-F]{4})|.)", m =>
        m.Groups[2].Success ? ((char)Convert.ToInt32(m.Groups[2].Value, 16)).ToString() : m.Groups[1].Value == "n" ? "\n" : m.Groups[1].Value);

    [GeneratedRegex(@"\b(?:T|THtml|N|t)\(\s*" + Literal)]
    private static partial Regex UsedText();

    [GeneratedRegex(@"\b(?:Tn|tn)\((?:[^,()""']|\([^()]*\))+,\s*" + Literal + @"\s*,\s*" + Literal)]
    private static partial Regex UsedPlural();

    [GeneratedRegex(@"\b(?:Required|MinLength|MaxLength|StringLength|Range|EmailAddress)\([^)\r\n]*ErrorMessage = " + Literal)]
    private static partial Regex Validation();

    // T("a" + b), T($"…{x}"): the translation could never be found.
    [GeneratedRegex(@"\b(?:(?:T|THtml|N|t)\(\s*(?:" + Literal + @"\s*\+|[$`@]).*|(?:Tn|tn)\([^)\r\n]*(?:\$""|`|""\s*\+|'\s*\+).*)")]
    private static partial Regex JoinedText();

    [GeneratedRegex(@"^\s*///.*$", RegexOptions.Multiline)]
    private static partial Regex DocComment();

    [GeneratedRegex(@"\{\d+\}|</?[a-z][^>]*>")]
    private static partial Regex Part();
}
