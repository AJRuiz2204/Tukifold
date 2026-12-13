namespace Tukifold.Core.Models;

/// <summary>A desktop folder. Identified by <see cref="Id"/>, which travels in the <c>.lnk</c> arguments (R12).</summary>
public sealed record Folder
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Last known file name of the folder's <c>.lnk</c> on the desktop. May go stale if the user renames it.</summary>
    public required string ShortcutFile { get; init; }

    /// <summary>
    /// Directory name of the folder's moved shortcuts under <c>Documents\&lt;App&gt;</c> (ADR 0008). Set by the App when it
    /// creates or renames a folder; <see langword="null"/> in hand-written files, which fall back to the name
    /// (<see cref="StorageFolderName.Of"/>).
    /// </summary>
    public string? StorageDirectory { get; set; }

    public LayoutSpec Layout { get; set; } = LayoutSpec.Default;
    public IReadOnlyList<FolderItem> Items { get; set; } = [];
}
