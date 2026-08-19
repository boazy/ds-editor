using System.Buffers.Binary;
using System.Text;
using DarkSunSaveEditor.Models;
using DarkSunSaveEditor.Services;

namespace DarkSunSaveEditor.Tests;

public sealed class SaveGameCodecTests
{
    [Fact]
    public void PsionicTaxonomyMovesDominationIntoTelepathy()
    {
        Assert.Equal("Psionic · Psychometabolism", GameDataCatalog.PsionicCategory(19));
        Assert.Equal("Psionic · Telepathy", GameDataCatalog.PsionicCategory(20));
    }

    [Fact]
    public void RavagerDiscoveryUsesCompanionCharacterStateFromSelectedSaveDirectory()
    {
        using var game = new TempDirectory();
        using var saves = new TempDirectory();
        var worldPath = saves.WriteGff("SAVE01.SAV");
        var characterPath = saves.WriteGff("CHARSAVE.GFF");

        GameInstall install = new RavagerInstall(game.Path);
        var save = Assert.Single(new SaveGameService().Discover(install, saves.Path));

        Assert.Equal(System.IO.Path.GetFullPath(worldPath), save.WorldStatePath);
        Assert.Equal(System.IO.Path.GetFullPath(characterPath), save.CharacterStatePath);
    }

