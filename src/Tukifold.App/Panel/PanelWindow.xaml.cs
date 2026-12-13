using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Tukifold.App.Services;
using Tukifold.Core.Layout;
using Tukifold.Core.Models;
using Tukifold.Shell.Windowing;
using Serilog;
using ShellForeground = Tukifold.Shell.Windowing.Foreground;

namespace Tukifold.App.Panel;

/// <summary>
/// Borderless, topmost panel over the folder's desktop cell. Placed in physical pixels with <see cref="WindowPlacement"/>
/// (R1), content laid out in DIP of the target monitor, closes on Esc, deactivation and after a launch (RF-06, RF-07).
/// Shortcuts can be dropped on it (RF-08), and its apps dragged out (RF-09) or onto another cell (RF-10). Follows the
/// Windows theme live (RF-12) and is fully usable from the keyboard (RNF-08, RF-16).
/// </summary>
public partial class PanelWindow : Window
{
    /// <summary>Marks drags that start in this panel, so a drop back on it reorders instead of adding.</summary>
    private const string InternalItemFormat = "Tukifold.PanelItem";

    private static readonly TimeSpan DeactivationWatchInterval = TimeSpan.FromMilliseconds(100);

    /// <remarks>A drag held longer than this is not heading for the panel; the watch gives up and closes it.</remarks>
    private static readonly TimeSpan DeactivationWatchLimit = TimeSpan.FromSeconds(60);

    private readonly long _requestedAt;
    private readonly ThemeService _theme;
    private PanelViewModel _viewModel;
    private GridRect _physicalBounds;
    private nint _hwnd;
    private bool _placing;
    private bool _closing;
    private bool _measured;

    private PanelAppCell? _pressedCell;
    private Point _pressedAt;
    private bool _draggingOut;
    private bool _externalDragInside;
    private bool _droppedWhileInactive;
    private DispatcherTimer? _deactivationWatch;
    private long _deactivationWatchStarted;

    /// <remarks>Active again: from now on a click outside is visible as a deactivation and closes the panel normally.</remarks>
    internal PanelWindow(PanelViewModel viewModel, GridRect physicalBounds, ThemeService theme, long requestedAt)
    {
        _viewModel = viewModel;
        _physicalBounds = physicalBounds;
        _requestedAt = requestedAt;
        _theme = theme;

        InitializeComponent();
        ApplyTheme(theme.Current);
        DataContext = viewModel;
        ApplyScrollMode();

        theme.Changed += OnThemeChanged;
        Closed += (_, _) =>
        {
            _theme.Changed -= OnThemeChanged;
            _viewModel.Detach();
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        ContentRendered += OnContentRendered;
        Deactivated += OnDeactivated;
        Activated += (_, _) =>
        {
            _droppedWhileInactive = false;
            StopDeactivationWatch();
        };
        PreviewKeyDown += OnPreviewKeyDown;
        viewModel.CloseRequested += OnCloseRequested;

        ItemsHost.PreviewMouseLeftButtonDown += OnItemsPreviewMouseLeftButtonDown;
        ItemsHost.PreviewMouseMove += OnItemsPreviewMouseMove;
        ItemsHost.PreviewMouseLeftButtonUp += (_, _) => _pressedCell = null;
        DragEnter += OnDragEnterOrOver;
        DragOver += OnDragEnterOrOver;
        DragLeave += (_, _) => _externalDragInside = false;
        Drop += OnDrop;
    }

    /// <summary>The folder this panel shows.</summary>
    public Guid FolderId => _viewModel.FolderId;

    /// <summary>Creates the window at its final physical position, shows it and takes the foreground (R4).</summary>
    /// <remarks>
    /// <para>Creating the HWND first runs OnSourceInitialized (backdrop and placement) before anything is visible.</para>
    /// <para>Show may resize from Width/Height with its own DPI rounding; put the exact physical rectangle back.</para>
    /// <para>After Show: the first frame the compositor draws is already the first step of the animation (RNF-01).</para>
    /// <para>Without the foreground, Esc and click-outside cannot close the panel (R4); usually means the launcher's
    /// AllowSetForegroundWindow did not reach us.</para>
    /// </remarks>
    public void ShowPanel()
    {
        new WindowInteropHelper(this).EnsureHandle();
        Show();

        ApplyPlacement();

        PanelAnimator.PlayOpening(Root, _viewModel.OpeningOrigin);

        if (!ShellForeground.Bring(_hwnd))
        {
            Log.Warning("Panel {Folder} could not take the foreground", _viewModel.FolderName);
        }

        Activate();
    }

    /// <summary>
    /// Shows new content in the same window after the folder's items changed. Reusing the window keeps its activation
    /// state: after a drop from Explorer the panel is not the foreground window, and a new one could not take it (R4).
    /// </summary>
    /// <remarks>Replaced again or closed before this ran; the newer content does its own focus and icons.</remarks>
    internal void Update(PanelViewModel viewModel, GridRect physicalBounds)
    {
        if (_closing)
        {
            return;
        }

        double offset = Scroller.VerticalOffset;
        PanelCell? focused = FocusedCell();
        _viewModel.CloseRequested -= OnCloseRequested;
        _viewModel.Detach();
        _viewModel = viewModel;
        _physicalBounds = physicalBounds;
        viewModel.CloseRequested += OnCloseRequested;

        DataContext = viewModel;
        ApplyScrollMode();
        ApplyPlacement();

        Dispatcher.BeginInvoke(
            () =>
            {
                Scroller.ScrollToVerticalOffset(offset);
                if (_closing || !ReferenceEquals(_viewModel, viewModel))
                {
                    return;
                }

                if (IsActive)
                {
                    FocusCell(viewModel.FocusTargetAfter(focused));
                }

                viewModel.StartIconLoading();
            },
            DispatcherPriority.Loaded);
    }

    /// <summary>Closes once; safe to call from Deactivated, key handlers and the service.</summary>
    public void ClosePanel()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        StopDeactivationWatch();
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        StopDeactivationWatch();
        base.OnClosing(e);
    }

