using static InventoryStore.Application.Localization.Texts;

namespace InventoryStore.Application.Localization;

/// <summary>
/// Values that are kept in English in the database or in an enum and translated where they are shown:
/// T(item.ItemType.ToString()), T(log.Action), t(item.itemType). Listed here so that they get a translation.
/// </summary>
public static class StoredTexts
{
    public static readonly string[] All =
    [
        // Item types
        N("Consumable"), N("Reusable"), N("Kit"),
        // Roles
        N("Admin"), N("Manager"), N("Viewer"), N("Staff"),
        // Units of a maintenance interval
        N("Days"), N("Months"), N("Years"),
        // State of a checkout
        N("Lost"), N("Returned"), N("Checked out"),
        // Actions in the activity log
        N("CategoryChanged"), N("CheckIn"), N("CheckOut"), N("Consume"), N("Created"), N("Deleted"), N("Found"),
        N("LocationChanged"), N("LocationCleared"), N("LocationRenamed"), N("Login"), N("PasswordReset"),
        N("PasswordResetCompleted"), N("PasswordResetRequested"), N("Restock"), N("System"), N("TypeConverted"), N("Updated"),
        N("KitCheckIn"), N("KitCheckOut"), N("KitComponentLinked"), N("KitComponentQuantity"), N("KitComponentUnlinked"),
        N("KitLost"), N("KitReconcile"), N("MaintenanceOut"), N("MaintenanceReturn"), N("MaintenanceSchedule"),
        N("TagAdded"), N("TagRemoved"), N("Suspended"), N("Unsuspended"),
        // Actions in the job history of an item
        N("Used"), N("Returned unused"),
        // Signal words and pictogram names of safety data
        N("Danger"), N("Warning"), N("Explosive"), N("Flammable"), N("Oxidizer"), N("Compressed Gas"), N("Corrosive"),
        N("Acute Toxic"), N("Irritant"), N("Health Hazard"), N("Environmental Hazard")
    ];
}
