namespace Tukifold.Core.Models;

/// <summary>
/// Picks a free name the way Explorer does: <c>Juegos.lnk</c>, then <c>Juegos (2).lnk</c>, <c>Juegos (3).lnk</c>…
/// Existing files are never overwritten: they may be the user's (ADR 0008).
/// </summary>
public static class UniqueFileName
{
    public const int MaxAttempts = 9_999;

    /// <param name="stem">Name without extension, already sanitized (e.g. by <see cref="StorageFolderName.For"/>).</param>
    /// <param name="extension">Including the dot (<c>.lnk</c>), or empty for directories.</param>
    /// <param name="isTaken">Whether a candidate name is in use. Case-insensitivity is the caller's (NTFS) business.</param>
    /// <exception cref="InvalidOperationException">Every candidate up to <see cref="MaxAttempts"/> is taken.</exception>
    public static string Choose(string stem, string extension, Func<string, bool> isTaken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stem);
        ArgumentNullException.ThrowIfNull(extension);
        ArgumentNullException.ThrowIfNull(isTaken);

        string candidate = stem + extension;
        if (!isTaken(candidate))
        {
            return candidate;
        }

        for (int n = 2; n <= MaxAttempts; n++)
        {
            candidate = $"{stem} ({n}){extension}";
            if (!isTaken(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"No free name for '{stem}{extension}' after {MaxAttempts} attempts.");
    }
}
