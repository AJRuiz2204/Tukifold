using System.Runtime.InteropServices;

namespace GridProbe;

// shortcut: Shell COM interfaces are hand-declared (ComImport) instead of CsWin32-generated. The generated shape of
// IShellWindows.FindWindowSW (VARIANT params), IFolderView and IShellFolder changes with CsWin32 options, and this
// probe cannot be compiled where it is written. Throwaway code; Tukifold.Shell must use CsWin32 (CLAUDE.md rule 3).
// Placeholder `void` methods only reserve vtable slots and must never be called.

internal static class ShellGuids
{
    public static readonly Guid ShellWindowsClsid = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
    public static readonly Guid ShellLinkClsid = new("00021401-0000-0000-C000-000000000046");
    public static readonly Guid SidSTopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
    public static readonly Guid IidShellBrowser = new("000214E2-0000-0000-C000-000000000046");
    public static readonly Guid IidFolderView = new("CDE725B0-CCC9-4519-917E-325D72FAB4CE");
    public static readonly Guid IidFolderView2 = new("1AF3A467-214F-4298-908E-06B03E0B39F9");
    public static readonly Guid IidShellFolder = new("000214E6-0000-0000-C000-000000000046");
    public static readonly Guid IidEnumIdList = new("000214F2-0000-0000-C000-000000000046");
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativePoint
{
    public int X;
    public int Y;
}

[ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellWindows
{
    // IDispatch slots
    void GetTypeInfoCount();
    void GetTypeInfo();
    void GetIDsOfNames();
    void Invoke();
    // IShellWindows slots before FindWindowSW
    void get_Count();
    void Item();
    void _NewEnum();
    void Register();
    void RegisterPending();
    void Revoke();
    void OnNavigate();
    void OnActivated();

    [return: MarshalAs(UnmanagedType.IDispatch)]
    object FindWindowSW(
        [In, MarshalAs(UnmanagedType.Struct)] ref object pvarLoc,
        [In, MarshalAs(UnmanagedType.Struct)] ref object pvarLocRoot,
        int swClass,
        out int pHWND,
        int swfwOptions);
}

[ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IServiceProviderCom
{
    [PreserveSig]
    int QueryService(
        ref Guid guidService,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out object ppvObject);
}

[ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellBrowser
{
    void GetWindow();
    void ContextSensitiveHelp();
    void InsertMenusSB();
    void SetMenuSB();
    void RemoveMenusSB();
    void SetStatusTextSB();
    void EnableModelessSB();
    void TranslateAcceleratorSB();
    void BrowseObject();
    void GetViewStateStream();
    void GetControlWindow();
    void SendControlMsg();

    [PreserveSig]
    int QueryActiveShellView(out IShellView ppshv);
}

[ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellView
{
    [PreserveSig]
    int GetWindow(out IntPtr phwnd);
    void ContextSensitiveHelp();
    void TranslateAccelerator();
    void EnableModeless();
    void UIActivate();
    void Refresh();
    void CreateViewWindow();
    void DestroyViewWindow();
    void GetCurrentInfo();
    void AddPropertySheetPages();
    void SaveViewState();
    void SelectItem();

    [PreserveSig]
    int GetItemObject(
        uint uItem,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out object ppv);
}

[ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFolderView
{
    [PreserveSig] int GetCurrentViewMode(out uint pViewMode);
    [PreserveSig] int SetCurrentViewMode(uint viewMode);
    [PreserveSig] int GetFolder(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
    [PreserveSig] int Item(int iItemIndex, out IntPtr ppidl);
    [PreserveSig] int ItemCount(uint uFlags, out int pcItems);
    [PreserveSig] int Items(uint uFlags, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
    [PreserveSig] int GetSelectionMarkedItem(out int piItem);
    [PreserveSig] int GetFocusedItem(out int piItem);
    [PreserveSig] int GetItemPosition(IntPtr pidl, out NativePoint ppt);
    [PreserveSig] int GetSpacing(out NativePoint ppt);
    [PreserveSig] int GetDefaultSpacing(out NativePoint ppt);
    [PreserveSig] int GetAutoArrange();
    [PreserveSig] int SelectItem(int iItem, uint dwFlags);
    [PreserveSig] int SelectAndPositionItems(uint cidl, IntPtr apidl, IntPtr apt, uint dwFlags);
}

// IFolderView2 only for the view's icon size: a .NET ComImport interface must repeat the base methods in vtable order.
[ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFolderView2
{
    [PreserveSig] int GetCurrentViewMode(out uint pViewMode);
    [PreserveSig] int SetCurrentViewMode(uint viewMode);
    [PreserveSig] int GetFolder(ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
    [PreserveSig] int Item(int iItemIndex, out IntPtr ppidl);
    [PreserveSig] int ItemCount(uint uFlags, out int pcItems);
    [PreserveSig] int Items(uint uFlags, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
    [PreserveSig] int GetSelectionMarkedItem(out int piItem);
    [PreserveSig] int GetFocusedItem(out int piItem);
    [PreserveSig] int GetItemPosition(IntPtr pidl, out NativePoint ppt);
    [PreserveSig] int GetSpacing(out NativePoint ppt);
    [PreserveSig] int GetDefaultSpacing(out NativePoint ppt);
    [PreserveSig] int GetAutoArrange();
    [PreserveSig] int SelectItem(int iItem, uint dwFlags);
    [PreserveSig] int SelectAndPositionItems(uint cidl, IntPtr apidl, IntPtr apt, uint dwFlags);
    void SetGroupBy();
    void GetGroupBy();
    void SetViewProperty();
    void GetViewProperty();
    void SetTileViewProperties();
    void SetExtendedTileViewProperties();
    void SetText();
    void SetCurrentFolderFlags();
    void GetCurrentFolderFlags();
    void GetSortColumnCount();
    void SetSortColumns();
    void GetSortColumns();
    void GetItem();
    void GetVisibleItem();
    void GetSelectedItem();
    void GetSelection();
    void GetSelectionState();
    void InvokeVerbOnSelection();
    void SetViewModeAndIconSize();
    [PreserveSig] int GetViewModeAndIconSize(out uint pViewMode, out int piImageSize);
}

[ComImport, Guid("000214F2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IEnumIDList
{
    // Returns S_OK (0) while items remain and S_FALSE (1) at the end.
    [PreserveSig] int Next(uint celt, out IntPtr rgelt, out uint pceltFetched);
    [PreserveSig] int Skip(uint celt);
    [PreserveSig] int Reset();
    [PreserveSig] int Clone(out IEnumIDList ppenum);
}

[ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellFolder
{
    void ParseDisplayName();
    void EnumObjects();
    void BindToObject();
    void BindToStorage();
    void CompareIDs();
    void CreateViewObject();
    void GetAttributesOf();
    void GetUIObjectOf();

    // pName points to a caller-allocated STRRET buffer; see DesktopProbe.ReadDisplayName.
    [PreserveSig]
    int GetDisplayNameOf(IntPtr pidl, uint uFlags, IntPtr pName);
}

[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellLinkW
{
    void GetPath();
    void GetIDList();
    void SetIDList();
    void GetDescription();
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
    void GetWorkingDirectory();
    void SetWorkingDirectory();
    void GetArguments();
    void SetArguments();
    void GetHotkey();
    void SetHotkey();
    void GetShowCmd();
    void SetShowCmd();
    void GetIconLocation();
    void SetIconLocation();
    void SetRelativePath();
    void Resolve();
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
}

[ComImport, Guid("0000010B-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPersistFile
{
    // IPersist
    void GetClassID();
    // IPersistFile
    [PreserveSig] int IsDirty();
    void Load();
    void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
    void SaveCompleted();
    void GetCurFile();
}
