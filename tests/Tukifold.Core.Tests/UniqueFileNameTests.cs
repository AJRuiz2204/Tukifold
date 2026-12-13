using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class UniqueFileNameTests
{
    private static readonly Guid Id = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");

    private static Func<string, bool> Taken(params string[] names)
    {
        HashSet<string> set = new(names, StringComparer.OrdinalIgnoreCase);
        return set.Contains;
    }

    [Fact]
    public void FreeName_IsUsedAsIs()
    {
        Assert.Equal("Juegos.lnk", DesktopShortcutName.Choose("Juegos", Id, Taken()));
    }

    [Fact]
    public void TakenName_GetsTheFirstFreeNumberedSuffix()
    {
        Assert.Equal("Juegos (2).lnk", DesktopShortcutName.Choose("Juegos", Id, Taken("Juegos.lnk")));
        Assert.Equal("Juegos (4).lnk", DesktopShortcutName.Choose("Juegos", Id, Taken("Juegos.lnk", "Juegos (2).lnk", "Juegos (3).lnk")));
    }

    /// <remarks>NTFS ignores case, and the App's callback is File.Exists; a case-insensitive set models that.</remarks>
    [Fact]
    public void Comparison_IsUpToTheCallback()
    {
        Assert.Equal("Juegos (2).lnk", DesktopShortcutName.Choose("Juegos", Id, Taken("JUEGOS.LNK")));
    }

    [Theory]
    [InlineData(@"IDEs/C#\Rider", "IDEs_C#_Rider.lnk")]
    [InlineData("  Juegos.  ", "Juegos.lnk")]
    [InlineData("CON", "_CON.lnk")]
    [InlineData("", "8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f.lnk")]
    public void Name_IsSanitizedLikeTheStorageDirectory(string folderName, string expected)
    {
        Assert.Equal(expected, DesktopShortcutName.Choose(folderName, Id, Taken()));
    }

    [Fact]
    public void Directories_UseAnEmptyExtension()
    {
        Assert.Equal("Juegos (2)", UniqueFileName.Choose("Juegos", string.Empty, Taken("Juegos")));
    }

    [Fact]
    public void EverythingTaken_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => UniqueFileName.Choose("Juegos", ".lnk", static _ => true));
    }
}
