using InventoryStore.App.Extensions;
using InventoryStore.App.Infrastructure;
using InventoryStore.Application.DTOs;
using InventoryStore.Application.Interfaces.Services;
using InventoryStore.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace InventoryStore.App.Pages.Inventory;

[Authorize]
public class IndexModel : PageModel
{
    private readonly IInventoryService _inventoryService;
    private readonly ICheckoutService _checkoutService;
    private readonly IKitService _kitService;
    private readonly ICategoryService _categoryService;
    private readonly ITagService _tagService;
    private readonly InventoryStore.App.Modules.IModuleRegistry _modules;
    private readonly InventoryStore.Domain.Interfaces.Repositories.ISafetyDataSheetRepository _sdsRepo;

    public IEnumerable<InventoryItemDto> Items { get; private set; } = [];
    public IEnumerable<CategoryDto> Categories { get; private set; } = [];

    // SDS ("hazmat") module: GHS pictogram names per item id, for the list. Empty when disabled.
    public bool HazmatEnabled { get; private set; }
    // Kits & Bundles module: gates the "Kit" item type and all kit management UI.
    public bool KitsEnabled { get; private set; }
    public IReadOnlyDictionary<int, List<string>> ItemPictograms { get; private set; } =
        new Dictionary<int, List<string>>();
    public string? Query { get; private set; }
    public int? Open { get; private set; }
    public int? CategoryFilter { get; private set; }
    public string? ImportResult { get; private set; }
    public int TotalCount { get; private set; }
    public bool IsFiltered => !string.IsNullOrWhiteSpace(Query) || CategoryFilter.HasValue;

    public IndexModel(IInventoryService inventoryService, ICheckoutService checkoutService,
        IKitService kitService,
        ICategoryService categoryService, ITagService tagService,
        InventoryStore.App.Modules.IModuleRegistry modules,
        InventoryStore.Domain.Interfaces.Repositories.ISafetyDataSheetRepository sdsRepo)
    {
        _inventoryService = inventoryService;
        _checkoutService  = checkoutService;
        _kitService       = kitService;
        _categoryService  = categoryService;
        _tagService       = tagService;
        _modules          = modules;
        _sdsRepo          = sdsRepo;
    }

    public async Task OnGetAsync(string? q, int? open, int? category, string? importResult)
    {
        Query          = q;
        Open           = open;
        CategoryFilter = category;
        ImportResult   = importResult;
        Categories     = await _categoryService.GetAllAsync();

        var items = string.IsNullOrWhiteSpace(q)
            ? await _inventoryService.GetAllItemsAsync()
            : await _inventoryService.SearchItemsAsync(q);

        TotalCount = items.Count();

        Items = category.HasValue
            ? items.Where(i => i.CategoryId == category.Value)
            : items;

        KitsEnabled   = await _modules.IsEnabledAsync("kits");
        HazmatEnabled = await _modules.IsEnabledAsync("sds");
        if (HazmatEnabled)
        {
            var ids = Items.Select(i => i.Id).ToHashSet();
            var pics = new Dictionary<int, List<string>>();
            foreach (var sds in await _sdsRepo.GetAllAsync())
            {
                if (!ids.Contains(sds.InventoryItemId)) continue;
                var names = InventoryStore.App.Modules.GhsPictograms.Split(sds.Pictograms).ToList();
                if (names.Count == 0) continue;
                if (!pics.TryGetValue(sds.InventoryItemId, out var list))
                    pics[sds.InventoryItemId] = list = new List<string>();
                foreach (var n in names)
                    if (!list.Contains(n, StringComparer.OrdinalIgnoreCase)) list.Add(n);
            }
            ItemPictograms = pics;
        }
    }

    public async Task<IActionResult> OnGetItemStatusAsync(int id)
    {
        var status = await _checkoutService.GetItemStatusAsync(id);
        return new JsonResult(status, AppJsonOptions.Web);
    }

    public async Task<IActionResult> OnGetAddItemDataAsync()
    {
        var categories = (await _categoryService.GetAllAsync()).Select(c => new { c.Id, c.Name, c.Color, c.LocationRequired });
        var locations  = (await _inventoryService.GetAllLocationsAsync()).Select(l => l.Name);
        var tags       = (await _tagService.GetAllAsync()).Select(t => t.Name);
        return new JsonResult(new { categories, locations, tags }, AppJsonOptions.Web);
    }

