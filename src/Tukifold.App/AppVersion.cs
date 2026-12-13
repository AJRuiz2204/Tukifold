using System.Reflection;
using Tukifold.Shell.Packaging;
using Windows.ApplicationModel;

namespace Tukifold.App;

/// <summary>The version shown in Settings and the log.</summary>
/// <remarks>
/// Packaged, it is the package version: that is what the Store and "Apps" in Windows Settings show, and the assembly
/// version is not bumped with it (#17). Without identity (development) it falls back to the assembly.
/// </remarks>
internal static class AppVersion
{
    public static Version Current { get; } = Read();

    private static Version Read()
    {
        if (PackageIdentity.HasIdentity())
        {
            PackageVersion version = Package.Current.Id.Version;
            return new Version(version.Major, version.Minor, version.Build, version.Revision);
        }

        return Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
    }
}
