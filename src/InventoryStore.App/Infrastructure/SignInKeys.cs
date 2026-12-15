using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using InventoryStore.Application.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace InventoryStore.App.Infrastructure;

/// <summary>
/// The Data Protection keys that encrypt the sign-in cookies live in a "keys" folder in the data folder, next to the
/// database, so sign-ins survive restarts and updates. Before, ASP.NET Core chose the place itself: the Linux service
/// has no home folder it may write to, so it kept the keys only in memory and every restart signed everybody out;
/// Windows kept them in the profile of the service account.
/// </summary>
internal static class SignInKeys
{
    internal static IDataProtectionBuilder AddSignInKeys(this IServiceCollection services, string dataFolder)
    {
        var folder = new DirectoryInfo(SignInKeyFolder.In(dataFolder));

        // Runs once, before the keys are first read. A problem is logged; it never stops the app.
        services.AddOptions<KeyManagementOptions>().Configure<ILoggerFactory>((_, loggers) =>
            Prepare(folder, loggers.CreateLogger(typeof(SignInKeys))));

        // Without a name, sign-ins are tied to the folder the app runs from, and an update that moves it signs everybody out.
        var builder = services.AddDataProtection().SetApplicationName("InventoryStore").PersistKeysToFileSystem(folder);

        // On Windows the keys are also encrypted with DPAPI for the account that runs the app (the service: SYSTEM),
        // as ASP.NET Core did by default in the profile folder. On Linux the folder and files are owner-only.
        if (OperatingSystem.IsWindows()) builder.ProtectKeysWithDpapi(protectToLocalMachine: false);
        return builder;
    }

    private static void Prepare(DirectoryInfo folder, ILogger logger)
    {
        try
        {
            if (OperatingSystem.IsWindows()) OnlyForTheApp(folder);
            else SignInKeyFolder.Prepare(folder.FullName);
        }
        catch (Exception ex)
        {
            // ASP.NET Core still creates the folder when it stores the first key; only the permissions are missing.
            logger.LogWarning(ex, "The folder for the sign-in keys could not be prepared: {Folder}", folder.FullName);
            folder.Refresh();
            if (!folder.Exists) return;
        }

        // The first start with this folder finds the keys where ASP.NET Core kept them by default and copies them,
        // so nobody is signed out by the move. On Windows they stay encrypted for the account, which still reads them.
        try
        {
            var old = SignInKeyFolder.DefaultFolder(OperatingSystem.IsWindows(),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetEnvironmentVariable("LOCALAPPDATA"),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (SignInKeyFolder.TakeOver(old, folder.FullName) is > 0 and var copied)
                logger.LogInformation("Took over {Count} sign-in key(s) from {Old}", copied, old);
        }
        catch (Exception ex)
        {
            // The only effect is that everybody signs in once more
            logger.LogWarning(ex, "The previous sign-in keys could not be taken over.");
        }
    }

    // The data folder in ProgramData lets every user of the computer add files, and a planted key would be trusted.
    // Only SYSTEM, the administrators and the account that runs the app get in; nothing is inherited. A new folder is
    // created with these rights; an existing one gets them on every start, so one changed by hand is put right.
    [SupportedOSPlatform("windows")]
    private static void OnlyForTheApp(DirectoryInfo folder)
    {
        var accounts = new List<SecurityIdentifier>
        {
            new(WellKnownSidType.LocalSystemSid, null),
            new(WellKnownSidType.BuiltinAdministratorsSid, null)
        };
        using (var self = WindowsIdentity.GetCurrent())
            if (self.User is { } user && !accounts.Contains(user)) accounts.Add(user);

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var account in accounts)
            security.AddAccessRule(new FileSystemAccessRule(account, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));

        if (folder.Exists) folder.SetAccessControl(security);
        else
        {
            folder.Parent?.Create();
            folder.Create(security);
        }
    }
}
