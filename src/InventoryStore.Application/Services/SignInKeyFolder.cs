namespace InventoryStore.Application.Services;

/// <summary>
/// The folder with the Data Protection keys that encrypt the sign-in cookies. It lives in the data folder, next to
/// the database, so the keys survive restarts and updates. This class creates it with tight permissions and takes
/// over the keys from where ASP.NET Core kept them by default before, so nobody is signed out by the move.
/// </summary>
public static class SignInKeyFolder
{
    public const string Name = "keys";

    /// <summary>Owner only: read, write and enter (0700).</summary>
    public const UnixFileMode FolderMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>Owner only: read and write (0600).</summary>
    public const UnixFileMode FileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const string KeyPattern = "key-*.xml";
    private const string RevocationPattern = "revocation-*.xml";

    public static string In(string dataFolder) => Path.Combine(dataFolder, Name);

    /// <summary>
    /// Where ASP.NET Core keeps the keys when no folder is configured, in its own search order: on Windows the local
    /// application data of the account; otherwise $LOCALAPPDATA, then the user profile (Windows: AppData\Local,
    /// elsewhere ~/.aspnet), then the local application data folder .NET reports. Null when none of them is known.
    /// </summary>
    public static string? DefaultFolder(bool windows, string? localAppData, string? localAppDataVariable, string? userProfile)
    {
        const string keys = "DataProtection-Keys";
        static string? Under(string? root, params string[] parts) =>
            string.IsNullOrEmpty(root) ? null : Path.Combine([root, .. parts]);

        if (windows && !string.IsNullOrEmpty(localAppData)) return Under(localAppData, "ASP.NET", keys);
        if (localAppDataVariable is not null) return Under(localAppDataVariable, "ASP.NET", keys);
        if (userProfile is not null)
            return windows ? Under(userProfile, "AppData", "Local", "ASP.NET", keys) : Under(userProfile, ".aspnet", keys);
        return Under(localAppData, "ASP.NET", keys);
    }

    /// <summary>
    /// Creates the folder if it is missing. On Linux and macOS the folder is made 0700 and every file in it 0600,
    /// also when it already existed, so a folder from an older version or changed by hand is put right.
    /// </summary>
    public static void Prepare(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
            return;
        }

        Directory.CreateDirectory(folder, FolderMode);
        Tighten(folder);
    }

    /// <summary>
    /// Sets the folder to 0700 and the files in it to 0600 where they are not already (Linux and macOS). ASP.NET Core
    /// itself writes new key files as 0600.
    /// </summary>
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public static void Tighten(string folder)
    {
        if (File.GetUnixFileMode(folder) != FolderMode) File.SetUnixFileMode(folder, FolderMode);
        foreach (var file in Directory.EnumerateFiles(folder))
            if (File.GetUnixFileMode(file) != FileMode) File.SetUnixFileMode(file, FileMode);
    }

    /// <summary>
    /// Copies the keys of the old folder into the new one, but only while the new one has no key yet, so the first
    /// start after the update signs nobody out. Nothing is deleted or overwritten. Returns how many were copied.
    /// The new folder must exist (see <see cref="Prepare"/>); the copies get its permissions.
    /// </summary>
    public static int TakeOver(string? oldFolder, string folder)
    {
        if (string.IsNullOrEmpty(oldFolder) || !Directory.Exists(oldFolder)) return 0;
        if (SameFolder(oldFolder, folder)) return 0;
        if (Directory.EnumerateFiles(folder, KeyPattern).Any()) return 0;

        var copied = 0;
        // Revocations go along with the keys, so a key revoked in the old folder stays revoked.
        foreach (var key in Directory.EnumerateFiles(oldFolder, KeyPattern)
                     .Concat(Directory.EnumerateFiles(oldFolder, RevocationPattern)))
        {
            var target = Path.Combine(folder, Path.GetFileName(key));
            File.Copy(key, target, overwrite: false);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(target, FileMode);
            copied++;
        }
        return copied;
    }

    private static bool SameFolder(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
