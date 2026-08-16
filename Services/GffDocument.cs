using System.Buffers.Binary;
using System.Text;

namespace DarkSunSaveEditor.Services;

public sealed record GffChunk(string Kind, int Id, int Offset, int Length, int MetadataOffset);

public sealed class GffDocument
{
    private const uint SegmentedFlag = 0x8000_0000;
    private readonly byte[] _bytes;
    private readonly Dictionary<(string Kind, int Id), GffChunk> _index;

    private GffDocument(string sourcePath, byte[] bytes, List<GffChunk> chunks)
    {
        SourcePath = sourcePath;
        _bytes = bytes;
        Chunks = chunks;
        _index = chunks.ToDictionary(chunk => (chunk.Kind, chunk.Id));
    }

    public string SourcePath { get; }
    public IReadOnlyList<GffChunk> Chunks { get; }

    public static GffDocument Open(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return Parse(path, bytes);
    }

    public static GffDocument Parse(string sourcePath, byte[] bytes)
    {
        if (bytes.Length < 28 || !bytes.AsSpan(0, 4).SequenceEqual("GFFI"u8))
            throw new InvalidDataException($"{sourcePath} is not an SSI GFF file.");

        var version = ReadUInt32(bytes, 4);
        if (version >> 16 != 3)
            throw new InvalidDataException($"Unsupported GFF version 0x{version:x8}.");

        var tocLocation = checked((int)ReadUInt32(bytes, 12));
        var tocLength = checked((int)ReadUInt32(bytes, 16));
        EnsureRange(bytes, tocLocation, tocLength, "table of contents");

        var typesOffset = checked((int)ReadUInt32(bytes, tocLocation));
        var cursor = checked(tocLocation + typesOffset);
        EnsureRange(bytes, cursor, 2, "type count");
        var typeCount = ReadUInt16(bytes, cursor);
        cursor += 2;

        var descriptors = new List<TypeDescriptor>(typeCount);
        for (var typeIndex = 0; typeIndex < typeCount; typeIndex++)
        {
            EnsureRange(bytes, cursor, 8, "type descriptor");
            var kind = Encoding.Latin1.GetString(bytes, cursor, 4);
            var rawCount = ReadUInt32(bytes, cursor + 4);
            cursor += 8;

            if ((rawCount & SegmentedFlag) == 0)
            {
                var entries = new List<IndexedEntry>(checked((int)rawCount));
                for (var entryIndex = 0; entryIndex < rawCount; entryIndex++)
                {
                    EnsureRange(bytes, cursor, 12, $"{kind} entry");
                    entries.Add(new IndexedEntry(
                        ReadInt32(bytes, cursor),
                        checked((int)ReadUInt32(bytes, cursor + 4)),
                        checked((int)ReadUInt32(bytes, cursor + 8)),
                        cursor + 4));
                    cursor += 12;
                }
                descriptors.Add(new IndexedType(kind, entries));
                continue;
            }

            EnsureRange(bytes, cursor, 12, $"{kind} segmented descriptor");
            var segmentCount = ReadInt32(bytes, cursor);
            var segmentLocationIndex = ReadInt32(bytes, cursor + 4);
            var runCount = checked((int)ReadUInt32(bytes, cursor + 8));
            cursor += 12;
            var runs = new List<SegmentRun>(runCount);
            for (var runIndex = 0; runIndex < runCount; runIndex++)
            {
                EnsureRange(bytes, cursor, 8, $"{kind} segment run");
                runs.Add(new SegmentRun(ReadInt32(bytes, cursor), ReadInt32(bytes, cursor + 4)));
                cursor += 8;
            }
            descriptors.Add(new SegmentedType(kind, segmentCount, segmentLocationIndex, runs));
        }

        var gffi = descriptors.OfType<IndexedType>().FirstOrDefault(type => type.Kind == "GFFI");
        var chunks = new List<GffChunk>();
        foreach (var descriptor in descriptors)
        {
            if (descriptor is IndexedType indexed)
            {
                foreach (var entry in indexed.Entries)
                    AddChunk(bytes, chunks, indexed.Kind, entry.Id, entry.Offset, entry.Length, entry.MetadataOffset);
                continue;
            }

            var segmented = (SegmentedType)descriptor;
            if (gffi is null || segmented.LocationIndex < 0 || segmented.LocationIndex >= gffi.Entries.Count)
                throw new InvalidDataException($"{segmented.Kind} has an invalid GFFI table index.");

            var table = gffi.Entries[segmented.LocationIndex];
            EnsureRange(bytes, table.Offset, table.Length, $"{segmented.Kind} secondary table");
            var entryCount = checked((int)ReadUInt32(bytes, table.Offset));
            var ids = segmented.Runs
                .SelectMany(run => Enumerable.Range(run.FirstId, run.Count))
                .ToArray();
            if (entryCount != ids.Length || segmented.Count != ids.Length)
                throw new InvalidDataException($"{segmented.Kind} secondary table count does not match its runs.");

            for (var entryIndex = 0; entryIndex < entryCount; entryIndex++)
            {
                var metadataOffset = checked(table.Offset + 4 + entryIndex * 8);
                EnsureRange(bytes, metadataOffset, 8, $"{segmented.Kind} secondary entry");
                AddChunk(
                    bytes,
                    chunks,
                    segmented.Kind,
                    ids[entryIndex],
                    checked((int)ReadUInt32(bytes, metadataOffset)),
                    checked((int)ReadUInt32(bytes, metadataOffset + 4)),
                    metadataOffset);
            }
        }

        return new GffDocument(sourcePath, bytes, chunks);
    }

