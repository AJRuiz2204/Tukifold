namespace Tukifold.Core.Models;

/// <summary>
/// Windows path comparisons written by hand for the same reason as <see cref="ShortcutFiles"/>: Core must behave the
/// same on Linux, where <see cref="Path"/> treats <c>\</c> as an ordinary character and compares case-sensitively.
/// </summary>
/// <remarks>
/// Inputs are expected to be full paths already (<c>Path.GetFullPath</c> on Windows). Paths that still contain
/// <c>.</c> or <c>..</c> segments are never considered equal to or inside anything, so a caller that forgot to
/// normalize falls on the safe side (copy instead of move, reject instead of accept).
/// </remarks>
public static class WindowsPath
{
    /// <summary>Forward slashes turned into backslashes and trailing separators removed: <c>C:/Users/x/</c> → <c>C:\Users\x</c>.</summary>
    public static string Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Replace('/', '\\').TrimEnd('\\');
    }

    /// <summary>The directory part of <paramref name="path"/> (<c>C:\a\b.lnk</c> → <c>C:\a</c>), or empty if there is none.</summary>
    public static string DirectoryOf(string path)
    {
        string normalized = Normalize(path);
        int slash = normalized.LastIndexOf('\\');
        return slash < 0 ? string.Empty : normalized[..slash];
    }

    /// <summary>The last segment of <paramref name="path"/>: <c>C:\a\Steam.lnk</c> → <c>Steam.lnk</c>.</summary>
    public static string FileNameOf(string path)
    {
        string normalized = Normalize(path);
        int slash = normalized.LastIndexOf('\\');
        return slash < 0 ? normalized : normalized[(slash + 1)..];
    }

    /// <summary>Same directory, ignoring case (NTFS) and trailing separators.</summary>
    public static bool IsSameDirectory(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b) || HasRelativeSegments(a) || HasRelativeSegments(b))
        {
            return false;
        }

        return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether <paramref name="path"/> is strictly below <paramref name="directory"/>, at any depth.</summary>
    /// <remarks>The separator after the root keeps "C:\Docs\Tukifold2" from counting as inside "C:\Docs\Tukifold".</remarks>
    public static bool IsInside(string? path, string? directory)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(directory) ||
            HasRelativeSegments(path) || HasRelativeSegments(directory))
        {
            return false;
        }

        string root = Normalize(directory);
        if (root.Length == 0)
        {
            return false;
        }

        string normalized = Normalize(path);
        return normalized.Length > root.Length + 1 &&
               normalized.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether any segment is <c>.</c> or <c>..</c>, which a full path never has.</summary>
    public static bool HasRelativeSegments(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        foreach (string segment in path.Replace('/', '\\').Split('\\'))
        {
            if (segment is "." or "..")
            {
                return true;
            }
        }

        return false;
    }
}
