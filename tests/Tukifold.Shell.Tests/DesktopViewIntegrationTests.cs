using Tukifold.Core.Ipc;
using Tukifold.Core.Layout;
using Tukifold.Shell.Desktop;
using Tukifold.Shell.Shortcuts;

namespace Tukifold.Shell.Tests;

/// <remarks>Needs a signed-in Windows session with Explorer running; skipped elsewhere. Run by hand, not in CI.</remarks>
public sealed class DesktopViewIntegrationTests
{
    public DesktopViewIntegrationTests()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs the real Windows desktop.");
    }

    /// <remarks>
    /// The app calls it from the WPF UI thread; on the test runner's MTA thread the Shell refuses the desktop view.
    /// </remarks>
    [Fact]
    public void TryCapture_ReadsTheDesktopGrid()
    {
        DesktopSnapshot? snapshot = null;
        Thread sta = new(() => snapshot = DesktopView.TryCapture());
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();

        Assert.NotNull(snapshot);
        Assert.True(snapshot.CellSize.Width > 0 && snapshot.CellSize.Height > 0, $"CellSize was {snapshot.CellSize}");
        Assert.All(snapshot.Items, item => Assert.False(string.IsNullOrEmpty(item.ParsingName)));

        if (snapshot.Items.Count > 0)
        {
            DesktopItem first = snapshot.Items[0];
            Assert.Same(first, DesktopView.FindByPath(snapshot, first.ParsingName.ToUpperInvariant()));
            GridRect cell = snapshot.CellOf(first);
            Assert.Equal(snapshot.CellSize.Width, cell.Width);
            Assert.InRange(first.ScreenX - cell.X, 1, snapshot.CellSize.Width / 2);
        }
    }

    [Fact]
    public void TryCapture_WithAPath_FindsTheSameIconAsTheFullRead()
    {
        DesktopSnapshot? all = OnSta(() => DesktopView.TryCapture());
        Assert.NotNull(all);
        DesktopItem? onUserDesktop = all.Items.FirstOrDefault(item =>
            string.Equals(Path.GetDirectoryName(item.ParsingName), KnownFolders.Desktop, StringComparison.OrdinalIgnoreCase));
        Assert.SkipWhen(onUserDesktop is null, "No file on the user's desktop to look up.");

        DesktopSnapshot? direct = OnSta(() => DesktopView.TryCapture(onUserDesktop.ParsingName));

        Assert.NotNull(direct);
        Assert.Equal(onUserDesktop, Assert.Single(direct.Items));
    }

    private static DesktopSnapshot? OnSta(Func<DesktopSnapshot?> capture)
    {
        DesktopSnapshot? snapshot = null;
        Thread sta = new(() => snapshot = capture());
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();
        return snapshot;
    }

    [Fact]
    public void KnownFolders_DesktopExists()
    {
        Assert.True(Directory.Exists(KnownFolders.Desktop), KnownFolders.Desktop);
        Assert.EndsWith(@"Microsoft\WindowsApps\Launcher.exe", KnownFolders.ExecutionAliasPath("Launcher.exe"), StringComparison.OrdinalIgnoreCase);
    }

    /// <remarks>
    /// F6/R9: creates a probe folder shortcut on the real desktop and removes it again. Skipped unless the desktop
    /// is redirected away from the profile <c>Desktop</c> folder (for example to OneDrive by Known Folder Move), so
    /// the icon only flashes on a machine that volunteered for this manual test.
    /// </remarks>
    [Fact]
    public void FolderShortcut_CreatesAndRemovesOnTheRedirectedDesktop()
    {
        string desktop = KnownFolders.Desktop;
        string profileDesktop = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Desktop");
        Assert.SkipWhen(
            string.Equals(
                Path.TrimEndingDirectorySeparator(desktop),
                Path.TrimEndingDirectorySeparator(profileDesktop),
                StringComparison.OrdinalIgnoreCase),
            $"Desktop is not redirected from the profile folder: {desktop}");

        Guid folderId = Guid.NewGuid();
        string lnkPath = Path.Combine(desktop, $"Tukifold F6 probe {folderId:N}.lnk");
        try
        {
            ShortcutService service = new();
            string target = Path.Combine(Environment.SystemDirectory, "cmd.exe");

            service.CreateFolderShortcut(lnkPath, target, LaunchArguments.ForShortcut(folderId), null, "Tukifold F6 probe");

            Assert.True(File.Exists(lnkPath), lnkPath);
            Assert.False(File.Exists(Path.Combine(profileDesktop, Path.GetFileName(lnkPath))));
            Assert.Equal(folderId, ShortcutService.TryGetFolderId(service.Read(lnkPath)));
        }
        finally
        {
            if (File.Exists(lnkPath))
            {
                File.Delete(lnkPath);
            }
        }
    }

    [Fact]
    public void FolderShortcut_RoundTripsThroughDisk()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("tukifold-shell-tests-");
        try
        {
            ShortcutService service = new();
            Guid folderId = Guid.NewGuid();
            string target = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            string folderLnk = Path.Combine(directory.FullName, "Juegos.lnk");
            string otherLnk = Path.Combine(directory.FullName, "Other.lnk");

            service.CreateFolderShortcut(folderLnk, target, LaunchArguments.ForShortcut(folderId), target, "Tukifold test folder");
            service.CreateFolderShortcut(otherLnk, target, "/c exit", null, "Not a folder");
            File.WriteAllText(Path.Combine(directory.FullName, "Broken.lnk"), "not a shell link");

            ShortcutInfo info = service.Read(folderLnk);

            Assert.Equal(target, info.TargetPath, ignoreCase: true);
            Assert.Equal(LaunchArguments.ForShortcut(folderId), info.Arguments);
            Assert.Equal(target, info.IconLocation, ignoreCase: true);
            Assert.Equal(0, info.IconIndex);
            Assert.Equal("Tukifold test folder", info.Description);
            Assert.Equal(folderId, ShortcutService.TryGetFolderId(info));

            (string Path, Guid FolderId) found = Assert.Single(service.FindFolderShortcuts(directory.FullName));
            Assert.Equal(folderLnk, found.Path, ignoreCase: true);
            Assert.Equal(folderId, found.FolderId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
