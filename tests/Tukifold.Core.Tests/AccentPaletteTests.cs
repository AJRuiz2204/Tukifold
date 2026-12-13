using Tukifold.Core.Theming;

namespace Tukifold.Core.Tests;

public sealed class AccentPaletteTests
{
    /// <remarks>
    /// <para>Windows' default blue accent #0078D4 as stored in DWM\AccentColor.</para>
    /// <para>The stored alpha is ignored.</para>
    /// </remarks>
    [Fact]
    public void FromAbgr_ReadsTheDwmByteOrder()
    {
        Assert.Equal(Rgba.Opaque(0x00, 0x78, 0xD4), Rgba.FromAbgr(0xFFD47800));

        Assert.Equal(0xFF, Rgba.FromAbgr(0x00D47800).A);
    }

    /// <remarks>
    /// <para><c>[InlineData(0x00, 0x78, 0xD4)]</c>: default blue</para>
    /// <para><c>[InlineData(0xFF, 0xB9, 0x00)]</c>: gold: too light for a light panel</para>
    /// <para><c>[InlineData(0x10, 0x10, 0x60)]</c>: navy: too dark for a dark panel</para>
    /// <para><c>[InlineData(0x80, 0x80, 0x80)]</c>: gray</para>
    /// </remarks>
    [Theory]
    [InlineData(0x00, 0x78, 0xD4)]
    [InlineData(0xFF, 0xB9, 0x00)]
    [InlineData(0x10, 0x10, 0x60)]
    [InlineData(0x80, 0x80, 0x80)]
    [InlineData(0xFF, 0xFF, 0xFF)]
    [InlineData(0x00, 0x00, 0x00)]
    public void Focus_IsVisibleOnBothThemes(byte r, byte g, byte b)
    {
        foreach (bool dark in new[] { false, true })
        {
            AccentPalette palette = AccentPalette.For(Rgba.Opaque(r, g, b), dark);

            Assert.Equal(0xFF, palette.Focus.A);
            Assert.True(
                Rgba.Contrast(palette.Focus, AccentPalette.Surface(dark)) >= AccentPalette.MinimumFocusContrast,
                $"#{r:X2}{g:X2}{b:X2} on {(dark ? "dark" : "light")}: {Rgba.Contrast(palette.Focus, AccentPalette.Surface(dark)):F2}");
        }
    }

    [Fact]
    public void Focus_KeepsAnAccentThatIsAlreadyVisible()
    {
        Rgba blue = Rgba.Opaque(0x00, 0x78, 0xD4);

        Assert.Equal(blue, AccentPalette.For(blue, dark: false).Focus);
    }

    [Fact]
    public void SelectionAndThumb_AreTranslucent()
    {
        AccentPalette palette = AccentPalette.For(Rgba.Opaque(0x00, 0x78, 0xD4), dark: true);

        Assert.InRange(palette.Selection.A, (byte)1, (byte)0x80);
        Assert.InRange(palette.ScrollThumb.A, (byte)1, (byte)0xFE);
    }

    [Fact]
    public void Contrast_MatchesWcagReferenceValues()
    {
        Assert.Equal(21.0, Rgba.Contrast(Rgba.Opaque(0, 0, 0), Rgba.Opaque(0xFF, 0xFF, 0xFF)), precision: 2);
        Assert.Equal(1.0, Rgba.Contrast(Rgba.Opaque(0x77, 0x77, 0x77), Rgba.Opaque(0x77, 0x77, 0x77)), precision: 2);
    }
}
