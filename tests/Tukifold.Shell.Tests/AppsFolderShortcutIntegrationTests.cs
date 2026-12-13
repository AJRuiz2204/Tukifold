using Tukifold.Shell.Shortcuts;

namespace Tukifold.Shell.Tests;

/// <remarks>Needs a signed-in Windows session; skipped elsewhere. Run by hand, not in CI.</remarks>
public sealed class AppsFolderShortcutIntegrationTests
{
    /// <remarks>The Settings app ships with every Windows 11 install, so it is always in the Apps folder.</remarks>
    private const string SettingsApp = @"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";

    public AppsFolderShortcutIntegrationTests()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs the Windows Shell.");
    }

    /// <remarks>An ID list to a virtual item has no file system target.</remarks>
    [Fact]
    public void CreatesALinkToAStoreApp()
    {
        WithTempDirectory(directory =>
        {
            string lnk = Path.Combine(directory, "Configuración.lnk");

            RunOnSta(() => new ShortcutService().CreateAppsFolderShortcut(lnk, SettingsApp, "test"));

            Assert.True(File.Exists(lnk));
            ShortcutInfo info = RunOnSta(() => new ShortcutService().Read(lnk));

            Assert.Equal(string.Empty, info.TargetPath);
            Assert.Equal("test", info.Description);
        });
    }

    [Fact]
    public void UnknownApp_Throws_AndWritesNothing()
    {
        WithTempDirectory(directory =>
        {
            string lnk = Path.Combine(directory, "Nada.lnk");

            Assert.ThrowsAny<Exception>(() => RunOnSta(() =>
                new ShortcutService().CreateAppsFolderShortcut(lnk, @"shell:AppsFolder\Tukifold.Missing_0000000000000!App", null)));
            Assert.False(File.Exists(lnk));
        });
    }

    [Fact]
    public void ExistingFile_IsNeverOverwritten()
    {
        WithTempDirectory(directory =>
        {
            string lnk = Path.Combine(directory, "Configuración.lnk");
            File.WriteAllText(lnk, "user data");

            Assert.ThrowsAny<IOException>(() => RunOnSta(() => new ShortcutService().CreateAppsFolderShortcut(lnk, SettingsApp, null)));
            Assert.Equal("user data", File.ReadAllText(lnk));
        });
    }

    [Fact]
    public void OnlyAppsFolderItemsAreAccepted()
    {
        Assert.Throws<ArgumentException>(() =>
            new ShortcutService().CreateAppsFolderShortcut(Path.Combine(Path.GetTempPath(), "x.lnk"), @"C:\Windows\notepad.exe", null));
    }

    private static void WithTempDirectory(Action<string> test)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("tukifold-appsfolder-tests-");
        try
        {
            test(directory.FullName);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void RunOnSta(Action work) => RunOnSta(() =>
    {
        work();
        return 0;
    });

    /// <remarks>Rethrown as is so the tests can assert on the exception type the App catches.</remarks>
    private static T RunOnSta<T>(Func<T> work)
    {
        T result = default!;
        Exception? error = null;
        Thread thread = new(() =>
        {
            try
            {
                result = work();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        return error is null ? result : throw error;
    }
}
