using Tukifold.Core.Icons;
using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class IconFileNameTests
{
    private static readonly Guid Id = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");
    private static readonly int[] Sizes = [16, 24, 32, 48, 64, 256];

    private static FolderItem Win32(string id, string storedPath) =>
        new() { Id = id, Kind = FolderItemKind.Win32, DisplayName = id, StoredPath = storedPath };

    private static FolderItem Packaged(string id, string aumid) =>
        new() { Id = id, Kind = FolderItemKind.Packaged, DisplayName = id, Aumid = aumid };

    private static readonly FolderItem[] Items =
    [
        Win32("a1", "Steam.lnk"),
        Packaged("a2", "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App"),
        Win32("a3", "Epic.lnk"),
        Win32("a4", "Riot.lnk"),
        Win32("a5", "EA.lnk"),
    ];

    [Fact]
    public void Format_IsIdDashHashDotIco()
    {
        string name = IconFileName.For(Id, Items, Sizes);

        Assert.Matches("^8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f-[0-9a-f]{16}\\.ico$", name);
        Assert.True(IconFileName.BelongsTo(name, Id));
        Assert.False(IconFileName.BelongsTo(name, Guid.NewGuid()));
    }

    /// <remarks>Equal content in fresh instances: the hash must not depend on references or on the process.</remarks>
    [Fact]
    public void SameInput_GivesTheSameName()
    {
        FolderItem[] copy = Items.Select(i => i with { }).ToArray();

        Assert.Equal(IconFileName.For(Id, Items, Sizes), IconFileName.For(Id, copy, [.. Sizes]));
    }

    /// <remarks>
    /// Pins the canonical form across runs and machines: changing it must be deliberate (and bump the format version).
    /// </remarks>
    [Fact]
    public void KnownInput_HasAFixedHash()
    {
        Assert.Equal("8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f-7235c87e96ca1446.ico", IconFileName.For(Id, [], Sizes));
        Assert.Equal("8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f-e02f10916665f4f3.ico", IconFileName.For(Id, Items[..2], Sizes));
    }

    /// <remarks>In order: an item removed, two reordered, one replaced, and different icon sizes.</remarks>
    [Fact]
    public void ChangesWhenTheFirstFourItemsChange()
    {
        string original = IconFileName.For(Id, Items, Sizes);

        Assert.NotEqual(original, IconFileName.For(Id, Items[1..], Sizes));
        Assert.NotEqual(original, IconFileName.For(Id, [Items[1], Items[0], .. Items[2..]], Sizes));
        Assert.NotEqual(original, IconFileName.For(Id, [Win32("a1", "Other.lnk"), .. Items[1..]], Sizes));
        Assert.NotEqual(original, IconFileName.For(Id, Items, [16, 32, 256]));
    }

    [Fact]
    public void IgnoresItemsBeyondTheFourth_AndDisplayNames()
    {
        string original = IconFileName.For(Id, Items, Sizes);

        Assert.Equal(original, IconFileName.For(Id, Items[..4], Sizes));
        Assert.Equal(original, IconFileName.For(Id, [Items[0] with { DisplayName = "Renamed" }, .. Items[1..]], Sizes));
    }

    [Fact]
    public void DifferentFolders_NeverShareAFile()
    {
        Assert.NotEqual(IconFileName.For(Id, Items, Sizes), IconFileName.For(Guid.NewGuid(), Items, Sizes));
    }

    [Theory]
    [InlineData("8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f-0123456789abcdef.ico", true)]
    [InlineData("8F1C2A903B4E4C1D9A7E1F2B3C4D5E6F-0123456789ABCDEF.ICO", true)]
    [InlineData("8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f-0123456789abcdef.ico.tmp", false)]
    [InlineData("8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f.ico", false)]
    public void BelongsTo_MatchesOnlyThatFoldersIcons(string fileName, bool expected)
    {
        Assert.Equal(expected, IconFileName.BelongsTo(fileName, Id));
    }
}
