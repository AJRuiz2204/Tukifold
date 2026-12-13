using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tukifold.Core.Layout;
using Tukifold.Core.Models;
using Serilog;

namespace Tukifold.App.Panel;

/// <summary>What a panel can ask of the folder service. Every call runs on the UI thread.</summary>
/// <param name="Launch">Starts an app (RF-06); <see langword="false"/> if Windows could not.</param>
/// <param name="AddFiles">Shortcuts dropped on the open panel (RF-08, alternative to R3).</param>
/// <param name="MoveItem">Reorder: the item and the index it should end up at (RF-10).</param>
/// <param name="DragOutPath">Full path of the stored file to offer when dragging out (RF-09), or <see langword="null"/> if the item cannot leave the panel.</param>
/// <param name="DraggedOut">A drag of the stored file ended with this effect, as reported by the drop target.</param>
/// <param name="LoadIcons">Starts loading the real icons of these cells in the background; cancelled with the token.</param>
internal sealed record PanelActions(
    Func<FolderItem, bool> Launch,
    Action<IReadOnlyList<string>> AddFiles,
    Action<FolderItem, int> MoveItem,
    Func<FolderItem, string?> DragOutPath,
    Action<FolderItem, string, DragDropEffects> DraggedOut,
    Action<IReadOnlyList<PanelAppCell>, CancellationToken> LoadIcons);

/// <summary>One open panel: the folder cell plus its apps, placed on the grid computed by <see cref="PanelLayoutCalculator"/>.</summary>
public sealed partial class PanelViewModel : ObservableObject
{
    private readonly PanelActions _actions;
    private readonly PanelLayout _layout;
    private readonly int _shownCount;
    private CancellationTokenSource? _iconLoading;

    /// <remarks>Apps first, so Tab starts on the first app and the folder cell comes last.</remarks>
    internal PanelViewModel(Folder folder, PanelLayout layout, PanelGeometry geometry, PanelActions actions)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(actions);

        _actions = actions;
        _layout = layout;
        FolderId = folder.Id;
        FolderName = folder.Name;
        Geometry = geometry;
        IsScrollable = layout.IsScrollable;
        OpeningOrigin = PanelOpening.Origin(layout);

        int count = Math.Min(folder.Items.Count, layout.ItemCapacity);
        if (count < folder.Items.Count)
        {
            Log.Warning("Folder {Folder} shows {Shown} of {Total} items", folder.Name, count, folder.Items.Count);
        }

        _shownCount = count;

        List<PanelCell> cells = new(count + 1);
        for (int i = 0; i < count; i++)
        {
            (int column, int row) = layout.GetItemCell(i);
            cells.Add(new PanelAppCell(folder.Items[i], i, count, column * geometry.CellWidth, row * geometry.CellHeight, geometry, LaunchItem));
        }

