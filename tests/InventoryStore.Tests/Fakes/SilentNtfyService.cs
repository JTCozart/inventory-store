using InventoryStore.Application.Interfaces.Services;

namespace InventoryStore.Tests.Fakes;

public class SilentNtfyService : INtfyService
{
    public Task NotifyCheckoutAsync(string itemName, string checkedOutBy, string? clientName) => Task.CompletedTask;
    public Task NotifyCheckinAsync(string itemName, string checkedInBy) => Task.CompletedTask;
    public Task NotifyLostAsync(string itemName, string checkedOutBy) => Task.CompletedTask;
    public Task NotifyLowStockAsync(string itemName, int available, int minimum) => Task.CompletedTask;
    public Task NotifyLoginAsync(string username) => Task.CompletedTask;
    public Task<(bool ok, int statusCode)> SendTestAsync() => throw new NotSupportedException();
}
