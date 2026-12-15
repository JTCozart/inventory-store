namespace InventoryStore.Domain.Entities;

public abstract class InventoryItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string? Description { get; set; }
    public string? Location { get; set; }
    public bool LocationRequired { get; set; }
    public string? SKU { get; set; }
    public int MinimumQuantity { get; set; }
    public string? ScanWarning { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public ICollection<Tag> Tags { get; set; } = new List<Tag>();
    public bool IsPublic { get; set; }
    public bool IsMetadataMatched { get; set; }
    public int? SelectedMetadataId { get; set; }
    public ProductMetadata? SelectedMetadata { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int CreatedByUserId { get; set; }

    public abstract int AvailableQuantity { get; }
    public bool IsLowStock => MinimumQuantity > 0 && AvailableQuantity <= MinimumQuantity;
}
