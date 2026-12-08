using InventoryStore.Application.Services;

namespace InventoryStore.Tests;

public class JobNumberFormatTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankEntry_IsNoJobNumber(string? entry) => Assert.Null(JobNumberFormat.Normalize(entry));

    [Fact]
    public void SurroundingSpacesAreRemoved() => Assert.Equal("J-1042", JobNumberFormat.Normalize("  J-1042 "));

    [Fact]
    public void AnOverlongEntry_IsCutToTheMaximum() =>
        Assert.Equal(JobNumberFormat.MaximumLength, JobNumberFormat.Normalize(new string('7', 200))!.Length);
}
