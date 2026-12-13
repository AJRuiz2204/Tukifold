using System.Buffers.Binary;

namespace Tukifold.Core.Icons;

/// <summary>One image of an <c>.ico</c>: a PNG of <see cref="Width"/>×<see cref="Height"/> pixels (1–256).</summary>
public sealed record IcoImage(int Width, int Height, byte[] Png);

/// <summary>
/// Writes a multi-resolution <c>.ico</c> whose entries are PNG-compressed (supported by Windows since Vista). Layout:
/// <c>ICONDIR</c> (6 bytes), one <c>ICONDIRENTRY</c> (16 bytes) per image, then the PNG streams back to back.
/// </summary>
public static class IcoWriter
{
    public const int HeaderSize = 6;
    public const int EntrySize = 16;
    public const int MaxDimension = 256;

    private const ushort IconResourceType = 1;
    private const ushort BitsPerPixel = 32;

    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    public static byte[] ToBytes(IReadOnlyList<IcoImage> images)
    {
        using MemoryStream stream = new();
        Write(stream, images);
        return stream.ToArray();
    }

    /// <exception cref="ArgumentException">No images, too many, a size outside 1–256 or data that is not a PNG.</exception>
    /// <remarks>
    /// ICONDIR starts with a reserved zero word. In each ICONDIRENTRY a byte cannot hold 256, so the format stores that
    /// dimension as 0; byte 2 (palette colors) is 0 for 32-bit images, byte 3 is reserved, and the color planes word is 1.
    /// </remarks>
    public static void Write(Stream destination, IReadOnlyList<IcoImage> images)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(images);
        Validate(images);

        byte[] header = new byte[HeaderSize + (EntrySize * images.Count)];
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(0), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(2), IconResourceType);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), (ushort)images.Count);

        long offset = header.Length;
        for (int i = 0; i < images.Count; i++)
        {
            IcoImage image = images[i];
            Span<byte> entry = header.AsSpan(HeaderSize + (EntrySize * i), EntrySize);

            entry[0] = EncodeDimension(image.Width);
            entry[1] = EncodeDimension(image.Height);
            entry[2] = 0;
            entry[3] = 0;
            BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], BitsPerPixel);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], (uint)image.Png.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[12..], checked((uint)offset));
            offset += image.Png.Length;
        }

        destination.Write(header);
        foreach (IcoImage image in images)
        {
            destination.Write(image.Png);
        }
    }

    private static byte EncodeDimension(int value) => value == MaxDimension ? (byte)0 : (byte)value;

    private static void Validate(IReadOnlyList<IcoImage> images)
    {
        if (images.Count is 0 or > ushort.MaxValue)
        {
            throw new ArgumentException($"An icon needs between 1 and {ushort.MaxValue} images.", nameof(images));
        }

        foreach (IcoImage image in images)
        {
            ArgumentNullException.ThrowIfNull(image);
            if (image.Width is < 1 or > MaxDimension || image.Height is < 1 or > MaxDimension)
            {
                throw new ArgumentException($"Icon images must be 1–{MaxDimension} px; got {image.Width}x{image.Height}.", nameof(images));
            }

            if (image.Png is null || !image.Png.AsSpan().StartsWith(PngSignature))
            {
                throw new ArgumentException("Icon images must be PNG data.", nameof(images));
            }
        }
    }
}
