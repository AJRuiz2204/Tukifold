using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Tukifold.Core.Models;

namespace Tukifold.Core.Icons;

/// <summary>
/// File name of a folder's composite icon: <c>{folderId:N}-{hash}.ico</c>. The hash changes whenever the drawn
/// content changes, so the <c>.lnk</c> gets a new <c>IconLocation</c> and Explorer cannot serve a stale cached
/// icon (R8).
/// </summary>
public static class IconFileName
{
    /// <summary>The 2×2 grid shows the first four items (RF-02).</summary>
    public const int ItemsInIcon = 4;

    public const string Extension = ".ico";

    private const int HashBytes = 8;

    /// <remarks>Bump when the drawing itself changes, so existing icons are regenerated with a new name.</remarks>
    private const string FormatVersion = "tukifold-icon-v1";

    /// <remarks>
    /// shortcut: the hash covers which apps are shown, not their own icons; an app that changes its icon keeps the old
    /// thumbnail until the folder's first four items change. Add the target's write time if that becomes a complaint.
    /// </remarks>
    public static string For(Guid folderId, IReadOnlyList<FolderItem> items, IReadOnlyList<int> sizes)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(sizes);

        StringBuilder canonical = new StringBuilder(FormatVersion).Append('\n');
        foreach (FolderItem? item in items.Take(ItemsInIcon))
        {
            string? source = item.Kind == FolderItemKind.Packaged ? item.Aumid : item.StoredPath;
            canonical.Append(item.Kind.ToString()).Append('\t').Append(source ?? string.Empty).Append('\n');
        }

        canonical.Append("sizes:").AppendJoin(',', sizes.Select(static s => s.ToString(CultureInfo.InvariantCulture)));

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()));
        return $"{folderId:N}-{Convert.ToHexStringLower(hash.AsSpan(0, HashBytes))}{Extension}";
    }

    /// <summary>Whether <paramref name="fileName"/> is a composite icon of <paramref name="folderId"/>, whatever its hash.</summary>
    public static bool BelongsTo(string fileName, Guid folderId)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return fileName.StartsWith($"{folderId:N}-", StringComparison.OrdinalIgnoreCase) &&
               fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);
    }
}
