using System.Xml.Linq;
using Tukifold.Core.Packaging;

namespace Tukifold.Core.Tests;

/// <summary>Keeps Package.appxmanifest and the constants in code from drifting apart (R2, RF-13, RNF-07).</summary>
public sealed class PackageManifestTests
{
    private static readonly XNamespace Foundation = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
    private static readonly XNamespace Uap = "http://schemas.microsoft.com/appx/manifest/uap/windows10";
    private static readonly XNamespace Uap3 = "http://schemas.microsoft.com/appx/manifest/uap/windows10/3";
    private static readonly XNamespace Desktop = "http://schemas.microsoft.com/appx/manifest/desktop/windows10";
    private static readonly XNamespace Rescap = "http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities";

    private static XElement LoadManifest()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "src", "Tukifold.Package", "Package.appxmanifest");
            if (File.Exists(path))
            {
                return XDocument.Load(path).Root!;
            }
        }

        throw new FileNotFoundException("src/Tukifold.Package/Package.appxmanifest not found above " + AppContext.BaseDirectory);
    }

    private static XElement Application(XElement manifest, string id) =>
        manifest.Element(Foundation + "Applications")!.Elements(Foundation + "Application").Single(a => (string?)a.Attribute("Id") == id);

    [Fact]
    public void ExecutionAliasMatchesLauncherLocator()
    {
        XElement launcher = Application(LoadManifest(), PackageManifestNames.LauncherApplicationId);
        XElement alias = launcher.Descendants(Desktop + "ExecutionAlias").Single();

        Assert.Equal(LauncherLocator.ExecutionAliasFileName, (string?)alias.Attribute("Alias"));
        Assert.Equal(@"Tukifold.App\" + LauncherLocator.LauncherFileName, (string?)launcher.Attribute("Executable"));
    }

    [Fact]
    public void ExecutionAliasLivesInAnApplicationHiddenFromTheStartMenu()
    {
        XElement launcher = Application(LoadManifest(), PackageManifestNames.LauncherApplicationId);

        Assert.Equal("none", (string?)launcher.Element(Uap + "VisualElements")!.Attribute("AppListEntry"));
        Assert.NotNull(launcher.Descendants(Uap3 + "AppExecutionAlias").SingleOrDefault());
    }

    [Fact]
    public void StartupTaskMatchesStartupServiceAndIsEnabledByDefault()
    {
        XElement app = Application(LoadManifest(), PackageManifestNames.AppApplicationId);
        XElement task = app.Descendants(Desktop + "StartupTask").Single();

        Assert.Equal(PackageManifestNames.StartupTaskId, (string?)task.Attribute("TaskId"));
        Assert.Equal("true", (string?)task.Attribute("Enabled"));
    }

    [Fact]
    public void OnlyRunFullTrustIsDeclaredAndTargetsWindows11()
    {
        XElement manifest = LoadManifest();
        List<XElement> capabilities = manifest.Element(Foundation + "Capabilities")!.Elements().ToList();

        XElement only = Assert.Single(capabilities);
        Assert.Equal(Rescap + "Capability", only.Name);
        Assert.Equal("runFullTrust", (string?)only.Attribute("Name"));

        XElement family = manifest.Element(Foundation + "Dependencies")!.Element(Foundation + "TargetDeviceFamily")!;
        Assert.Equal("Windows.Desktop", (string?)family.Attribute("Name"));
        Assert.Equal("10.0.22000.0", (string?)family.Attribute("MinVersion"));
    }

    /// <remarks>The wapproj lays the entry project out in "Tukifold.App\"; Launcher finds App.exe beside itself.</remarks>
    [Fact]
    public void ApplicationsPointAtTheExecutablesNextToEachOther()
    {
        XElement manifest = LoadManifest();

        Assert.Equal(@"Tukifold.App\App.exe", (string?)Application(manifest, PackageManifestNames.AppApplicationId).Attribute("Executable"));
        Assert.Equal(@"Tukifold.App\Launcher.exe", (string?)Application(manifest, PackageManifestNames.LauncherApplicationId).Attribute("Executable"));
    }

    [Fact]
    public void EveryLogoDeclaredInTheManifestHasImageFiles()
    {
        XElement manifest = LoadManifest();
        List<string> declared = manifest.Descendants()
            .SelectMany(e => e.Attributes().Select(a => a.Value).Concat(e.HasElements ? [] : [e.Value]))
            .Where(v => v.StartsWith(@"Images\", StringComparison.Ordinal) && v.EndsWith(".png", StringComparison.Ordinal))
            .Distinct()
            .ToList();
        Assert.NotEmpty(declared);

        string imagesDir = Path.Combine(FindPackageDirectory(), "Images");
        foreach (string logo in declared)
        {
            string stem = Path.GetFileNameWithoutExtension(logo.Replace('\\', '/'));
            Assert.True(
                Directory.EnumerateFiles(imagesDir, stem + ".*png").Any(),
                $"No scaled file for {logo} in {imagesDir}");
        }
    }

    private static string FindPackageDirectory()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "src", "Tukifold.Package");
            if (Directory.Exists(path))
            {
                return path;
            }
        }

        throw new DirectoryNotFoundException("src/Tukifold.Package not found");
    }
}
