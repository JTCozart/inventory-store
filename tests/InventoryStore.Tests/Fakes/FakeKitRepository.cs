using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class FakeKitRepository : IKitRepository
{
    public KitCheckout? Checkout { get; private set; }

    public Task<KitCheckout> CreateCheckoutAsync(KitCheckout checkout) { Checkout = checkout; return Task.FromResult(checkout); }
    public Task<KitCheckout?> GetCheckoutAsync(int id) => Task.FromResult(Checkout);
    public Task UpdateCheckoutAsync(KitCheckout checkout) => Task.CompletedTask;
    public Task AddAllocationAsync(KitConsumableAllocation allocation) { Checkout!.ConsumableAllocations.Add(allocation); return Task.CompletedTask; }
    public Task UpdateAllocationAsync(KitConsumableAllocation allocation) => Task.CompletedTask;

    public Task<KitComponent?> GetComponentAsync(int kitItemId, int componentItemId) => throw new NotSupportedException();
    public Task AddComponentAsync(KitComponent component) => throw new NotSupportedException();
    public Task UpdateComponentAsync(KitComponent component) => throw new NotSupportedException();
    public Task RemoveComponentAsync(int kitItemId, int componentItemId) => throw new NotSupportedException();
    public Task RemoveComponentsReferencingItemAsync(int componentItemId) => throw new NotSupportedException();
    public Task<IEnumerable<KitCheckout>> GetActiveByKitAsync(int kitItemId) => throw new NotSupportedException();
    public Task<IEnumerable<KitCheckout>> GetAllActiveAsync() => throw new NotSupportedException();
    public Task DeleteByKitItemIdAsync(int kitItemId) => throw new NotSupportedException();
    public Task<IEnumerable<KitCheckout>> GetPendingReconciliationsAsync() => throw new NotSupportedException();
}
