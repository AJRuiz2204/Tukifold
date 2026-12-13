using Tukifold.Core.Ipc;

namespace Tukifold.Core.Tests;

public sealed class LaunchArgumentsTests
{
    private static readonly Guid FolderId = Guid.Parse("8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f");

    [Fact]
    public void ShortcutArguments_ParseBackToOpen()
    {
        string[] args = LaunchArguments.ForShortcut(FolderId).Split(' ');

        LaunchArgumentsResult result = LaunchArguments.Parse(args);

        Assert.Equal("--open {8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", LaunchArguments.ForShortcut(FolderId));
        Assert.True(result.IsSuccess);
        Assert.Equal([IpcRequest.Open(FolderId)], result.Requests);
    }

    [Fact]
    public void FilesDroppedOnTheFolderShortcut_BecomeAdds()
    {
        string[] args = ["--open", "{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", @"C:\Users\Ana\Desktop\Steam.lnk", @"C:\Users\Ana\Desktop\Docs.url"];

        LaunchArgumentsResult result = LaunchArguments.Parse(args);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [IpcRequest.Add(FolderId, @"C:\Users\Ana\Desktop\Steam.lnk"), IpcRequest.Add(FolderId, @"C:\Users\Ana\Desktop\Docs.url")],
            result.Requests);
    }

    [Fact]
    public void ExplicitAdd_Works()
    {
        LaunchArgumentsResult result = LaunchArguments.Parse(["--add", FolderId.ToString(), @"\\nas\share\Tool.lnk"]);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Requests);
    }

    [Fact]
    public void MixedDrop_KeepsTheShortcuts()
    {
        LaunchArgumentsResult result = LaunchArguments.Parse(["--open", "{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", @"C:\Users\a\Desktop\Steam.lnk", @"C:\notes.txt"]);

        Assert.True(result.IsSuccess);
        Assert.Equal(@"C:\Users\a\Desktop\Steam.lnk", Assert.Single(result.Requests).Path);
    }

    [Theory]
    [InlineData(LaunchArgumentsError.Empty)]
    [InlineData(LaunchArgumentsError.UnknownSwitch, "--delete", "{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}")]
    [InlineData(LaunchArgumentsError.MissingFolderId, "--open")]
    [InlineData(LaunchArgumentsError.InvalidFolderId, "--open", "Juegos")]
    [InlineData(LaunchArgumentsError.InvalidFolderId, "--open", "{00000000-0000-0000-0000-000000000000}")]
    [InlineData(LaunchArgumentsError.MissingPath, "--add", "{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}")]
    [InlineData(LaunchArgumentsError.InvalidPath, "--open", "{8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", @"C:\Windows\System32\cmd.exe")]
    public void InvalidArguments_AreRejectedWithoutRequests(LaunchArgumentsError expected, params string[] args)
    {
        LaunchArgumentsResult result = LaunchArguments.Parse(args);

        Assert.Equal(expected, result.Error);
        Assert.Empty(result.Requests);
    }
}
