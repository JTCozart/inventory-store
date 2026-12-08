using InventoryStore.Application.DTOs;

namespace InventoryStore.Application.Interfaces.Services;

public interface IJobReportService
{
    Task<IReadOnlyList<JobSummaryDto>> GetAsync();
}
