using System.Windows.Media.Imaging;
using Tukifold.Core.Models;

namespace Tukifold.App.Icons;

/// <summary>
/// App icons already shown in a panel, so reopening a folder shows them on the first frame. Least recently used
/// entries go first once the pixels exceed <see cref="MaxBytes"/>, which keeps the resident process small (RNF-02).
/// UI thread only.
/// </summary>
/// <remarks>
/// shortcut: an app that changes its own icon (an update) keeps the cached one until "Recargar carpetas", a restart of
/// Tukifold or eviction; key on the stored file's write time if users notice stale icons.
/// </remarks>
internal sealed class AppIconCache
{
    /// <summary>About 128 icons at 64 px (200 % scaling), 512 at 32 px.</summary>
    public const long MaxBytes = 2 * 1024 * 1024;

    private readonly LinkedList<(string Key, BitmapSource Image, long Bytes)> _order = new();
    private readonly Dictionary<string, LinkedListNode<(string Key, BitmapSource Image, long Bytes)>> _entries = new(StringComparer.Ordinal);
    private long _bytes;

    public long Bytes => _bytes;

    public int Count => _entries.Count;

    /// <summary>Same item, same target, same pixel size; a reordered item keeps its icon.</summary>
    public static string KeyFor(Guid folderId, FolderItem item, int pixels) =>
        $"{folderId:N}|{item.Id}|{item.StoredPath ?? item.Aumid}|{pixels}";

    public BitmapSource? TryGet(string key)
    {
        if (!_entries.TryGetValue(key, out LinkedListNode<(string Key, BitmapSource Image, long Bytes)>? node))
        {
            return null;
        }

        _order.Remove(node);
        _order.AddFirst(node);
        return node.Value.Image;
    }

    public void Add(string key, BitmapSource image)
    {
        if (_entries.Remove(key, out LinkedListNode<(string Key, BitmapSource Image, long Bytes)>? existing))
        {
            _order.Remove(existing);
            _bytes -= existing.Value.Bytes;
        }

        long bytes = (long)image.PixelWidth * image.PixelHeight * 4;
        if (bytes > MaxBytes)
        {
            return;
        }

        _entries[key] = _order.AddFirst((key, image, bytes));
        _bytes += bytes;

        while (_bytes > MaxBytes && _order.Last is { } oldest)
        {
            _order.RemoveLast();
            _entries.Remove(oldest.Value.Key);
            _bytes -= oldest.Value.Bytes;
        }
    }

    public void Clear()
    {
        _order.Clear();
        _entries.Clear();
        _bytes = 0;
    }
}
