namespace InventoryStore.Application.Services;

public static class DurationText
{
    public static string Of(TimeSpan duration)
    {
        if (duration.TotalDays >= 1) return $"{(int)duration.TotalDays}d {duration.Hours}h";
        if (duration.TotalHours >= 1) return $"{duration.Hours}h {duration.Minutes}m";
        return $"{Math.Max(0, duration.Minutes)}m";
    }
}