    public bool TryGetChunk(string kind, int id, out GffChunk chunk) =>
        _index.TryGetValue((kind, id), out chunk!);

    public GffChunk GetChunk(string kind, int id) =>
        TryGetChunk(kind, id, out var chunk)
            ? chunk
            : throw new InvalidDataException($"Missing GFF chunk {kind}/{id} in {SourcePath}.");

    public ReadOnlySpan<byte> ReadChunk(string kind, int id)
    {
        var chunk = GetChunk(kind, id);
        return _bytes.AsSpan(chunk.Offset, chunk.Length);
    }

    public ReadOnlySpan<byte> ReadChunk(GffChunk chunk) => _bytes.AsSpan(chunk.Offset, chunk.Length);

    public void ReplaceChunk(string kind, int id, ReadOnlySpan<byte> replacement)
    {
        var chunk = GetChunk(kind, id);
        if (replacement.Length != chunk.Length)
            throw new InvalidOperationException(
                $"Replacement for {kind}/{id} must remain {chunk.Length} bytes; got {replacement.Length}.");
        replacement.CopyTo(_bytes.AsSpan(chunk.Offset, chunk.Length));
    }

    public byte[] ToArray() => (byte[])_bytes.Clone();

    private static void AddChunk(
        byte[] bytes,
        List<GffChunk> chunks,
        string kind,
        int id,
        int offset,
        int length,
        int metadataOffset)
    {
        EnsureRange(bytes, offset, length, $"{kind}/{id}");
        chunks.Add(new GffChunk(kind, id, offset, length, metadataOffset));
    }

    private static ushort ReadUInt16(byte[] bytes, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2));

    private static uint ReadUInt32(byte[] bytes, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));

    private static int ReadInt32(byte[] bytes, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4));

    private static void EnsureRange(byte[] bytes, int offset, int length, string label)
    {
        if (offset < 0 || length < 0 || offset > bytes.Length - length)
            throw new InvalidDataException($"Truncated GFF {label} at offset {offset}.");
    }

    private abstract record TypeDescriptor(string Kind);
    private sealed record IndexedType(string TypeKind, List<IndexedEntry> Entries) : TypeDescriptor(TypeKind);
    private sealed record SegmentedType(string TypeKind, int Count, int LocationIndex, List<SegmentRun> Runs) : TypeDescriptor(TypeKind);
    private sealed record IndexedEntry(int Id, int Offset, int Length, int MetadataOffset);
    private sealed record SegmentRun(int FirstId, int Count);
}
