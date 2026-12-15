namespace InventoryStore.Application.DTOs;

public record CategoryDto(int Id, string Name, string? Color, bool LocationRequired = false);
public record CreateCategoryDto(string Name, string? Color, bool LocationRequired = false);
// A null LocationRequired leaves the setting as it is.
public record UpdateCategoryDto(string Name, string? Color, bool? LocationRequired = null);
