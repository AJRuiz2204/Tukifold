namespace Tukifold.Core.Packaging;

/// <summary>
/// Identifiers that App code and <c>Package.appxmanifest</c> must agree on. Kept as constants here, not read from the
/// manifest at run time, because Core cannot see package identity; <c>PackageManifestTests</c> compares both sides.
/// </summary>
public static class PackageManifestNames
{
    /// <summary><c>desktop:StartupTask TaskId</c> of the App application (RF-13).</summary>
    public const string StartupTaskId = "TukifoldStartup";

    /// <summary><c>Application Id</c> that runs <c>App.exe</c> (also the entry point of the package).</summary>
    public const string AppApplicationId = "App";

    /// <summary><c>Application Id</c> that only exists to host the <c>tukifold.exe</c> alias of <c>Launcher.exe</c>.</summary>
    public const string LauncherApplicationId = "Launcher";
}
