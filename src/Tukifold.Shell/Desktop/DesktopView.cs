using System.Drawing;
using System.Runtime.InteropServices;
using Tukifold.Core.Layout;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;
using ComServiceProvider = Windows.Win32.System.Com.IServiceProvider;

namespace Tukifold.Shell.Desktop;

/// <summary>An icon on the desktop. Coordinates are physical screen pixels and can be negative (monitor left of the primary, R1).</summary>
/// <param name="ParsingName">Full path for file system items (<c>SHGDN_FORPARSING</c>); <c>::{CLSID}</c> for virtual ones.</param>
public sealed record DesktopItem(string ParsingName, int ScreenX, int ScreenY);

/// <summary>One read of the desktop grid. A value, not a live view: take a new one on every open (R5, R15).</summary>
/// <param name="CellSize">Grid pitch from <c>IFolderView::GetSpacing</c>, in physical pixels.</param>
/// <param name="IconOffset">Where the icon bitmap sits inside its cell, in physical pixels.</param>
public sealed record DesktopSnapshot(Size CellSize, Point IconOffset, IReadOnlyList<DesktopItem> Items)
{
    /// <summary>Physical screen rectangle of the grid cell that holds <paramref name="item"/>.</summary>
    /// <remarks>
    /// <c>IFolderView::GetItemPosition</c> is the top-left of the icon bitmap, not of the cell (measured in F0 with
    /// GridProbe), so the cell starts <see cref="IconOffset"/> before it. <c>GetSpacing</c> is the cell size.
    /// </remarks>
    public GridRect CellOf(DesktopItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new GridRect(item.ScreenX - IconOffset.X, item.ScreenY - IconOffset.Y, CellSize.Width, CellSize.Height);
    }
}

/// <summary>
/// The only code that asks the Shell for icon positions and grid spacing (CLAUDE.md rule 4). Documented COM only:
/// <c>IFolderView</c>, never <c>LVM_*</c> messages to the desktop ListView (R6, ADR 0006).
/// </summary>
/// <remarks>
/// Coordinates are physical pixels only when the calling process is PerMonitorV2; otherwise Windows virtualizes them
/// and the panel drifts on scaled monitors (R1). Call from an STA thread (the WPF UI thread) so Shell proxies are
/// created in the apartment that will use them.
/// </remarks>
public static class DesktopView
{
    /// <summary>Medium desktop icons, the Windows default, used if the view does not expose <c>IFolderView2</c>.</summary>
    private const int DefaultIconSize = 48;

    /// <summary>Gap between the top of a desktop cell and its icon at 96 DPI, measured in F0.</summary>
    private const int CellTopPadding = 2;

