using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class RecordingStockMovementRepository : IStockMovementRepository
{
    public List<StockMovement> Movements { get; } = new();

    public Task AddAsync(StockMovement movement)
    {
        Movements.Add(movement);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<StockMovement>> GetWithJobNumberAsync() =>
        Task.FromResult<IEnumerable<StockMovement>>(Movements.Where(m => m.JobNumber is not null).ToList());

    public Task<IEnumerable<StockMovement>> GetByInventoryItemIdAsync(int inventoryItemId) => throw new NotSupportedException();
    public Task<IEnumerable<StockMovement>> GetConsumeSinceAsync(DateTime cutoffUtc) => throw new NotSupportedException();
}