    [Fact]
    public void RavagerDiscoveryRejectsDirectoryWithoutCompanionCharacterState()
    {
        using var game = new TempDirectory();
        using var saves = new TempDirectory();
        saves.WriteGff("SAVE01.SAV");
        GameInstall install = new RavagerInstall(game.Path);

        var error = Assert.Throws<FileNotFoundException>(
            () => new SaveGameService().Discover(install, saves.Path));

        Assert.Contains("CHARSAVE.GFF", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RavagerUsesWorldPartyReferencesAndSkipsShortItemBlocks()
    {
        using var directory = new TempDirectory();
        var party = new[]
        {
            (Id: 36, Reference: (short)-32744, Name: "Clk'whrr"),
            (Id: 37, Reference: (short)-32745, Name: "Meggyn"),
            (Id: 38, Reference: (short)-32746, Name: "Zontorra"),
            (Id: 39, Reference: (short)-32747, Name: "Borzak"),
        };
        var worldCombat = new byte[4 * 49];
        var worldCharacters = new byte[4 * 66];
        var characterChunks = new List<Chunk>();
        for (var index = 0; index < party.Length; index++)
        {
            var (id, reference, name) = party[index];
            var combat = RavagerCombat(name, 20 + index, (short)(3 - index));
            var character = RavagerCharacter((uint)(1_000 + index), (ushort)(100 + index), reference);
            if (index == 0)
            {
                WriteUInt32(character, 4, 0x1122_3344);
                WriteUInt16(character, 10, 0x5566);
                var shortItem = new byte[21];
                WriteInt16(shortItem, 0, -999);
                shortItem[18] = 5;
                shortItem[19] = 7;
                shortItem[20] = 36;
                var item = new byte[23];
                WriteInt16(item, 0, -831);
                WriteUInt16(item, 2, 1);
                WriteInt16(item, 10, 55);
                WriteUInt16(item, 14, 3);
                item[18] = 5;
                item[19] = 7;
                item[20] = 36;
                item[21] = 4;
                item[22] = 1;
                characterChunks.Add(new Chunk("CHAR", id, BuildRdff(combat, character, shortItem, item)));
            }
            else
            {
                characterChunks.Add(new Chunk("CHAR", id, BuildRdff(combat, character)));
            }
            characterChunks.Add(new Chunk("CACT", id, Int16Bytes(reference)));
            var spells = new byte[5];
            if (index == 0)
                spells[4] = 1; // Spell 32: Lightning Bolt.
            characterChunks.Add(new Chunk("SPST", id, spells));
            RavagerCombat(name, 50 + index, (short)index).CopyTo(worldCombat, index * 49);
            RavagerCharacter((uint)(10_000 + index), (ushort)(200 + index), reference)
                .CopyTo(worldCharacters, index * 66);
        }

        foreach (var (id, _, name) in new[]
                 {
                     (Id: 50, Reference: (short)-32750, Name: "Damaris"),
                     (Id: 51, Reference: (short)-32751, Name: "T'Sharr"),
                     (Id: 52, Reference: (short)-32752, Name: "Terrannus"),
                     (Id: 53, Reference: (short)-32753, Name: "Hamonde"),
                 })
        {
            characterChunks.Add(new Chunk(
                "CHAR",
                id,
                BuildRdff(RavagerCombat(name, 1, (short)(id - 50)), RavagerCharacter(1, 1, 0))));
        }

        var characterPath = directory.WriteGff("CHARSAVE.GFF", [.. characterChunks]);
        var worldPath = directory.WriteGff(
            "SAVE01.SAV",
            new Chunk("SAVE", 5, worldCombat),
            new Chunk("SAVE", 6, worldCharacters),
            new Chunk("SAVE", 39, UInt32Bytes(250)));
        var itemNames = Enumerable.Range(0, 36)
            .Select(index => index == 35 ? "Helm" : $"Item {index}");
        var resourceChunks = new List<Chunk>
        {
            new("TEXT", 1000, Encoding.Latin1.GetBytes(string.Join("\r\n", itemNames))),
        };
        resourceChunks.AddRange(Enumerable.Range(0, 33)
            .Select(index => new Chunk("DATA", index, RavagerSpellData(index == 32 ? "LIGHTNING BOLT" : $"Spell {index}"))));
        directory.WriteGff("RESOURCE.GFF", [.. resourceChunks]);

        GameInstall install = new RavagerInstall(directory.Path);
        var info = new SaveGameInfo("Save 01", worldPath, characterPath, DateTime.Now, false);
        var codec = new GameSaveCodec(new AtomicFileWriter());
        var session = codec.Load(install, info);

        Assert.Equal(["Clk'whrr", "Meggyn", "Zontorra", "Borzak"], session.PartyMembers.Select(member => member.Name));
        Assert.DoesNotContain(session.PartyMembers, member => member.Name is "Damaris" or "T'Sharr");
        var member = session.PartyMembers[0];
        var inventory = Assert.Single(member.Inventory);
        Assert.Equal("Helm", inventory.Name);
        Assert.Equal("Head", inventory.Location);
        Assert.Equal(4, inventory.Bonus);
        var lightningBolt = Assert.Single(member.Abilities, ability => ability.Name == "LIGHTNING BOLT");
        Assert.True(lightningBolt.Learned);

        member.CurrentHitPoints = 321;
        member.MaximumHitPoints = 432;
        member.Experience = 12_345;
        inventory.Bonus = 9;
        lightningBolt.Learned = false;
        session.PartyMoney = 9_876;
        codec.Save(session);

        var savedWorld = GffDocument.Open(worldPath);
        var savedWorldCombat = savedWorld.ReadChunk("SAVE", 5);
        var savedWorldCharacter = savedWorld.ReadChunk("SAVE", 6);
        Assert.Equal((short)321, BinaryPrimitives.ReadInt16LittleEndian(savedWorldCombat));
        Assert.Equal((uint)12_345, ReadUInt32(savedWorldCharacter, 0));
        Assert.Equal((ushort)432, ReadUInt16(savedWorldCharacter, 8));

        var savedCharacter = GffDocument.Open(characterPath).ReadChunk("CHAR", 36);
        var characterBodyOffset = 10 + 49 + 10;
        Assert.Equal((uint)12_345, ReadUInt32(savedCharacter, characterBodyOffset));
        Assert.Equal(0x1122_3344u, ReadUInt32(savedCharacter, characterBodyOffset + 4));
        Assert.Equal((ushort)432, ReadUInt16(savedCharacter, characterBodyOffset + 8));
        Assert.Equal((ushort)0x5566, ReadUInt16(savedCharacter, characterBodyOffset + 10));
        var itemBodyOffset = characterBodyOffset + 66 + 10 + 21 + 10;
        Assert.Equal(7, savedCharacter[itemBodyOffset + 19]);
        Assert.Equal(5, savedCharacter[itemBodyOffset + 18]);
        Assert.Equal(9, savedCharacter[itemBodyOffset + 21]);
        Assert.Equal(9_876u, ReadUInt32(savedWorld.ReadChunk("SAVE", 39), 0));
        Assert.False(codec.Load(install, info).PartyMembers[0].Abilities
            .Single(ability => ability.Name == "LIGHTNING BOLT").Learned);
        Assert.Contains(Directory.EnumerateFiles(directory.Path), path => path.Contains(".bak.", StringComparison.Ordinal));
    }

    [Fact]
    public void ShatteredLandsSaveRoundTripsCompanionInventoryAndAbilities()
    {
        using var directory = new TempDirectory();
        var combat = new byte[58];
        WriteInt16(combat, 0, 30);
        WriteInt16(combat, 2, 15);
        WriteInt16(combat, 8, -1);
        WriteInt16(combat, 10, -1);
        WriteInt16(combat, 12, -1);
        combat.AsSpan(34, 6).Fill(12);
        WriteFixedString(combat.AsSpan(40, 18), "Sadira");

        var character = new byte[72];
        WriteUInt32(character, 0, 2_000);
        WriteUInt32(character, 4, 0x2233_4455);
        WriteUInt16(character, 8, 120);
        WriteUInt16(character, 10, 0x6677);
        WriteUInt16(character, 12, 30);
        character.AsSpan(27, 6).Fill(12);

        var item = new byte[21];
        WriteInt16(item, 0, -100);
        WriteUInt16(item, 2, 2);
        WriteUInt16(item, 14, 3);
        item[17] = 3;
        item[18] = 0;
        item[19] = 2;

        var savePath = directory.WriteGff(
            "SAVE01.SAV",
            new Chunk("SAVE", 5, combat),
            new Chunk("SAVE", 6, character),
            new Chunk("SAVE", 38, UInt32Bytes(500)));
        var companionPath = directory.WriteGff(
            "CHARSAVE.GFF",
            new Chunk("CHAR", 15, BuildRdff(combat, character[..71], item)),
            new Chunk("SPST", 15, [0]),
            new Chunk("PSIN", 15, [0]));
        var itemName = new byte[25];
        WriteFixedString(itemName, "Test Sword");
        directory.WriteGff("GPLDATA.GFF", new Chunk("NAME", 1, itemName));
        directory.WriteGff(
            "RESOURCE.GFF",
            new Chunk("SPIN", 1, Encoding.Latin1.GetBytes("Magic Missile: spell")),
            new Chunk("SPIN", 139, Encoding.Latin1.GetBytes("Mind Blank: power")));

        GameInstall install = new ShatteredLandsInstall(directory.Path);
        var info = new SaveGameInfo("Save 01", savePath, companionPath, DateTime.Now, false);
        var codec = new GameSaveCodec(new AtomicFileWriter());
        var session = codec.Load(install, info);
        var member = Assert.Single(session.PartyMembers);
        var inventory = Assert.Single(member.Inventory);
        Assert.Equal("Test Sword", inventory.Name);
        Assert.Equal(2, member.Abilities.Count);

        member.MaximumHitPoints = 432;
        member.Experience = 54_321;
        inventory.Quantity = 9;
        inventory.Charges = 8;
        inventory.Bonus = 7;
        foreach (var ability in member.Abilities)
            ability.Learned = true;
        session.PartyMoney = 7_654;
        codec.Save(session);

        var reloaded = codec.Load(install, info);
        var savedMember = Assert.Single(reloaded.PartyMembers);
        var savedItem = Assert.Single(savedMember.Inventory);
        Assert.Equal(9, savedItem.Quantity);
        Assert.Equal(8, savedItem.Charges);
        Assert.Equal(7, savedItem.Bonus);
        Assert.All(savedMember.Abilities, ability => Assert.True(ability.Learned));

        var saved = GffDocument.Open(savePath);
        var savedCharacter = saved.ReadChunk("SAVE", 6);
        Assert.Equal(54_321u, ReadUInt32(savedCharacter, 0));
        Assert.Equal(0x2233_4455u, ReadUInt32(savedCharacter, 4));
        Assert.Equal((ushort)432, ReadUInt16(savedCharacter, 8));
        Assert.Equal((ushort)0x6677, ReadUInt16(savedCharacter, 10));
        Assert.Equal(7_654u, ReadUInt32(saved.ReadChunk("SAVE", 38), 0));

        var savedCompanion = GffDocument.Open(companionPath).ReadChunk("CHAR", 15);
        var companionCharacterOffset = 10 + combat.Length + 10;
        Assert.Equal(0x2233_4455u, ReadUInt32(savedCompanion, companionCharacterOffset + 4));
        Assert.Equal((ushort)0x6677, ReadUInt16(savedCompanion, companionCharacterOffset + 10));
    }

    [Fact]
    public void GameDirectoryDetectionFindsRavagerNestedInMacApplicationResourcesWithTrailingSeparator()
    {
        using var directory = new TempDirectory();
        var application = Path.Combine(directory.Path, "Dark Sun.app");
        var game = Path.Combine(application, "Contents", "Resources", "dos", "game");
        Directory.CreateDirectory(game);
        foreach (var file in new[] { "DSUN.EXE", "RESOURCE.GFF", "GPLDATA.GFF", "CHARSAVE.GFF", "OBJEX.GFF", "ITEMS.BIN" })
            File.WriteAllBytes(Path.Combine(game, file), []);

        var install = new GameDirectoryService().Detect($"{application}{Path.DirectorySeparatorChar}");

        Assert.Equal(GameKind.WakeOfTheRavager, install.Kind());
        Assert.Equal(Path.GetFullPath(game), install.RootPath());
    }

    private static byte[] RavagerCombat(string name, int hitPoints, short characterIndex)
    {
        var combat = new byte[49];
        WriteInt16(combat, 0, checked((short)hitPoints));
        WriteInt16(combat, 2, 10);
        WriteInt16(combat, 4, characterIndex);
        WriteInt16(combat, 8, -1);
        WriteInt16(combat, 10, -1);
        WriteInt16(combat, 12, -1);
        combat.AsSpan(25, 6).Fill(10);
        WriteFixedString(combat.AsSpan(33, 16), name);
        return combat;
    }

    private static byte[] RavagerCharacter(uint experience, ushort maximumHitPoints, short reference)
    {
        var character = new byte[66];

        WriteUInt32(character, 0, experience);
        WriteUInt16(character, 8, maximumHitPoints);
        WriteUInt16(character, 12, 20);
        WriteInt16(character, 14, reference);
        character.AsSpan(21, 6).Fill(10);
        return character;
    }
    private static byte[] RavagerSpellData(string name)
    {
        var bytes = new byte[64];
        WriteFixedString(bytes.AsSpan(32, 32), name);
        return bytes;
    }

    private static byte[] Int16Bytes(short value)
    {
        var bytes = new byte[2];
        WriteInt16(bytes, 0, value);
        return bytes;
    }

    private static byte[] BuildRdff(params byte[][] bodies)
    {
        using var stream = new MemoryStream();
        for (short index = 0; index < bodies.Length; index++)
        {
            var header = new byte[10];
            header[1] = checked((byte)bodies.Length);
            BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(4), index);
            BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(8), checked((short)bodies[index].Length));
            stream.Write(header);
            stream.Write(bodies[index]);
        }
        return stream.ToArray();
    }

