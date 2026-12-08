using InventoryStore.App.Modules;
using InventoryStore.Application.Services;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.App.Api;

internal static class JobEndpoints
{
    internal static IEndpointRouteBuilder MapJobHistory(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/jobs/item/{id:int}", async (int id, IModuleRegistry modules,
            ICheckoutRepository checkouts, IStockMovementRepository movements) =>
        {
            if (!await modules.IsEnabledAsync("jobs")) return Results.NotFound();
            return Results.Ok(JobHistory.Build(
                await checkouts.GetAllByItemAsync(id),
                await movements.GetByInventoryItemIdAsync(id)));
        }).RequireAuthorization();
        return endpoints;
    }
}
