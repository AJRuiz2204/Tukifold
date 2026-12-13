using System.IO;

namespace Tukifold.App;

/// <summary>Where the resident process keeps its own data.</summary>
/// <remarks>
/// Packaged: the package's <c>LocalState</c>, by its real path. Writing to <c>%LOCALAPPDATA%\Tukifold</c> from inside
/// the MSIX is silently redirected to <c>LocalCache\Local</c>, so the paths the app hands out (each folder
/// <c>.lnk</c>'s <c>IconLocation</c>, "Abrir carpeta de datos") would not exist for Explorer, which runs outside the
/// package. <c>LocalState</c> still goes away on uninstall (ARCHITECTURE.md, "Modelo de datos"). Shortcuts are the
/// opposite and live in Documents (ADR 0008).
/// </remarks>
internal sealed record AppPaths(string DataDirectory)
{
    /// <summary>Provisional product name; also the folder under Documents for moved shortcuts.</summary>
    public const string ProductFolderName = "Tukifold";

    public string FoldersFile => Path.Combine(DataDirectory, "folders.json");

    public string LogsDirectory => Path.Combine(DataDirectory, "logs");

    /// <summary>Composite folder icons <c>{id}-{hash}.ico</c> (R8). Regenerated if deleted, so it is a cache.</summary>
    public string IconsDirectory => Path.Combine(DataDirectory, "icons");

    public static AppPaths Resolve() =>
        new(Tukifold.Shell.Packaging.PackageIdentity.HasIdentity()
            ? Windows.Storage.ApplicationData.Current.LocalFolder.Path
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                ProductFolderName));
}
