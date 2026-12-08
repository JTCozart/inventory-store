namespace InventoryStore.Application.DTOs;

public record ClientImportResultDto(int Imported, int Skipped, IReadOnlyList<string> Errors);
