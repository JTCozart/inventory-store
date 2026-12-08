using InventoryStore.Application.Services;
using InventoryStore.Domain.Entities;

namespace InventoryStore.Tests;

public class JobHistoryTests
{
    private static readonly DateTime Monday = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CheckoutsAndStockUse_AreListedNewestFirst()
    {
        var history = JobHistory.Build(
            [new CheckoutRecord { JobNumber = "J-1", CheckedOutBy = "Sam", Quantity = 2, CheckedOutAt = Monday }],
            [new StockMovement { JobNumber = "J-2", ChangeType = "Consume", Username = "alex", Quantity = 5, Timestamp = Monday.AddDays(1) }]);

        Assert.Equal(["J-2", "J-1"], history.Select(e => e.JobNumber));
        Assert.Equal(["Used", "Checked out"], history.Select(e => e.Action));
        Assert.Equal(["alex", "Sam"], history.Select(e => e.Who));
    }

    [Fact]
    public void ActivityWithoutAJobNumber_IsLeftOut()
    {
        var history = JobHistory.Build(
            [new CheckoutRecord { CheckedOutBy = "Sam" }],
            [new StockMovement { ChangeType = "Consume" }]);

        Assert.Empty(history);
    }

    [Fact]
    public void StockReturnedFromAJob_IsShownAsReturned()
    {
        var history = JobHistory.Build([], [new StockMovement { JobNumber = "J-1", ChangeType = "Restock", Quantity = 1 }]);

        Assert.Equal("Returned unused", Assert.Single(history).Action);
    }

    [Theory]
    [InlineData(false, false, "Checked out")]
    [InlineData(true, false, "Returned")]
    [InlineData(true, true, "Lost")]
    public void ACheckoutShowsWhereItStands(bool closed, bool lost, string expected)
    {
        var record = new CheckoutRecord { JobNumber = "J-1", IsLost = lost, CheckedInAt = closed ? Monday : null };

        Assert.Equal(expected, Assert.Single(JobHistory.Build([record], [])).Action);
    }
}
