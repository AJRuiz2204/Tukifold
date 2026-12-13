using Tukifold.Core.Models;
using Tukifold.Shell.Launch;
using Tukifold.Shell.Packaging;
using Tukifold.Shell.Shortcuts;

namespace Tukifold.Shell.Tests;

public sealed class PackagingAndLaunchTests
{
    /// <remarks>dotnet test runs outside any MSIX package; inside one, StartupTask becomes available (RF-13).</remarks>
    [Fact]
    public void HasIdentity_IsFalseForTheUnpackagedTestHost()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs kernel32's package APIs.");

        Assert.False(PackageIdentity.HasIdentity());
    }

    /// <remarks>Resolved before anything reaches the Shell, so it holds on any OS.</remarks>
    [Fact]
    public void TryLaunch_ReportsAMissingStoredShortcutAsNotFound()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("tukifold-launch-tests-");
        try
        {
            FolderItem item = new() { Id = "a1", Kind = FolderItemKind.Win32, DisplayName = "Steam", StoredPath = "Steam.lnk" };

            Assert.Equal(AppLaunchResult.NotFound, new AppLauncher().TryLaunch(item, directory.FullName, out int error));
            Assert.Equal(0, error);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryLaunch_ReportsAnImplausibleAumidAsNotFound()
    {
        FolderItem item = new() { Id = "a2", Kind = FolderItemKind.Packaged, DisplayName = "Xbox", Aumid = @"..\..\Windows!x" };

        Assert.Equal(AppLaunchResult.NotFound, new AppLauncher().TryLaunch(item, Path.GetTempPath(), out _));
    }

    /// <summary>A stored shortcut whose program was uninstalled must notify the user, not pass as a refused UAC (#14).</summary>
    [Fact]
    public void TryLaunch_ReportsAShortcutWithAMissingTargetAsNotFound()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs IShellLinkW and ShellExecuteEx.");

        DirectoryInfo directory = Directory.CreateTempSubdirectory("tukifold-launch-tests-");
        try
        {
            string target = Path.Combine(directory.FullName, "gone.exe");
            File.WriteAllBytes(target, []);
            new ShortcutService().CreateFolderShortcut(Path.Combine(directory.FullName, "Gone.lnk"), target, "", null, "Gone");
            File.Delete(target);
            FolderItem item = new() { Id = "a3", Kind = FolderItemKind.Win32, DisplayName = "Gone", StoredPath = "Gone.lnk" };

            Assert.Equal(AppLaunchResult.NotFound, new AppLauncher().TryLaunch(item, directory.FullName, out _));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
