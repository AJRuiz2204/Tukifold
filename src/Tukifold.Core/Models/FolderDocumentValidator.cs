namespace Tukifold.Core.Models;

/// <summary>Semantic checks that JSON deserialization cannot express.</summary>
public static class FolderDocumentValidator
{
    /// <remarks>
    /// <para>RespectNullableAnnotations covers properties, not list elements: "folders": [null] reaches here.</para>
    /// <para>A path here would put moved shortcuts (and what a click launches) outside Documents\&lt;App&gt;.</para>
    /// </remarks>
    public static IReadOnlyList<string> Validate(FolderDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        List<string> problems = new();
        HashSet<Guid> folderIds = new();

        foreach (Folder? folder in document.Folders)
        {
            if (folder is null)
            {
                problems.Add("folders: contains null");
                continue;
            }

            string where = $"folder {folder.Id}";

            if (folder.Id == Guid.Empty)
            {
                problems.Add($"{where}: id is empty");
            }
            else if (!folderIds.Add(folder.Id))
            {
                problems.Add($"{where}: duplicate id");
            }

            if (string.IsNullOrWhiteSpace(folder.Name))
            {
                problems.Add($"{where}: name is empty");
            }

            if (!IsPlainFileName(folder.ShortcutFile))
            {
                problems.Add($"{where}: shortcutFile must be a file name without directories");
            }

            if (folder.StorageDirectory is not null && !IsPlainFileName(folder.StorageDirectory))
            {
                problems.Add($"{where}: storageDirectory must be a directory name without separators");
            }

            if (folder.Layout.Mode == LayoutMode.Fixed &&
                (folder.Layout.Columns is < 1 or > LayoutSpec.MaxFixedColumns ||
                 folder.Layout.Rows is < 1 or > LayoutSpec.MaxFixedRows))
            {
                problems.Add($"{where}: fixed layout must be between 1x1 and {LayoutSpec.MaxFixedColumns}x{LayoutSpec.MaxFixedRows}");
            }

            ValidateItems(folder, where, problems);
        }

        return problems;
    }

    /// <remarks>A stored path with directories would let a tampered folders.json launch anything on disk.</remarks>
    private static void ValidateItems(Folder folder, string where, List<string> problems)
    {
        HashSet<string> itemIds = new(StringComparer.Ordinal);

        foreach (FolderItem? item in folder.Items)
        {
            if (item is null)
            {
                problems.Add($"{where}: items contains null");
                continue;
            }

            string itemWhere = $"{where}, item '{item.Id}'";

            if (string.IsNullOrWhiteSpace(item.Id))
            {
                problems.Add($"{where}: item id is empty");
            }
            else if (!itemIds.Add(item.Id))
            {
                problems.Add($"{itemWhere}: duplicate id");
            }

            switch (item.Kind)
            {
                case FolderItemKind.Win32 when !IsPlainFileName(item.StoredPath):
                    problems.Add($"{itemWhere}: win32 item needs storedPath as a plain file name");
                    break;
                case FolderItemKind.Win32 when !ShortcutFiles.HasShortcutExtension(item.StoredPath!):
                    problems.Add($"{itemWhere}: storedPath must be a .lnk or .url file");
                    break;
                case FolderItemKind.Packaged when string.IsNullOrWhiteSpace(item.Aumid) || !item.Aumid.Contains('!', StringComparison.Ordinal):
                    problems.Add($"{itemWhere}: packaged item needs an AUMID like 'PackageFamilyName!AppId'");
                    break;
            }
        }
    }

    private static bool IsPlainFileName(string? name) =>
        !string.IsNullOrWhiteSpace(name) &&
        name is not "." and not ".." &&
        name.IndexOfAny(['\\', '/', ':']) < 0 &&
        !ShortcutFiles.ContainsForbiddenCharacters(name);
}
