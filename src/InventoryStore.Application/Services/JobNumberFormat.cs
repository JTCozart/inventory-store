namespace InventoryStore.Application.Services;

// A job number is the team's own free-text reference, so it is tidied but never validated.
public static class JobNumberFormat
{
    public const int MaximumLength = 50;

    public static string? Normalize(string? entry)
    {
        var trimmed = entry?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length > MaximumLength ? trimmed[..MaximumLength] : trimmed;
    }

    public static string Suffix(string? jobNumber) => jobNumber is null ? "" : $" (job {jobNumber})";
}
