using System.Globalization;
using InventoryStore.Application.DTOs;
using InventoryStore.Application.Interfaces.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Application.Services;

public class ClientImportService : IClientImportService
{
    // Four digits for the year: in a date of birth, 45 could be 1945 or 2045.
    private static readonly string[] DateFormats = ["yyyy-M-d", "d.M.yyyy", "M/d/yyyy"];

    private readonly IClientRepository _clients;

    public ClientImportService(IClientRepository clients) => _clients = clients;

    public async Task<ClientImportResultDto> ImportAsync(TextReader csv)
    {
        var records = CsvRecordReader.Read(await csv.ReadToEndAsync()).ToList();
        var columns = records.Count == 0 ? new Dictionary<string, int>() : MapColumns(records[0]);
        if (!columns.ContainsKey("name") && !columns.ContainsKey("firstname"))
            return new ClientImportResultDto(0, 0, [T("The first row must be a header with a Name or FirstName column.")]);

        var imported = 0;
        var skipped = 0;
        var errors = new List<string>();

        for (var i = 1; i < records.Count; i++)
        {
            var record = records[i];
            if (record.All(string.IsNullOrEmpty)) continue;

            string? Value(string column) =>
                columns.TryGetValue(column, out var index) && index < record.Count && record[index].Length > 0
                    ? record[index]
                    : null;

            var (firstName, lastName) = NameFrom(Value("firstname"), Value("lastname"), Value("name"));
            if (firstName is null)
            {
                errors.Add(T("Row {0}: no name.", i + 1));
                continue;
            }

            var birthText = Value("dateofbirth");
            DateOnly birth = default;
            if (birthText is not null && !DateOnly.TryParseExact(
                    birthText, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out birth))
            {
                errors.Add(T("Row {0}: date of birth must look like 1990-04-02 or 4/2/1990.", i + 1));
                continue;
            }

            if (await _clients.GetByNameAsync(firstName, lastName) is not null)
            {
                skipped++;
                continue;
            }

            await _clients.CreateAsync(new Client
            {
                FirstName   = firstName,
                LastName    = lastName,
                Phone       = Value("phone"),
                Email       = Value("email"),
                DateOfBirth = birthText is null ? null : birth,
                Address     = Value("address"),
                Notes       = Value("notes")
            });
            imported++;
        }

        return new ClientImportResultDto(imported, skipped, errors);
    }

    // "First Name", "first_name" and "FirstName" are the same column.
    private static Dictionary<string, int> MapColumns(IReadOnlyList<string> header)
    {
        var columns = new Dictionary<string, int>();
        for (var i = 0; i < header.Count; i++)
        {
            var key = new string(header[i].Where(char.IsLetter).ToArray()).ToLowerInvariant();
            columns.TryAdd(key, i);
        }
        return columns;
    }

    private static (string? First, string? Last) NameFrom(string? firstName, string? lastName, string? fullName)
    {
        if (firstName is not null) return (firstName, lastName);
        var parts = fullName?.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts is { Length: > 0 } ? (parts[0], parts.Length > 1 ? parts[1] : null) : (null, null);
    }
}
