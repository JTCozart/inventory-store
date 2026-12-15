using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class SilentActivityLogRepository : IActivityLogRepository
{
    public List<ActivityLog> Logs { get; } = new();
    public Task<ActivityLog> CreateAsync(ActivityLog log) { Logs.Add(log); return Task.FromResult(log); }
    public Task<IEnumerable<ActivityLog>> GetRecentAsync(int count = 20) => throw new NotSupportedException();
    public Task<IEnumerable<ActivityLog>> GetAllAsync(int page = 1, int pageSize = 50) =>
        Task.FromResult(Logs.OrderByDescending(l => l.Timestamp).Skip((page - 1) * pageSize).Take(pageSize));
    public Task<IEnumerable<ActivityLog>> GetByDateRangeAsync(DateTime fromUtc, DateTime toUtc) =>
        Task.FromResult(Logs.Where(l => l.Timestamp >= fromUtc && l.Timestamp <= toUtc));
    public Task<int> CountAsync() => throw new NotSupportedException();
}
