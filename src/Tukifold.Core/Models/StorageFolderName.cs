using System.Text;

namespace Tukifold.Core.Models;

/// <summary>
/// Directory name for a folder's moved shortcuts under <c>Documents\&lt;App&gt;</c> (ADR 0008). Folder names are free
/// text typed by the user; the directory name must be a valid, non-reserved Windows file name.
/// </summary>
public static class StorageFolderName
{
    public const int MaxLength = 64;

    private static readonly string[] ReservedDeviceNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    ];

    /// <summary>The folder's storage directory name: the stored one, or the name derived from <see cref="Folder.Name"/>.</summary>
    public static string Of(Folder folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return string.IsNullOrWhiteSpace(folder.StorageDirectory) ? For(folder.Name, folder.Id) : folder.StorageDirectory;
    }

    /// <summary>Sanitized <paramref name="folderName"/>, or the folder id when nothing usable is left.</summary>
    /// <remarks>
    /// Two folders with the same name map to the same directory here; the App avoids that by picking a unique name
    /// with <see cref="UniqueFileName"/> and storing it in <see cref="Folder.StorageDirectory"/>.
    /// </remarks>
    public static string For(string? folderName, Guid folderId)
    {
        string name = Sanitize(folderName);
        return name.Length == 0 ? folderId.ToString("N") : name;
    }

    /// <summary>
    /// <paramref name="text"/> as a valid, non-reserved Windows file name of at most <see cref="MaxLength"/> characters,
    /// or an empty string when nothing usable is left. Also used for shortcut names restored to the desktop.
    /// </summary>
    /// <remarks>Never split a surrogate pair: a lone surrogate is an invalid file name on NTFS.</remarks>
    public static string Sanitize(string? text)
    {
        StringBuilder builder = new(text?.Length ?? 0);
        foreach (char c in (text ?? string.Empty).Trim())
        {
            builder.Append(IsInvalid(c) ? '_' : c);
        }

        string name = TrimEndForWindows(builder.ToString());
        if (name.Length > MaxLength)
        {
            int cut = char.IsHighSurrogate(name[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            name = TrimEndForWindows(name[..cut]);
        }

        if (name.Length == 0 || name.All(static c => c == '.'))
        {
            return string.Empty;
        }

        return IsReservedDeviceName(name) ? "_" + name : name;
    }

    private static bool IsInvalid(char c) =>
        c < ' ' || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';

    /// <remarks>
    /// Windows silently drops trailing dots and spaces, so "Juegos." and "Juegos" would be the same directory.
    /// </remarks>
    private static string TrimEndForWindows(string value) => value.TrimEnd(' ', '.');

    /// <remarks>"CON" and "CON.txt" both open the console device, so the part before the first dot is what matters.</remarks>
    private static bool IsReservedDeviceName(string name)
    {
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        string stem = (dot < 0 ? name : name[..dot]).TrimEnd(' ');
        return ReservedDeviceNames.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }
}
