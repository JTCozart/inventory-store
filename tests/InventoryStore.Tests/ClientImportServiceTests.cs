using InventoryStore.Application.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Tests.Fakes;

namespace InventoryStore.Tests;

public class ClientImportServiceTests
{
    private readonly FakeClientRepository _clients = new();

    private Task<InventoryStore.Application.DTOs.ClientImportResultDto> Import(string csv) =>
        new ClientImportService(_clients).ImportAsync(new StringReader(csv));

    [Fact]
    public async Task EveryColumnIsRead_WhateverTheHeaderSpellingOrOrder()
    {
        var result = await Import("Email,First Name,last_name,Phone,Date of Birth,Address,Notes\n" +
                                  "sam@example.com, Sam ,Reed,555-0101,1990-04-02,1 Main St,VIP\n");

        Assert.Equal(1, result.Imported);
        var client = Assert.Single(_clients.Clients);
        Assert.Equal("Sam Reed", client.DisplayName);
        Assert.Equal("sam@example.com", client.Email);
        Assert.Equal("555-0101", client.Phone);
        Assert.Equal(new DateOnly(1990, 4, 2), client.DateOfBirth);
        Assert.Equal("1 Main St", client.Address);
        Assert.Equal("VIP", client.Notes);
    }

    [Fact]
    public async Task ASingleNameColumn_IsSplitIntoFirstAndLast()
    {
        await Import("Name\nMary Jane Watson\n");

        var client = Assert.Single(_clients.Clients);
        Assert.Equal("Mary", client.FirstName);
        Assert.Equal("Jane Watson", client.LastName);
    }

    [Fact]
    public async Task QuotedValuesKeepTheirCommasQuotesAndLineBreaks()
    {
        await Import("FirstName,Address,Notes\r\nSam,\"1 Main St,\r\nSpringfield\",\"Says \"\"hi\"\"\"\r\n");

        var client = Assert.Single(_clients.Clients);
        Assert.Equal("1 Main St,\nSpringfield", client.Address);
        Assert.Equal("Says \"hi\"", client.Notes);
    }

    [Fact]
    public async Task ClientsAlreadyOnFile_AndRepeatsInTheFile_AreSkipped()
    {
        _clients.Clients.Add(new Client { FirstName = "Sam", LastName = "Reed" });

        var result = await Import("Name\nsam reed\nAlex Poe\nAlex Poe\n");

        Assert.Equal(1, result.Imported);
        Assert.Equal(2, result.Skipped);
    }

    [Theory]
    [InlineData("1990-04-02")]
    [InlineData("4/2/1990")]
    [InlineData("2.4.1990")]
    public async Task DatesAreReadInTheUsualForms(string date)
    {
        await Import($"Name,DateOfBirth\nSam Reed,{date}\n");

        Assert.Equal(new DateOnly(1990, 4, 2), Assert.Single(_clients.Clients).DateOfBirth);
    }

    [Fact]
    public async Task ABadRowIsReportedByNumber_AndTheRestStillImport()
    {
        var result = await Import("Name,DateOfBirth\nSam,not-a-date\n,2000-01-01\n\nAlex,4/2/1990\n");

        Assert.Equal(1, result.Imported);
        Assert.Collection(result.Errors,
            e => Assert.StartsWith("Row 2:", e),
            e => Assert.StartsWith("Row 3:", e));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Phone,Email\n555,a@example.com\n")]
    public async Task AFileWithoutANameColumn_ImportsNothing(string csv)
    {
        var result = await Import(csv);

        Assert.Equal(0, result.Imported);
        Assert.Single(result.Errors);
    }
}
