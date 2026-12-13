using Tukifold.Core.Models;
using Tukifold.Core.Persistence;

namespace Tukifold.Core.Tests;

public sealed class FolderStoreTests : IDisposable
{
    /// <remarks>Same sample as docs/ARCHITECTURE.md, so the documented format and the code cannot drift apart.</remarks>
    private const string ArchitectureSample = """
        {
          "schemaVersion": 1,
          "folders": [
            {
              "id": "8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f",
              "name": "Juegos",
              "shortcutFile": "Juegos.lnk",
              "storageDirectory": "Juegos",
              "layout": { "mode": "auto", "columns": 5, "rows": 3 },
              "items": [
                { "id": "a1", "kind": "win32", "displayName": "Steam", "storedPath": "Steam.lnk" },
                { "id": "a2", "kind": "packaged", "displayName": "Xbox", "aumid": "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App" }
              ]
            }
          ],
          "settings": { "openMode": "doubleClick", "startWithWindows": true, "theme": "system" }
        }
        """;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tukifold-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 1, "folders": [null] }""")]
    [InlineData("""{ "schemaVersion": 1, "folders": [{ "id": "8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f", "name": "A", "shortcutFile": "A.lnk", "items": [null] }] }""")]
    public void NullListElements_AreInvalidNotACrash(string json)
    {
        Assert.Equal(FolderStoreStatus.Invalid, FolderStore.Parse(json).Status);
    }

    [Fact]
    public void ArchitectureSample_Loads()
    {
        FolderStoreLoadResult result = FolderStore.Parse(ArchitectureSample);

        Assert.Equal(FolderStoreStatus.Loaded, result.Status);
        Folder folder = Assert.Single(result.Document.Folders);
        Assert.Equal("Juegos", folder.Name);
        Assert.Equal("Juegos", folder.StorageDirectory);
        Assert.Equal(LayoutMode.Auto, folder.Layout.Mode);
        Assert.Equal(FolderItemKind.Win32, folder.Items[0].Kind);
        Assert.Equal(FolderItemKind.Packaged, folder.Items[1].Kind);
        Assert.Equal("Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App", folder.Items[1].Aumid);
        Assert.Equal(ThemePreference.System, result.Document.Settings.Theme);
        Assert.Same(folder, result.Document.FindFolder(folder.Id));
    }

    [Fact]
    public void Serialize_UsesTheDocumentedNames()
    {
        FolderDocument document = FolderStore.Parse(ArchitectureSample).Document;

        string json = FolderStore.Serialize(document);

        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"kind\": \"win32\"", json);
        Assert.Contains("\"kind\": \"packaged\"", json);
        Assert.Contains("\"openMode\": \"doubleClick\"", json);
        Assert.DoesNotContain("\"aumid\": null", json);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        FolderStore store = new(Path.Combine(_directory, "nested", "folders.json"));
        FolderDocument document = FolderStore.Parse(ArchitectureSample).Document;

        store.Save(document);
        FolderStoreLoadResult loaded = store.Load();

        Assert.Equal(FolderStoreStatus.Loaded, loaded.Status);
        Assert.Equal(FolderStore.Serialize(document), FolderStore.Serialize(loaded.Document));
        Assert.False(File.Exists(store.FilePath + ".tmp"));
    }

    [Fact]
    public void MissingFile_IsEmptyAndSafeToSave()
    {
        FolderStoreLoadResult result = new FolderStore(Path.Combine(_directory, "folders.json")).Load();

        Assert.Equal(FolderStoreStatus.Missing, result.Status);
        Assert.Empty(result.Document.Folders);
        Assert.True(result.CanSaveOver);
    }

    [Fact]
    public void HandWrittenFileWithoutVersionOrOptionalFields_Loads()
    {
        const string json = """
            {
              // comments and trailing commas are fine in a hand-written file
              "folders": [
                { "id": "8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f", "name": "Dev", "shortcutFile": "Dev.lnk", },
              ],
            }
            """;

        FolderStoreLoadResult result = FolderStore.Parse(json);

        Assert.Equal(FolderStoreStatus.Loaded, result.Status);
        Assert.Equal(FolderDocument.CurrentSchemaVersion, result.Document.SchemaVersion);
        Assert.Equal(LayoutMode.Auto, result.Document.Folders[0].Layout.Mode);
        Assert.True(result.Document.Settings.StartWithWindows);
    }

    /// <remarks>Regression: the source generator used to overwrite init-only defaults with null/0/false.</remarks>
    [Fact]
    public void PartialObjects_KeepDefaultsForMissingMembers()
    {
        const string json = """
            {
              "folders": [
                { "id": "8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f", "name": "Dev", "shortcutFile": "Dev.lnk", "layout": { "mode": "fixed", "columns": 3 } }
              ],
              "settings": { "theme": "dark" }
            }
            """;

        FolderStoreLoadResult result = FolderStore.Parse(json);

        Assert.Equal(FolderStoreStatus.Loaded, result.Status);
        Assert.Equal(3, result.Document.Folders[0].Layout.Rows);
        Assert.Empty(result.Document.Folders[0].Items);
        Assert.True(result.Document.Settings.StartWithWindows);
        Assert.Equal(ThemePreference.Dark, result.Document.Settings.Theme);
    }

    [Fact]
    public void SharedDefaults_AreNotShared()
    {
        Assert.NotSame(LayoutSpec.Default, LayoutSpec.Default);
        Assert.NotSame(FolderDocument.Empty, FolderDocument.Empty);
    }

    [Fact]
    public void NewerSchema_IsNotOverwritable()
    {
        FolderStoreLoadResult result = FolderStore.Parse("""{ "schemaVersion": 2, "folders": [] }""");

        Assert.Equal(FolderStoreStatus.NewerSchema, result.Status);
        Assert.False(result.CanSaveOver);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("""{ "schemaVersion": "one" }""")]
    [InlineData("""{ "folders": [ { "name": "No id" } ] }""")]
    [InlineData("""{ "folders": [ { "id": "8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f", "name": "X", "shortcutFile": "X.lnk", "layout": { "mode": "diagonal" } } ] }""")]
    public void BrokenJson_IsCorrupt_NotAnException(string json)
    {
        FolderStoreLoadResult result = FolderStore.Parse(json);

        Assert.Equal(FolderStoreStatus.Corrupt, result.Status);
        Assert.False(result.CanSaveOver);
        Assert.NotEmpty(result.Problems);
    }

    [Fact]
    public void Quarantine_KeepsTheFileUnderANewName()
    {
        FolderStore store = new(Path.Combine(_directory, "folders.json"));
        Directory.CreateDirectory(_directory);
        File.WriteAllText(store.FilePath, "{ broken");

        string moved = store.Quarantine(new DateTimeOffset(2026, 11, 6, 7, 30, 0, TimeSpan.Zero));

        Assert.EndsWith("folders.json.corrupt-20261106073000", moved);
        Assert.Equal("{ broken", File.ReadAllText(moved));
        Assert.False(File.Exists(store.FilePath));
    }

    [Fact]
    public void Save_RefusesInvalidDocuments()
    {
        FolderStore store = new(Path.Combine(_directory, "folders.json"));
        FolderDocument invalid = new() { Folders = [new Folder { Id = Guid.Empty, Name = "", ShortcutFile = "x.lnk" }] };

        Assert.Throws<InvalidOperationException>(() => store.Save(invalid));
        Assert.False(File.Exists(store.FilePath));
    }
}
