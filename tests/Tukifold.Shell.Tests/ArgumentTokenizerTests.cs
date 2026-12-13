using Tukifold.Shell.Shortcuts;

namespace Tukifold.Shell.Tests;

/// <remarks>Pure logic: runs on any OS, unlike the rest of this project.</remarks>
public sealed class ArgumentTokenizerTests
{
    [Theory]
    [InlineData("", new string[0])]
    [InlineData("   ", new string[0])]
    [InlineData("--open {8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", new[] { "--open", "{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}" })]
    [InlineData("  --open \t x  ", new[] { "--open", "x" })]
    [InlineData("--add id \"C:\\Users\\Ana\\My Desktop\\Steam.lnk\"", new[] { "--add", "id", @"C:\Users\Ana\My Desktop\Steam.lnk" })]
    [InlineData("a\"b c\"d", new[] { "ab cd" })]
    [InlineData("a \"\" b", new[] { "a", "", "b" })]
    [InlineData("\"unterminated quote", new[] { "unterminated quote" })]
    [InlineData(@"C:\dir\ next", new[] { @"C:\dir\", "next" })]
    public void Split_FollowsQuotingRules(string arguments, string[] expected)
    {
        Assert.Equal(expected, ArgumentTokenizer.Split(arguments));
    }

    [Fact]
    public void FolderShortcutArguments_RoundTripToFolderId()
    {
        Guid folderId = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");
        ShortcutInfo info = new(@"C:\Users\Ana\AppData\Local\Microsoft\WindowsApps\Launcher.exe",
            Core.Ipc.LaunchArguments.ForShortcut(folderId), null, 0, null);

        Assert.Equal(folderId, ShortcutService.TryGetFolderId(info));
    }

    [Theory]
    [InlineData("")]
    [InlineData("--open")]
    [InlineData("--open not-a-guid")]
    [InlineData("--add {8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f} C:\\x.lnk")]
    [InlineData("--open {8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f} C:\\x.lnk")]
    [InlineData("/c start notepad")]
    public void OtherShortcutArguments_HaveNoFolderId(string arguments)
    {
        ShortcutInfo info = new(@"C:\Windows\System32\cmd.exe", arguments, null, 0, null);

        Assert.Null(ShortcutService.TryGetFolderId(info));
    }
}
