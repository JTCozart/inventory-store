using InventoryStore.Application.DTOs;

namespace InventoryStore.Application.Interfaces.Services;

public interface IClientImportService
{
    Task<ClientImportResultDto> ImportAsync(TextReader csv);
}