    /// <summary>
    /// Walks ShellWindows → desktop browser → active view → <c>IFolderView</c> from scratch. Returns <see langword="null"/>
    /// when any step fails, which is expected while Explorer restarts (R5) or if its internals change (R6); the caller
    /// then anchors to the cell under the cursor.
    /// </summary>
    /// <param name="itemPath">
    /// Full path of the one item the caller needs. When given and found directly, <see cref="DesktopSnapshot.Items"/>
    /// holds only that item: two calls to Explorer instead of two per icon (#12). <see langword="null"/>, or a direct
    /// lookup that fails, reads every icon.
    /// </param>
    /// <remarks>
    /// Every RCW is released before returning: holding one across Explorer restarts is exactly what R5 forbids. Each
    /// COM object is stored in its outer variable as soon as it exists so the <see langword="finally"/> block releases
    /// it. <c>CSIDL_DESKTOP</c> goes as VT_I4, not VT_UI4, as in the documented sample and the F0 probe; S_FALSE with no
    /// dispatch means there is no desktop window right now. QueryInterface on the view is the documented route to
    /// <c>IFolderView</c> (Raymond Chen's FindDesktopFolderView); <c>GetItemObject(SVGIO_BACKGROUND)</c> is the fallback
    /// if the cast is refused. <c>SHELLDLL_DefView</c> is the window <c>GetItemPosition</c> is relative to (R1).
    /// </remarks>
    public static unsafe DesktopSnapshot? TryCapture(string? itemPath = null)
    {
        IShellWindows? shellWindows = null;
        object? dispatch = null;
        IShellBrowser? browser = null;
        IShellView? view = null;
        IFolderView? folderView = null;
        IShellFolder? folder = null;

        try
        {
            if (PInvoke.CoCreateInstance(typeof(ShellWindows).GUID, null, CLSCTX.CLSCTX_ALL, out shellWindows).Failed ||
                shellWindows is null)
            {
                return null;
            }

            object location = (int)PInvoke.CSIDL_DESKTOP;
            object root = null!;
            dispatch = shellWindows.FindWindowSW(
                location,
                root,
                ShellWindowTypeConstants.SWC_DESKTOP,
                out _,
                ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH);

            if (dispatch is not ComServiceProvider serviceProvider)
            {
                return null;
            }

            serviceProvider.QueryService(PInvoke.SID_STopLevelBrowser, out IShellBrowser shellBrowser);
            browser = shellBrowser;
            shellBrowser.QueryActiveShellView(out IShellView shellView);
            view = shellView;
            shellView.GetWindow(out HWND defView);
            IFolderView desktopView;
            if (shellView is IFolderView viewAsFolderView)
            {
                desktopView = viewAsFolderView;
            }
            else
            {
                shellView.GetItemObject(_SVGIO.SVGIO_BACKGROUND, out desktopView);
            }

            folderView = desktopView;

            Point spacing = default;
            desktopView.GetSpacing(&spacing);
            if (spacing.X <= 0 || spacing.Y <= 0)
            {
                return null;
            }

            desktopView.GetFolder(out IShellFolder desktopFolder);
            folder = desktopFolder;

            IReadOnlyList<DesktopItem> items = itemPath is not null && TryReadByPath(desktopView, desktopFolder, defView, itemPath) is { } direct
                ? [direct]
                : ReadAll(desktopView, desktopFolder, defView);

            return new DesktopSnapshot(new Size(spacing.X, spacing.Y), IconOffset(shellView, defView, spacing.X), items);
        }
        catch (Exception ex) when (IsShellUnavailable(ex))
        {
            return null;
        }
        finally
        {
            Release(folder);
            Release(folderView);
            Release(view);
            Release(browser);
            Release(dispatch);
            Release(shellWindows);
        }
    }

