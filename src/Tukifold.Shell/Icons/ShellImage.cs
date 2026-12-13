namespace Tukifold.Shell.Icons;

/// <summary>
/// Pixels of a shell image: top-down rows, 4 bytes per pixel in B, G, R, A order, <b>premultiplied</b> alpha
/// (WPF <c>PixelFormats.Pbgra32</c>), stride <c>Width * 4</c>. A plain value so Shell stays free of WPF.
/// </summary>
public sealed record ShellImage(int Width, int Height, byte[] Bgra);
