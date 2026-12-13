using Tukifold.Core.Icons;
using Tukifold.Shell.Icons;
using Tukifold.Shell.Shortcuts;

namespace Tukifold.Shell.Tests;

/// <remarks>Needs a signed-in Windows session; skipped elsewhere. Run by hand, not in CI.</remarks>
public sealed class IconIntegrationTests
{
    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    public IconIntegrationTests()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs the Windows Shell.");
    }

    /// <remarks>
    /// <para>BIGGERSIZEOK allows more than asked; the composer scales whatever comes back.</para>
    /// <para>Not a blank bitmap, and premultiplied: no color channel above its alpha.</para>
    /// </remarks>
    [Theory]
    [InlineData(32)]
    [InlineData(256)]
    public void IconExtractor_ReadsNotepad(int size)
    {
        ShellImage? image = RunOnSta(() => IconExtractor.TryGetImage(Notepad, size));

        Assert.NotNull(image);
        Assert.True(image.Width > 0 && image.Height > 0, $"Got {image.Width}x{image.Height} for {size}");
        Assert.Equal(image.Width * image.Height * 4, image.Bgra.Length);

        bool visible = false;
        for (int i = 0; i < image.Bgra.Length; i += 4)
        {
            byte a = image.Bgra[i + 3];
            visible |= a != 0;
            Assert.True(image.Bgra[i] <= a && image.Bgra[i + 1] <= a && image.Bgra[i + 2] <= a, $"Pixel {i / 4} is not premultiplied");
        }

        Assert.True(visible, "Every pixel is transparent");
    }

    [Fact]
    public void IconExtractor_ReturnsNullForAMissingItem()
    {
        string missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lnk");

        Assert.Null(RunOnSta(() => IconExtractor.TryGetImage(missing, 32)));
    }

    /// <remarks>Everything else in the link is preserved.</remarks>
    [Fact]
    public void SetIcon_RoundTripsThroughDisk()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("tukifold-icon-tests-");
        try
        {
            ShortcutService service = new();
            string lnk = Path.Combine(directory.FullName, "Juegos.lnk");
            string ico = Path.Combine(directory.FullName, "folder-0123456789abcdef.ico");
            File.WriteAllBytes(ico, IcoWriter.ToBytes([new IcoImage(16, 16, MinimalPng)]));

            service.CreateFolderShortcut(lnk, Notepad, "--open {8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", null, "test");
            service.SetIcon(lnk, ico);
            ShellNotify.ItemUpdated(lnk);

            ShortcutInfo info = service.Read(lnk);
            Assert.Equal(ico, info.IconLocation, ignoreCase: true);
            Assert.Equal(0, info.IconIndex);

            Assert.Equal(Notepad, info.TargetPath, ignoreCase: true);
            Assert.Equal("--open {8f1c2a90-3b4e-4c1d-9a7e-1f2b3c4d5e6f}", info.Arguments);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <remarks>1x1 transparent PNG; SetIcon only stores the location, it does not parse the file.</remarks>
    private static readonly byte[] MinimalPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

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

        return error is null ? result : throw new InvalidOperationException("STA work failed", error);
    }
}
