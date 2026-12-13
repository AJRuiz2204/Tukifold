using Tukifold.Core.Packaging;

namespace Tukifold.Core.Tests;

public sealed class LauncherLocatorTests
{
    private const string Alias = @"C:\Users\ana\AppData\Local\Microsoft\WindowsApps\tukifold.exe";
    private const string Beside = @"C:\dev\tukifold\App\bin\Launcher.exe";
    private const string Override = @"C:\dev\tukifold\Launcher\bin\Launcher.exe";

    private static Func<string, bool> Existing(params string[] paths) => new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase).Contains;

    [Fact]
    public void ExecutionAlias_WinsWhenItExists()
    {
        LauncherTarget? target = LauncherLocator.Resolve(Alias, Beside, Override, Existing(Alias, Beside, Override));

        Assert.Equal(new LauncherTarget(Alias, LauncherTargetSource.ExecutionAlias), target);
    }

    [Fact]
    public void WithoutAlias_UsesTheLauncherNextToTheApp()
    {
        LauncherTarget? target = LauncherLocator.Resolve(Alias, Beside, Override, Existing(Beside, Override));

        Assert.Equal(new LauncherTarget(Beside, LauncherTargetSource.BesideApp), target);
    }

    [Fact]
    public void EnvironmentOverride_IsTheLastResort_AndMayBeQuoted()
    {
        LauncherTarget? target = LauncherLocator.Resolve(Alias, Beside, $"  \"{Override}\" ", Existing(Override));

        Assert.Equal(new LauncherTarget(Override, LauncherTargetSource.EnvironmentOverride), target);
    }

    [Fact]
    public void NothingExists_ReturnsNull()
    {
        Assert.Null(LauncherLocator.Resolve(Alias, Beside, Override, Existing()));
        Assert.Null(LauncherLocator.Resolve(null, null, null, Existing()));
    }

    [Theory]
    [InlineData(@"Launcher.exe")]
    [InlineData(@"..\Launcher.exe")]
    [InlineData(@"C:\dev\Launcher.bat")]
    [InlineData(@"C:\dev\Laun|cher.exe")]
    public void Override_MustBeAnAbsoluteExe(string value)
    {
        Assert.Null(LauncherLocator.Resolve(null, null, value, static _ => true));
    }

    [Fact]
    public void AliasName_IsABareExeName()
    {
        Assert.EndsWith(".exe", LauncherLocator.ExecutionAliasFileName, StringComparison.Ordinal);
        Assert.DoesNotContain('\\', LauncherLocator.ExecutionAliasFileName);
    }
}
