using InventoryStore.Application.Interfaces.Services;
using InventoryStore.Application.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Tests.Fakes;

namespace InventoryStore.Tests;

public class ActivityReportTests
{
    private static readonly DateTime Start = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private readonly SilentActivityLogRepository _activity = new();

    // The printed Activity Log says "Latest 500 entries", so both cases below must hold.
    public ActivityReportTests()
    {
        for (var i = 0; i < ReportService.ActivityLimit + 20; i++)
            _activity.Logs.Add(new ActivityLog { Id = i, Timestamp = Start.AddMinutes(i) });
    }

    private ReportService Service() =>
        new(null!, _activity, null!, null!, null!, null!, null!, new SelfHosted(), null!);

    [Fact]
    public async Task WithoutADateRange_OnlyTheNewestEntriesAreListed()
    {
        var logs = (await Service().GetActivityReportAsync()).ToList();

        Assert.Equal(500, logs.Count);
        Assert.Equal(_activity.Logs[^1].Timestamp, logs[0].Timestamp);
    }

    [Fact]
    public async Task WithADateRange_EveryEntryInItIsListed()
    {
        var logs = await Service().GetActivityReportAsync(Start, Start.AddDays(1));

        Assert.Equal(_activity.Logs.Count, logs.Count());
    }

    [Fact]
    public async Task ADateRange_IncludesTheWholeLastDay()
    {
        var day = new DateTime(2026, 5, 4);
        _activity.Logs.Clear();
        foreach (var local in new[] { day.AddSeconds(-1), day, day.AddDays(1).AddSeconds(-1), day.AddDays(1) })
            _activity.Logs.Add(new ActivityLog { Timestamp = local.ToUniversalTime() });

        var logs = await Service().GetActivityReportAsync(day, day);

        Assert.Equal(_activity.Logs.Skip(1).Take(2).Select(l => l.Timestamp), logs.Select(l => l.Timestamp));
    }

    private class SelfHosted : IHostingMode
    {
        public bool IsProfessionalServicesHosted => false;
    }
}