    public async Task<IActionResult> OnPostCreateItemAsync(
        string name, int quantity, int minimumQuantity, string itemType,
        string? sku, string? location, int? categoryId, string? expiryDate,
        string? scanWarning, string? description, string? tags = null, bool allowPartial = false,
        bool locationRequired = false)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        if (string.IsNullOrWhiteSpace(name))
            return new JsonResult(new { success = false, error = "Name is required." });

        var (uid, uname) = GetUser();
        DateOnly? expiry = null;
        if (!string.IsNullOrWhiteSpace(expiryDate) && DateOnly.TryParse(expiryDate, out var parsed))
            expiry = parsed;

        var type = Enum.TryParse<ItemType>(itemType, out var t) ? t : ItemType.Consumable;
        if (type == ItemType.Kit && !await _modules.IsEnabledAsync("kits"))
            return new JsonResult(new { success = false, error = "The Kits module is not enabled." });
        try
        {
            var created = await _inventoryService.CreateItemAsync(new CreateInventoryItemDto(
                name, quantity, description, location, sku, minimumQuantity, type, scanWarning, categoryId, expiry,
                null, SplitTags(tags), allowPartial, locationRequired
            ), uid, uname);
            return new JsonResult(new { success = true, id = created.Id });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
        catch (Exception)
        {
            return new JsonResult(new { success = false, error = "Failed to save item." });
        }
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!CanWrite()) return Forbid();
        var (uid, uname) = GetUser();
        await _inventoryService.DeleteItemAsync(id, uid, uname);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnGetEditItemDataAsync(int id)
    {
        var item = await _inventoryService.GetItemAsync(id);
        if (item is null) return new JsonResult(new { success = false, error = "Item not found." });
        var categories = (await _categoryService.GetAllAsync())
            .Select(c => new { c.Id, c.Name, c.Color, c.LocationRequired });
        var locations = (await _inventoryService.GetAllLocationsAsync())
            .Select(l => l.Name);
        var tags = (await _tagService.GetAllAsync()).Select(t => t.Name);
        return new JsonResult(new { success = true, item, categories, locations, tags }, AppJsonOptions.Web);
    }

    public async Task<IActionResult> OnPostEditItemAsync(
        int id, string name, int quantity, int minimumQuantity,
        string? sku, string? location, int? categoryId, string? expiryDate,
        string? scanWarning, string? description, int? selectedMetadataId = null, string? tags = null,
        bool allowPartial = false, bool? locationRequired = null)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        DateOnly? expiry = null;
        if (!string.IsNullOrWhiteSpace(expiryDate) && DateOnly.TryParse(expiryDate, out var parsed))
            expiry = parsed;
        try
        {
            await _inventoryService.UpdateItemAsync(id, new UpdateInventoryItemDto(
                name, quantity, description, location, sku, minimumQuantity, scanWarning, categoryId, expiry,
                selectedMetadataId, SplitTags(tags) ?? [], allowPartial, locationRequired
            ), uid, uname);
            return new JsonResult(new { success = true });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
        catch (Exception)
        {
            return new JsonResult(new { success = false, error = "Failed to save item." });
        }
    }

    // ── Kit component editing (edit-mode wiring) ─────────────────────────
    public async Task<IActionResult> OnGetKitComponentsAsync(int id)
    {
        var item = await _inventoryService.GetItemAsync(id);
        if (item is null) return new JsonResult(new { success = false, error = "Kit not found." });
        return new JsonResult(new { success = true, components = item.Components ?? [], buildable = item.BuildableQuantity }, AppJsonOptions.Web);
    }

    public async Task<IActionResult> OnPostKitLinkAsync(int kitId, int componentItemId, int quantity)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        try
        {
            await _kitService.LinkComponentAsync(new LinkKitComponentDto(kitId, componentItemId, quantity), uid, uname);
            return new JsonResult(new { success = true });
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
    }

    public async Task<IActionResult> OnPostKitUnlinkAsync(int kitId, int componentItemId)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        try
        {
            await _kitService.UnlinkComponentAsync(kitId, componentItemId, uid, uname);
            return new JsonResult(new { success = true });
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
    }

    public async Task<IActionResult> OnPostKitSetQtyAsync(int kitId, int componentItemId, int quantity)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        try
        {
            await _kitService.SetComponentQuantityAsync(kitId, componentItemId, quantity, uid, uname);
            return new JsonResult(new { success = true });
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
    }

