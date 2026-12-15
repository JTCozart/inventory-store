namespace InventoryStore.Application.Services;

public static class DurationText
{
    public static string Of(TimeSpan duration)
    {
        if (duration.TotalDays >= 1) return T("{0}d {1}h", (int)duration.TotalDays, duration.Hours);
        if (duration.TotalHours >= 1) return T("{0}h {1}m", duration.Hours, duration.Minutes);
        return T("{0}m", Math.Max(0, duration.Minutes));
    }
}
