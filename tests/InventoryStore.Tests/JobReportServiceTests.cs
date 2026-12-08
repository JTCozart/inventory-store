using InventoryStore.Application.DTOs;
using InventoryStore.Application.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Tests.Fakes;

namespace InventoryStore.Tests;

public class JobReportServiceTests
{
    private const int DrillId = 101;
    private const int ScrewsId = 102;
    private static readonly DateTime Monday = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private readonly FakeInventoryRepository _inventory = new();
    private readonly RecordingCheckoutRepository _checkouts = new();
    private readonly RecordingStockMovementRepository _movements = new();
    private readonly FakeTimeProvider _time = new() { Now = new DateTimeOffset(Monday.AddDays(3)) };

    public JobReportServiceTests() => _inventory.Items.AddRange(
        [new ReusableItem { Id = DrillId, Name = "Drill" }, new ConsumableItem { Id = ScrewsId, Name = "Screws" }]);

    private Task<IReadOnlyList<JobSummaryDto>> Report() =>
        new JobReportService(_inventory, _checkouts, _movements, _time).GetAsync();

    private void CheckOut(string job, TimeSpan? returnedAfter = null, bool lost = false, int quantity = 1) =>
        _checkouts.Records.Add(new CheckoutRecord
        {
            InventoryItemId = DrillId, JobNumber = job, CheckedOutBy = "Sam", Quantity = quantity, IsLost = lost,
            CheckedOutAt = Monday, CheckedInAt = returnedAfter is null ? null : Monday + returnedAfter
        });

    private void Move(string job, string changeType, int quantity) =>
        _movements.Movements.Add(new StockMovement
        {
            InventoryItemId = ScrewsId, JobNumber = job, ChangeType = changeType, Quantity = quantity, Timestamp = Monday
        });

    [Fact]
    public async Task ConsumablesAreTotalled_LessWhatCameBackUnused()
    {
        Move("J-1", "Consume", 10);
        Move("J-1", "Consume", 5);
        Move("J-1", "Restock", 4);

        var used = Assert.Single(Assert.Single(await Report()).Consumables);

        Assert.Equal("Screws", used.ItemName);
        Assert.Equal(11, used.QuantityUsed);
    }

    [Fact]
    public async Task EachCheckoutHasItsOwnDuration_AndTheItemIsCountedAndTotalled()
    {
        CheckOut("J-1", returnedAfter: TimeSpan.FromHours(2));
        CheckOut("J-1", returnedAfter: TimeSpan.FromHours(5));

        var drill = Assert.Single(Assert.Single(await Report()).Reusables);

        Assert.Equal(2, drill.TimesCheckedOut);
        Assert.Equal(TimeSpan.FromHours(7), drill.TotalTimeOut);
        Assert.Equal([2d, 5d], drill.Checkouts.Select(c => c.Duration.TotalHours).Order());
    }

    [Fact]
    public async Task AnItemStillOut_IsTimedUpToNow()
    {
        CheckOut("J-1");

        var checkout = Assert.Single(Assert.Single(Assert.Single(await Report()).Reusables).Checkouts);

        Assert.Equal(TimeSpan.FromDays(3), checkout.Duration);
        Assert.Null(checkout.EndedAt);
        Assert.Equal("Checked out", checkout.Standing);
    }

    [Fact]
    public async Task LostUnitsAreCountedAgainstTheJob()
    {
        CheckOut("J-1", returnedAfter: TimeSpan.FromDays(1), lost: true, quantity: 2);
        CheckOut("J-1", returnedAfter: TimeSpan.FromDays(1));

        var job = Assert.Single(await Report());

        Assert.Equal(2, job.LostUnits);
        Assert.Equal(2, Assert.Single(job.Reusables).UnitsLost);
    }

    [Fact]
    public async Task JobNumbersDifferingOnlyInCapitals_AreOneJob()
    {
        CheckOut("ab-1");
        Move("AB-1", "Consume", 1);

        var job = Assert.Single(await Report());

        Assert.Single(job.Reusables);
        Assert.Single(job.Consumables);
    }

    [Fact]
    public async Task TheMostRecentlyActiveJobComesFirst()
    {
        Move("old", "Consume", 1);
        CheckOut("recent", returnedAfter: TimeSpan.FromDays(2));

        Assert.Equal(["recent", "old"], (await Report()).Select(j => j.JobNumber));
    }

    [Fact]
    public async Task HistoryForARemovedItem_IsStillReported()
    {
        _inventory.Items.Clear();
        Move("J-1", "Consume", 1);

        Assert.Equal("Deleted item", Assert.Single(Assert.Single(await Report()).Consumables).ItemName);
    }
}
