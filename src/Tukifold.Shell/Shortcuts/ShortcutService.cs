using System.Buffers;
using System.Runtime.InteropServices;
using Tukifold.Core.Ipc;
using Tukifold.Shell.Launch;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;

namespace Tukifold.Shell.Shortcuts;

/// <summary>What a <c>.lnk</c> stores. Empty strings mean "not set"; <see cref="TargetPath"/> is empty for links to virtual items.</summary>
public sealed record ShortcutInfo(string TargetPath, string Arguments, string? IconLocation, int IconIndex, string? Description);

/// <summary>Reads and writes <c>.lnk</c> files through <c>IShellLinkW</c>, the format Explorer itself owns.</summary>
public sealed class ShortcutService
{
    private const string ShortcutExtension = ".lnk";

    /// <remarks>Long-path aware upper bound; IShellLinkW truncates silently to the buffer it is given.</remarks>
    private const int MaxLinkString = 32_767;

    /// <exception cref="IOException">The file does not exist or cannot be opened.</exception>
    /// <exception cref="COMException">The file is not a valid shell link.</exception>
    public ShortcutInfo Read(string lnkPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);

        IShellLinkW link = CreateLink();
        char[] buffer = ArrayPool<char>.Shared.Rent(MaxLinkString + 1);
        try
        {
            ((IPersistFile)link).Load(lnkPath, STGM.STGM_READ);

            string targetPath = ReadTargetPath(link, buffer);

            buffer[0] = '\0';
            link.GetArguments(buffer.AsSpan());
            string arguments = TakeString(buffer);

            buffer[0] = '\0';
            link.GetIconLocation(buffer.AsSpan(), out int iconIndex);
            string iconLocation = TakeString(buffer);

            buffer[0] = '\0';
            link.GetDescription(buffer.AsSpan());
            string description = TakeString(buffer);

            return new ShortcutInfo(
                targetPath,
                arguments,
                iconLocation.Length == 0 ? null : iconLocation,
                iconIndex,
                description.Length == 0 ? null : description);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
            Marshal.ReleaseComObject(link);
        }
    }

    /// <summary>
    /// Writes the desktop <c>.lnk</c> of a folder. <paramref name="targetPath"/> should come from
    /// <see cref="KnownFolders.ExecutionAliasPath"/> (R2) and <paramref name="arguments"/> from
    /// <see cref="LaunchArguments.ForShortcut"/> so the folder can be found again after a rename (R12).
    /// </summary>
    /// <remarks>
    /// IPersistFile::Save resolves relative paths against the process directory, which is never what we mean.
    /// </remarks>
    public void CreateFolderShortcut(string lnkPath, string targetPath, string arguments, string? iconPath, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(description);

        if (!Path.IsPathFullyQualified(lnkPath))
        {
            throw new ArgumentException("The shortcut path must be absolute.", nameof(lnkPath));
        }

        IShellLinkW link = CreateLink();
        try
        {
            link.SetPath(targetPath);
            link.SetArguments(arguments);
            link.SetDescription(description);
            if (!string.IsNullOrEmpty(iconPath))
            {
                link.SetIconLocation(iconPath, 0);
            }

            ((IPersistFile)link).Save(lnkPath, true);
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    /// <summary>
    /// Creates a <c>.lnk</c> to a Store app, the same kind Explorer creates when an app is dragged from the Apps folder
    /// to the desktop (R11). The link stores the item's ID list from <c>SHParseDisplayName</c> instead of a path:
    /// <c>IShellLinkW::SetPath</c> expects a file system path and its handling of <c>shell:</c> strings is undocumented.
    /// </summary>
    /// <param name="appsFolderParsingName"><c>shell:AppsFolder\&lt;AUMID&gt;</c>, as built by <c>AppLauncher.TryResolveParsingName</c>.</param>
    /// <exception cref="IOException"><paramref name="lnkPath"/> already exists, or the file cannot be written.</exception>
    /// <exception cref="COMException">The Shell does not know the app (e.g. it was uninstalled).</exception>
    /// <remarks>
    /// IPersistFile::Save overwrites; the caller picked a free name, and a file that appeared since then is the user's.
    /// shortcut: a file created between this check and Save is still overwritten; write to a temp name and move
    /// without overwrite if that ever matters.
    /// </remarks>
    public unsafe void CreateAppsFolderShortcut(string lnkPath, string appsFolderParsingName, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(appsFolderParsingName);
        if (!Path.IsPathFullyQualified(lnkPath))
        {
            throw new ArgumentException("The shortcut path must be absolute.", nameof(lnkPath));
        }

        if (!appsFolderParsingName.StartsWith(AppLauncher.AppsFolderPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Only shell:AppsFolder items are supported.", nameof(appsFolderParsingName));
        }

        if (Path.Exists(lnkPath))
        {
            throw new IOException($"'{lnkPath}' already exists.");
        }

        HRESULT hr = PInvoke.SHParseDisplayName(appsFolderParsingName, null, out ITEMIDLIST* pidl, 0, out _);
        if (hr.Failed)
        {
            Marshal.ThrowExceptionForHR(hr.Value);
        }

        IShellLinkW? link = null;
        try
        {
            link = CreateLink();
            link.SetIDList(pidl);
            if (!string.IsNullOrEmpty(description))
            {
                link.SetDescription(description);
            }

            ((IPersistFile)link).Save(lnkPath, true);
        }
        finally
        {
            PInvoke.ILFree(pidl);
            if (link is not null)
            {
                Marshal.ReleaseComObject(link);
            }
        }
    }

    /// <summary>
    /// Points an existing <c>.lnk</c> at <paramref name="iconPath"/>. Use a new file name for every new icon content
    /// and then <see cref="Icons.ShellNotify.ItemUpdated"/>: Explorer caches icons by location (R8).
    /// </summary>
    /// <exception cref="IOException">The file does not exist or cannot be written.</exception>
    /// <exception cref="COMException">The file is not a valid shell link.</exception>
    public void SetIcon(string lnkPath, string iconPath, int iconIndex = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lnkPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(iconPath);
        if (!Path.IsPathFullyQualified(lnkPath) || !Path.IsPathFullyQualified(iconPath))
        {
            throw new ArgumentException("The shortcut and icon paths must be absolute.");
        }

        IShellLinkW link = CreateLink();
        try
        {
            IPersistFile file = (IPersistFile)link;
            file.Load(lnkPath, STGM.STGM_READWRITE);
            link.SetIconLocation(iconPath, iconIndex);
            file.Save(lnkPath, true);
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    /// <summary>
    /// Folder id carried by a folder shortcut, or <see langword="null"/> if <paramref name="info"/> is any other link.
    /// The id, not the file name, identifies the folder because users rename shortcuts (R12).
    /// </summary>
    /// <remarks>A folder shortcut stores exactly "--open {guid}"; anything else (e.g. "--add") is not one of ours.</remarks>
    public static Guid? TryGetFolderId(ShortcutInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        LaunchArgumentsResult result = LaunchArguments.Parse(ArgumentTokenizer.Split(info.Arguments));

        return result is { IsSuccess: true, Requests: [{ Command: IpcCommand.Open } request] } ? request.FolderId : null;
    }

    /// <summary>Folder shortcuts in <paramref name="directory"/> (not recursive). Unreadable <c>.lnk</c> files are skipped.</summary>
    /// <remarks>Guards against legacy 8.3 wildcard matching (".lnk" also matching ".lnkx").</remarks>
    public IReadOnlyList<(string Path, Guid FolderId)> FindFolderShortcuts(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        List<(string Path, Guid FolderId)> found = new();
        foreach (string path in Directory.EnumerateFiles(directory, "*" + ShortcutExtension))
        {
            if (!path.EndsWith(ShortcutExtension, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryReadFolderId(path) is { } folderId)
            {
                found.Add((path, folderId));
            }
        }

        return found;
    }

    /// <summary>The folder GUID in the <c>.lnk</c> at <paramref name="path"/>; null if it is not a folder shortcut or unreadable.</summary>
    public Guid? TryReadFolderId(string path)
    {
        try
        {
            return TryGetFolderId(Read(path));
        }
        catch (Exception ex) when (ex is ExternalException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            return null;
        }
    }

    private static IShellLinkW CreateLink()
    {
        HRESULT hr = PInvoke.CoCreateInstance(typeof(ShellLink).GUID, null, CLSCTX.CLSCTX_INPROC_SERVER, out IShellLinkW link);
        if (hr.Failed)
        {
            Marshal.ThrowExceptionForHR(hr.Value);
        }

        return link;
    }

    /// <remarks>
    /// <para>Flags 0: the expanded, long-form path. pfd may be null per the IShellLinkW::GetPath contract.</para>
    /// <para>S_FALSE: the link has no file system target (e.g. an IDList to a virtual item).</para>
    /// </remarks>
    private static unsafe string ReadTargetPath(IShellLinkW link, char[] buffer)
    {
        buffer[0] = '\0';
        fixed (char* pBuffer = buffer)
        {
            HRESULT hr = link.GetPath(new PWSTR(pBuffer), buffer.Length, null, 0);

            return hr == HRESULT.S_OK ? TakeString(buffer) : string.Empty;
        }
    }

    private static string TakeString(ReadOnlySpan<char> buffer)
    {
        int end = buffer.IndexOf('\0');
        return new string(end < 0 ? buffer : buffer[..end]);
    }
}
