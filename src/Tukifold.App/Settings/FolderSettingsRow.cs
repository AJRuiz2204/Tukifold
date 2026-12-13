using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tukifold.Core.Layout;
using Tukifold.Core.Models;

namespace Tukifold.App.Settings;

/// <summary>One folder in the "Carpetas" section: name, app count, rename/delete and its panel size.</summary>
public sealed partial class FolderSettingsRow : ObservableObject
{
    private readonly Action<Guid, LayoutSpec> _saveLayout;
    private readonly Action<Guid> _rename;
    private readonly Action<Guid> _delete;
    private bool _updating;

    internal FolderSettingsRow(Folder folder, Action<Guid, LayoutSpec> saveLayout, Action<Guid> rename, Action<Guid> delete)
    {
        Id = folder.Id;
        _saveLayout = saveLayout;
        _rename = rename;
        _delete = delete;
        Update(folder);
    }

    public Guid Id { get; }

    public static double MaxColumns => LayoutSpec.MaxFixedColumns;

    public static double MaxRows => LayoutSpec.MaxFixedRows;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    /// <summary>"Fijo": the panel always has <see cref="Columns"/> × <see cref="Rows"/> cells; otherwise it sizes itself.</summary>
    [ObservableProperty]
    public partial bool IsFixed { get; set; }

    [ObservableProperty]
    public partial double? Columns { get; set; }

    [ObservableProperty]
    public partial double? Rows { get; set; }

    internal void Update(Folder folder)
    {
        _updating = true;
        try
        {
            Name = folder.Name;
            Summary = folder.Items.Count switch
            {
                0 => "Sin apps",
                1 => "1 app",
                int n => string.Create(CultureInfo.InvariantCulture, $"{n} apps"),
            } + (folder.Layout.Mode == LayoutMode.Auto
                ? string.Create(CultureInfo.InvariantCulture, $" · tamaño automático (hasta {PanelLayoutCalculator.AutoMaxColumns}×{PanelLayoutCalculator.AutoMaxRows})")
                : string.Create(CultureInfo.InvariantCulture, $" · {folder.Layout.Columns}×{folder.Layout.Rows} fijo"));
            IsFixed = folder.Layout.Mode == LayoutMode.Fixed;
            Columns = folder.Layout.Columns;
            Rows = folder.Layout.Rows;
        }
        finally
        {
            _updating = false;
        }
    }

    partial void OnIsFixedChanged(bool value) => Save();

    partial void OnColumnsChanged(double? value) => Save();

    partial void OnRowsChanged(double? value) => Save();

    [RelayCommand]
    private void Rename() => _rename(Id);

    [RelayCommand]
    private void Delete() => _delete(Id);

    /// <remarks>
    /// A box being cleared while typing is not a size yet; the last valid one stays until a number is entered.
    /// </remarks>
    private void Save()
    {
        if (_updating || Columns is not { } columns || Rows is not { } rows)
        {
            return;
        }

        _saveLayout(Id, new LayoutSpec
        {
            Mode = IsFixed ? LayoutMode.Fixed : LayoutMode.Auto,
            Columns = Math.Clamp((int)Math.Round(columns), 1, LayoutSpec.MaxFixedColumns),
            Rows = Math.Clamp((int)Math.Round(rows), 1, LayoutSpec.MaxFixedRows),
        });
    }
}
