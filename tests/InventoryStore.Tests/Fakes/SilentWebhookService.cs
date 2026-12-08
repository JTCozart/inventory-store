using InventoryStore.Application.Interfaces.Services;

namespace InventoryStore.Tests.Fakes;

public class SilentWebhookService : IWebhookService
{
    public Task DispatchAsync(string eventName, object payload) => Task.CompletedTask;
    public Task<(bool ok, int status, string? error)> SendTestAsync(int endpointId) => throw new NotSupportedException();
}
