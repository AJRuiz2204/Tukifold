using System.Text;
using System.Text.Json;
using Tukifold.Core.Models;

namespace Tukifold.Core.Persistence;

public enum FolderStoreStatus
{
    Loaded,
    Missing,
    Corrupt,
    NewerSchema,
    Invalid,
}

/// <summary>
/// Outcome of <see cref="FolderStore.Load"/>. On anything but <see cref="FolderStoreStatus.Loaded"/> or
/// <see cref="FolderStoreStatus.Missing"/>, the caller must not save over the file without keeping a copy:
/// it may hold the user's only list of moved shortcuts (ADR 0008).
/// </summary>
public sealed record FolderStoreLoadResult(FolderStoreStatus Status, FolderDocument Document, IReadOnlyList<string> Problems)
{
    public bool CanSaveOver => Status is FolderStoreStatus.Loaded or FolderStoreStatus.Missing;
}

/// <summary>Reads and writes <c>folders.json</c>. Never throws for bad file content; reports it instead.</summary>
public sealed class FolderStore
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public FolderStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    public string FilePath { get; }

    public static string Serialize(FolderDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return JsonSerializer.Serialize(document, StorageJsonContext.Default.FolderDocument);
    }

    /// <remarks>A hand-written file may omit the field; normalize so the next save writes it.</remarks>
    public static FolderStoreLoadResult Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            int version = Migrations.ReadSchemaVersion(json);
            if (version > FolderDocument.CurrentSchemaVersion)
            {
                return new(FolderStoreStatus.NewerSchema, FolderDocument.Empty, [$"schemaVersion {version} is newer than {FolderDocument.CurrentSchemaVersion}"]);
            }

            if (!Migrations.IsSupported(version))
            {
                return new(FolderStoreStatus.Invalid, FolderDocument.Empty, [$"schemaVersion {version} is not supported"]);
            }

            FolderDocument? document = JsonSerializer.Deserialize(json, StorageJsonContext.Default.FolderDocument);
            if (document is null)
            {
                return new(FolderStoreStatus.Corrupt, FolderDocument.Empty, ["document is null"]);
            }

            document = document with { SchemaVersion = FolderDocument.CurrentSchemaVersion };

            IReadOnlyList<string> problems = FolderDocumentValidator.Validate(document);
            return problems.Count == 0
                ? new(FolderStoreStatus.Loaded, document, [])
                : new(FolderStoreStatus.Invalid, FolderDocument.Empty, problems);
        }
        catch (JsonException ex)
        {
            return new(FolderStoreStatus.Corrupt, FolderDocument.Empty, [ex.Message]);
        }
    }

    public FolderStoreLoadResult Load()
    {
        if (!File.Exists(FilePath))
        {
            return new(FolderStoreStatus.Missing, FolderDocument.Empty, []);
        }

        return Parse(File.ReadAllText(FilePath, Encoding.UTF8));
    }

    /// <summary>Writes to a temp file next to the target and swaps it in, so a crash never leaves half a file.</summary>
    public void Save(FolderDocument document)
    {
        IReadOnlyList<string> problems = FolderDocumentValidator.Validate(document);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException($"Refusing to save an invalid folder document: {string.Join("; ", problems)}");
        }

        string? directory = Path.GetDirectoryName(Path.GetFullPath(FilePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = FilePath + ".tmp";
        using (FileStream stream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (StreamWriter writer = new(stream, Utf8NoBom))
        {
            writer.Write(Serialize(document));
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

        File.Move(tempPath, FilePath, overwrite: true);
    }

    /// <summary>Moves an unreadable file aside so it is kept for the user, and returns where it went.</summary>
    public string Quarantine(DateTimeOffset now)
    {
        string target = $"{FilePath}.corrupt-{now.UtcDateTime:yyyyMMddHHmmss}";
        File.Move(FilePath, target, overwrite: false);
        return target;
    }
}
