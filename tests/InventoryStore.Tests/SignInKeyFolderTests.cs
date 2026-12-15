using InventoryStore.Application.Services;

namespace InventoryStore.Tests;

public class SignInKeyFolderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"signin-keys-{Guid.NewGuid():N}");

    public SignInKeyFolderTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string DataFolder => Path.Combine(_root, "data");
    private string OldFolder => Path.Combine(_root, "old");

    private static void WriteKey(string folder, string id, string content = "<key/>")
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"key-{id}.xml"), content);
    }

    [Fact]
    public void TheKeysLiveInAKeysFolderInTheDataFolder()
    {
        Assert.Equal(Path.Combine(DataFolder, "keys"), SignInKeyFolder.In(DataFolder));
    }

    [Fact]
    public void PrepareCreatesTheFolder()
    {
        var folder = SignInKeyFolder.In(DataFolder);

        SignInKeyFolder.Prepare(folder);
        SignInKeyFolder.Prepare(folder);

        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public void OnLinux_TheFolderIsOwnerOnly()
    {
        if (OperatingSystem.IsWindows()) return;
        var folder = SignInKeyFolder.In(DataFolder);

        SignInKeyFolder.Prepare(folder);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
    }

    [Fact]
    public void OnLinux_AnExistingFolderAndItsKeysAreTightened()
    {
        if (OperatingSystem.IsWindows()) return;
        var folder = SignInKeyFolder.In(DataFolder);
        WriteKey(folder, "a");
        var open = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        File.SetUnixFileMode(folder, open | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        File.SetUnixFileMode(Path.Combine(folder, "key-a.xml"), open);

        SignInKeyFolder.Prepare(folder);

        Assert.Equal(SignInKeyFolder.FolderMode, File.GetUnixFileMode(folder));
        Assert.Equal(SignInKeyFolder.FileMode, File.GetUnixFileMode(Path.Combine(folder, "key-a.xml")));
    }

    [Fact]
    public void OnLinux_ANewKeyFileIsTightened()
    {
        if (OperatingSystem.IsWindows()) return;
        var folder = SignInKeyFolder.In(DataFolder);
        SignInKeyFolder.Prepare(folder);
        WriteKey(folder, "new");
        File.SetUnixFileMode(Path.Combine(folder, "key-new.xml"),
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        SignInKeyFolder.Tighten(folder);

        Assert.Equal(SignInKeyFolder.FileMode, File.GetUnixFileMode(Path.Combine(folder, "key-new.xml")));
    }

    [Fact]
    public void TheKeysOfTheOldFolderAreTakenOver()
    {
        WriteKey(OldFolder, "a", "<key id='a'/>");
        WriteKey(OldFolder, "b", "<key id='b'/>");
        File.WriteAllText(Path.Combine(OldFolder, "revocation-20261201.xml"), "<revocation/>");
        File.WriteAllText(Path.Combine(OldFolder, "notes.txt"), "not a key");
        var folder = SignInKeyFolder.In(DataFolder);
        SignInKeyFolder.Prepare(folder);

        Assert.Equal(3, SignInKeyFolder.TakeOver(OldFolder, folder));

        Assert.Equal(["key-a.xml", "key-b.xml", "revocation-20261201.xml"],
            Directory.GetFiles(folder).Select(Path.GetFileName).Order());
        Assert.Equal("<key id='a'/>", File.ReadAllText(Path.Combine(folder, "key-a.xml")));
        // The old folder is left as it was
        Assert.Equal(4, Directory.GetFiles(OldFolder).Length);
    }

    [Fact]
    public void OnLinux_TakenOverKeysAreOwnerOnly()
    {
        if (OperatingSystem.IsWindows()) return;
        WriteKey(OldFolder, "a");
        File.SetUnixFileMode(Path.Combine(OldFolder, "key-a.xml"),
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        var folder = SignInKeyFolder.In(DataFolder);
        SignInKeyFolder.Prepare(folder);

        SignInKeyFolder.TakeOver(OldFolder, folder);

        Assert.Equal(SignInKeyFolder.FileMode, File.GetUnixFileMode(Path.Combine(folder, "key-a.xml")));
    }

    [Fact]
    public void NothingIsTakenOverOnceTheFolderHasItsOwnKeys()
    {
        WriteKey(OldFolder, "old");
        var folder = SignInKeyFolder.In(DataFolder);
        SignInKeyFolder.Prepare(folder);
        WriteKey(folder, "current");

        Assert.Equal(0, SignInKeyFolder.TakeOver(OldFolder, folder));
        Assert.Equal(["key-current.xml"], Directory.GetFiles(folder).Select(Path.GetFileName));
    }

    [Fact]
    public void TheTakeOverHappensOnlyOnce()
    {
        WriteKey(OldFolder, "a");
        var folder = SignInKeyFolder.In(DataFolder);
        SignInKeyFolder.Prepare(folder);

        Assert.Equal(1, SignInKeyFolder.TakeOver(OldFolder, folder));
        Assert.Equal(0, SignInKeyFolder.TakeOver(OldFolder, folder));
    }

    [Fact]
    public void AMissingOrUnknownOldFolderTakesOverNothing()
    {
        var folder = SignInKeyFolder.In(DataFolder);
        SignInKeyFolder.Prepare(folder);

        Assert.Equal(0, SignInKeyFolder.TakeOver(null, folder));
        Assert.Equal(0, SignInKeyFolder.TakeOver(OldFolder, folder));
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void TheFolderDoesNotTakeOverFromItself()
    {
        var folder = SignInKeyFolder.In(DataFolder);
        WriteKey(folder, "a");

        Assert.Equal(0, SignInKeyFolder.TakeOver(folder + Path.DirectorySeparatorChar, folder));
    }

    [Fact]
    public void TheOldPlaceFollowsTheOrderOfAspNetCore()
    {
        string P(params string[] parts) => Path.Combine(parts);

        // Windows: the local application data of the account (for the service, the profile of SYSTEM)
        Assert.Equal(P("C:", "sys", "ASP.NET", "DataProtection-Keys"),
            SignInKeyFolder.DefaultFolder(true, P("C:", "sys"), P("C:", "env"), P("C:", "profile")));
        Assert.Equal(P("C:", "profile", "AppData", "Local", "ASP.NET", "DataProtection-Keys"),
            SignInKeyFolder.DefaultFolder(true, "", null, P("C:", "profile")));
        // Elsewhere: $LOCALAPPDATA, then ~/.aspnet, then the folder .NET reports
        Assert.Equal(P("/env", "ASP.NET", "DataProtection-Keys"),
            SignInKeyFolder.DefaultFolder(false, "/sys", "/env", "/home/u"));
        Assert.Equal(P("/home/u", ".aspnet", "DataProtection-Keys"),
            SignInKeyFolder.DefaultFolder(false, "/sys", null, "/home/u"));
        Assert.Equal(P("/sys", "ASP.NET", "DataProtection-Keys"),
            SignInKeyFolder.DefaultFolder(false, "/sys", null, null));
        Assert.Null(SignInKeyFolder.DefaultFolder(false, "", null, null));
    }
}
