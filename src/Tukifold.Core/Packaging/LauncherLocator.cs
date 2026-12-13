using Tukifold.Core.Models;

namespace Tukifold.Core.Packaging;

public enum LauncherTargetSource
{
    /// <summary><c>%LOCALAPPDATA%\Microsoft\WindowsApps\&lt;alias&gt;</c>: the only target that survives updates (R2, ADR 0005).</summary>
    ExecutionAlias,

    /// <summary><c>Launcher.exe</c> next to <c>App.exe</c>: unpackaged runs where both were built into one directory.</summary>
    BesideApp,

    /// <summary>The path in <see cref="LauncherLocator.OverrideVariable"/>, for development without the package.</summary>
    EnvironmentOverride,
}

public sealed record LauncherTarget(string Path, LauncherTargetSource Source);

/// <summary>Chooses what a new folder <c>.lnk</c> points to. Pure: the caller supplies the candidate paths and the file check.</summary>
public static class LauncherLocator
{
    /// <summary>Execution alias of <c>Launcher.exe</c>.</summary>
    /// <remarks>
    /// Must match desktop:ExecutionAlias Alias in src/Tukifold.Package/Package.appxmanifest; PackageManifestTests reads
    /// the manifest and fails if they drift.
    /// </remarks>
    public const string ExecutionAliasFileName = "tukifold.exe";

    public const string LauncherFileName = "Launcher.exe";

    /// <summary>Development override: full path to a built <c>Launcher.exe</c>.</summary>
    public const string OverrideVariable = "TUKIFOLD_LAUNCHER";

    /// <summary>
    /// First existing of: execution alias, launcher next to the App, environment override. <see langword="null"/>
    /// when none exists; the caller must then refuse to create the shortcut rather than point it at nothing.
    /// </summary>
    public static LauncherTarget? Resolve(
        string? executionAliasPath,
        string? besideAppPath,
        string? overrideValue,
        Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(fileExists);

        if (IsUsable(executionAliasPath, fileExists))
        {
            return new(executionAliasPath!, LauncherTargetSource.ExecutionAlias);
        }

        if (IsUsable(besideAppPath, fileExists))
        {
            return new(besideAppPath!, LauncherTargetSource.BesideApp);
        }

        string? overridePath = NormalizeOverride(overrideValue);
        return IsUsable(overridePath, fileExists) ? new(overridePath!, LauncherTargetSource.EnvironmentOverride) : null;
    }

    /// <remarks>People paste paths from Explorer's "Copy as path", which adds quotes.</remarks>
    private static string? NormalizeOverride(string? value) => value?.Trim().Trim('"').Trim();

    private static bool IsUsable(string? path, Func<string, bool> fileExists) =>
        !string.IsNullOrWhiteSpace(path) &&
        ShortcutFiles.IsWindowsAbsolutePath(path) &&
        !ShortcutFiles.ContainsForbiddenCharacters(path) &&
        path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
        fileExists(path);
}
