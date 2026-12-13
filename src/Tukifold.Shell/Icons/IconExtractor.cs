using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Shell;

namespace Tukifold.Shell.Icons;

/// <summary>
/// The icon Explorer shows for an item, through <c>IShellItemImageFactory</c>: works for <c>.lnk</c>/<c>.url</c>
/// paths, executables and <c>shell:AppsFolder\&lt;AUMID&gt;</c> (Store apps) alike (RF-02).
/// </summary>
/// <remarks>
/// Call from an STA thread other than the UI thread: extraction may load shell extensions and can block (e.g. a link
/// to an unreachable network path). Nothing is cached; every call creates and releases its own COM objects (R5).
/// </remarks>
public static class IconExtractor
{
    public const int MaxSize = 1024;

    /// <summary>
    /// Image of at least <paramref name="size"/> px (<c>SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK</c>: the icon, never a
    /// content thumbnail; a larger image may come back and the caller scales it). <see langword="null"/> on any failure.
    /// </summary>
    /// <param name="parsingName">Full file system path or a <c>shell:</c> parsing name.</param>
    public static unsafe ShellImage? TryGetImage(string parsingName, int size)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parsingName);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, MaxSize);

        IShellItemImageFactory? factory = null;
        try
        {
            if (PInvoke.SHCreateItemFromParsingName(parsingName, null, out factory).Failed || factory is null)
            {
                return null;
            }

            HBITMAP bitmap = default;
            factory.GetImage(new SIZE(size, size), SIIGBF.SIIGBF_ICONONLY | SIIGBF.SIIGBF_BIGGERSIZEOK, &bitmap);
            try
            {
                return bitmap.IsNull ? null : ReadPixels(bitmap);
            }
            finally
            {
                if (!bitmap.IsNull)
                {
                    PInvoke.DeleteObject(bitmap);
                }
            }
        }
        catch (Exception ex) when (ex is ExternalException or InvalidCastException or UnauthorizedAccessException
                                       or FileNotFoundException or DirectoryNotFoundException or ArgumentException)
        {
            return null;
        }
        finally
        {
            if (factory is not null)
            {
                Marshal.ReleaseComObject(factory);
            }
        }
    }

    /// <remarks>Negative height asks GetDIBits for top-down rows; 32 bpp BI_RGB rows need no padding.</remarks>
    private static unsafe ShellImage? ReadPixels(HBITMAP bitmap)
    {
        BITMAP info;
        if (PInvoke.GetObject(bitmap, sizeof(BITMAP), &info) == 0 || info.bmWidth <= 0 || info.bmHeight == 0)
        {
            return null;
        }

        int width = info.bmWidth;
        int height = Math.Abs(info.bmHeight);
        if (width > MaxSize * 2 || height > MaxSize * 2)
        {
            return null;
        }

        BITMAPINFO header = new()
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB,
            },
        };

        byte[] pixels = new byte[width * height * 4];
        HDC dc = PInvoke.CreateCompatibleDC(HDC.Null);
        if (dc.IsNull)
        {
            return null;
        }

        int lines;
        try
        {
            fixed (byte* p = pixels)
            {
                lines = PInvoke.GetDIBits(dc, bitmap, 0, (uint)height, p, &header, DIB_USAGE.DIB_RGB_COLORS);
            }
        }
        finally
        {
            PInvoke.DeleteDC(dc);
        }

        if (lines != height)
        {
            return null;
        }

        NormalizeToPremultiplied(pixels);
        return new ShellImage(width, height, pixels);
    }

    /// <summary>
    /// The factory documents no alpha format. Shell bitmaps are meant for <c>AlphaBlend</c> and come premultiplied;
    /// two exceptions are handled so callers can always assume premultiplied BGRA: no alpha at all (every A is 0, an
    /// opaque 24-bit source) and straight alpha (some color channel above its alpha, impossible when premultiplied).
    /// </summary>
    /// <remarks>
    /// shortcut: the straight-alpha check is a heuristic; if icons on Windows show dark fringes or halos, compare with
    /// WTS_ALPHATYPE from IThumbnailProvider and decide per item instead.
    /// </remarks>
    private static void NormalizeToPremultiplied(Span<byte> bgra)
    {
        bool anyAlpha = false;
        bool straight = false;
        for (int i = 0; i < bgra.Length; i += 4)
        {
            byte a = bgra[i + 3];
            anyAlpha |= a != 0;
            straight |= bgra[i] > a || bgra[i + 1] > a || bgra[i + 2] > a;
        }

        if (!anyAlpha)
        {
            for (int i = 3; i < bgra.Length; i += 4)
            {
                bgra[i] = 0xFF;
            }

            return;
        }

        if (!straight)
        {
            return;
        }

        for (int i = 0; i < bgra.Length; i += 4)
        {
            byte a = bgra[i + 3];
            bgra[i] = (byte)((bgra[i] * a + 127) / 255);
            bgra[i + 1] = (byte)((bgra[i + 1] * a + 127) / 255);
            bgra[i + 2] = (byte)((bgra[i + 2] * a + 127) / 255);
        }
    }
}
