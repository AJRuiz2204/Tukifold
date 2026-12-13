namespace Tukifold.Core.Models;

/// <summary>Where a dropped shortcut comes from, which decides whether Tukifold may move it (ADR 0008, R10).</summary>
public enum ShortcutOrigin
{
    /// <summary>Directly on the user's desktop: moved into the folder, so the desktop gets cleaner.</summary>
    UserDesktop,

    /// <summary>On the public desktop: shown to every user and deleting it needs admin, so it is copied (R10).</summary>
    PublicDesktop,

    /// <summary>Anywhere else (Start menu, a subfolder, another drive): copied, the user did not ask to clean it up.</summary>
    Other,
}

/// <summary>
/// Pure rules for adding a dropped <c>.lnk</c>/<c>.url</c> to a folder (RF-08). Everything here takes paths that came
/// from outside the process and are untrusted (R14); the App still checks the file on disk.
/// </summary>
public static class ShortcutDrop
{
    /// <summary>Real shortcuts are a few KB; anything bigger is not one and is not worth copying.</summary>
    public const long MaxShortcutBytes = 1024 * 1024;

    /// <summary>Stem used when a file is called just <c>.lnk</c>.</summary>
    public const string FallbackStem = "Acceso directo";

    /// <summary>
    /// Shape check for a dropped path, already made full with <c>Path.GetFullPath</c>: absolute, no wildcard or control
    /// characters, no <c>.</c>/<c>..</c> segments, <c>.lnk</c>/<c>.url</c> extension and no colon after the drive, so an
    /// alternate data stream such as <c>C:\x\notes.txt:evil.lnk</c> is not taken for a shortcut.
    /// </summary>
    /// <remarks>
    /// <para>Drive-absolute paths have their only colon at index 1; UNC paths have none.</para>
    /// <para>A name made only of the extension (".lnk") or ending in a separator is not a file.</para>
    /// </remarks>
    public static bool IsAcceptablePath(string? fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) ||
            fullPath.Length > ShortcutFiles.MaxWindowsPathLength ||
            !ShortcutFiles.IsWindowsAbsolutePath(fullPath) ||
            ShortcutFiles.ContainsForbiddenCharacters(fullPath) ||
            !ShortcutFiles.HasShortcutExtension(fullPath) ||
            WindowsPath.HasRelativeSegments(fullPath))
        {
            return false;
        }

        int lastColon = fullPath.LastIndexOf(':');
        if (lastColon > 1)
        {
            return false;
        }

        string name = WindowsPath.FileNameOf(fullPath);
        return name.Length > 0 && !fullPath.EndsWith('\\') && !fullPath.EndsWith('/');
    }

    /// <summary>
    /// Classifies by the directory that directly contains the file. A shortcut in a subfolder of the desktop counts as
    /// <see cref="ShortcutOrigin.Other"/>: copying is the safe default whenever the answer is not obvious.
    /// </summary>
    /// <param name="userDesktop"><c>FOLDERID_Desktop</c> (R9); <see langword="null"/> if it could not be resolved.</param>
    /// <param name="publicDesktop"><c>FOLDERID_PublicDesktop</c>; <see langword="null"/> if it could not be resolved.</param>
    /// <remarks>
    /// Public first: if both resolve to the same place (misconfigured redirection), copying is what keeps files safe.
    /// </remarks>
    public static ShortcutOrigin ClassifyOrigin(string fullPath, string? userDesktop, string? publicDesktop)
    {
        ArgumentNullException.ThrowIfNull(fullPath);

        string directory = WindowsPath.DirectoryOf(fullPath);

        if (WindowsPath.IsSameDirectory(directory, publicDesktop))
        {
            return ShortcutOrigin.PublicDesktop;
        }

        return WindowsPath.IsSameDirectory(directory, userDesktop) ? ShortcutOrigin.UserDesktop : ShortcutOrigin.Other;
    }

    /// <summary>Whether the user moves/copies a shortcut is a choice for the origin, never for anything else.</summary>
    public static bool ShouldMove(ShortcutOrigin origin) => origin == ShortcutOrigin.UserDesktop;

    /// <summary>
    /// A file that already lives under <c>Documents\Tukifold</c> belongs to some folder; adding it again would make two
    /// items share one file (and removing one would break the other).
    /// </summary>
    public static bool IsInsideStorage(string fullPath, string? storageRoot) => WindowsPath.IsInside(fullPath, storageRoot);

    /// <summary>Label of the new item: the file name without its extension, as Explorer shows it on the desktop.</summary>
    public static string DisplayNameOf(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        string stem = StemOf(WindowsPath.FileNameOf(fileName)).Trim();
        return stem.Length == 0 ? FallbackStem : stem;
    }

    /// <summary>
    /// File name inside the folder's storage directory: the original one, or <c>Steam (2).lnk</c> if taken. Never
    /// overwrites (ADR 0008).
    /// </summary>
    /// <param name="sourceFileName">Name of the dropped file, with its <c>.lnk</c>/<c>.url</c> extension.</param>
    /// <param name="isTaken">Whether a candidate exists on disk or is already used by an item of the folder.</param>
    public static string ChooseStoredFileName(string sourceFileName, Func<string, bool> isTaken)
    {
        ArgumentNullException.ThrowIfNull(sourceFileName);
        ArgumentNullException.ThrowIfNull(isTaken);

        string name = WindowsPath.FileNameOf(sourceFileName);
        if (!ShortcutFiles.HasShortcutExtension(name))
        {
            throw new ArgumentException("Expected a .lnk or .url file name.", nameof(sourceFileName));
        }

        string extension = name[^4..];
        string stem = StorageFolderName.Sanitize(StemOf(name));
        return UniqueFileName.Choose(stem.Length == 0 ? FallbackStem : stem, extension, isTaken);
    }

    private static string StemOf(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        return dot < 0 ? fileName : fileName[..dot];
    }
}
