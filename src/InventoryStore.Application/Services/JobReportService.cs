using InventoryStore.Application.DTOs;
using InventoryStore.Application.Interfaces.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Application.Services;

public class JobReportService : IJobReportService
{
    private readonly IInventoryRepository _inventory;
    private readonly ICheckoutRepository _checkouts;
    private readonly IStockMovementRepository _movements;
    private readonly TimeProvider _time;

    public JobReportService(IInventoryRepository inventory, ICheckoutRepository checkouts,
        IStockMovementRepository movements, TimeProvider time)
    {
        _inventory = inventory;
        _checkouts = checkouts;
        _movements = movements;
        _time = time;
    }

    public async Task<IReadOnlyList<JobSummaryDto>> GetAsync()
    {
        var itemNames = (await _inventory.GetAllAsync()).ToDictionary(i => i.Id, i => i.Name);
        return Build(
            await _checkouts.GetWithJobNumberAsync(),
            await _movements.GetWithJobNumberAsync(),
            itemNames,
            _time.GetUtcNow().UtcDateTime);
    }

    private static IReadOnlyList<JobSummaryDto> Build(IEnumerable<CheckoutRecord> checkouts,
        IEnumerable<StockMovement> movements, IReadOnlyDictionary<int, string> itemNames, DateTime now)
    {
        var checkoutsByJob = checkouts.ToLookup(c => c.JobNumber!, StringComparer.OrdinalIgnoreCase);
        var movementsByJob = movements.ToLookup(m => m.JobNumber!, StringComparer.OrdinalIgnoreCase);
        string NameOf(int itemId) => itemNames.GetValueOrDefault(itemId, "Deleted item");

        return checkoutsByJob.Select(g => g.Key)
            .Union(movementsByJob.Select(g => g.Key), StringComparer.OrdinalIgnoreCase)
            .Select(job => new JobSummaryDto(
                job,
                checkoutsByJob[job].Select(c => c.CheckedInAt ?? c.CheckedOutAt)
                    .Concat(movementsByJob[job].Select(m => m.Timestamp))
                    .Max(),
                ConsumablesOf(movementsByJob[job], NameOf),
                ReusablesOf(checkoutsByJob[job], NameOf, now)))
            .OrderByDescending(j => j.LastActivityAt)
            .ToList();
    }

    private static List<JobConsumableDto> ConsumablesOf(IEnumerable<StockMovement> movements, Func<int, string> nameOf) =>
        movements.GroupBy(m => m.InventoryItemId)
            .Select(item => new JobConsumableDto(
                nameOf(item.Key),
                item.Sum(m => m.ChangeType == "Consume" ? m.Quantity : -m.Quantity)))
            .OrderBy(c => c.ItemName)
            .ToList();

    private static List<JobReusableDto> ReusablesOf(
        IEnumerable<CheckoutRecord> checkouts, Func<int, string> nameOf, DateTime now) =>
        checkouts.GroupBy(c => c.InventoryItemId)
            .Select(item => new JobReusableDto(
                nameOf(item.Key),
                item.OrderBy(c => c.CheckedOutAt)
                    .Select(c => new JobCheckoutDto(c.CheckedOutBy, c.Quantity, c.CheckedOutAt, c.CheckedInAt,
                        (c.CheckedInAt ?? now) - c.CheckedOutAt, CheckoutStanding.Of(c)))
                    .ToList()))
            .OrderBy(r => r.ItemName)
            .ToList();
}