        cells.Add(new PanelFolderCell(
            folder.Name,
            layout.AnchorColumn * geometry.CellWidth,
            layout.AnchorRow * geometry.CellHeight,
            geometry,
            RequestClose));
        Cells = cells;
        Apps = cells.OfType<PanelAppCell>().ToArray();
        FolderCell = (PanelFolderCell)cells[^1];
        HelpText = count == 0
            ? "Carpeta vacía. Arrastra accesos directos aquí para agregarlos. Esc cierra."
            : $"Carpeta con {Plural.Of(count, "app", "apps")}. Flechas para moverse, Enter para abrir, 1 a 9 abren la app en esa posición, Esc cierra.";
    }

    /// <summary>Raised when the panel should close: after a launch or a click on the folder cell (RF-06).</summary>
    public event EventHandler? CloseRequested;

    public Guid FolderId { get; }

    public string FolderName { get; }

    public PanelGeometry Geometry { get; }

    public bool IsScrollable { get; }

    public IReadOnlyList<PanelCell> Cells { get; }

    /// <summary>The app cells, in <c>Items</c> order; index = navigation position.</summary>
    public IReadOnlyList<PanelAppCell> Apps { get; }

    public PanelFolderCell FolderCell { get; }

    /// <summary>Screen reader help for the panel window (RNF-08).</summary>
    public string HelpText { get; }

    /// <summary>Where the opening animation grows from, relative to the visible panel.</summary>
    public (double X, double Y) OpeningOrigin { get; }

    /// <summary>
    /// The cell focused when the panel opens: the first app in the rows shown at the initial scroll (a panel that grows
    /// up opens scrolled to the folder's row), else the folder cell. Focusing a cell out of view would scroll it away.
    /// </summary>
    internal PanelCell InitialFocus
    {
        get
        {
            double top = Geometry.InitialScrollOffset - (Geometry.CellHeight / 2);
            double bottom = Geometry.InitialScrollOffset + Geometry.Height - (Geometry.CellHeight / 2);
            foreach (PanelAppCell app in Apps)
            {
                if (app.Top >= top && app.Top < bottom)
                {
                    return app;
                }
            }

            return FolderCell;
        }
    }

    /// <summary>Navigation position of a cell: its app index, or <see cref="PanelNavigation.Anchor"/>.</summary>
    internal static int PositionOf(PanelCell cell) => cell is PanelAppCell app ? app.Index : PanelNavigation.Anchor;

    internal PanelCell CellAt(int position) =>
        position >= 0 && position < Apps.Count ? Apps[position] : FolderCell;

    /// <summary>Where an arrow, Home/End or PageUp/PageDown key moves the focus from <paramref name="from"/> (RNF-08).</summary>
    internal PanelCell Navigate(PanelCell from, PanelNavigationKey key) =>
        CellAt(PanelNavigation.Move(_layout, _shownCount, PositionOf(from), key));

    /// <summary>Launches the app for digit key 1–9 (RF-16). <see langword="false"/> if there is no app in that position.</summary>
    internal bool LaunchDigit(int digit)
    {
        if (PanelNavigation.ItemForDigit(digit, _shownCount) is not { } index)
        {
            return false;
        }

        LaunchItem(Apps[index]);
        return true;
    }

    /// <summary>
    /// The cell to focus after this content replaces the panel's previous one, where <paramref name="focused"/> had the focus: the same app if it is still shown,
    /// otherwise the same position, so a refresh does not throw keyboard users back to the first app.
    /// </summary>
    internal PanelCell FocusTargetAfter(PanelCell? focused)
    {
        switch (focused)
        {
            case PanelFolderCell:
                return FolderCell;
            case PanelAppCell app:
                foreach (PanelAppCell candidate in Apps)
                {
                    if (string.Equals(candidate.Item.Id, app.Item.Id, StringComparison.Ordinal))
                    {
                        return candidate;
                    }
                }

                return Apps.Count > 0 ? Apps[Math.Min(app.Index, Apps.Count - 1)] : FolderCell;
            default:
                return Apps.Count > 0 ? Apps[0] : FolderCell;
        }
    }

    /// <summary>
    /// Loads the real app icons after the first frame (the initials are placeholders until then). Icons already in
    /// the cache were set when the cells were built, so only the missing ones are requested.
    /// </summary>
    internal void StartIconLoading()
    {
        if (_iconLoading is not null)
        {
            return;
        }

        PanelAppCell[] missing = Apps.Where(static app => app.Icon is null).ToArray();
        if (missing.Length == 0)
        {
            return;
        }

        _iconLoading = new CancellationTokenSource();
        _actions.LoadIcons(missing, _iconLoading.Token);
    }

    /// <summary>The window closed or swapped this content out: stop loading icons nobody will see.</summary>
    internal void Detach()
    {
        _iconLoading?.Cancel();
        _iconLoading?.Dispose();
        _iconLoading = null;
    }

    /// <summary>Index in the folder's items for a drop at this point of the content (DIP, scroll included), or <see langword="null"/>.</summary>
    internal int? DropIndexAt(double x, double y) =>
        PanelReorder.CellAt(_layout, x, y, Geometry.CellWidth, Geometry.CellHeight) is { } cell
            ? PanelReorder.TargetIndex(_layout, cell.Column, cell.Row, _shownCount)
            : null;

    internal void AddFiles(IReadOnlyList<string> paths) => _actions.AddFiles(paths);

    internal void MoveItem(string itemId, int index)
    {
        foreach (PanelCell cell in Cells)
        {
            if (cell is PanelAppCell app && string.Equals(app.Item.Id, itemId, StringComparison.Ordinal))
            {
                _actions.MoveItem(app.Item, index);
                return;
            }
        }
    }

    internal string? DragOutPath(FolderItem item) => _actions.DragOutPath(item);

    internal void DraggedOut(FolderItem item, string storedPath, DragDropEffects effect) => _actions.DraggedOut(item, storedPath, effect);

    /// <remarks>A failure is logged and shown to the user by the folder service; the panel closes either way (RF-06).</remarks>
    private void LaunchItem(PanelAppCell cell)
    {
        if (!_actions.Launch(cell.Item))
        {
            Log.Debug("Launch of {Item} did not start", cell.Item.DisplayName);
        }

        RequestClose();
    }

    private void RequestClose() => CloseRequested?.Invoke(this, EventArgs.Empty);
}

