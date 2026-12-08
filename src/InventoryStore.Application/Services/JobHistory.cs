using InventoryStore.Application.DTOs;
using InventoryStore.Domain.Entities;

namespace InventoryStore.Application.Services;

// Every job one item has been used on: checkouts for reusables, stock movements for consumables.
public static class JobHistory
{
    public static IReadOnlyList<JobHistoryEntryDto> Build(
        IEnumerable<CheckoutRecord> checkouts, IEnumerable<StockMovement> movements)
    {
        var fromCheckouts = checkouts
            .Where(c => c.JobNumber is not null)
            .Select(c => new JobHistoryEntryDto(c.JobNumber!, c.CheckedOutAt, c.CheckedOutBy, CheckoutStanding.Of(c), c.Quantity));
        var fromStock = movements
            .Where(m => m.JobNumber is not null)
            .Select(m => new JobHistoryEntryDto(m.JobNumber!, m.Timestamp, m.Username ?? "",
                m.ChangeType == "Consume" ? "Used" : "Returned unused", m.Quantity));

        return fromCheckouts.Concat(fromStock).OrderByDescending(e => e.At).ToList();
    }
}