    /// <remarks>
    /// WPF rescales the window to the DPI it lands on; the size is already right in physical pixels, so restore it.
    /// During ApplyPlacement the caller re-applies the bounds itself right after this returns.
    /// </remarks>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);

        if (!_placing && !_closing)
        {
            Dispatcher.BeginInvoke(ApplyPlacement, DispatcherPriority.Send);
        }
    }

    private void OnCloseRequested(object? sender, EventArgs e) => ClosePanel();

    /// <remarks>The overlay scroll bar of Themes/Panel.xaml floats over the last column instead of taking its width.</remarks>
    private void ApplyScrollMode()
    {
        Scroller.VerticalScrollBarVisibility = _viewModel.IsScrollable ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
    }

    /// <remarks>The default black composition background would hide the backdrop behind the transparent window.</remarks>
    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;

        if (HwndSource.FromHwnd(_hwnd)?.CompositionTarget is { } target)
        {
            target.BackgroundColor = Colors.Transparent;
        }

        Backdrop.Apply(_hwnd, _theme.Current.Dark);
        ApplyPlacement();
    }

    /// <remarks>
    /// <para>Moving onto the folder's monitor can raise WM_DPICHANGED synchronously; WPF then picks a size of its own.</para>
    /// <para>The geometry is already in DIP of that monitor, so content and window agree on one size.</para>
    /// <para>Setting Width/Height goes through WPF's DIP→pixel rounding; the exact rectangle is the last word.</para>
    /// </remarks>
    private void ApplyPlacement()
    {
        if (_hwnd == 0 || _closing)
        {
            return;
        }

        _placing = true;
        try
        {
            _ = WindowPlacement.SetBounds(_hwnd, _physicalBounds);

            Width = _viewModel.Geometry.Width;
            Height = _viewModel.Geometry.Height;

            if (!WindowPlacement.SetBounds(_hwnd, _physicalBounds))
            {
                Log.Warning("SetWindowPos failed for panel {Folder} at {Bounds}", _viewModel.FolderName, _physicalBounds);
            }
        }
        finally
        {
            _placing = false;
        }
    }

    /// <remarks>Focus the first visible app so Enter/Space launch it right away; arrows move from there (RNF-08).</remarks>
    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        Scroller.ScrollToVerticalOffset(_viewModel.Geometry.InitialScrollOffset);

        FocusCell(_viewModel.InitialFocus);
    }

    /// <remarks>
    /// <para>RNF-01: from the request reaching the IPC handler to the first rendered frame of the panel.</para>
    /// <para>Only now: extracting icons competes for the CPU with the first frame, which is what RNF-01 measures.</para>
    /// </remarks>
    private void OnContentRendered(object? sender, EventArgs e)
    {
        if (_measured)
        {
            return;
        }

        _measured = true;

        Log.Information(
            "Panel {Folder} rendered {ElapsedMs:F1} ms after the open request",
            _viewModel.FolderName,
            Stopwatch.GetElapsedTime(_requestedAt).TotalMilliseconds);

        _viewModel.StartIconLoading();
    }

    /// <remarks>
    /// <para>Ctrl/Alt/Win combinations stay with the system (Alt+F4, Win+D...); Shift+Tab is handled by WPF's Tab order.</para>
    /// </remarks>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ClosePanel();
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        if (NavigationKeyOf(e.Key) is { } navigation)
        {
            e.Handled = true;
            PanelCell? from = FocusedCell();
            FocusCell(from is null ? _viewModel.InitialFocus : _viewModel.Navigate(from, navigation));
            return;
        }

        if (DigitOf(e.Key) is { } digit && _viewModel.LaunchDigit(digit))
        {
            e.Handled = true;
        }
    }

    private static PanelNavigationKey? NavigationKeyOf(Key key) => key switch
    {
        Key.Left => PanelNavigationKey.Left,
        Key.Right => PanelNavigationKey.Right,
        Key.Up => PanelNavigationKey.Up,
        Key.Down => PanelNavigationKey.Down,
        Key.Home => PanelNavigationKey.Home,
        Key.End => PanelNavigationKey.End,
        Key.PageUp => PanelNavigationKey.PageUp,
        Key.PageDown => PanelNavigationKey.PageDown,
        _ => null,
    };

    private static int? DigitOf(Key key) => key switch
    {
        >= Key.D1 and <= Key.D9 => key - Key.D0,
        >= Key.NumPad1 and <= Key.NumPad9 => key - Key.NumPad0,
        _ => null,
    };

    private PanelCell? FocusedCell() =>
        Keyboard.FocusedElement is FrameworkElement { DataContext: PanelCell cell } element && IsAncestorOf(element) ? cell : null;

    /// <remarks>Scrolls a cell outside the visible rows into view (R7).</remarks>
    private void FocusCell(PanelCell cell)
    {
        if (ItemsHost.ItemContainerGenerator.ContainerFromItem(cell) is not ContentPresenter presenter)
        {
            return;
        }

        presenter.ApplyTemplate();
        if (VisualTreeHelper.GetChildrenCount(presenter) > 0 && VisualTreeHelper.GetChild(presenter, 0) is FrameworkElement button)
        {
            button.Focus();

            button.BringIntoView();
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (_closing)
        {
            return;
        }

        ThemeSnapshot theme = _theme.Current;
        ApplyTheme(theme);
        if (_hwnd != 0)
        {
            Backdrop.Apply(_hwnd, theme.Dark);
        }
    }

    /// <remarks>
    /// <para>Our own drag-out runs a modal OLE loop; whatever it does to activation, the panel must survive it.</para>
    /// <para>Pressing the button outside is either a click (close, RF-07) or the start of a drag from the desktop that
    /// may end on this panel. Which one is only known when the button is released.</para>
    /// </remarks>
    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_closing || _draggingOut)
        {
            return;
        }

        if (MouseButtons.IsPrimaryDown())
        {
            StartDeactivationWatch();
            return;
        }

        ClosePanel();
    }

    /// <remarks>
    /// Polling only while the primary button is held after the panel lost focus, i.e. during one click or drag that
    /// started outside it. It stops on release, so nothing runs at rest (RNF-03); no global hook (ADR 0009).
    /// </remarks>
    private void StartDeactivationWatch()
    {
        if (_deactivationWatch is not null)
        {
            return;
        }

        _deactivationWatchStarted = Stopwatch.GetTimestamp();
        _deactivationWatch = new DispatcherTimer(DeactivationWatchInterval, DispatcherPriority.Input, OnDeactivationWatchTick, Dispatcher);
        _deactivationWatch.Start();
    }

    private void StopDeactivationWatch()
    {
        _deactivationWatch?.Stop();
        _deactivationWatch = null;
    }

    /// <remarks>
    /// After a drop the panel stays open as a drop zone for the next shortcut; it closes from its folder cell, or
    /// with a click on it and then outside (it is not the active window, so a click outside alone cannot be seen).
    /// </remarks>
    private void OnDeactivationWatchTick(object? sender, EventArgs e)
    {
        if (_closing || IsActive)
        {
            StopDeactivationWatch();
            return;
        }

        bool waiting = MouseButtons.IsPrimaryDown() || _externalDragInside;
        if (waiting && Stopwatch.GetElapsedTime(_deactivationWatchStarted) < DeactivationWatchLimit)
        {
            return;
        }

        StopDeactivationWatch();

        if (!_droppedWhileInactive)
        {
            ClosePanel();
        }
    }

    private void OnDragEnterOrOver(object sender, DragEventArgs e)
    {
        bool internalDrag = e.Data.GetDataPresent(InternalItemFormat);
        _externalDragInside = !internalDrag;
        e.Effects = EffectFor(e, internalDrag);
        e.Handled = true;
    }

    /// <remarks>
    /// Always Copy, even for shortcuts that Tukifold will move off the desktop: the effect reported back is what
    /// Explorer acts on, and with Move it may delete the source itself, including on the public desktop (R10).
    /// Tukifold does the move or copy on its own once it has validated the file.
    /// </remarks>
    private static DragDropEffects EffectFor(DragEventArgs e, bool internalDrag)
    {
        if (internalDrag)
        {
            return e.AllowedEffects & DragDropEffects.Move;
        }

        return ShortcutPathsOf(e.Data).Length > 0 ? e.AllowedEffects & DragDropEffects.Copy : DragDropEffects.None;
    }

    /// <remarks>
    /// <para>None: the source must not treat a reorder as the file having left the panel.</para>
    /// <para>After returning: Explorer's drag loop waits for this handler, and moving or copying files must not stall it.</para>
    /// </remarks>
    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        _externalDragInside = false;

        if (e.Data.GetDataPresent(InternalItemFormat))
        {
            e.Effects = DragDropEffects.None;
            Point position = e.GetPosition(ItemsHost);
            if (e.Data.GetData(InternalItemFormat) is string itemId && _viewModel.DropIndexAt(position.X, position.Y) is { } index)
            {
                PanelViewModel viewModel = _viewModel;
                Dispatcher.BeginInvoke(() => viewModel.MoveItem(itemId, index), DispatcherPriority.Normal);
            }

            return;
        }

        string[] paths = ShortcutPathsOf(e.Data);
        if (paths.Length == 0)
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        e.Effects = e.AllowedEffects & DragDropEffects.Copy;
        if (!IsActive)
        {
            _droppedWhileInactive = true;
        }

        PanelViewModel target = _viewModel;
        Dispatcher.BeginInvoke(() => target.AddFiles(paths), DispatcherPriority.Normal);
    }

    /// <remarks>Another process's data object can fail in any way; treat it as nothing we can use.</remarks>
    private static string[] ShortcutPathsOf(IDataObject data)
    {
        try
        {
            return data.GetData(DataFormats.FileDrop) is string[] files
                ? files.Where(static f => !string.IsNullOrWhiteSpace(f) && ShortcutFiles.HasShortcutExtension(f)).ToArray()
                : [];
        }
        catch (Exception ex) when (ex is COMException or ExternalException or InvalidOperationException)
        {
            return [];
        }
    }

    private void OnItemsPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressedCell = CellOf(e.OriginalSource as DependencyObject);
        _pressedAt = e.GetPosition(this);
    }

    private void OnItemsPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedCell is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        Vector delta = e.GetPosition(this) - _pressedAt;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        PanelAppCell cell = _pressedCell;
        _pressedCell = null;
        e.Handled = true;
        StartItemDrag(cell);
    }

    /// <remarks>
    /// Only <see cref="DragDropEffects.Move"/> is offered: with Copy also allowed, Explorer picks Copy when the source
    /// is in another storage provider (Documents in OneDrive) and the shortcut ends up both on the desktop and in the
    /// folder (#13).
    /// <para>Store apps have no file to hand to Explorer: they can be reordered but not dragged out. A temporary .lnk
    /// would be a file Tukifold has to clean up after a drop it cannot observe; "Eliminar carpeta" restores them.</para>
    /// <para>Even on None: Explorer's optimized move moves the file itself and reports None so the source does not delete
    /// it. CompleteDragOut checks the disk, which is the only reliable answer.</para>
    /// <para>Deactivation was ignored during the drag; if the panel is no longer the active window, close it as RF-07 says.</para>
    /// </remarks>
    private void StartItemDrag(PanelAppCell cell)
    {
        PanelViewModel viewModel = _viewModel;
        DataObject data = new();
        data.SetData(InternalItemFormat, cell.Item.Id);
        const DragDropEffects allowed = DragDropEffects.Move;

        string? storedPath = viewModel.DragOutPath(cell.Item);
        if (storedPath is not null)
        {
            data.SetData(DataFormats.FileDrop, new[] { storedPath });
        }

        DragDropEffects result;
        _draggingOut = true;
        try
        {
            result = DragDrop.DoDragDrop(this, data, allowed);
        }
        catch (Exception ex) when (ex is COMException or ExternalException or InvalidOperationException)
        {
            Log.Warning(ex, "Dragging {Item} out of panel {Folder} failed", cell.Item.DisplayName, viewModel.FolderName);
            result = DragDropEffects.None;
        }
        finally
        {
            _draggingOut = false;
        }

        if (storedPath is not null)
        {
            viewModel.DraggedOut(cell.Item, storedPath, result);
        }

        if (!IsActive && !_closing && !MouseButtons.IsPrimaryDown())
        {
            Dispatcher.BeginInvoke(ClosePanel, DispatcherPriority.Background);
        }
    }

    private static PanelAppCell? CellOf(DependencyObject? source)
    {
        for (DependencyObject? current = source; current is not null; current = Parent(current))
        {
            switch (current)
            {
                case FrameworkElement { DataContext: PanelAppCell cell }:
                    return cell;
                case FrameworkElement { DataContext: PanelCell }:
                    return null;
                case FrameworkContentElement { DataContext: PanelAppCell contentCell }:
                    return contentCell;
            }
        }

        return null;

        static DependencyObject? Parent(DependencyObject node) =>
            node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
    }

    /// <remarks>
    /// <para>Contrast themes: only the user's system colors, opaque, and no accent (Windows' own rule for them).</para>
    /// <para>Neutral hover and pressed fills like Windows 11 lists; the accent marks the focused cell (focus and selection).
    /// The tint sits on top of Acrylic and also keeps text readable if the backdrop is unavailable.</para>
    /// </remarks>
    private void ApplyTheme(ThemeSnapshot theme)
    {
        if (theme.HighContrast)
        {
            SetBrush("Panel.TintBrush", SystemColors.WindowColor);
            SetBrush("Panel.ForegroundBrush", SystemColors.WindowTextColor);
            SetBrush("Panel.HoverBrush", Colors.Transparent);
            SetBrush("Panel.PressedBrush", Colors.Transparent);
            SetBrush("Panel.FocusBrush", SystemColors.HighlightColor);
            SetBrush("Panel.SelectionBrush", Colors.Transparent);
            SetBrush("Panel.PlaceholderBrush", Colors.Transparent);
            SetBrush("Panel.ScrollThumbBrush", SystemColors.WindowTextColor);
            return;
        }

        bool dark = theme.Dark;

        SetBrush("Panel.TintBrush", dark ? Color.FromArgb(0x40, 0x20, 0x20, 0x20) : Color.FromArgb(0x40, 0xF3, 0xF3, 0xF3));
        SetBrush("Panel.ForegroundBrush", dark ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A));
        SetBrush("Panel.HoverBrush", dark ? Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0x00, 0x00, 0x00));
        SetBrush("Panel.PressedBrush", dark ? Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x24, 0x00, 0x00, 0x00));
        SetBrush("Panel.FocusBrush", ThemeSnapshot.ToColor(theme.Palette.Focus));
        SetBrush("Panel.SelectionBrush", ThemeSnapshot.ToColor(theme.Palette.Selection));
        SetBrush("Panel.PlaceholderBrush", dark ? Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x1F, 0x00, 0x00, 0x00));
        SetBrush("Panel.ScrollThumbBrush", ThemeSnapshot.ToColor(theme.Palette.ScrollThumb));
    }

    private void SetBrush(string key, Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        Resources[key] = brush;
    }
}
