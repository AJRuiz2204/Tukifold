namespace Tukifold.Core.Models;

/// <summary>Short ids for new folder items, unique within their folder (<see cref="FolderDocumentValidator"/>).</summary>
public static class FolderItemIds
{
    public const int Length = 8;

    private const int MaxAttempts = 64;

    /// <summary>The first <see cref="Length"/> hex digits of a new GUID, re-rolled on a collision with <paramref name="existing"/>.</summary>
    /// <param name="newGuid">Source of randomness; <see cref="Guid.NewGuid"/> in the App, deterministic in tests.</param>
    /// <remarks>
    /// 8 hex digits collide 64 times in a row only with a broken generator; the full GUID is still a valid id.
    /// </remarks>
    public static string Create(IEnumerable<string> existing, Func<Guid> newGuid)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(newGuid);

        HashSet<string> taken = new(existing, StringComparer.Ordinal);
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            string candidate = newGuid().ToString("N")[..Length];
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }

        return newGuid().ToString("N");
    }
}
