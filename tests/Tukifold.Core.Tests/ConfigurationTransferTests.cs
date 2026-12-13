using Tukifold.Core.Models;
using Tukifold.Core.Persistence;

namespace Tukifold.Core.Tests;

public sealed class ConfigurationTransferTests
{
    private static readonly Folder Games = new()
    {
        Id = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f"),
        Name = "Juegos",
        ShortcutFile = "Juegos.lnk",
        StorageDirectory = "Juegos",
        Items =
        [
            new FolderItem { Id = "a1", Kind = FolderItemKind.Win32, DisplayName = "Steam", StoredPath = "Steam.lnk" },
            new FolderItem { Id = "a2", Kind = FolderItemKind.Packaged, DisplayName = "Xbox", Aumid = "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App" },
        ],
    };

    private static readonly Folder Tools = new()
    {
        Id = Guid.Parse("11111111-2222-3333-4444-555555555555"),
        Name = "Herramientas",
        ShortcutFile = "Herramientas.lnk",
    };

    [Fact]
    public void Export_RoundTripsThroughPlanImport()
    {
        FolderDocument document = new()
        {
            Folders = [Games],
            Settings = new AppSettings { Theme = ThemePreference.Dark, StartWithWindows = false },
        };

        ImportPlan plan = ConfigurationTransfer.PlanImport(ConfigurationTransfer.Export(document), FolderDocument.Empty);

        Assert.True(plan.CanImport);
        Assert.Equal(1, plan.FolderCount);
        Assert.Equal(2, plan.ItemCount);
        Assert.Equal(ThemePreference.Dark, plan.Document.Settings.Theme);
        Assert.False(plan.Document.Settings.StartWithWindows);
        Assert.Equal("Steam", plan.Document.Folders[0].Items[0].DisplayName);
    }

    [Fact]
    public void Export_RefusesAnInvalidDocument()
    {
        FolderDocument duplicated = new() { Folders = [Games, Games] };

        Assert.Throws<InvalidOperationException>(() => ConfigurationTransfer.Export(duplicated));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ not json")]
    [InlineData("[]")]
    public void PlanImport_RejectsWhatIsNotAFoldersFile(string json)
    {
        ImportPlan plan = ConfigurationTransfer.PlanImport(json, FolderDocument.Empty);

        Assert.False(plan.CanImport);
        Assert.NotEmpty(plan.Problems);
        Assert.Empty(plan.Document.Folders);
    }

    [Fact]
    public void PlanImport_RejectsANewerSchema()
    {
        ImportPlan plan = ConfigurationTransfer.PlanImport("""{ "schemaVersion": 99, "folders": [] }""", FolderDocument.Empty);

        Assert.Equal(FolderStoreStatus.NewerSchema, plan.Status);
        Assert.False(plan.CanImport);
    }

    [Fact]
    public void PlanImport_RejectsAPathThatEscapesTheStorageDirectory()
    {
        string json = ConfigurationTransfer.Export(new FolderDocument { Folders = [Games] })
            .Replace("\"Steam.lnk\"", "\"..\\\\..\\\\evil.lnk\"", StringComparison.Ordinal);

        ImportPlan plan = ConfigurationTransfer.PlanImport(json, FolderDocument.Empty);

        Assert.Equal(FolderStoreStatus.Invalid, plan.Status);
        Assert.NotEmpty(plan.Problems);
    }

    [Fact]
    public void PlanImport_ListsTheCurrentFoldersTheFileDoesNotHave()
    {
        FolderDocument current = new() { Folders = [Games, Tools] };
        string json = ConfigurationTransfer.Export(new FolderDocument { Folders = [Games] });

        ImportPlan plan = ConfigurationTransfer.PlanImport(json, current);

        Assert.True(plan.CanImport);
        Assert.Equal(["Herramientas"], plan.DroppedFolders);
    }

    [Fact]
    public void BackupPath_IsNextToTheFileAndStampedInUtc()
    {
        string path = ConfigurationTransfer.BackupPath(@"C:\data\folders.json", new DateTimeOffset(2026, 11, 6, 21, 5, 9, TimeSpan.FromHours(-6)));

        Assert.Equal(@"C:\data\folders.json.backup-20261107030509", path);
    }
}
