using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class FakeClientRepository : IClientRepository
{
    public List<Client> Clients { get; } = new();

    public Task<Client?> GetByNameAsync(string firstName, string? lastName) =>
        Task.FromResult(Clients.FirstOrDefault(c =>
            string.Equals(c.FirstName, firstName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.LastName ?? "", lastName ?? "", StringComparison.OrdinalIgnoreCase)));

    public Task<Client> CreateAsync(Client client)
    {
        Clients.Add(client);
        return Task.FromResult(client);
    }

    public Task<IEnumerable<Client>> GetAllAsync() => throw new NotSupportedException();
    public Task<Client?> GetByIdAsync(int id) => throw new NotSupportedException();
    public Task<IEnumerable<Client>> SearchAsync(string query) => throw new NotSupportedException();
    public Task UpdateAsync(Client client) => throw new NotSupportedException();
    public Task DeleteAsync(int id) => throw new NotSupportedException();
}
