using Windows.Win32;
using Windows.Win32.Foundation;

namespace Tukifold.Shell.Packaging;

public static class PackageIdentity
{
    /// <summary>
    /// Whether this process runs with MSIX package identity. Without it (a development build run from <c>bin</c>)
    /// package-only APIs such as <c>StartupTask</c> throw, so callers check this first.
    /// </summary>
    /// <remarks>
    /// Asking for the length only: a packaged process answers "buffer too small", an unpackaged one "no package".
    /// </remarks>
    public static bool HasIdentity()
    {
        uint length = 0;
        WIN32_ERROR result = PInvoke.GetCurrentPackageFullName(ref length, null);
        return result != WIN32_ERROR.APPMODEL_ERROR_NO_PACKAGE;
    }
}
