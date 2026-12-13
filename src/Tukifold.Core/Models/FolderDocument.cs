namespace Tukifold.Core.Models;

/// <summary>Root of <c>folders.json</c>.</summary>
/// <remarks>
/// Optional members use <c>set</c> instead of <c>init</c> across the model: the System.Text.Json source generator
/// assigns every init-only property, so a member missing from a hand-written file would get <c>null</c>/<c>0</c>
/// instead of its default.
/// </remarks>
public sealed record FolderDocument
{
    public const int CurrentSchemaVersion = 1;

    public static FolderDocument Empty => new();

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public IReadOnlyList<Folder> Folders { get; set; } = [];
    public AppSettings Settings { get; set; } = new();

    public Folder? FindFolder(Guid id)
    {
        foreach (Folder folder in Folders)
        {
            if (folder.Id == id)
            {
                return folder;
            }
        }

        return null;
    }
}