    public async Task<IActionResult> OnPostCreateCategoryAsync(string name, string? color)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        try
        {
            var cat = await _categoryService.CreateAsync(new CreateCategoryDto(name, color));
            return new JsonResult(new { id = cat.Id, name = cat.Name, color = cat.Color });
        }
        catch (Exception) { return BadRequest("Failed to create category."); }
    }

    public async Task<IActionResult> OnPostUpdateItemAsync(
        int id, string name, int quantity, string? description, string? location,
        string? sku, int minimumQuantity, string? scanWarning)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        var existing = await _inventoryService.GetItemAsync(id);
        try
        {
            await _inventoryService.UpdateItemAsync(id, new UpdateInventoryItemDto(
                name, quantity, description, location, sku, minimumQuantity, scanWarning,
                existing?.CategoryId, existing?.ExpiryDate
            ), uid, uname);
            return new JsonResult(new { success = true });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
    }

    public async Task<IActionResult> OnPostImportCsvAsync(IFormFile? csvFile)
    {
        if (!CanWrite()) return RedirectToPage();
        if (csvFile is null || csvFile.Length == 0)
            return RedirectToPage(new { importResult = "error:No file selected." });

        var (uid, uname) = GetUser();
        await using var stream = csvFile.OpenReadStream();
        var (imported, failed, errors) = await _inventoryService.ImportFromCsvAsync(stream, uid, uname);

        var msg = failed == 0
            ? $"ok:{imported} item(s) imported successfully."
            : $"warn:{imported} imported, {failed} failed. {string.Join(" | ", errors.Take(5))}";
        return RedirectToPage(new { importResult = msg });
    }

    public async Task<IActionResult> OnPostCheckOutItemAsync(
        int itemId, string checkedOutBy, int quantity, string? notes, int? clientId = null, string? jobNumber = null)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        try
        {
            var record = await _checkoutService.CheckOutAsync(
                new CheckOutItemDto(itemId, checkedOutBy, quantity, notes, clientId, jobNumber), uid, uname);
            return new JsonResult(new { success = true, record }, AppJsonOptions.Web);
        }
        catch (Exception)
        {
            return new JsonResult(new { success = false, error = "Check out failed." });
        }
    }

    public async Task<IActionResult> OnPostCheckInItemAsync(int recordId, string? notes)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        await _checkoutService.CheckInAsync(new CheckInItemDto(recordId, notes), uid, uname);
        return new JsonResult(new { success = true });
    }

    public async Task<IActionResult> OnPostMarkLostItemAsync(int recordId, string? notes)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        await _checkoutService.MarkLostAsync(new MarkLostDto(recordId, notes), uid, uname);
        return new JsonResult(new { success = true });
    }

    public async Task<IActionResult> OnPostMarkFoundItemAsync(int recordId, string? notes)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        await _checkoutService.MarkFoundAsync(new MarkFoundDto(recordId, notes), uid, uname);
        return new JsonResult(new { success = true });
    }

    public async Task<IActionResult> OnPostConsumeItemAsync(int itemId, int quantity, string? notes, string? jobNumber = null)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        try
        {
            await _checkoutService.ConsumeAsync(new ConsumeItemDto(itemId, quantity, notes, jobNumber), uid, uname);
            return new JsonResult(new { success = true });
        }
        catch (Exception)
        {
            return new JsonResult(new { success = false, error = "Consume failed." });
        }
    }

    public async Task<IActionResult> OnPostRestockItemAsync(int itemId, int quantity, string? notes)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        await _checkoutService.RestockAsync(new RestockItemDto(itemId, quantity, notes), uid, uname);
        return new JsonResult(new { success = true });
    }

    public async Task<IActionResult> OnPostConvertItemTypeAsync(int id)
    {
        if (!CanWrite()) return new JsonResult(new { success = false, error = "Insufficient permissions." }) { StatusCode = 403 };
        var (uid, uname) = GetUser();
        try
        {
            var updated = await _inventoryService.ConvertItemTypeAsync(id, uid, uname);
            return new JsonResult(new { success = true, newType = updated.ItemType.ToString() });
        }
        catch (InvalidOperationException ex)
        {
            return new JsonResult(new { success = false, error = ex.Message });
        }
        catch (Exception)
        {
            return new JsonResult(new { success = false, error = "Conversion failed." });
        }
    }

    private (int userId, string username) GetUser() => User.GetIdentity();
    private bool CanWrite() => User.IsInRole("Admin") || User.IsInRole("Manager");

    // Tag fields post a comma-separated string of names; null/absent means "not provided".
    private static List<string>? SplitTags(string? tags)
    {
        if (tags is null) return null;
        return tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
