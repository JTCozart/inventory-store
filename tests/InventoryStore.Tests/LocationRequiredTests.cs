using System.Text;
using InventoryStore.Application.DTOs;
using InventoryStore.Application.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Enums;
using InventoryStore.Tests.Fakes;

namespace InventoryStore.Tests;

public class LocationRequiredTests
{
    private const int ToolsId = 1;
    private const int PartsId = 2;
    private const string ToolsMessage = "Location is required for items in category 'Tools'.";
    private const string ItemMessage = "Location is required for this item.";

    private readonly FakeInventoryRepository _inventory = new();
    private readonly FakeCategoryRepository _categories = new();
    private readonly SilentActivityLogRepository _activity = new();
    private readonly Category _tools = new() { Id = ToolsId, Name = "Tools", LocationRequired = true };
    private readonly Category _parts = new() { Id = PartsId, Name = "Parts" };
    private readonly InventoryService _service;

    public LocationRequiredTests()
    {
        _categories.Categories.AddRange([_tools, _parts]);
        // The tag and checkout repositories are only used for tags and deletes, which these tests never do.
        _service = new InventoryService(_inventory, _activity, _categories, null!, null!, new FakeKitRepository(), new SilentWebhookService());
    }

    private T Existing<T>(T item, string? location = null, Category? category = null, bool locationRequired = false) where T : InventoryItem
    {
        item.Id = _inventory.Items.Count + 1;
        if (item.Name == "") item.Name = $"Item {item.Id}";
        item.Location = location;
        item.Category = category;
        item.CategoryId = category?.Id;
        item.LocationRequired = locationRequired;
        _inventory.Items.Add(item);
        return item;
    }

    private Task<InventoryItemDto> Create(string? location, int? categoryId = null, bool locationRequired = false, ItemType type = ItemType.Reusable) =>
        _service.CreateItemAsync(new CreateInventoryItemDto("Drill", 1, null, location, null, 0, type, null, categoryId, null,
            LocationRequired: locationRequired), 1, "alex");

    private Task Update(InventoryItem item, string? location, int? categoryId = null, bool? locationRequired = null) =>
        _service.UpdateItemAsync(item.Id, new UpdateInventoryItemDto("Renamed", 1, null, location, null, 0, null, categoryId, null,
            LocationRequired: locationRequired), 1, "alex");

    private static async Task AssertRefused(string message, Func<Task> action) =>
        Assert.Equal(message, (await Assert.ThrowsAsync<InvalidOperationException>(action)).Message);

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task CreatingWithoutALocation_IsRefused_WhenTheCategoryNeedsOne(string? location)
    {
        await AssertRefused(ToolsMessage, () => Create(location, ToolsId));
        Assert.Empty(_inventory.Items);
    }

    [Fact]
    public async Task CreatingWithoutALocation_IsRefused_WhenTheItemNeedsOne()
    {
        await AssertRefused(ItemMessage, () => Create(null, locationRequired: true));
        Assert.Empty(_inventory.Items);
    }

    [Fact]
    public async Task Creating_Works_WithALocationOrWhenNothingNeedsOne()
    {
        Assert.True((await Create("Shelf A", ToolsId, locationRequired: true)).LocationRequired);
        Assert.False((await Create(null, PartsId)).LocationRequired);
        Assert.Null((await Create(null)).Location);
    }

    [Fact]
    public async Task Kits_NeverNeedALocation()
    {
        await Create(null, ToolsId, locationRequired: true, ItemType.Kit);
        var kit = Existing(new KitItem(), "Shelf A", _tools);

        await Update(kit, "Shelf A", ToolsId);
        await _service.ClearLocationAsync("Shelf A", 1, "alex");

        Assert.Null(kit.Location);
        Assert.Equal(0, await _service.CountItemsWithoutLocationAsync(ToolsId));
    }

    [Fact]
    public async Task EditingWithoutALocation_IsRefusedAndChangesNothing()
    {
        var byCategory = Existing(new ReusableItem { Name = "Drill" }, "Shelf A", _tools);
        var byItem = Existing(new ConsumableItem { Name = "Screws" }, "Shelf B", _parts, locationRequired: true);

        await AssertRefused(ToolsMessage, () => Update(byCategory, "", ToolsId));
        await AssertRefused(ItemMessage, () => Update(byItem, null, PartsId));

        Assert.Equal(("Drill", "Shelf A"), (byCategory.Name, byCategory.Location));
        Assert.Equal(("Screws", "Shelf B"), (byItem.Name, byItem.Location));
    }

    [Fact]
    public async Task TickingTheItemBox_NeedsALocationInTheSameSave()
    {
        var item = Existing(new ReusableItem());

        await AssertRefused(ItemMessage, () => Update(item, null, locationRequired: true));
        await Update(item, "Shelf A", locationRequired: true);

        Assert.True(item.LocationRequired);
    }

    [Fact]
    public async Task AnUpdateThatDoesNotSendTheItemBox_KeepsIt()
    {
        var item = Existing(new ReusableItem(), "Shelf A", locationRequired: true);

        await Update(item, "Shelf B");
        Assert.True(item.LocationRequired);

        await Update(item, null, locationRequired: false);
        Assert.False(item.LocationRequired);
        Assert.Null(item.Location);
    }

