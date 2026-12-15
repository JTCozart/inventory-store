using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Tests.Fakes;

public class FakeCategoryRepository : ICategoryRepository
{
    public List<Category> Categories { get; } = new();

    public Task<IEnumerable<Category>> GetAllAsync() => Task.FromResult<IEnumerable<Category>>(Categories);
    public Task<Category?> GetByIdAsync(int id) => Task.FromResult(Categories.FirstOrDefault(c => c.Id == id));
    public Task<Category?> GetByNameAsync(string name) =>
        Task.FromResult(Categories.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)));

    public Task<Category> CreateAsync(Category category)
    {
        category.Id = Categories.Count + 1;
        Categories.Add(category);
        return Task.FromResult(category);
    }

    public Task UpdateAsync(Category category) => Task.CompletedTask;
    public Task DeleteAsync(int id) => throw new NotSupportedException();
}
