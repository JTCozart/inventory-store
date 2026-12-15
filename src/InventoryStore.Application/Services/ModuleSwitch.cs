namespace InventoryStore.Application.Services;

// How a module's on/off state is kept in its setting. A missing value means the module's default,
// so a module that is on by default has to store "false" to stay off.
public static class ModuleSwitch
{
    public static bool IsOn(string? stored, bool enabledByDefault) =>
        enabledByDefault ? stored != "false" : stored == "true";

    public static string? ToStored(bool enabled, bool enabledByDefault) =>
        enabled ? "true" : enabledByDefault ? "false" : null;
}
