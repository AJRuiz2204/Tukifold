using System.Text.Json.Serialization;

namespace Tukifold.Core.Models;

public enum LayoutMode
{
    [JsonStringEnumMemberName("auto")] Auto,
    [JsonStringEnumMemberName("fixed")] Fixed,
}

/// <summary>
/// Panel size of a folder. In <see cref="LayoutMode.Auto"/> the size comes from the item count and
/// <see cref="Columns"/>/<see cref="Rows"/> are ignored; in <see cref="LayoutMode.Fixed"/> they are the panel size.
/// </summary>
public sealed record LayoutSpec
{
    public const int MaxFixedColumns = 12;
    public const int MaxFixedRows = 12;

    public static LayoutSpec Default => new();

    public LayoutMode Mode { get; set; } = LayoutMode.Auto;
    public int Columns { get; set; } = 5;
    public int Rows { get; set; } = 3;
}
