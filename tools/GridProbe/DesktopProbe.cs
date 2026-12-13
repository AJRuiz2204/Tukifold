using System.Runtime.InteropServices;

namespace GridProbe;

internal sealed record DesktopIcon(string Name, int ViewX, int ViewY);

// IconSize: IFolderView2.GetViewModeAndIconSize, 0 if the view does not expose IFolderView2.
internal sealed record DesktopSnapshot(nint ViewHwnd, int SpacingX, int SpacingY, int IconSize, IReadOnlyList<DesktopIcon> Icons);

// Documented COM only (ADR 0006): no LVM_* messages to the desktop ListView.
// A fresh snapshot per call and no cached COM objects, as R5 will require in the real app.
internal static class DesktopProbe
{
    private const int CsidlDesktop = 0;
    private const int SwcDesktop = 0x8;
    private const int SwfoNeedDispatch = 0x1;
    private const uint SvgioAllView = 2;
    private const uint SvgioBackground = 0;
    private const uint ShgdnNormal = 0;
    private const int StrretBufferSize = 272; // sizeof(STRRET) on x64

    public static DesktopSnapshot Capture()
    {
        // Activator.CreateInstance on the CLSID is a CoCreateInstance; the thread is STA via [STAThread] on Main.
        IShellWindows shellWindows = (IShellWindows)Activator.CreateInstance(
            Type.GetTypeFromCLSID(ShellGuids.ShellWindowsClsid, true)!)!;

        object location = CsidlDesktop;
        object locationRoot = null!; // VT_EMPTY, as the documented sample passes
        object dispatch = shellWindows.FindWindowSW(ref location, ref locationRoot, SwcDesktop, out _, SwfoNeedDispatch);

        IServiceProviderCom serviceProvider = (IServiceProviderCom)dispatch;
        Guid sid = ShellGuids.SidSTopLevelBrowser;
        Guid iidBrowser = ShellGuids.IidShellBrowser;
        Check(serviceProvider.QueryService(ref sid, ref iidBrowser, out object browserObj), "QueryService(IShellBrowser)");

        IShellBrowser browser = (IShellBrowser)browserObj;
        Check(browser.QueryActiveShellView(out IShellView view), "QueryActiveShellView");
        Check(view.GetWindow(out IntPtr viewHwnd), "IShellView.GetWindow"); // SHELLDLL_DefView

        // QueryInterface on the view is the documented route (Raymond Chen's FindDesktopFolderView);
        // GetItemObject(SVGIO_BACKGROUND) stays as a fallback. The output says which one worked.
        IFolderView folderView;
        if (view is IFolderView viewAsFolderView)
        {
            folderView = viewAsFolderView;
            Console.WriteLine("IFolderView via QueryInterface");
        }
        else
        {
            Guid iidFolderView = ShellGuids.IidFolderView;
            Check(view.GetItemObject(SvgioBackground, ref iidFolderView, out object folderViewObj), "GetItemObject(IFolderView)");
            folderView = (IFolderView)folderViewObj;
            Console.WriteLine("IFolderView via GetItemObject(SVGIO_BACKGROUND)");
        }

        Check(folderView.GetSpacing(out NativePoint spacing), "IFolderView.GetSpacing");

        int iconSize = 0;
        if (folderView is IFolderView2 folderView2 && folderView2.GetViewModeAndIconSize(out _, out int size) >= 0)
        {
            iconSize = size;
        }

        Guid iidShellFolder = ShellGuids.IidShellFolder;
        Check(folderView.GetFolder(ref iidShellFolder, out object folderObj), "IFolderView.GetFolder");
        IShellFolder folder = (IShellFolder)folderObj;

        Guid iidEnum = ShellGuids.IidEnumIdList;
        Check(folderView.Items(SvgioAllView, ref iidEnum, out object enumObj), "IFolderView.Items");
        IEnumIDList enumerator = (IEnumIDList)enumObj;

        List<DesktopIcon> icons = new();
        while (enumerator.Next(1, out IntPtr pidl, out uint fetched) == 0 && fetched == 1)
        {
            try
            {
                Check(folderView.GetItemPosition(pidl, out NativePoint pos), "IFolderView.GetItemPosition");
                icons.Add(new DesktopIcon(ReadDisplayName(folder, pidl), pos.X, pos.Y));
            }
            finally
            {
                Marshal.FreeCoTaskMem(pidl); // ILFree is CoTaskMemFree
            }
        }

        return new DesktopSnapshot(viewHwnd, spacing.X, spacing.Y, iconSize, icons);
    }

    // Own StrRetToStr: avoids depending on the generated STRRET/StrRetToStr shape.
    // STRRET: uType (4 bytes) then a union at pointer alignment; WSTR=0 (CoTaskMem string), OFFSET=1, CSTR=2.
    private static string ReadDisplayName(IShellFolder folder, IntPtr pidl)
    {
        IntPtr buffer = Marshal.AllocHGlobal(StrretBufferSize);
        try
        {
            for (int i = 0; i < StrretBufferSize; i += 8)
            {
                Marshal.WriteInt64(buffer, i, 0);
            }

            int hr = folder.GetDisplayNameOf(pidl, ShgdnNormal, buffer);
            if (hr < 0)
            {
                return $"<GetDisplayNameOf failed 0x{hr:X8}>";
            }

            int type = Marshal.ReadInt32(buffer);
            IntPtr union = buffer + IntPtr.Size;
            switch (type)
            {
                case 0:
                    IntPtr wide = Marshal.ReadIntPtr(union);
                    string text = Marshal.PtrToStringUni(wide) ?? string.Empty;
                    Marshal.FreeCoTaskMem(wide);
                    return text;
                case 1:
                    return Marshal.PtrToStringAnsi(pidl + Marshal.ReadInt32(union)) ?? string.Empty;
                case 2:
                    return Marshal.PtrToStringAnsi(union) ?? string.Empty;
                default:
                    return $"<unknown STRRET type {type}>";
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static void Check(int hr, string what)
    {
        if (hr < 0)
        {
            throw new InvalidOperationException($"{what} failed with HRESULT 0x{hr:X8}");
        }
    }
}