    [Fact]
    public async Task AnUpdateThatDoesNotSendTheCategoryBox_KeepsIt()
    {
        var service = new CategoryService(_categories);

        await service.UpdateAsync(ToolsId, new UpdateCategoryDto("Hand tools", null));
        Assert.True(_tools.LocationRequired);

        await service.UpdateAsync(ToolsId, new UpdateCategoryDto("Hand tools", null, false));
        Assert.False(_tools.LocationRequired);
    }

    [Fact]
    public async Task MovingAnItemIntoTheCategory_NeedsALocation()
    {
        var without = Existing(new ReusableItem(), category: _parts);
        var with = Existing(new ReusableItem(), "Shelf A", _parts);

        await AssertRefused(ToolsMessage, () => _service.SetItemCategoryAsync(without.Id, ToolsId, 1, "alex"));
        await _service.SetItemCategoryAsync(with.Id, ToolsId, 1, "alex");

        Assert.Equal(PartsId, without.CategoryId);
        Assert.Equal(ToolsId, with.CategoryId);
    }

    [Fact]
    public async Task AnItemWithoutALocation_CanLeaveTheCategory()
    {
        var item = Existing(new ReusableItem(), category: _tools);

        await _service.SetItemCategoryAsync(item.Id, null, 1, "alex");

        Assert.Null(item.CategoryId);
    }

    [Fact]
    public async Task RemovingTheLocationOfOneItem_IsRefused_WhenItNeedsOne()
    {
        var item = Existing(new ReusableItem(), "Shelf A", _tools);

        await AssertRefused(ToolsMessage, () => _service.SetItemLocationAsync(item.Id, " ", 1, "alex"));
        Assert.Equal("Shelf A", item.Location);

        await _service.SetItemLocationAsync(item.Id, "Shelf B", 1, "alex");
        Assert.Equal("Shelf B", item.Location);
    }

    [Fact]
    public async Task ClearingALocation_IsRefusedAndNamesTheItemsThatNeedIt()
    {
        Existing(new ReusableItem { Name = "Drill" }, "Shelf A", _tools);
        Existing(new ConsumableItem { Name = "Screws" }, "Shelf A", locationRequired: true);
        var free = Existing(new ConsumableItem { Name = "Tape" }, "Shelf A", _parts);
        Existing(new ReusableItem { Name = "Saw" }, "Shelf B", _tools);

        await AssertRefused("Location 'Shelf A' was not removed. These items need one: 'Drill', 'Screws'.",
            () => _service.ClearLocationAsync("Shelf A", 1, "alex"));

        Assert.Equal("Shelf A", free.Location);
        Assert.Empty(_activity.Logs);
    }

    [Fact]
    public async Task ClearingALocation_NamesFiveItemsAndCountsTheRest()
    {
        for (var i = 0; i < 7; i++) Existing(new ReusableItem(), "Shelf A", _tools);

        await AssertRefused(
            "Location 'Shelf A' was not removed. These items need one: 'Item 1', 'Item 2', 'Item 3', 'Item 4', 'Item 5' and 2 more.",
            () => _service.ClearLocationAsync("Shelf A", 1, "alex"));
    }

    [Fact]
    public async Task ClearingALocation_Works_WhenNoItemNeedsIt()
    {
        var item = Existing(new ReusableItem(), "Shelf A", _parts);

        await _service.ClearLocationAsync("Shelf A", 1, "alex");

        Assert.Null(item.Location);
    }

    [Fact]
    public async Task Importing_FailsTheRowsWithoutALocationAndKeepsTheOthers()
    {
        const string csv = """
            Type,Name,Quantity,MinimumQuantity,SKU,Location,Category
            Reusable,Drill,1,0,,,Tools
            Reusable,Saw,1,0,,Shelf A,Tools
            Consumable,Screws,1,0,,,Parts
            Consumable,Glue,1,0,,,New category
            """;

        var (imported, failed, errors) = await _service.ImportFromCsvAsync(new MemoryStream(Encoding.UTF8.GetBytes(csv)), 1, "alex");

        Assert.Equal((3, 1), (imported, failed));
        Assert.Equal($"Row 2: {ToolsMessage}", Assert.Single(errors));
        Assert.Equal(["Saw", "Screws", "Glue"], _inventory.Items.Select(i => i.Name));
    }

    [Fact]
    public async Task ItemsWithoutALocation_CanStillBeCheckedOutAndReturned()
    {
        var item = Existing(new ReusableItem { Quantity = 1 }, category: _tools);
        var records = new RecordingCheckoutRepository();
        var checkouts = new CheckoutService(_inventory, records, _activity, new RecordingStockMovementRepository(),
            new FakeKitRepository(), null!, new SilentNtfyService(), new SilentWebhookService());

        await checkouts.CheckOutAsync(new CheckOutItemDto(item.Id, "Sam", 1, null), 1, "alex");
        Assert.Equal(1, item.CheckedOutCount);

        await checkouts.CheckInAsync(new CheckInItemDto(Assert.Single(records.Records).Id, null), 1, "alex");
        Assert.Equal(0, item.CheckedOutCount);
    }

    [Fact]
    public async Task CountingItemsWithoutALocation_LooksAtOneCategory()
    {
        Existing(new ReusableItem(), category: _tools);
        Existing(new ConsumableItem(), "", _tools);
        Existing(new ReusableItem(), "Shelf A", _tools);
        Existing(new ReusableItem(), category: _parts);

        Assert.Equal(2, await _service.CountItemsWithoutLocationAsync(ToolsId));
    }
}