/// <summary>A grid cell of the panel, in DIP relative to the top of the scrollable content.</summary>
public abstract class PanelCell : ObservableObject
{
    private protected PanelCell(double left, double top, PanelGeometry geometry)
    {
        Left = left;
        Top = top;
        Width = geometry.CellWidth;
        Height = geometry.CellHeight;
    }

    public double Left { get; }

    public double Top { get; }

    public double Width { get; }

    public double Height { get; }
}

public sealed partial class PanelAppCell : PanelCell
{
    private readonly Action<PanelAppCell> _launch;

    internal PanelAppCell(FolderItem item, int index, int count, double left, double top, PanelGeometry geometry, Action<PanelAppCell> launch)
        : base(left, top, geometry)
    {
        Item = item;
        Index = index;
        _launch = launch;
        Initial = InitialOf(item.DisplayName);
        PositionInSet = index + 1;
        SizeOfSet = count;
        HelpText = string.Create(CultureInfo.InvariantCulture, $"{item.DisplayName}, {index + 1} de {count}");
    }

    public FolderItem Item { get; }

    /// <summary>Position in <c>Items</c>, 0-based; digit key <c>Index + 1</c> launches it (RF-16).</summary>
    public int Index { get; }

    public string DisplayName => Item.DisplayName;

    /// <summary>Placeholder shown until <see cref="Icon"/> arrives, and for apps whose icon cannot be read.</summary>
    public string Initial { get; }

    /// <summary>The app's real icon, loaded in the background after the panel is on screen; <see langword="null"/> until then.</summary>
    [ObservableProperty]
    public partial ImageSource? Icon { get; set; }

    /// <summary>1-based, for UI Automation (RNF-08).</summary>
    public int PositionInSet { get; }

    public int SizeOfSet { get; }

    /// <summary>"Steam, 1 de 7": what a screen reader adds after the name (RNF-08).</summary>
    public string HelpText { get; }

    [RelayCommand]
    private void Launch() => _launch(this);

    /// <remarks>A whole text element, so an emoji or accented letter is not cut in half.</remarks>
    private static string InitialOf(string name)
    {
        string trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            return "?";
        }

        return trimmed[..StringInfo.GetNextTextElementLength(trimmed)].ToUpperInvariant();
    }
}

/// <summary>The folder's own cell (ADR 0007): it stays under the cursor, and clicking it closes the panel.</summary>
public sealed partial class PanelFolderCell : PanelCell
{
    private readonly Action _close;

    internal PanelFolderCell(string name, double left, double top, PanelGeometry geometry, Action close)
        : base(left, top, geometry)
    {
        Name = name;
        _close = close;
    }

    public string Name { get; }

    [RelayCommand]
    private void Close() => _close();
}
