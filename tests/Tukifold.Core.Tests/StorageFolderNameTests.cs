using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class StorageFolderNameTests
{
    private static readonly Guid Id = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");

    [Theory]
    [InlineData("Juegos", "Juegos")]
    [InlineData("  Herramientas de red  ", "Herramientas de red")]
    [InlineData("Diseño & Música", "Diseño & Música")]
    [InlineData(@"IDEs/C#\Rider", "IDEs_C#_Rider")]
    [InlineData("a<b>c:d\"e|f?g*h", "a_b_c_d_e_f_g_h")]
    [InlineData("tab\there", "tab_here")]
    [InlineData("Juegos.", "Juegos")]
    [InlineData("Juegos . . ", "Juegos")]
    [InlineData("..\\..\\Windows", ".._.._Windows")]
    public void SanitizesToAValidWindowsName(string folderName, string expected)
    {
        Assert.Equal(expected, StorageFolderName.For(folderName, Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("...")]
    [InlineData(null)]
    public void NothingUsableLeft_FallsBackToTheFolderId(string? folderName)
    {
        Assert.Equal("8f1c2a903b4e4c1d9a7e1f2b3c4d5e6f", StorageFolderName.For(folderName, Id));
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("con", "_con")]
    [InlineData("Nul.txt", "_Nul.txt")]
    [InlineData("COM1", "_COM1")]
    [InlineData("LPT9 .x", "_LPT9 .x")]
    [InlineData("CONSOLA", "CONSOLA")]
    [InlineData("COM10", "COM10")]
    public void ReservedDeviceNames_ArePrefixed(string folderName, string expected)
    {
        Assert.Equal(expected, StorageFolderName.For(folderName, Id));
    }

    [Fact]
    public void LongNames_AreCutWithoutLeavingTrailingDotsOrSpaces()
    {
        string name = new string('a', StorageFolderName.MaxLength - 2) + " .bbbbbb";

        string result = StorageFolderName.For(name, Id);

        Assert.Equal(new string('a', StorageFolderName.MaxLength - 2), result);
    }

    [Fact]
    public void LongNames_NeverSplitASurrogatePair()
    {
        string name = new string('a', StorageFolderName.MaxLength - 1) + "🎮🎮";

        string result = StorageFolderName.For(name, Id);

        Assert.Equal(new string('a', StorageFolderName.MaxLength - 1), result);
        Assert.False(char.IsHighSurrogate(result[^1]));
    }

    [Fact]
    public void Of_PrefersTheStoredDirectory()
    {
        Folder folder = new() { Id = Id, Name = "Juegos", ShortcutFile = "Juegos.lnk", StorageDirectory = "Juegos (2)" };

        Assert.Equal("Juegos (2)", StorageFolderName.Of(folder));
        Assert.Equal("Juegos", StorageFolderName.Of(folder with { StorageDirectory = null }));
    }
}
