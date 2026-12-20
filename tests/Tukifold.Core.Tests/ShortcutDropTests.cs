using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class ShortcutDropTests
{
    private const string Desktop = @"C:\Users\ale\OneDrive\Escritorio";
    private const string ProfileDesktop = @"C:\Users\ale\Desktop";
    private const string PublicDesktop = @"C:\Users\Public\Desktop";
    private const string StorageRoot = @"C:\Users\ale\Documents\Tukifold";

    [Theory]
    [InlineData(@"C:\Users\ale\OneDrive\Escritorio\Steam.lnk", ShortcutOrigin.UserDesktop)]
    [InlineData(@"c:\users\ALE\onedrive\escritorio\Steam.lnk", ShortcutOrigin.UserDesktop)]
    [InlineData(@"C:/Users/ale/OneDrive/Escritorio/Steam.url", ShortcutOrigin.UserDesktop)]
    [InlineData(@"C:\Users\Public\Desktop\Edge.lnk", ShortcutOrigin.PublicDesktop)]
    [InlineData(@"C:\USERS\PUBLIC\DESKTOP\Edge.lnk", ShortcutOrigin.PublicDesktop)]
    [InlineData(@"C:\Users\ale\OneDrive\Escritorio\Juegos\Steam.lnk", ShortcutOrigin.Other)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Steam.lnk", ShortcutOrigin.Other)]
    [InlineData(@"D:\Steam.lnk", ShortcutOrigin.Other)]
    public void Origin_IsTheDirectoryThatDirectlyContainsTheFile(string path, ShortcutOrigin expected)
    {
        Assert.Equal(expected, ShortcutDrop.ClassifyOrigin(path, Desktop, PublicDesktop));
    }

    [Theory]
    [InlineData(@"C:\Users\ale\OneDrive\Escritorio\")]
    [InlineData(@"C:\Users\ale\OneDrive\Escritorio\\")]
    [InlineData(@"C:/Users/ale/OneDrive/Escritorio/")]
    public void Origin_IgnoresTrailingSeparatorsOnTheKnownFolder(string desktop)
    {
        Assert.Equal(ShortcutOrigin.UserDesktop, ShortcutDrop.ClassifyOrigin(Desktop + @"\Steam.lnk", desktop, PublicDesktop));
    }

    [Fact]
    public void Origin_IsOtherWhenTheKnownFoldersAreUnknown()
    {
        Assert.Equal(ShortcutOrigin.Other, ShortcutDrop.ClassifyOrigin(Desktop + @"\Steam.lnk", null, null));
    }

    /// <remarks>
    /// F6/R9: with Known Folder Move the real desktop is the OneDrive folder, so a shortcut left under the old
    /// profile <c>Desktop</c> is not on the user's desktop and must be copied, never moved.
    /// </remarks>
    [Fact]
    public void Origin_ProfileDesktopIsOtherWhenDesktopIsRedirectedToOneDrive()
    {
        Assert.Equal(ShortcutOrigin.Other, ShortcutDrop.ClassifyOrigin(ProfileDesktop + @"\Steam.lnk", Desktop, PublicDesktop));
        Assert.False(ShortcutDrop.ShouldMove(ShortcutDrop.ClassifyOrigin(ProfileDesktop + @"\Steam.lnk", Desktop, PublicDesktop)));
        Assert.Equal(ShortcutOrigin.UserDesktop, ShortcutDrop.ClassifyOrigin(Desktop + @"\Steam.lnk", Desktop, PublicDesktop));
        Assert.True(ShortcutDrop.ShouldMove(ShortcutDrop.ClassifyOrigin(Desktop + @"\Steam.lnk", Desktop, PublicDesktop)));
    }

    /// <remarks>Copying is what keeps the file if the redirection is odd.</remarks>
    [Fact]
    public void Origin_PrefersPublicWhenBothKnownFoldersAreTheSame()
    {
        Assert.Equal(ShortcutOrigin.PublicDesktop, ShortcutDrop.ClassifyOrigin(Desktop + @"\Steam.lnk", Desktop, Desktop));
    }

    [Fact]
    public void Origin_WithRelativeSegments_IsOther()
    {
        Assert.Equal(ShortcutOrigin.Other, ShortcutDrop.ClassifyOrigin(@"C:\Users\ale\OneDrive\Escritorio\x\..\Steam.lnk", Desktop + @"\x\..", PublicDesktop));
        Assert.Equal(ShortcutOrigin.Other, ShortcutDrop.ClassifyOrigin(@"C:\Users\ale\OneDrive\Escritorio\.\Steam.lnk", Desktop, PublicDesktop));
    }

    [Fact]
    public void OnlyTheUserDesktopIsMoved()
    {
        Assert.True(ShortcutDrop.ShouldMove(ShortcutOrigin.UserDesktop));
        Assert.False(ShortcutDrop.ShouldMove(ShortcutOrigin.PublicDesktop));
        Assert.False(ShortcutDrop.ShouldMove(ShortcutOrigin.Other));
    }

    [Theory]
    [InlineData(@"C:\Users\ale\Documents\Tukifold\Juegos\Steam.lnk", true)]
    [InlineData(@"c:\users\ale\documents\tukifold\juegos\steam.lnk", true)]
    [InlineData(@"C:\Users\ale\Documents\Tukifold\Steam.lnk", true)]
    [InlineData(@"C:\Users\ale\Documents\Tukifold2\Steam.lnk", false)]
    [InlineData(@"C:\Users\ale\Documents\Steam.lnk", false)]
    [InlineData(@"C:\Users\ale\Documents\Tukifold", false)]
    public void InsideStorage_IsAnyDepthBelowTheRoot(string path, bool expected)
    {
        Assert.Equal(expected, ShortcutDrop.IsInsideStorage(path, StorageRoot));
        Assert.Equal(expected, ShortcutDrop.IsInsideStorage(path, StorageRoot + @"\"));
    }

    [Fact]
    public void InsideStorage_IsFalseWithoutARoot()
    {
        Assert.False(ShortcutDrop.IsInsideStorage(@"C:\x\Steam.lnk", null));
        Assert.False(ShortcutDrop.IsInsideStorage(@"C:\x\Steam.lnk", ""));
    }

    [Theory]
    [InlineData(@"C:\Users\ale\Desktop\Steam.lnk")]
    [InlineData(@"C:\Users\ale\Desktop\Mi web.URL")]
    [InlineData(@"\\server\share\Steam.lnk")]
    public void AcceptablePath_TakesRealShortcutPaths(string path)
    {
        Assert.True(ShortcutDrop.IsAcceptablePath(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"Steam.lnk")]
    [InlineData(@"C:Steam.lnk")]
    [InlineData(@"C:\Users\ale\Desktop\Steam.exe")]
    [InlineData(@"C:\Users\ale\Desktop\notes.txt:evil.lnk")]
    [InlineData(@"C:\Users\ale\Desktop\..\Steam.lnk")]
    [InlineData(@"C:\Users\ale\Desktop\*.lnk")]
    [InlineData(@"\\?\C:\Users\ale\Desktop\Steam.lnk")]
    [InlineData(@"\\.\pipe\Steam.lnk")]
    [InlineData(@"C:\Users\ale\Desktop\Steam.lnk\")]
    public void AcceptablePath_RejectsAnythingElse(string? path)
    {
        Assert.False(ShortcutDrop.IsAcceptablePath(path));
    }

    [Theory]
    [InlineData("Steam.lnk", "Steam")]
    [InlineData(@"C:\x\Visual Studio 2026.lnk", "Visual Studio 2026")]
    [InlineData("Mi.web.url", "Mi.web")]
    [InlineData(".lnk", ShortcutDrop.FallbackStem)]
    public void DisplayName_IsTheFileNameWithoutExtension(string fileName, string expected)
    {
        Assert.Equal(expected, ShortcutDrop.DisplayNameOf(fileName));
    }

    [Fact]
    public void StoredFileName_KeepsTheNameAndExtensionWhenFree()
    {
        Assert.Equal("Steam.lnk", ShortcutDrop.ChooseStoredFileName("Steam.lnk", _ => false));
        Assert.Equal("Mi web.URL", ShortcutDrop.ChooseStoredFileName(@"C:\x\Mi web.URL", _ => false));
    }

    [Fact]
    public void StoredFileName_NeverOverwrites()
    {
        HashSet<string> taken = new(["steam.lnk", "Steam (2).lnk"], StringComparer.OrdinalIgnoreCase);
        Assert.Equal("Steam (3).lnk", ShortcutDrop.ChooseStoredFileName("Steam.lnk", taken.Contains));
    }

    [Fact]
    public void StoredFileName_FallsBackForAnEmptyStem()
    {
        Assert.Equal(ShortcutDrop.FallbackStem + ".lnk", ShortcutDrop.ChooseStoredFileName(".lnk", _ => false));
    }

    [Fact]
    public void StoredFileName_RejectsOtherExtensions()
    {
        Assert.Throws<ArgumentException>(() => ShortcutDrop.ChooseStoredFileName("Steam.exe", _ => false));
    }

    [Fact]
    public void ItemIds_AreShortAndUniqueWithinTheFolder()
    {
        Guid first = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
        Guid second = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
        Queue<Guid> queue = new([first, second]);

        string id = FolderItemIds.Create(["aaaaaaaa", "a1"], queue.Dequeue);

        Assert.Equal("bbbbbbbb", id);
        Assert.Equal(FolderItemIds.Length, id.Length);
    }

    [Fact]
    public void ItemIds_FallBackToTheFullGuidWithABrokenGenerator()
    {
        Guid always = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

        Assert.Equal(always.ToString("N"), FolderItemIds.Create(["aaaaaaaa"], () => always));
    }
}
