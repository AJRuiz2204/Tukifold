using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class FolderDocumentValidatorTests
{
    private static readonly Guid Id = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");

    private static FolderDocument With(params FolderItem[] items) =>
        new() { Folders = [new Folder { Id = Id, Name = "Juegos", ShortcutFile = "Juegos.lnk", Items = items }] };

    private static FolderItem Win32(string id, string? storedPath) =>
        new() { Id = id, Kind = FolderItemKind.Win32, DisplayName = id, StoredPath = storedPath };

    [Fact]
    public void ValidDocument_HasNoProblems()
    {
        FolderDocument document = With(
            Win32("a1", "Steam.lnk"),
            new FolderItem { Id = "a2", Kind = FolderItemKind.Packaged, DisplayName = "Xbox", Aumid = "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App" });

        Assert.Empty(FolderDocumentValidator.Validate(document));
    }

    [Theory]
    [InlineData(@"..\..\Windows\System32\cmd.lnk")]
    [InlineData(@"C:\Windows\notepad.lnk")]
    [InlineData("sub/Steam.lnk")]
    [InlineData("Steam.exe")]
    [InlineData("..")]
    [InlineData(null)]
    public void Win32StoredPath_MustBeAPlainShortcutFileName(string? storedPath)
    {
        Assert.NotEmpty(FolderDocumentValidator.Validate(With(Win32("a1", storedPath))));
    }

    [Fact]
    public void PackagedItem_NeedsAumid()
    {
        FolderItem item = new() { Id = "a1", Kind = FolderItemKind.Packaged, DisplayName = "Xbox", Aumid = "NoBang" };

        Assert.NotEmpty(FolderDocumentValidator.Validate(With(item)));
    }

    [Fact]
    public void DuplicateIds_AreReported()
    {
        Folder folder = new() { Id = Id, Name = "A", ShortcutFile = "A.lnk", Items = [Win32("a1", "x.lnk"), Win32("a1", "y.lnk")] };
        FolderDocument document = new() { Folders = [folder, folder with { Items = [] }] };

        IReadOnlyList<string> problems = FolderDocumentValidator.Validate(document);

        Assert.Equal(2, problems.Count);
    }

    [Fact]
    public void FixedLayoutOutOfRange_IsReported()
    {
        Folder folder = new()
        {
            Id = Id,
            Name = "A",
            ShortcutFile = "A.lnk",
            Layout = new LayoutSpec { Mode = LayoutMode.Fixed, Columns = 0, Rows = 3 },
        };

        Assert.Single(FolderDocumentValidator.Validate(new FolderDocument { Folders = [folder] }));
    }

    [Theory]
    [InlineData(@"..\Windows")]
    [InlineData("sub/dir")]
    [InlineData("..")]
    [InlineData("   ")]
    public void StorageDirectory_MustBeAPlainName(string storageDirectory)
    {
        Folder folder = new() { Id = Id, Name = "A", ShortcutFile = "A.lnk", StorageDirectory = storageDirectory };

        Assert.Single(FolderDocumentValidator.Validate(new FolderDocument { Folders = [folder] }));
    }

    [Fact]
    public void StorageDirectory_IsOptional()
    {
        Folder folder = new() { Id = Id, Name = "A", ShortcutFile = "A.lnk", StorageDirectory = "A (2)" };

        Assert.Empty(FolderDocumentValidator.Validate(new FolderDocument { Folders = [folder] }));
        Assert.Empty(FolderDocumentValidator.Validate(new FolderDocument { Folders = [folder with { StorageDirectory = null }] }));
    }
}
