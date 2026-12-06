using System.Buffers.Binary;

namespace DarkSunSaveEditor.Services;

public sealed record DecodedSprite(int Width, int Height, int[] ArgbPixels);

public static class GameSpriteDecoder
{
    public static int FrameCount(ReadOnlySpan<byte> bitmap)
    {
        if (bitmap.Length < 10)
            throw new InvalidDataException("Bitmap chunk is truncated.");
        var frameCount = ReadUInt16(bitmap, 4);
        if (frameCount == 0 || bitmap.Length < 6 + frameCount * 4)
            throw new InvalidDataException("Bitmap has no valid frame table.");
        return frameCount;
    }

    public static DecodedSprite Decode(
        ReadOnlySpan<byte> bitmap,
        ReadOnlySpan<byte> palette,
        int frame = 0,
        bool flipRleRows = true)
    {
        if (bitmap.Length < 10)
            throw new InvalidDataException("Bitmap chunk is truncated.");
        if (palette.Length != 768)
            throw new InvalidDataException("Palette chunk must contain 256 RGB entries.");

        var frameCount = ReadUInt16(bitmap, 4);
        if (frame < 0 || frame >= frameCount || bitmap.Length < 6 + frameCount * 4)
            throw new InvalidDataException("Bitmap has no valid frame table.");
        var frameOffset = checked((int)ReadUInt32(bitmap, 6 + frame * 4));
        if (frameOffset < 0 || frameOffset + 9 > bitmap.Length)
            throw new InvalidDataException("Bitmap frame points outside its chunk.");

        var width = ReadUInt16(bitmap, frameOffset);
        var height = ReadUInt16(bitmap, frameOffset + 2);
        if (width == 0 || height == 0 || (long)width * height > 16_777_216)
            throw new InvalidDataException("Bitmap dimensions are invalid.");

        var tag = bitmap.Slice(frameOffset + 5, 4);
        byte[] indices;
        if (tag.SequenceEqual("PLNR"u8))
            indices = DecodePlnr(bitmap, frameOffset, width, height);
        else if (tag.SequenceEqual("PLAN"u8))
            indices = DecodePlan(bitmap, frameOffset, width, height);
        else
            indices = DecodeRle(bitmap, frameOffset + 4, width, height, flipRleRows);

        var pixels = new int[indices.Length];
        for (var index = 0; index < indices.Length; index++)
        {
            var paletteIndex = indices[index];
            var offset = paletteIndex * 3;
            var red = Math.Min(255, palette[offset] * 4);
            var green = Math.Min(255, palette[offset + 1] * 4);
            var blue = Math.Min(255, palette[offset + 2] * 4);
            var alpha = paletteIndex == 0 ? 0 : 255;
            pixels[index] = alpha << 24 | red << 16 | green << 8 | blue;
        }
        return new DecodedSprite(width, height, pixels);
    }

    private static byte[] DecodeRle(
        ReadOnlySpan<byte> bytes,
        int position,
        int width,
        int height,
        bool flipRows)
    {
        var output = new byte[checked(width * height)];
        var rowsDecoded = 0;
        while (rowsDecoded < height)
        {
            Ensure(bytes, position, 1);
            var rowNumber = bytes[position++];
            if (rowNumber == 0xff)
                break;
            if (rowNumber >= height)
                throw new InvalidDataException("RLE row is outside the bitmap.");
            var rowStart = (flipRows ? height - rowNumber - 1 : rowNumber) * width;
            rowsDecoded++;

            while (true)
            {
                Ensure(bytes, position, 4);
                var x = (int)bytes[position];
                var flags = bytes[position + 1];
                var compressedLength = bytes[position + 3];
                position += 4;
                if ((flags & 1) != 0)
                    x += 256;
                Ensure(bytes, position, compressedLength);
                var end = position + compressedLength;
                while (position < end)
                {
                    var code = bytes[position++];
                    var runLength = code / 2 + 1;
                    if ((code & 1) == 0)
                    {
                        Ensure(bytes, position, runLength);
                        for (var run = 0; run < runLength; run++, x++)
                            if (x < width)
                                output[rowStart + x] = bytes[position + run];
                        position += runLength;
                    }
                    else
                    {
                        Ensure(bytes, position, 1);
                        var value = bytes[position++];
                        for (var run = 0; run < runLength; run++, x++)
                            if (x < width)
                                output[rowStart + x] = value;
                    }
                }
                if ((flags & 0x80) != 0)
                    break;
            }
        }
        return output;
    }

    private static byte[] DecodePlan(ReadOnlySpan<byte> bytes, int frameOffset, int width, int height)
    {
        Ensure(bytes, frameOffset + 9, 1);
        var bits = bytes[frameOffset + 9];
        var output = new byte[checked(width * height)];
        if (bits == 0)
            return output;
        if (bits > 8)
            throw new InvalidDataException($"Unsupported PLAN symbol width {bits}.");
        var dictionarySize = 1 << bits;
        var dictionaryOffset = frameOffset + 10;
        Ensure(bytes, dictionaryOffset, dictionarySize);
        var reader = new BigEndianBitReader(bytes, dictionaryOffset + dictionarySize);
        for (var index = 0; index < output.Length; index++)
            output[index] = bytes[dictionaryOffset + reader.Read(bits)];
        return output;
    }

    private static byte[] DecodePlnr(ReadOnlySpan<byte> bytes, int frameOffset, int width, int height)
    {
        Ensure(bytes, frameOffset + 9, 1);
        var bits = bytes[frameOffset + 9];
        if (bits is 0 or > 8)
            throw new InvalidDataException($"Unsupported PLNR symbol width {bits}.");
        var dictionarySize = 1 << bits;
        var dictionaryOffset = frameOffset + 10;
        Ensure(bytes, dictionaryOffset, dictionarySize);
        var reader = new BigEndianBitReader(bytes, dictionaryOffset + dictionarySize);
        var output = new byte[checked(width * height)];
        var lastValue = 0;
        var remaining = 0;
        for (var index = 0; index < output.Length; index++)
        {
            if (remaining == 0)
            {
                var first = reader.Read(bits);
                if (first == 0)
                {
                    var second = reader.Read(bits);
                    if (second == 0)
                    {
                        lastValue = 0;
                        remaining = 1;
                    }
                    else
                    {
                        remaining = second + 2;
                    }
                }
                else
                {
                    lastValue = first;
                    remaining = 1;
                }
            }
            remaining--;
            output[index] = bytes[dictionaryOffset + lastValue];
        }
        return output;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(offset, 2));
    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, 4));

    private static void Ensure(ReadOnlySpan<byte> bytes, int offset, int length)
    {
        if (offset < 0 || length < 0 || offset > bytes.Length - length)
            throw new InvalidDataException($"Bitmap data is truncated at offset {offset}.");
    }

    private ref struct BigEndianBitReader
    {
        private readonly ReadOnlySpan<byte> _bytes;
        private int _bitPosition;

        public BigEndianBitReader(ReadOnlySpan<byte> bytes, int startByte)
        {
            _bytes = bytes;
            _bitPosition = checked(startByte * 8);
        }

        public int Read(int count)
        {
            var value = 0;
            for (var bit = 0; bit < count; bit++)
            {
                var byteOffset = _bitPosition / 8;
                if (byteOffset >= _bytes.Length)
                    throw new InvalidDataException("Bitmap bit stream is truncated.");
                var bitOffset = 7 - _bitPosition % 8;
                value = value << 1 | ((_bytes[byteOffset] >> bitOffset) & 1);
                _bitPosition++;
            }
            return value;
        }
    }
}
