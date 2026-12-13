namespace Tukifold.Core.Models;

/// <summary>File name of a folder's <c>.lnk</c> on the desktop, which Explorer shows as the folder's label (RF-02).</summary>
public static class DesktopShortcutName
{
    public const string Extension = ".lnk";

    /// <summary>
    /// Sanitized with the same rules as the storage directory (a valid, non-reserved Windows name) and made unique
    /// against <paramref name="isTaken"/>: <c>Juegos.lnk</c>, <c>Juegos (2).lnk</c>…
    /// </summary>
    public static string Choose(string folderName, Guid folderId, Func<string, bool> isTaken) =>
        UniqueFileName.Choose(StorageFolderName.For(folderName, folderId), Extension, isTaken);
}
