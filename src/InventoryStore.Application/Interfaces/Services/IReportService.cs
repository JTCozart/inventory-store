using InventoryStore.Application.DTOs;

namespace InventoryStore.Application.Interfaces.Services;

public interface IReportService
{
    Task<StockReportDto>        GetStockReportAsync();
    Task<CheckedOutReportDto>   GetCheckedOutReportAsync();
    Task<LostItemsReportDto>    GetLostItemsReportAsync();
    Task<TakeInventoryReportDto> GetTakeInventoryReportAsync();
    Task<IncompleteKitsReportDto> GetIncompleteKitsReportAsync();
    Task<MaintenanceReportDto>  GetMaintenanceDueReportAsync();
    Task<IEnumerable<ActivityLogDto>> GetActivityReportAsync(DateTime? fromDay = null, DateTime? toDay = null);
    Task<DashboardSummaryDto>   GetDashboardSummaryAsync();
}
