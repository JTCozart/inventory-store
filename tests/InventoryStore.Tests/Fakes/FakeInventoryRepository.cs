using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class FakeInventoryRepository : IInventoryRepository
{
    public List<InventoryItem> Items { get; } = new();

    public Task<InventoryItem?> GetByIdAsync(int id) => Task.FromResult(Items.FirstOrDefault(i => i.Id == id));
    public Task UpdateAsync(InventoryItem item) => Task.CompletedTask;

    public Task<InventoryItem> CreateAsync(InventoryItem item)
    {
        item.Id = Items.Count + 1;
        Items.Add(item);
        return Task.FromResult(item);
    }

    public Task BulkUpdateLocationAsync(string from, string? to)
    {
        foreach (var item in Items.Where(i => i.Location == from)) item.Location = to;
        return Task.CompletedTask;
    }

    public Task<IEnumerable<InventoryItem>> GetAllAsync() => Task.FromResult<IEnumerable<InventoryItem>>(Items);
    public Task<IEnumerable<InventoryItem>> SearchAsync(string query) => throw new NotSupportedException();
    public Task<IEnumerable<InventoryItem>> GetLowStockAsync() => throw new NotSupportedException();
    public Task<IEnumerable<InventoryItem>> GetPublicAsync() => throw new NotSupportedException();
    public Task DeleteAsync(int id) => throw new NotSupportedException();
    public Task<int> CountAsync() => throw new NotSupportedException();
    public Task<int> TotalQuantityAsync() => throw new NotSupportedException();
    public Task<IEnumerable<(string Location, int Count)>> GetAllLocationsAsync() => throw new NotSupportedException();
    public Task ConvertTypeAsync(int id, int newTypeValue) => throw new NotSupportedException();
    public Task SetTagsAsync(int itemId, IEnumerable<int> tagIds) => throw new NotSupportedException();
}
