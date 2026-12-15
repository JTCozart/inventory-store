using System.Text;
using InventoryStore.Application.DTOs;
using InventoryStore.Application.Interfaces.Services;
using InventoryStore.Domain.Entities;
using InventoryStore.Domain.Enums;
using InventoryStore.Domain.Interfaces.Repositories;

namespace InventoryStore.Application.Services;

public class InventoryService : IInventoryService
{
    private readonly IInventoryRepository _inventoryRepository;
    private readonly IActivityLogRepository _activityLogRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ITagRepository _tagRepository;
    private readonly ICheckoutRepository _checkoutRepository;
    private readonly IKitRepository _kitRepository;
    private readonly IWebhookService _webhooks;

    public InventoryService(
        IInventoryRepository inventoryRepository,
        IActivityLogRepository activityLogRepository,
        ICategoryRepository categoryRepository,
        ITagRepository tagRepository,
        ICheckoutRepository checkoutRepository,
        IKitRepository kitRepository,
        IWebhookService webhooks)
    {
        _inventoryRepository  = inventoryRepository;
        _activityLogRepository = activityLogRepository;
        _categoryRepository   = categoryRepository;
        _tagRepository        = tagRepository;
        _checkoutRepository   = checkoutRepository;
        _kitRepository        = kitRepository;
        _webhooks             = webhooks;
    }

    private static object ItemPayload(InventoryItem item) =>
        new { id = item.Id, name = item.Name, sku = item.SKU, quantity = item.Quantity };

    public async Task<IEnumerable<InventoryItemDto>> GetAllItemsAsync()
        => (await _inventoryRepository.GetAllAsync()).Select(MapToDto);

    public async Task<IEnumerable<InventoryItemDto>> SearchItemsAsync(string query)
        => (await _inventoryRepository.SearchAsync(query)).Select(MapToDto);

    public async Task<InventoryItemDto?> GetItemAsync(int id)
    {
        var item = await _inventoryRepository.GetByIdAsync(id);
        return item is null ? null : MapToDto(item);
    }

    // Called before an item is changed: the context tracks it, so a later save would store a refused change.
    private async Task EnsureLocationAsync(InventoryItem item, string? location, int? categoryId, bool locationRequired)
    {
        // Kits hold no stock of their own, so they never need a location.
        if (item is KitItem || !string.IsNullOrWhiteSpace(location)) return;

        if (locationRequired)
            throw new InvalidOperationException("Location is required for this item.");

        if (categoryId.HasValue
            && await _categoryRepository.GetByIdAsync(categoryId.Value) is { LocationRequired: true } category)
            throw new InvalidOperationException($"Location is required for items in category '{category.Name}'.");
    }

