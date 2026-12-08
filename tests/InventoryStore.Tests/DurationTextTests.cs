using InventoryStore.Application.Services;

namespace InventoryStore.Tests;

public class DurationTextTests
{
    [Theory]
    [InlineData(5, "5m")]
    [InlineData(200, "3h 20m")]
    [InlineData(3060, "2d 3h")]
    public void ADurationReadsInItsTwoLargestUnits(int minutes, string expected) =>
        Assert.Equal(expected, DurationText.Of(TimeSpan.FromMinutes(minutes)));
}
