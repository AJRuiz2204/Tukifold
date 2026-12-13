using System.Globalization;
using Tukifold.Core.Models;

namespace Tukifold.Core.Persistence;

/// <summary>What importing a configuration file would do, worked out before anything is written (RF-14).</summary>
/// <param name="Status">How the file parsed; only <see cref="FolderStoreStatus.Loaded"/> can be imported.</param>
/// <param name="Document">The document to save; <see cref="FolderDocument.Empty"/> unless it can be imported.</param>
/// <param name="Problems">Why it cannot be imported, for the log and the message to the user.</param>
/// <param name="DroppedFolders">Names of current folders the file does not have: Tukifold forgets them, but their moved shortcuts stay in Documents (ADR 0008).</param>
public sealed record ImportPlan(
    FolderStoreStatus Status,
    FolderDocument Document,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> DroppedFolders)
{
    public bool CanImport => Status == FolderStoreStatus.Loaded;

    public int FolderCount => Document.Folders.Count;

    public int ItemCount => Document.Folders.Sum(f => f.Items.Count);
}

/// <summary>Export and import of <c>folders.json</c> (RF-14). Never overwrites the current file without a backup.</summary>
public static class ConfigurationTransfer
{
    /// <summary>Far above any real configuration; a bigger file is not one of ours and is not read into memory.</summary>
    public const long MaxImportBytes = 4 * 1024 * 1024;

    /// <summary>The document as JSON, refusing an invalid one so an export can always be imported back.</summary>
    /// <exception cref="InvalidOperationException">The document does not pass <see cref="FolderDocumentValidator"/>.</exception>
    public static string Export(FolderDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        IReadOnlyList<string> problems = FolderDocumentValidator.Validate(document);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"Refusing to export an invalid folder document: {string.Join("; ", problems)}");
        }

        return FolderStore.Serialize(document);
    }

    /// <summary>Parses and validates an imported file with the same rules as loading <c>folders.json</c>.</summary>
    public static ImportPlan PlanImport(string json, FolderDocument current)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(current);

        if (string.IsNullOrWhiteSpace(json))
        {
            return new ImportPlan(FolderStoreStatus.Corrupt, FolderDocument.Empty, ["the file is empty"], []);
        }

        FolderStoreLoadResult parsed = FolderStore.Parse(json);
        if (parsed.Status != FolderStoreStatus.Loaded)
        {
            return new ImportPlan(parsed.Status, FolderDocument.Empty, parsed.Problems, []);
        }

        string[] dropped = current.Folders
            .Where(folder => parsed.Document.FindFolder(folder.Id) is null)
            .Select(folder => folder.Name)
            .ToArray();
        return new ImportPlan(FolderStoreStatus.Loaded, parsed.Document, [], dropped);
    }

    /// <summary>Where the current file is copied before an import replaces it; next to it, stamped to the second (UTC).</summary>
    public static string BackupPath(string foldersFile, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(foldersFile);
        return $"{foldersFile}.backup-{now.UtcDateTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}";
    }
}