    public async Task<InventoryItemDto> CreateItemAsync(CreateInventoryItemDto dto, int userId, string username)
    {
        InventoryItem item = dto.ItemType switch
        {
            ItemType.Reusable => new ReusableItem(),
            ItemType.Kit      => new KitItem { AllowPartial = dto.AllowPartial },
            _                 => new ConsumableItem()
        };

        await EnsureLocationAsync(item, dto.Location, dto.CategoryId, dto.LocationRequired);

        item.Name            = dto.Name.Trim();
        item.Quantity        = dto.Quantity;
        item.Description     = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        item.Location        = string.IsNullOrWhiteSpace(dto.Location) ? null : dto.Location.Trim();
        item.LocationRequired = dto.LocationRequired;
        item.SKU             = string.IsNullOrWhiteSpace(dto.SKU) ? null : dto.SKU.Trim();
        item.MinimumQuantity = dto.MinimumQuantity;
        item.ScanWarning        = string.IsNullOrWhiteSpace(dto.ScanWarning) ? null : dto.ScanWarning.Trim();
        item.CategoryId         = dto.CategoryId;
        item.ExpiryDate         = dto.ExpiryDate;
        item.SelectedMetadataId = dto.SelectedMetadataId;
        item.CreatedByUserId    = userId;
        item.CreatedAt       = DateTime.UtcNow;
        item.UpdatedAt       = DateTime.UtcNow;

        if (dto.Tags is { Count: > 0 })
            item.Tags = await _tagRepository.GetOrCreateByNamesAsync(dto.Tags);

        var created = await _inventoryRepository.CreateAsync(item);

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "Created", EntityType = "InventoryItem", EntityId = created.Id,
            Details = $"Created {dto.ItemType} item '{created.Name}'"
        });

        _ = _webhooks.DispatchAsync("item.created", new { item = ItemPayload(created), actor = username });
        return MapToDto(created);
    }

    public async Task UpdateItemAsync(int id, UpdateInventoryItemDto dto, int userId, string username)
    {
        var item = await _inventoryRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Inventory item {id} not found.");

        if (item is ReusableItem reusable && dto.Quantity < reusable.CheckedOutCount)
            throw new InvalidOperationException(
                $"Cannot set Quantity to {dto.Quantity}: {reusable.CheckedOutCount} unit(s) are currently checked out.");

        var locationRequired = dto.LocationRequired ?? item.LocationRequired;
        await EnsureLocationAsync(item, dto.Location, dto.CategoryId, locationRequired);

        // A kit holds no stock of its own; only its AllowPartial flag is editable here.
        if (item is KitItem kit)
            kit.AllowPartial = dto.AllowPartial;

        item.Name            = dto.Name.Trim();
        item.Quantity        = dto.Quantity;
        item.Description     = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        item.Location        = string.IsNullOrWhiteSpace(dto.Location) ? null : dto.Location.Trim();
        item.SKU             = string.IsNullOrWhiteSpace(dto.SKU) ? null : dto.SKU.Trim();
        item.MinimumQuantity = dto.MinimumQuantity;
        item.ScanWarning        = string.IsNullOrWhiteSpace(dto.ScanWarning) ? null : dto.ScanWarning.Trim();
        item.CategoryId         = dto.CategoryId;
        item.ExpiryDate         = dto.ExpiryDate;
        item.LocationRequired   = locationRequired;
        item.UpdatedAt          = DateTime.UtcNow;

        // Only relink product metadata when a fresh lookup was applied; a normal
        // edit sends null here so the existing match is preserved.
        if (dto.SelectedMetadataId.HasValue)
        {
            item.SelectedMetadataId = dto.SelectedMetadataId;
            item.IsMetadataMatched  = true;
        }

        await _inventoryRepository.UpdateAsync(item);

        // A null Tags list means "leave tags untouched"; any list (incl. empty) replaces them.
        if (dto.Tags is not null)
        {
            var tags = await _tagRepository.GetOrCreateByNamesAsync(dto.Tags);
            await _inventoryRepository.SetTagsAsync(id, tags.Select(t => t.Id));
        }

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "Updated", EntityType = "InventoryItem", EntityId = id,
            Details = $"Updated item '{item.Name}'"
        });

        _ = _webhooks.DispatchAsync("item.updated", new { item = ItemPayload(item), actor = username });
    }

    public async Task DeleteItemAsync(int id, int userId, string username)
    {
        var item = await _inventoryRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Inventory item {id} not found.");

        // A kit can't be deleted while it is out as a unit — its members would stay checked out
        // with no way to return them.
        if (item is KitItem)
        {
            var active = await _kitRepository.GetActiveByKitAsync(id);
            if (active.Any())
                throw new InvalidOperationException(
                    "This kit is currently checked out. Check it in before deleting.");
            // Drop its checkout-group history (member lines cascade with the kit row).
            await _kitRepository.DeleteByKitItemIdAsync(id);
        }

        // If this item is a member of any kit, remove those links first (the FK is RESTRICT).
        await _kitRepository.RemoveComponentsReferencingItemAsync(id);

        // Remove the item's checkout history first; otherwise those records (active or lost) become
        // orphaned and show up as "Unknown" in reports with no way to clear them.
        await _checkoutRepository.DeleteByInventoryItemIdAsync(id);
        await _inventoryRepository.DeleteAsync(id);

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "Deleted", EntityType = "InventoryItem", EntityId = id,
            Details = $"Deleted item '{item.Name}'"
        });

        _ = _webhooks.DispatchAsync("item.deleted", new { item = ItemPayload(item), actor = username });
    }

    public async Task<IEnumerable<InventoryItemDto>> GetLowStockItemsAsync()
        => (await _inventoryRepository.GetLowStockAsync()).Select(MapToDto);

    public async Task<IEnumerable<InventoryItemDto>> GetPublicItemsAsync()
        => (await _inventoryRepository.GetPublicAsync()).Select(MapToDto);

    public async Task SetItemPublicAsync(int id, bool isPublic)
    {
        var item = await _inventoryRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Inventory item {id} not found.");
        item.IsPublic  = isPublic;
        item.UpdatedAt = DateTime.UtcNow;
        await _inventoryRepository.UpdateAsync(item);
    }

    internal static InventoryItemDto MapToDto(InventoryItem item)
    {
        var (itemType, checkedOut, lost) = item switch
        {
            ReusableItem r  => (ItemType.Reusable,   r.CheckedOutCount, r.LostCount),
            KitItem         => (ItemType.Kit,         0,                 0),
            ConsumableItem  => (ItemType.Consumable,  0,                 0),
            _               => throw new InvalidOperationException($"Unknown item type: {item.GetType().Name}")
        };

        var (allowPartial, buildable, components) = KitFields(item);

        return new InventoryItemDto(
            item.Id, item.Name, item.Quantity, item.AvailableQuantity,
            item.Description, item.Location, item.SKU, item.MinimumQuantity,
            itemType, checkedOut, lost, item.IsLowStock,
            item.ScanWarning, item.CreatedAt, item.UpdatedAt,
            item.CategoryId, item.Category?.Name, item.ExpiryDate,
            item.IsPublic, item.Category?.Color,
            item.Tags.OrderBy(t => t.Name).Select(t => new TagDto(t.Id, t.Name)).ToList(),
            item.SelectedMetadata?.ImageUrl, item.SelectedMetadata?.Brand, item.SelectedMetadata?.Category, item.SelectedMetadata?.Description,
            AllowPartial: allowPartial, BuildableQuantity: buildable, Components: components,
            LocationRequired: item.LocationRequired
        );
    }

    // Maps a kit's member lines (with each member's standalone availability) for the DTO layer.
    // Returns defaults for non-kit items.
    internal static (bool AllowPartial, int Buildable, IReadOnlyList<KitComponentDto>? Components) KitFields(InventoryItem item)
    {
        if (item is not KitItem kit) return (false, 0, null);

        var components = kit.Components
            .OrderBy(c => c.ComponentItem?.Name)
            .Select(c => new KitComponentDto(
                c.ComponentItemId,
                c.ComponentItem?.Name ?? "Unknown",
                c.ComponentItem?.SKU,
                ComponentItemType(c.ComponentItem),
                c.Quantity,
                c.ComponentItem?.AvailableQuantity ?? 0))
            .ToList();

        return (kit.AllowPartial, kit.AvailableQuantity, components);
    }

    private static ItemType ComponentItemType(InventoryItem? item) => item switch
    {
        ReusableItem => ItemType.Reusable,
        KitItem      => ItemType.Kit,
        _            => ItemType.Consumable
    };

    public async Task<IEnumerable<LocationSummaryDto>> GetAllLocationsAsync()
    {
        var locations = await _inventoryRepository.GetAllLocationsAsync();
        return locations.Select(l => new LocationSummaryDto(l.Location, l.Count));
    }

    public async Task<int> CountItemsWithoutLocationAsync(int categoryId)
        => (await _inventoryRepository.GetAllAsync()).Count(i =>
            i is not KitItem && i.CategoryId == categoryId && string.IsNullOrWhiteSpace(i.Location));

    public async Task RenameLocationAsync(string from, string to, int userId, string username)
    {
        from = from.Trim();
        to   = to.Trim();
        if (string.IsNullOrWhiteSpace(to))
            throw new ArgumentException("New location name cannot be empty.");
        if (from == to) return;

        await _inventoryRepository.BulkUpdateLocationAsync(from, to);

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "LocationRenamed",
            Details = $"Location '{from}' renamed to '{to}'"
        });
    }

    public async Task SetItemLocationAsync(int itemId, string? location, int userId, string username)
    {
        var item = await _inventoryRepository.GetByIdAsync(itemId)
            ?? throw new KeyNotFoundException($"Item {itemId} not found.");

        await EnsureLocationAsync(item, location, item.CategoryId, item.LocationRequired);

        var oldLocation = item.Location;
        item.Location  = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        item.UpdatedAt = DateTime.UtcNow;
        await _inventoryRepository.UpdateAsync(item);

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "LocationChanged", EntityType = "InventoryItem", EntityId = itemId,
            Details = $"'{item.Name}' location changed from '{oldLocation ?? "none"}' to '{item.Location ?? "none"}'"
        });
    }

    public async Task SetItemCategoryAsync(int itemId, int? categoryId, int userId, string username)
    {
        var item = await _inventoryRepository.GetByIdAsync(itemId)
            ?? throw new KeyNotFoundException($"Item {itemId} not found.");

        await EnsureLocationAsync(item, item.Location, categoryId, item.LocationRequired);

        var oldName = item.Category?.Name ?? "none";
        item.CategoryId = categoryId;
        item.UpdatedAt  = DateTime.UtcNow;
        await _inventoryRepository.UpdateAsync(item);

        var newName = categoryId.HasValue
            ? (await _categoryRepository.GetByIdAsync(categoryId.Value))?.Name ?? categoryId.ToString()
            : "none";

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "CategoryChanged", EntityType = "InventoryItem", EntityId = itemId,
            Details = $"'{item.Name}' category changed from '{oldName}' to '{newName}'"
        });
    }

    public async Task SetItemTagAsync(int itemId, int tagId, bool assigned, int userId, string username)
    {
        var item = await _inventoryRepository.GetByIdAsync(itemId)
            ?? throw new KeyNotFoundException($"Item {itemId} not found.");

        var ids = item.Tags.Select(t => t.Id).ToHashSet();
        if (assigned) ids.Add(tagId);
        else ids.Remove(tagId);

        await _inventoryRepository.SetTagsAsync(itemId, ids);

        var tagName = (await _tagRepository.GetByIdAsync(tagId))?.Name ?? tagId.ToString();
        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = assigned ? "TagAdded" : "TagRemoved", EntityType = "InventoryItem", EntityId = itemId,
            Details = $"'{item.Name}' tag '{tagName}' {(assigned ? "added" : "removed")}"
        });
    }

    public async Task ClearLocationAsync(string location, int userId, string username)
    {
        location = location.Trim();

        var needLocation = (await _inventoryRepository.GetAllAsync())
            .Where(i => i is not KitItem && i.Location == location
                     && (i.LocationRequired || i.Category?.LocationRequired == true))
            .Select(i => $"'{i.Name}'")
            .ToList();
        if (needLocation.Count > 0)
            throw new InvalidOperationException(
                $"Location '{location}' was not removed. These items need one: {string.Join(", ", needLocation.Take(5))}"
                + (needLocation.Count > 5 ? $" and {needLocation.Count - 5} more." : "."));

        await _inventoryRepository.BulkUpdateLocationAsync(location, null);

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "LocationCleared",
            Details = $"Location '{location}' cleared from all items"
        });
    }

    public async Task<string> ExportToCsvAsync()
    {
        var items = await _inventoryRepository.GetAllAsync();
        var sb = new StringBuilder();
        sb.AppendLine("Type,Name,Quantity,MinimumQuantity,SKU,Location,Category,ExpiryDate,Description,ScanWarning,Tags");
        foreach (var item in items)
        {
            var type = item switch
            {
                ReusableItem => "Reusable",
                KitItem      => "Kit",
                _            => "Consumable"
            };
            sb.AppendLine(string.Join(",",
                CsvEscape(type),
                CsvEscape(item.Name),
                item.Quantity.ToString(),
                item.MinimumQuantity.ToString(),
                CsvEscape(item.SKU),
                CsvEscape(item.Location),
                CsvEscape(item.Category?.Name),
                CsvEscape(item.ExpiryDate?.ToString("yyyy-MM-dd")),
                CsvEscape(item.Description),
                CsvEscape(item.ScanWarning),
                CsvEscape(string.Join("; ", item.Tags.Select(t => t.Name)))));
        }
        return sb.ToString();
    }

    public async Task<(int Imported, int Failed, IReadOnlyList<string> Errors)> ImportFromCsvAsync(
        Stream csvStream, int userId, string username)
    {
        var errors = new List<string>();
        int imported = 0, failed = 0;

        var categories = (await _categoryRepository.GetAllAsync()).ToList();

        using var reader = new System.IO.StreamReader(csvStream);
        var header = await reader.ReadLineAsync();
        if (header is null) return (0, 0, errors);

        int lineNum = 1;
        string? line;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            lineNum++;
            if (string.IsNullOrWhiteSpace(line)) continue;

            var cols = ParseCsvLine(line);
            if (cols.Length < 2)
            {
                errors.Add($"Row {lineNum}: too few columns.");
                failed++;
                continue;
            }

            var typeStr  = cols.Length > 0 ? cols[0].Trim() : "";
            var name     = cols.Length > 1 ? cols[1].Trim() : "";
            var qtyStr   = cols.Length > 2 ? cols[2].Trim() : "0";
            var minStr   = cols.Length > 3 ? cols[3].Trim() : "0";
            var sku        = cols.Length > 4 ? cols[4].Trim() : null;
            var location   = cols.Length > 5 ? cols[5].Trim() : null;
            var catName    = cols.Length > 6 ? cols[6].Trim() : null;
            var expiryStr  = cols.Length > 7 ? cols[7].Trim() : null;
            var desc       = cols.Length > 8 ? cols[8].Trim() : null;
            var warning    = cols.Length > 9 ? cols[9].Trim() : null;
            var tagsStr    = cols.Length > 10 ? cols[10].Trim() : null;

            var tagNames = string.IsNullOrWhiteSpace(tagsStr)
                ? new List<string>()
                : tagsStr.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

            DateOnly? expiryDate = null;
            if (!string.IsNullOrWhiteSpace(expiryStr) && DateOnly.TryParse(expiryStr, out var parsedExpiry))
                expiryDate = parsedExpiry;

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add($"Row {lineNum}: Name is required.");
                failed++;
                continue;
            }

            ItemType itemType;
            if (string.Equals(typeStr, "Reusable", StringComparison.OrdinalIgnoreCase))
                itemType = ItemType.Reusable;
            else if (string.Equals(typeStr, "Consumable", StringComparison.OrdinalIgnoreCase))
                itemType = ItemType.Consumable;
            else if (string.Equals(typeStr, "Kit", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Row {lineNum}: Kits can't be imported from CSV; build them in the app.");
                failed++;
                continue;
            }
            else
            {
                errors.Add($"Row {lineNum}: Type must be 'Reusable' or 'Consumable' (got '{typeStr}').");
                failed++;
                continue;
            }

            if (!int.TryParse(qtyStr, out var qty) || qty < 0)
            {
                errors.Add($"Row {lineNum}: Quantity must be a non-negative integer.");
                failed++;
                continue;
            }

            int.TryParse(minStr, out var minQty);

            // Resolve category by name, creating it if needed
            int? categoryId = null;
            if (!string.IsNullOrWhiteSpace(catName))
            {
                var cat = categories.FirstOrDefault(c =>
                    string.Equals(c.Name, catName, StringComparison.OrdinalIgnoreCase));
                if (cat is null)
                {
                    cat = await _categoryRepository.CreateAsync(new Category { Name = catName });
                    categories.Add(cat);
                }
                categoryId = cat.Id;
            }

            try
            {
                await CreateItemAsync(new CreateInventoryItemDto(
                    name, qty, string.IsNullOrWhiteSpace(desc) ? null : desc,
                    string.IsNullOrWhiteSpace(location) ? null : location,
                    string.IsNullOrWhiteSpace(sku) ? null : sku,
                    minQty, itemType,
                    string.IsNullOrWhiteSpace(warning) ? null : warning,
                    categoryId, expiryDate, null, tagNames), userId, username);
                imported++;
            }
            catch (Exception ex)
            {
                errors.Add($"Row {lineNum}: {ex.Message}");
                failed++;
            }
        }

        return (imported, failed, errors);
    }

    public async Task<InventoryItemDto> ConvertItemTypeAsync(int id, int userId, string username)
    {
        var item = await _inventoryRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Inventory item {id} not found.");

        if (item is KitItem)
            throw new InvalidOperationException("Kits cannot be converted to another item type.");

        string oldType, newType;
        int newTypeValue;

        if (item is ReusableItem reusable)
        {
            if (reusable.CheckedOutCount > 0)
                throw new InvalidOperationException(
                    $"Cannot convert: {reusable.CheckedOutCount} unit(s) are currently checked out.");
            if (reusable.LostCount > 0)
                throw new InvalidOperationException(
                    $"Cannot convert: {reusable.LostCount} unit(s) are marked as lost.");
            oldType = "Reusable";
            newType = "Consumable";
            newTypeValue = (int)ItemType.Consumable;
        }
        else
        {
            oldType = "Consumable";
            newType = "Reusable";
            newTypeValue = (int)ItemType.Reusable;
        }

        await _inventoryRepository.ConvertTypeAsync(id, newTypeValue);

        await _activityLogRepository.CreateAsync(new ActivityLog
        {
            UserId = userId, Username = username,
            Action = "TypeConverted", EntityType = "InventoryItem", EntityId = id,
            Details = $"Converted '{item.Name}' from {oldType} to {newType}"
        });

        _ = _webhooks.DispatchAsync("item.updated", new { item = ItemPayload(item), actor = username });

        var updated = await _inventoryRepository.GetByIdAsync(id);
        return MapToDto(updated!);
    }

    private static string CsvEscape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        int i = 0;
        while (i < line.Length)
        {
            if (line[i] == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < line.Length)
                {
                    if (line[i] == '"')
                    {
                        i++;
                        if (i < line.Length && line[i] == '"') { sb.Append('"'); i++; }
                        else break;
                    }
                    else { sb.Append(line[i]); i++; }
                }
                fields.Add(sb.ToString());
                if (i < line.Length && line[i] == ',') i++;
            }
            else
            {
                int start = i;
                while (i < line.Length && line[i] != ',') i++;
                fields.Add(line[start..i]);
                if (i < line.Length) i++;
            }
        }
        return fields.ToArray();
    }
}
