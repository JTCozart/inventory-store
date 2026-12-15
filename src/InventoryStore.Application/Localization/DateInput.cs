using System.Globalization;

namespace InventoryStore.Application.Localization;

/// <summary>
/// Reads dates the same way in every language. Browsers and the API send yyyy-MM-dd. Spreadsheets add the local
/// form: with dots the day comes first (31.12.2026), with slashes the month (12/31/2026). A time after the date
/// is ignored. Anything else is no date, never a guess.
/// </summary>
public static class DateInput
{
    private static readonly string[] _dates =
        ["yyyy-M-d", "yyyy/M/d", "d.M.yyyy", "d.M.yy", "M/d/yyyy", "M/d/yy", "d MMM yyyy", "d MMMM yyyy", "MMM d, yyyy", "MMMM d, yyyy"];

    private static readonly string[] _times = ["", " H:mm", " H:mm:ss", " h:mm tt", " h:mm:ss tt"];

    private static readonly string[] _formats =
    [
        .. _dates.SelectMany(date => _times.Select(time => date + time)),
        "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"
    ];

    public static DateOnly? Parse(string? text) =>
        DateTime.TryParseExact(text, _formats, CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind, out var date)
            ? DateOnly.FromDateTime(date)
            : null;
}
