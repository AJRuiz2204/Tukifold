using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Tukifold.Shell.Icons;

/// <summary>Tells Explorer that something changed so it redraws without waiting for its own refresh.</summary>
public static class ShellNotify
{
    /// <summary>
    /// <c>SHCNE_UPDATEITEM</c> for a file whose icon changed (R8). Together with a new <c>.ico</c> file name in the
    /// <c>.lnk</c>, this makes the desktop drop its cached icon. <c>FLUSHNOWAIT</c>: delivered right away without
    /// blocking on Explorer, which may be busy or restarting.
    /// </summary>
    public static unsafe void ItemUpdated(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        fixed (char* p = path)
        {
            PInvoke.SHChangeNotify(SHCNE_ID.SHCNE_UPDATEITEM, SHCNF_FLAGS.SHCNF_PATHW | SHCNF_FLAGS.SHCNF_FLUSHNOWAIT, p, null);
        }
    }

    /// <summary>
    /// <c>SHCNE_DELETE</c> for a file Tukifold moved away, so the desktop drops its icon at once instead of waiting
    /// for its directory watcher, which was seen to lag until F5 (#16).
    /// </summary>
    public static unsafe void ItemRemoved(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        fixed (char* p = path)
        {
            PInvoke.SHChangeNotify(SHCNE_ID.SHCNE_DELETE, SHCNF_FLAGS.SHCNF_PATHW | SHCNF_FLAGS.SHCNF_FLUSHNOWAIT, p, null);
        }
    }

    /// <summary><c>SHCNE_CREATE</c> for a file Tukifold put back on the desktop (restore), for the same reason (#16).</summary>
    public static unsafe void ItemCreated(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        fixed (char* p = path)
        {
            PInvoke.SHChangeNotify(SHCNE_ID.SHCNE_CREATE, SHCNF_FLAGS.SHCNF_PATHW | SHCNF_FLAGS.SHCNF_FLUSHNOWAIT, p, null);
        }
    }
}
