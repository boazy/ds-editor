using System.Buffers.Binary;

namespace DarkSunSaveEditor.Services;

internal sealed record RdffBlock(
    sbyte LoadAction,
    short Type,
    short RecordIndex,
    short From,
    int BodyOffset,
    int Length);

internal static class RdffReader
{
    public static bool TryRead(ReadOnlySpan<byte> payload, out List<RdffBlock> blocks)
    {
        blocks = [];
        var position = 0;
        while (position + 10 <= payload.Length)
        {
            var loadAction = unchecked((sbyte)payload[position]);
            if (loadAction == -1)
                return blocks.Count != 0;

            var type = BinaryPrimitives.ReadInt16LittleEndian(payload.Slice(position + 2, 2));
            var recordIndex = BinaryPrimitives.ReadInt16LittleEndian(payload.Slice(position + 4, 2));
            var from = BinaryPrimitives.ReadInt16LittleEndian(payload.Slice(position + 6, 2));
            var length = BinaryPrimitives.ReadInt16LittleEndian(payload.Slice(position + 8, 2));
            if (length < 0 || position + 10 + length > payload.Length)
                return false;

            blocks.Add(new RdffBlock(loadAction, type, recordIndex, from, position + 10, length));
            position += 10 + length;
        }
        return blocks.Count != 0 && position == payload.Length;
    }
}
