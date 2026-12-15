using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class RecordingCheckoutRepository : ICheckoutRepository
{
    public List<CheckoutRecord> Records { get; } = new();

    public Task<CheckoutRecord> CreateAsync(CheckoutRecord record)
    {
        Records.Add(record);
        return Task.FromResult(record);
    }

    public Task<IEnumerable<CheckoutRecord>> GetWithJobNumberAsync() =>
        Task.FromResult<IEnumerable<CheckoutRecord>>(Records.Where(r => r.JobNumber is not null).ToList());

    public Task<CheckoutRecord?> GetByIdAsync(int id) => Task.FromResult(Records.FirstOrDefault(r => r.Id == id));
    public Task UpdateAsync(CheckoutRecord record) => Task.CompletedTask;

    public Task<IEnumerable<CheckoutRecord>> GetActiveByItemAsync(int inventoryItemId) => throw new NotSupportedException();
    public Task<IEnumerable<CheckoutRecord>> GetLostByItemAsync(int inventoryItemId) => throw new NotSupportedException();
    public Task<IEnumerable<CheckoutRecord>> GetAllByItemAsync(int inventoryItemId) => throw new NotSupportedException();
    public Task<IEnumerable<CheckoutRecord>> GetAllActiveAsync() => throw new NotSupportedException();
    public Task<IEnumerable<CheckoutRecord>> GetAllLostAsync() => throw new NotSupportedException();
    public Task<IEnumerable<CheckoutRecord>> GetByClientIdAsync(int clientId) => throw new NotSupportedException();
    public Task DeleteByInventoryItemIdAsync(int inventoryItemId) => throw new NotSupportedException();
}
