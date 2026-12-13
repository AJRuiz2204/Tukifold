using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace Tukifold.Shell.Shortcuts;

/// <summary>
/// Real user folders, resolved on every access. Never <c>%USERPROFILE%\Desktop</c>: Known Folder Move puts the
/// desktop in OneDrive and the user can redirect it at any time (R9).
/// </summary>
public static class KnownFolders
{
    private const string WindowsAppsRelativePath = @"Microsoft\WindowsApps";

    public static string Desktop => GetPath(PInvoke.FOLDERID_Desktop);

    /// <summary><c>C:\Users\Public\Desktop</c>: its shortcuts show on every user's desktop and need admin to delete (R10).</summary>
    public static string PublicDesktop => GetPath(PInvoke.FOLDERID_PublicDesktop);

    /// <summary>Parent of the storage for moved shortcuts; outside the package so uninstalling keeps them (ADR 0008).</summary>
    public static string Documents => GetPath(PInvoke.FOLDERID_Documents);

    public static string LocalAppData => GetPath(PInvoke.FOLDERID_LocalAppData);

    /// <summary>
    /// Path of the package's execution alias. Folder shortcuts must target it: it survives updates, while the real
    /// <c>Program Files\WindowsApps\&lt;version&gt;</c> path changes with each one (R2, ADR 0005).
    /// </summary>
    public static string ExecutionAliasPath(string exeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exeName);
        if (exeName.IndexOfAny(['\\', '/', ':']) >= 0)
        {
            throw new ArgumentException("Expected a bare file name such as Launcher.exe.", nameof(exeName));
        }

        return Path.Combine(LocalAppData, WindowsAppsRelativePath, exeName);
    }

    /// <remarks>
    /// <para>Without NO_PACKAGE_REDIRECTION a packaged process may get a path inside its own container; these paths end up
    /// in .lnk files that Explorer, outside the package, has to resolve.</para>
    /// <para>Documented to be freed even when the call fails.</para>
    /// </remarks>
    private static unsafe string GetPath(Guid folderId)
    {
        PWSTR path = default;
        HRESULT hr = PInvoke.SHGetKnownFolderPath(&folderId, KNOWN_FOLDER_FLAG.KF_FLAG_NO_PACKAGE_REDIRECTION, HANDLE.Null, &path);
        try
        {
            if (hr.Failed)
            {
                Marshal.ThrowExceptionForHR(hr.Value);
            }

            return path.ToString();
        }
        finally
        {
            PInvoke.CoTaskMemFree(path.Value);
        }
    }
}
