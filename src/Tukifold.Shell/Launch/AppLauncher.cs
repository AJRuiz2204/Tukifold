using System.Runtime.InteropServices;
using Tukifold.Core.Models;
using Tukifold.Shell.Shortcuts;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tukifold.Shell.Launch;

/// <summary>How a launch ended, so the App can tell the user what went wrong instead of only logging it.</summary>
public enum AppLaunchResult
{
    Started,

    /// <summary>The item is invalid or its stored shortcut no longer exists.</summary>
    NotFound,

    /// <summary>The user said no, typically to the UAC prompt of an app that runs as administrator. Not an error.</summary>
    Cancelled,

    /// <summary>Windows could not start it (broken target, missing app, no association...).</summary>
    Failed,
}

/// <summary>Starts an app from a folder: its stored <c>.lnk</c>/<c>.url</c>, or a Store app by AUMID.</summary>
/// <remarks>Call from an STA thread (the WPF UI thread): ShellExecuteEx may load shell extensions that require one.</remarks>
public sealed class AppLauncher
{
    private const string OpenVerb = "open";
    /// <summary>Parsing-name prefix of a Store app; also checked by <c>ShortcutService.CreateAppsFolderShortcut</c>.</summary>
    internal const string AppsFolderPrefix = @"shell:AppsFolder\";

    /// <summary>Returns <see langword="false"/> when the item is invalid or Windows cannot start it; never throws for that.</summary>
    /// <param name="storageDirectory">The folder's storage directory (<c>Documents\&lt;App&gt;\&lt;Folder&gt;</c>, ADR 0008).</param>
    public bool Launch(FolderItem item, string storageDirectory) => TryLaunch(item, storageDirectory, out _) == AppLaunchResult.Started;

    /// <summary>Starts the item and says why it did not start; never throws for an item Windows cannot start.</summary>
    /// <param name="storageDirectory">The folder's storage directory (<c>Documents\&lt;App&gt;\&lt;Folder&gt;</c>, ADR 0008).</param>
    /// <param name="error">The Win32 error of a <see cref="AppLaunchResult.Failed"/> launch, for the log; 0 otherwise.</param>
    public AppLaunchResult TryLaunch(FolderItem item, string storageDirectory, out int error)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(storageDirectory);

        error = 0;
        string? file = TryResolveParsingName(item, storageDirectory);
        if (file is null)
        {
            return AppLaunchResult.NotFound;
        }

        if (ShellExecute(file))
        {
            return AppLaunchResult.Started;
        }

        error = Marshal.GetLastPInvokeError();
        return error switch
        {
            (int)WIN32_ERROR.ERROR_CANCELLED when TargetIsMissing(file) => AppLaunchResult.NotFound,
            (int)WIN32_ERROR.ERROR_CANCELLED => AppLaunchResult.Cancelled,
            (int)WIN32_ERROR.ERROR_FILE_NOT_FOUND or (int)WIN32_ERROR.ERROR_PATH_NOT_FOUND => AppLaunchResult.NotFound,
            _ => AppLaunchResult.Failed,
        };
    }

    /// <summary>
    /// What the item points to for the Shell: the full path of its stored shortcut or <c>shell:AppsFolder\&lt;AUMID&gt;</c>.
    /// <see langword="null"/> if the item is invalid, missing or would escape the storage directory. Launching and the
    /// composite icon use the same answer, so the icon never shows something a click would not open.
    /// </summary>
    public static string? TryResolveParsingName(FolderItem item, string? storageDirectory)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Kind switch
        {
            FolderItemKind.Win32 => ResolveStoredShortcut(item.StoredPath, storageDirectory),
            FolderItemKind.Packaged => IsPlausibleAumid(item.Aumid) ? AppsFolderPrefix + item.Aumid : null,
            _ => null,
        };
    }

    /// <summary>
    /// Full path of the stored shortcut, or <see langword="null"/> if it is missing or escapes the storage directory.
    /// <c>FolderDocumentValidator</c> already rejects such paths; this is defense in depth because a tampered
    /// <c>folders.json</c> could otherwise make a click run any file on disk.
    /// </summary>
    private static string? ResolveStoredShortcut(string? storedPath, string? storageDirectory)
    {
        if (string.IsNullOrWhiteSpace(storedPath) || string.IsNullOrWhiteSpace(storageDirectory) ||
            !ShortcutFiles.HasShortcutExtension(storedPath))
        {
            return null;
        }

        try
        {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storageDirectory)) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(root, storedPath));

            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// Only the characters a packaged AUMID (<c>PackageFamilyName!AppId</c>) can contain. Anything else, such as
    /// <c>\</c> or <c>..</c> segments, could steer the <c>shell:</c> namespace to an arbitrary location.
    /// </summary>
    private static bool IsPlausibleAumid(string? aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid))
        {
            return false;
        }

        int bangs = 0;
        foreach (char c in aumid)
        {
            if (c == '!')
            {
                bangs++;
            }
            else if (!char.IsAsciiLetterOrDigit(c) && c is not '.' and not '-' and not '_')
            {
                return false;
            }
        }

        return bangs == 1 && aumid[0] != '!' && aumid[^1] != '!';
    }

    /// <summary>
    /// <see langword="true"/> only for a <c>.lnk</c> whose file-system target is gone. Links to virtual items (empty
    /// target) and unreadable links count as present, so a doubtful case stays a silent cancel rather than a false alarm.
    /// </summary>
    /// <remarks>
    /// <c>SEE_MASK_FLAG_NO_UI</c> turns a broken shortcut into <c>ERROR_CANCELLED</c> (the "Problem with Shortcut"
    /// dialog is suppressed), the same code as a refused UAC prompt. Only the second one is the user's choice (#14).
    /// </remarks>
    private static bool TargetIsMissing(string file)
    {
        if (!file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            string target = new ShortcutService().Read(file).TargetPath;
            return target.Length > 0 && !File.Exists(target) && !Directory.Exists(target);
        }
        catch (Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <remarks>
    /// NOASYNC: the caller may not pump messages afterwards (the panel closes right away), and an async
    /// launch can be cut short when that happens. FLAG_NO_UI: a failure returns false so the App shows its
    /// own message instead of an unowned system dialog behind the closing panel.
    /// </remarks>
    private static unsafe bool ShellExecute(string file)
    {
        fixed (char* verb = OpenVerb)
        fixed (char* path = file)
        {
            SHELLEXECUTEINFOW info = new()
            {
                cbSize = (uint)sizeof(SHELLEXECUTEINFOW),
                fMask = PInvoke.SEE_MASK_NOASYNC | PInvoke.SEE_MASK_FLAG_NO_UI,
                lpVerb = verb,
                lpFile = path,
                nShow = (int)SHOW_WINDOW_CMD.SW_SHOWNORMAL,
            };

            return PInvoke.ShellExecuteEx(ref info);
        }
    }
}
