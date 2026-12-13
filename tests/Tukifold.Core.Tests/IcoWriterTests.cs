using System.Buffers.Binary;
using Tukifold.Core.Icons;

namespace Tukifold.Core.Tests;

public sealed class IcoWriterTests
{
    private static readonly int[] Sizes = [16, 24, 32, 48, 64, 256];

    private static IcoImage[] Images() =>
        Sizes.Select(s => new IcoImage(s, s, TestPng.Solid(s, s, 0x20, 0x40, 0x80, 0xFF))).ToArray();

    /// <remarks>ICONDIR: reserved word 0, type 1 (icon), then the image count.</remarks>
    [Fact]
    public void Header_DeclaresAnIconWithOneEntryPerImage()
    {
        byte[] ico = IcoWriter.ToBytes(Images());

        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(ico));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2)));
        Assert.Equal(Sizes.Length, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4)));
    }

    [Fact]
    public void Entries_HaveSizesPlanesBitCountAndContiguousOffsets()
    {
        IcoImage[] images = Images();
        byte[] ico = IcoWriter.ToBytes(images);

        int expectedOffset = IcoWriter.HeaderSize + (IcoWriter.EntrySize * images.Length);
        for (int i = 0; i < images.Length; i++)
        {
            Span<byte> entry = ico.AsSpan(IcoWriter.HeaderSize + (IcoWriter.EntrySize * i), IcoWriter.EntrySize);
            int expectedDimension = images[i].Width == 256 ? 0 : images[i].Width;

            Assert.Equal(expectedDimension, entry[0]);
            Assert.Equal(expectedDimension, entry[1]);
            Assert.Equal(0, entry[2]);
            Assert.Equal(0, entry[3]);
            Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]));
            Assert.Equal(32, BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]));
            Assert.Equal((uint)images[i].Png.Length, BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]));
            Assert.Equal((uint)expectedOffset, BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]));
            expectedOffset += images[i].Png.Length;
        }

        Assert.Equal(expectedOffset, ico.Length);
    }

    [Fact]
    public void Size256_IsStoredAsZero()
    {
        byte[] ico = IcoWriter.ToBytes([new IcoImage(256, 256, TestPng.Solid(256, 256, 0, 0, 0, 0))]);

        Assert.Equal(0, ico[IcoWriter.HeaderSize]);
        Assert.Equal(0, ico[IcoWriter.HeaderSize + 1]);
    }

    [Fact]
    public void RoundTrip_EveryEntryPointsAtItsOwnPng()
    {
        IcoImage[] images = Images();
        byte[] ico = IcoWriter.ToBytes(images);

        ushort count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4));
        for (int i = 0; i < count; i++)
        {
            Span<byte> entry = ico.AsSpan(IcoWriter.HeaderSize + (IcoWriter.EntrySize * i), IcoWriter.EntrySize);
            int length = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            int offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            Span<byte> png = ico.AsSpan(offset, length);

            Assert.True(png.SequenceEqual(images[i].Png));
            int declared = entry[0] == 0 ? 256 : entry[0];
            Assert.Equal((declared, declared), TestPng.ReadSize(png));
        }
    }

    [Fact]
    public void Write_AppendsToTheStream()
    {
        using MemoryStream stream = new();
        stream.WriteByte(0xAA);

        IcoWriter.Write(stream, Images());

        Assert.Equal(1 + IcoWriter.ToBytes(Images()).Length, stream.Length);
    }

    [Fact]
    public void InvalidInput_IsRejected()
    {
        byte[] png = TestPng.Solid(16, 16, 0, 0, 0, 0);

        Assert.Throws<ArgumentException>(() => IcoWriter.ToBytes([]));
        Assert.Throws<ArgumentException>(() => IcoWriter.ToBytes([new IcoImage(0, 16, png)]));
        Assert.Throws<ArgumentException>(() => IcoWriter.ToBytes([new IcoImage(257, 257, png)]));
        Assert.Throws<ArgumentException>(() => IcoWriter.ToBytes([new IcoImage(16, 16, [1, 2, 3])]));
    }
}
