using InventoryStore.Application.DTOs;
using InventoryStore.Application.Services;

namespace InventoryStore.Tests;

public class JobReportCsvTests
{
    private static readonly DateTime Monday = new(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc);

    private static JobSummaryDto Job(string jobNumber, string who) => new(jobNumber, Monday,
        [new JobConsumableDto("Screws, wood", 11)],
        [new JobReusableDto("Drill", [new JobCheckoutDto(who, 1, Monday, Monday.AddMinutes(90), TimeSpan.FromMinutes(90), "Returned")])]);

    [Fact]
    public void ThereIsOneRowPerConsumableAndPerCheckout_WithDurationInMinutes()
    {
        var lines = JobReportCsv.Write([Job("J-1", "Sam")]).TrimEnd().Split('\n').Select(l => l.TrimEnd('\r')).ToList();

        Assert.Equal(3, lines.Count);
        Assert.Equal("J-1,\"Screws, wood\",Consumable,11,,,,,", lines[1]);
        Assert.Equal("J-1,Drill,Reusable,1,Sam,2026-03-02 09:00,2026-03-02 10:30,90,Returned", lines[2]);
    }

    [Fact]
    public void TextThatASpreadsheetWouldRunAsAFormula_IsDefused()
    {
        var csv = JobReportCsv.Write([Job("=1+1", "@cmd")]);

        Assert.Contains("'=1+1,", csv);
        Assert.Contains("'@cmd,", csv);
    }
}