    private static byte[] BuildGff(params Chunk[] chunks)
    {
        var grouped = chunks.GroupBy(chunk => chunk.Kind).ToArray();
        var dataLength = chunks.Sum(chunk => chunk.Data.Length);
        var tocLocation = 28 + dataLength;
        var tocLength = 8 + 2 + grouped.Sum(group => 8 + group.Count() * 12);
        var bytes = new byte[tocLocation + tocLength];
        "GFFI"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x0003_0000);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), checked((uint)tocLocation));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), checked((uint)tocLength));

        var offsets = new Dictionary<Chunk, int>();
        var dataOffset = 28;
        foreach (var chunk in chunks)
        {
            offsets[chunk] = dataOffset;
            chunk.Data.CopyTo(bytes, dataOffset);
            dataOffset += chunk.Data.Length;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(tocLocation), 8);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(tocLocation + 4), checked((uint)tocLength));
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(tocLocation + 8), checked((ushort)grouped.Length));
        var cursor = tocLocation + 10;
        foreach (var group in grouped)
        {
            Encoding.Latin1.GetBytes(group.Key, bytes.AsSpan(cursor, 4));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(cursor + 4), checked((uint)group.Count()));
            cursor += 8;
            foreach (var chunk in group)
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(cursor), chunk.Id);
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(cursor + 4), checked((uint)offsets[chunk]));
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(cursor + 8), checked((uint)chunk.Data.Length));
                cursor += 12;
            }
        }
        return bytes;
    }

    private static byte[] UInt32Bytes(uint value)
    {
        var bytes = new byte[4];
        WriteUInt32(bytes, 0, value);
        return bytes;
    }

    private static void WriteFixedString(Span<byte> target, string value)
    {
        target.Clear();
        Encoding.Latin1.GetBytes(value, target);
    }

    private static void WriteInt16(Span<byte> bytes, int offset, short value) =>
        BinaryPrimitives.WriteInt16LittleEndian(bytes[offset..], value);

    private static void WriteUInt16(Span<byte> bytes, int offset, ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(bytes[offset..], value);

    private static void WriteUInt32(Span<byte> bytes, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[offset..], value);

    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]);

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);

    private sealed record Chunk(string Kind, int Id, byte[] Data);

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"ds-editor-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string WriteGff(string fileName, params Chunk[] chunks)
        {
            var path = System.IO.Path.Combine(Path, fileName);
            File.WriteAllBytes(path, BuildGff(chunks));
            return path;
        }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
