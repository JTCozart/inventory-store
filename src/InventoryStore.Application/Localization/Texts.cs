using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace InventoryStore.Application.Localization;

public sealed record Language(string Code, string Name);

/// <summary>
/// Translates user-facing text into the language of the current request (CurrentUICulture). The English
/// text is the key, so a missing translation shows English. Translations live in &lt;code&gt;.json next to
/// this file; pages, scripts and services share them.
///
/// Usage, with <c>using static</c>: T("Save"), T("Moved to {0}", place), Tn(count, "{0} item", "{0} items").
/// Pass whole literal sentences, never joined parts: TextCatalogTests reads the calls from the source.
/// Stored or exchanged text (activity log, CSV, webhooks, public API) stays English.
/// </summary>
public static class Texts
{
    // To add a language, add its line here and its json file.
    public static readonly IReadOnlyList<Language> Languages = [new("en", "English"), new("de", "Deutsch")];

    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> _catalogs = new();
    private static readonly ConcurrentDictionary<string, string> _catalogVersions = new();

    public static Language Current =>
        Languages.FirstOrDefault(l => l.Code == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? Languages[0];

    public static string T(string text, params object?[] values)
    {
        var translated = Catalog(Current.Code).GetValueOrDefault(text, text);
        return values.Length == 0 ? translated : string.Format(CultureInfo.CurrentCulture, translated, values);
    }

    /// <summary>Picks singular or plural. {0} is the count, further values follow from {1}.</summary>
    public static string Tn(int count, string one, string many, params object?[] values) =>
        T(count == 1 ? one : many, [count, .. values]);

    /// <summary>Marks a text that is kept in a variable and translated later with T(variable).</summary>
    public static string N(string text) => text;

    public static string ShortDate(DateOnly date) => date.ToString(T("MMM d, yyyy"), CultureInfo.CurrentCulture);

    public static string ShortDate(DateTime date) => ShortDate(DateOnly.FromDateTime(date));

    public static string DayMonth(DateOnly date) => date.ToString(T("MMM d"), CultureInfo.CurrentCulture);

    /// <summary>The translations of one language; empty for English.</summary>
    public static IReadOnlyDictionary<string, string> Catalog(string code) => _catalogs.GetOrAdd(code, static c =>
    {
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream($"InventoryStore.Application.Localization.{c}.json");
        return stream is null
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    });

    /// <summary>Changes whenever the translations change, so browsers can keep the file until then.</summary>
    public static string CatalogVersion(string code) => _catalogVersions.GetOrAdd(code, static c =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(Catalog(c))))[..12].ToLowerInvariant());
}
