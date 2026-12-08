namespace InventoryStore.Application.DTOs;

public record JobHistoryEntryDto(string JobNumber, DateTime At, string Who, string Action, int Quantity);