    /// <summary>Item whose <see cref="DesktopItem.ParsingName"/> equals <paramref name="fullPath"/>, ignoring case like NTFS.</summary>
    public static DesktopItem? FindByPath(DesktopSnapshot snapshot, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(fullPath);

        foreach (DesktopItem item in snapshot.Items)
        {
            if (string.Equals(item.ParsingName, fullPath, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// The icon bitmap is centered horizontally in its cell and sits <see cref="CellTopPadding"/> below the cell top.
    /// </summary>
    /// <remarks>
    /// shortcut: the icon size is scaled with the DPI of the desktop view window, verified at 100 % only; if F0 at
    /// 125-200 % or on a mixed-DPI setup shows a drift, this is where the per-monitor scale goes.
    /// </remarks>
    private static Point IconOffset(IShellView view, HWND defView, int spacingX)
    {
        int dpi = (int)PInvoke.GetDpiForWindow(defView);
        if (dpi <= 0)
        {
            dpi = 96;
        }

        int iconSize = DefaultIconSize;
        if (view is IFolderView2 folderView2)
        {
            folderView2.GetViewModeAndIconSize(out _, out iconSize);
        }

        return new Point((spacingX - (iconSize * dpi / 96)) / 2, CellTopPadding * dpi / 96);
    }

    /// <summary>
    /// Parses the file name against the desktop folder and asks the view for that one item. <see langword="null"/> if
    /// the parse fails, the view does not know the item, or the name resolves to another file (for example a file of the
    /// same name on the public desktop); the caller then reads every icon.
    /// </summary>
    private static unsafe DesktopItem? TryReadByPath(IFolderView folderView, IShellFolder folder, HWND defView, string fullPath)
    {
        ITEMIDLIST* pidl = null;
        uint noAttributes = 0;
        try
        {
            fixed (char* name = Path.GetFileName(fullPath))
            {
                folder.ParseDisplayName(HWND.Null, null, name, null, &pidl, ref noAttributes);
            }

            DesktopItem? item = pidl is null ? null : ReadItem(folderView, folder, defView, pidl);
            return item is not null && string.Equals(item.ParsingName, fullPath, StringComparison.OrdinalIgnoreCase) ? item : null;
        }
        catch (Exception ex) when (IsShellUnavailable(ex) || ex is ArgumentException)
        {
            return null;
        }
        finally
        {
            PInvoke.CoTaskMemFree(pidl);
        }
    }

    /// <summary>Every icon the view enumerates; an icon whose position or name cannot be read is skipped.</summary>
    /// <remarks><c>ILFree</c> is <c>CoTaskMemFree</c>, so each child ID list is freed with the latter.</remarks>
    private static unsafe List<DesktopItem> ReadAll(IFolderView folderView, IShellFolder folder, HWND defView)
    {
        folderView.ItemCount(_SVGIO.SVGIO_ALLVIEW, out int count);
        folderView.Items(_SVGIO.SVGIO_ALLVIEW, out IEnumIDList enumerator);
        try
        {
            List<DesktopItem> items = new(Math.Max(count, 0));
            while (true)
            {
                ITEMIDLIST* pidl = null;
                if (enumerator.Next(1, &pidl, out uint fetched) != HRESULT.S_OK || fetched != 1)
                {
                    return items;
                }

                try
                {
                    if (ReadItem(folderView, folder, defView, pidl) is { } item)
                    {
                        items.Add(item);
                    }
                }
                finally
                {
                    PInvoke.CoTaskMemFree(pidl);
                }
            }
        }
        finally
        {
            Release(enumerator);
        }
    }

    /// <summary>Screen position and parsing name of one item.</summary>
    /// <remarks><c>GetItemPosition</c> is relative to the view's client area; the panel needs screen coordinates (R1).</remarks>
    private static unsafe DesktopItem? ReadItem(IFolderView folderView, IShellFolder folder, HWND defView, ITEMIDLIST* pidl)
    {
        Point position = default;
        folderView.GetItemPosition(pidl, &position);

        if (!PInvoke.ClientToScreen(defView, ref position))
        {
            return null;
        }

        string? parsingName = GetParsingName(folder, pidl);
        return parsingName is null ? null : new DesktopItem(parsingName, position.X, position.Y);
    }

    /// <summary><c>SHGDN_FORPARSING</c> name of an item: its full path for file system items.</summary>
    /// <remarks><c>StrRetToStr</c> frees the STRRET's own buffer and resolves <c>STRRET_OFFSET</c> against the pidl.</remarks>
    private static unsafe string? GetParsingName(IShellFolder folder, ITEMIDLIST* pidl)
    {
        STRRET strret = default;
        folder.GetDisplayNameOf(pidl, SHGDNF.SHGDN_FORPARSING, &strret);

        PWSTR text = default;
        if (PInvoke.StrRetToStr(&strret, pidl, &text).Failed)
        {
            return null;
        }

        try
        {
            return text.ToString();
        }
        finally
        {
            PInvoke.CoTaskMemFree(text.Value);
        }
    }

    /// <summary>HRESULT failures surface as these when Explorer is gone or a QueryInterface is refused.</summary>
    private static bool IsShellUnavailable(Exception ex) =>
        ex is ExternalException or InvalidCastException or UnauthorizedAccessException or NotImplementedException
            or InvalidComObjectException;

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }
}
