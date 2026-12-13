using Tukifold.Core.Models;

namespace Tukifold.Core.Tests;

public sealed class WindowsPathTests
{
    [Theory]
    [InlineData(@"C:\a\b.lnk", @"C:\a")]
    [InlineData(@"C:/a/b.lnk", @"C:\a")]
    [InlineData(@"\\srv\share\b.lnk", @"\\srv\share")]
    [InlineData(@"b.lnk", "")]
    public void DirectoryOf_IsEverythingBeforeTheLastSeparator(string path, string expected)
    {
        Assert.Equal(expected, WindowsPath.DirectoryOf(path));
    }

    [Theory]
    [InlineData(@"C:\a\b.lnk", "b.lnk")]
    [InlineData(@"C:/a/b.lnk", "b.lnk")]
    [InlineData(@"b.lnk", "b.lnk")]
    public void FileNameOf_IsTheLastSegment(string path, string expected)
    {
        Assert.Equal(expected, WindowsPath.FileNameOf(path));
    }

    [Theory]
    [InlineData(@"C:\Users\x\Desktop", @"c:\users\X\DESKTOP\", true)]
    [InlineData(@"C:\Users\x\Desktop", @"C:/Users/x/Desktop", true)]
    [InlineData(@"C:\Users\x\Desktop", @"C:\Users\x\Desktop2", false)]
    [InlineData(@"C:\Users\x\Desktop", null, false)]
    [InlineData(@"C:\Users\x\Desktop\..\Desktop", @"C:\Users\x\Desktop", false)]
    public void IsSameDirectory_IgnoresCaseAndTrailingSeparators(string a, string? b, bool expected)
    {
        Assert.Equal(expected, WindowsPath.IsSameDirectory(a, b));
    }

    [Fact]
    public void IsInside_RequiresASeparatorAfterTheRoot()
    {
        Assert.True(WindowsPath.IsInside(@"C:\Docs\Tukifold\J\a.lnk", @"C:\Docs\Tukifold"));
        Assert.False(WindowsPath.IsInside(@"C:\Docs\TukifoldX\a.lnk", @"C:\Docs\Tukifold"));
        Assert.False(WindowsPath.IsInside(@"C:\Docs\Tukifold\", @"C:\Docs\Tukifold"));
        Assert.False(WindowsPath.IsInside(@"C:\Docs\Tukifold\..\a.lnk", @"C:\Docs\Tukifold"));
    }
}
