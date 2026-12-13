namespace Tukifold.Core.Models;

/// <summary>
/// Windows path rules implemented by hand because Core targets <c>net10.0</c> and must behave the same when
/// tests run on Linux, where <see cref="Path"/> uses Unix semantics.
/// </summary>
public static class ShortcutFiles
{
    public const int MaxWindowsPathLength = 32_767;

    public static bool HasShortcutExtension(string path) =>
        path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);

    /// <summary>Drive-absolute (<c>C:\x</c>) or UNC (<c>\\server\share\x</c>). Relative and drive-relative paths are rejected.</summary>
    public static bool IsWindowsAbsolutePath(string path)
    {
        if (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/')
        {
            return true;
        }

        return path.Length >= 5 && path[0] == '\\' && path[1] == '\\' && path[2] is not '\\' and not '?' and not '.';
    }

    public static bool ContainsForbiddenCharacters(string value)
    {
        foreach (char c in value)
        {
            if (c < ' ' || c is '"' or '<' or '>' or '|' or '?' or '*')
            {
                return true;
            }
        }

        return false;
    }
}
