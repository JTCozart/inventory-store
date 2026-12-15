using InventoryStore.Application.Services;

namespace InventoryStore.Tests;

public class ModuleSwitchTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void AModuleOnByDefault_IsOffOnlyWhenSwitchedOff(string? stored, bool expected) =>
        Assert.Equal(expected, ModuleSwitch.IsOn(stored, enabledByDefault: true));

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void AModuleOffByDefault_IsOnOnlyWhenSwitchedOn(string? stored, bool expected) =>
        Assert.Equal(expected, ModuleSwitch.IsOn(stored, enabledByDefault: false));

    [Theory]
    [InlineData(true, true, "true")]
    [InlineData(false, true, "false")]
    [InlineData(true, false, "true")]
    [InlineData(false, false, null)]
    public void SwitchingStoresTheValueForTheDefault(bool enabled, bool enabledByDefault, string? expected) =>
        Assert.Equal(expected, ModuleSwitch.ToStored(enabled, enabledByDefault));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void AStoredStateReadsBackTheSame(bool enabled, bool enabledByDefault) =>
        Assert.Equal(enabled, ModuleSwitch.IsOn(ModuleSwitch.ToStored(enabled, enabledByDefault), enabledByDefault));
}
