namespace Tukifold.Core.Theming;

/// <summary>A color as four 8-bit channels; alpha is straight (not premultiplied).</summary>
public readonly record struct Rgba(byte A, byte R, byte G, byte B)
{
    public static Rgba Opaque(byte r, byte g, byte b) => new(0xFF, r, g, b);

    public Rgba WithAlpha(byte alpha) => this with { A = alpha };

    /// <summary>
    /// Windows stores the accent in <c>HKCU\Software\Microsoft\Windows\DWM\AccentColor</c> as a DWORD laid out
    /// <c>0xAABBGGRR</c>. The alpha byte there is meaningless for drawing, so the result is opaque.
    /// </summary>
    public static Rgba FromAbgr(uint abgr) => Opaque((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));

    /// <summary>WCAG relative luminance, 0 (black) to 1 (white); alpha is ignored.</summary>
    public double RelativeLuminance()
    {
        return (0.2126 * Linear(R)) + (0.7152 * Linear(G)) + (0.0722 * Linear(B));

        static double Linear(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }

    /// <summary>WCAG contrast ratio between two opaque colors, 1 to 21.</summary>
    public static double Contrast(Rgba first, Rgba second)
    {
        double a = first.RelativeLuminance();
        double b = second.RelativeLuminance();
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>Linear mix toward <paramref name="other"/>; <paramref name="amount"/> 0 keeps this color, 1 gives the other.</summary>
    public Rgba Mix(Rgba other, double amount)
    {
        double t = Math.Clamp(amount, 0, 1);
        return new Rgba(A, Channel(R, other.R), Channel(G, other.G), Channel(B, other.B));

        byte Channel(byte from, byte to) => (byte)Math.Round(from + ((to - from) * t));
    }
}

/// <summary>Brush colors the panel derives from the Windows accent color (RF-12).</summary>
/// <param name="Focus">Keyboard focus ring: opaque, with at least 3:1 contrast against the panel (WCAG 1.4.11).</param>
/// <param name="Selection">Translucent accent fill of the focused cell, so the selection reads at a glance.</param>
/// <param name="ScrollThumb">Overlay scroll bar thumb.</param>
public sealed record AccentPalette(Rgba Focus, Rgba Selection, Rgba ScrollThumb)
{
    /// <summary>Minimum contrast for a non-text indicator such as a focus ring (WCAG 2.2, 1.4.11).</summary>
    public const double MinimumFocusContrast = 3.0;

    /// <summary>The panel's approximate surface color in each theme (its tint over Acrylic), used for the contrast check.</summary>
    public static Rgba Surface(bool dark) => dark ? Rgba.Opaque(0x2B, 0x2B, 0x2B) : Rgba.Opaque(0xEE, 0xEE, 0xEE);

    /// <remarks>
    /// Windows itself uses a lighter accent shade on dark surfaces and a darker one on light surfaces; push the
    /// accent the same way, in small steps, until the focus ring is visible enough on the panel.
    /// </remarks>
    public static AccentPalette For(Rgba accent, bool dark)
    {
        Rgba opaque = accent.WithAlpha(0xFF);
        Rgba surface = Surface(dark);

        Rgba toward = dark ? Rgba.Opaque(0xFF, 0xFF, 0xFF) : Rgba.Opaque(0x00, 0x00, 0x00);
        Rgba focus = opaque;
        for (int step = 1; step <= 10 && Rgba.Contrast(focus, surface) < MinimumFocusContrast; step++)
        {
            focus = opaque.Mix(toward, step / 10.0);
        }

        return new AccentPalette(
            focus,
            opaque.WithAlpha(dark ? (byte)0x40 : (byte)0x30),
            focus.WithAlpha(0xA0));
    }
}
