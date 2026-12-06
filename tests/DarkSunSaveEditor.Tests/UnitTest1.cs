using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using DarkSunSaveEditor.Models;
using DarkSunSaveEditor.Services;
using DarkSunSaveEditor.ViewModels;

namespace DarkSunSaveEditor.Tests;

public sealed class SaveGameCodecTests
{
    [Fact]
    public void PsionicTaxonomyMovesDominationIntoTelepathy()
    {
        Assert.Equal("Psychometabolism", GameDataCatalog.PsionicCategory(19));
        Assert.Equal("Telepathy", GameDataCatalog.PsionicCategory(20));
    }


    [Fact]
    public void ItemDisplayMappingsAreGameSpecificAndPreserveOriginalNames()
    {
        using var directory = new TempDirectory();
        var shattered = new GameDataCatalog(new ShatteredLandsInstall(directory.Path));
        var ravager = new GameDataCatalog(new RavagerInstall(directory.Path));

        Assert.Equal(
            "Slavepen key",
            shattered.MapDisplayItemName(-30032, "Slavepen key", null, 0));
        Assert.Equal(
            "Red book",
            ravager.MapDisplayItemName(-30032, "Book", null, 0));
    }

    [Fact]
    public void ReadableItemsAreExtractedFromRuntimeGameScriptsAndCachedByGameData()
    {
        using var directory = new TempDirectory();
        var cacheRoot = Path.Combine(directory.Path, "cache");
        const int readableObjectId = 30_000;
        WriteReadableGameData(directory.Path, readableObjectId, "First runtime page.");
        var items = new[]
        {
            ReadableCandidate(readableObjectId, "Book"),
            ReadableCandidate(30_001, "Scroll"),
            ReadableCandidate(30_002, "Key"),
        };
        GameInstall install = new RavagerInstall(directory.Path);

        var first = new ReadableItemCatalog(install, cacheRoot).Load(items);

        var readable = Assert.Single(first);
        Assert.Equal(readableObjectId, readable.Key);
        Assert.Equal(["First runtime page."], readable.Value.Pages);
        Assert.Single(Directory.GetFiles(cacheRoot, "readable-items-v48.json", SearchOption.AllDirectories));

        WriteReadableGameData(directory.Path, readableObjectId, "Second, longer runtime page.");
        var refreshed = new ReadableItemCatalog(install, cacheRoot).Load(items);
        Assert.Equal(["Second, longer runtime page."], refreshed[readableObjectId].Pages);
        Assert.Equal(2, Directory.GetFiles(cacheRoot, "readable-items-v48.json", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void MultiPartNarrativeIsRecognizedWithoutDocumentKeywords()
    {
        using var directory = new TempDirectory();
        const int readableObjectId = 30_003;
        var expected = new[]
        {
            new string('A', 180),
            new string('B', 180),
            new string('C', 180),
        };
        WriteReadableGameData(directory.Path, readableObjectId, expected);
        var items = new[] { ReadableCandidate(readableObjectId, "Scroll") };

        var result = new ReadableItemCatalog(
            new RavagerInstall(directory.Path),
            Path.Combine(directory.Path, "cache")).Load(items);

        Assert.Equal(expected, result[readableObjectId].Pages);
    }


    [Fact]
    public void ReadableMenuBranchIsSelectedWithoutExecutingTheScript()
    {
        using var directory = new TempDirectory();
        const int readableObjectId = 30_004;
        WriteMenuReadableGameData(directory.Path, readableObjectId, "Installed runtime secret.");
        var items = new[] { ReadableCandidate(readableObjectId, "Book") };

        var result = new ReadableItemCatalog(
            new RavagerInstall(directory.Path),
            Path.Combine(directory.Path, "cache")).Load(items);

        Assert.Equal(
            ["Installed runtime secret."],
            result[readableObjectId].Pages);
    }

    [Fact]
    public void LastReadableMenuBranchIsSelectedWithoutExecutingTheScript()
    {
        using var directory = new TempDirectory();
        const int readableObjectId = 30_004;
        WriteMenuReadableGameData(
            directory.Path,
            readableObjectId,
            "Installed runtime secret.",
            openLast: true);
        var items = new[] { ReadableCandidate(readableObjectId, "Book") };

        var result = new ReadableItemCatalog(
            new RavagerInstall(directory.Path),
            Path.Combine(directory.Path, "cache")).Load(items);

        Assert.Equal(
            ["Installed runtime secret."],
            result[readableObjectId].Pages);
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
                character[27] = 11;
                character[30] = 9;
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
            var psionics = new byte[34];
            if (index == 0)
                psionics[20] = 7; // Telepathy: Domination.
            characterChunks.Add(new Chunk("PSST", id, psionics));
            RavagerCombat(name, 50 + index, (short)index).CopyTo(worldCombat, index * 49);
            var worldCharacter = RavagerCharacter((uint)(10_000 + index), (ushort)(200 + index), reference);
            if (index == 0)
            {
                worldCharacter[27] = 11;
                worldCharacter[30] = 9;
            }
            worldCharacter.CopyTo(worldCharacters, index * 66);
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
        resourceChunks.AddRange(Enumerable.Range(0, 34)
            .Select(index => new Chunk("DATA", 235 + index,
                RavagerSpellData(index == 20 ? "DOMINATION" : $"Power {index}"))));
        directory.WriteGff("RESOURCE.GFF", [.. resourceChunks]);
        directory.WriteGff("OBJEX.GFF");

        GameInstall install = new RavagerInstall(directory.Path);
        var info = new SaveGameInfo("Save 01", worldPath, characterPath, DateTime.Now, false);
        var codec = new GameSaveCodec(new AtomicFileWriter());
        var session = codec.Load(install, info);

        Assert.Equal(["Clk'whrr", "Meggyn", "Zontorra", "Borzak"], session.PartyMembers.Select(member => member.Name));
        Assert.DoesNotContain(session.PartyMembers, member => member.Name is "Damaris" or "T'Sharr");
        var member = session.PartyMembers[0];
        Assert.Empty(member.Inventory);
        var lightningBolt = Assert.Single(member.Abilities, ability => ability.Name == "LIGHTNING BOLT");
        Assert.True(lightningBolt.Learned);
        var domination = Assert.Single(member.Abilities, ability => ability.Name == "DOMINATION");
        Assert.Equal("Telepathy", domination.Category);
        Assert.Equal(7, domination.Mastery);

        member.CurrentHitPoints = 321;
        member.MaximumHitPoints = 432;
        member.Experience = 12_345;
        member.Stats.Strength = 18;
        lightningBolt.Learned = false;
        domination.Learned = false;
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
        var embeddedItemBodyOffset = characterBodyOffset + 66 + 10 + 21 + 10;
        Assert.Equal(7, savedCharacter[embeddedItemBodyOffset + 19]);
        Assert.Equal(4, savedCharacter[embeddedItemBodyOffset + 21]);
        Assert.Equal(1, savedCharacter[embeddedItemBodyOffset + 22]);
        Assert.Equal(9_876u, ReadUInt32(savedWorld.ReadChunk("SAVE", 39), 0));
        var reloadedAbilities = codec.Load(install, info).PartyMembers[0].Abilities;
        Assert.False(reloadedAbilities.Single(ability => ability.Name == "LIGHTNING BOLT").Learned);
        Assert.False(reloadedAbilities.Single(ability => ability.Name == "DOMINATION").Learned);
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
        directory.WriteGff("SEGOBJEX.GFF");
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
        Assert.Equal("Test Sword", inventory.OriginalName);
        Assert.Equal("Test Sword", inventory.DisplayName);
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
    public void ShatteredLandsActiveInventoryAndAbilitiesOverrideAndSyncCompanionData()
    {
        using var directory = new TempDirectory();
        var combat = new byte[58];
        WriteInt16(combat, 0, 30);
        WriteInt16(combat, 2, 15);
        WriteInt16(combat, 8, 0);
        WriteInt16(combat, 10, 9999);
        WriteInt16(combat, 12, 9999);
        combat.AsSpan(34, 6).Fill(12);
        WriteFixedString(combat.AsSpan(40, 18), "Sadira");

        var character = new byte[71];
        WriteUInt32(character, 0, 2_000);
        WriteUInt16(character, 8, 120);
        WriteUInt16(character, 12, 30);
        character.AsSpan(27, 6).Fill(12);

        var handles = new byte[3];
        handles[0] = 1;
        WriteUInt16(handles, 1, 0);
        var activeItem = new byte[21];
        WriteInt16(activeItem, 0, -100);
        WriteUInt16(activeItem, 2, 2);
        WriteInt16(activeItem, 4, 9999);
        WriteInt16(activeItem, 8, 9999);
        WriteUInt16(activeItem, 14, 3);
        activeItem[17] = 3;
        activeItem[19] = 2;

        var companionItem = activeItem.ToArray();
        WriteUInt16(companionItem, 2, 99);
        var savePath = directory.WriteGff(
            "SAVE01.SAV",
            new Chunk("SAVE", 3, handles),
            new Chunk("SAVE", 5, combat),
            new Chunk("SAVE", 6, character),
            new Chunk("SAVE", 7, activeItem),
            new Chunk("SAVE", 19, [1, 0]),
            new Chunk("SAVE", 20, [8]),
            new Chunk("SAVE", 38, UInt32Bytes(500)));
        var companionPath = directory.WriteGff(
            "CHARSAVE.GFF",
            new Chunk("CHAR", 15, BuildRdff(combat, character, companionItem)),
            new Chunk("SPST", 15, [0, 1]),
            new Chunk("PSST", 15, [3]));
        var itemName = new byte[25];
        WriteFixedString(itemName, "Test Sword");
        directory.WriteGff("GPLDATA.GFF", new Chunk("NAME", 1, itemName));
        directory.WriteGff("SEGOBJEX.GFF");
        directory.WriteGff(
            "RESOURCE.GFF",
            new Chunk("SPIN", 1, Encoding.Latin1.GetBytes("Grease: spell")),
            new Chunk("SPIN", 2, Encoding.Latin1.GetBytes("Magic Missile: spell")),
            new Chunk("SPIN", 139, Encoding.Latin1.GetBytes("Detonate: power")));

        GameInstall install = new ShatteredLandsInstall(directory.Path);
        var info = new SaveGameInfo("Save 01", savePath, companionPath, DateTime.Now, false);
        var codec = new GameSaveCodec(new AtomicFileWriter());
        var session = codec.Load(install, info);
        var member = Assert.Single(session.PartyMembers);
        var item = Assert.Single(member.Inventory);
        Assert.Equal(ItemStorageKind.ActiveWorld, item.Wire.Storage);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(3, member.Abilities.Count);
        Assert.True(member.Abilities.Single(ability => ability.Name == "Grease").Learned);
        Assert.False(member.Abilities.Single(ability => ability.Name == "Magic Missile").Learned);
        var psionic = member.Abilities.Single(ability => ability.Name == "Detonate");
        Assert.True(psionic.Learned);
        Assert.Equal(8, psionic.Mastery);

        item.Quantity = 9;
        member.Abilities.Single(ability => ability.Name == "Grease").Learned = false;
        member.Abilities.Single(ability => ability.Name == "Magic Missile").Learned = true;
        psionic.Mastery = 12;
        codec.Save(session);

        var reloaded = codec.Load(install, info);
        var savedMember = Assert.Single(reloaded.PartyMembers);
        Assert.Equal(9, Assert.Single(savedMember.Inventory).Quantity);
        Assert.False(savedMember.Abilities.Single(ability => ability.Name == "Grease").Learned);
        Assert.True(savedMember.Abilities.Single(ability => ability.Name == "Magic Missile").Learned);
        Assert.Equal(12, savedMember.Abilities.Single(ability => ability.Name == "Detonate").Mastery);

        var savedWorld = GffDocument.Open(savePath);
        Assert.Equal([0, 1], savedWorld.ReadChunk("SAVE", 19).ToArray());
        Assert.Equal([12], savedWorld.ReadChunk("SAVE", 20).ToArray());
        var savedCompanion = GffDocument.Open(companionPath);
        Assert.Equal([0, 1], savedCompanion.ReadChunk("SPST", 15).ToArray());
        Assert.Equal([12], savedCompanion.ReadChunk("PSST", 15).ToArray());
    }

    [Fact]
    public void PartyMoneyEditingIsLockedAcrossTheSaveBoundary()
    {
        var viewModel = new MainViewModel { MoneyEditable = true };
        var changedProperties = new List<string?>();
        viewModel.PropertyChanged += (_, eventArgs) => changedProperties.Add(eventArgs.PropertyName);

        Assert.True(viewModel.CanEditMoney);
        viewModel.IsBusy = true;

        Assert.False(viewModel.CanEditMoney);
        Assert.Contains(nameof(MainViewModel.CanEditMoney), changedProperties);

        viewModel.IsBusy = false;
        Assert.True(viewModel.CanEditMoney);
    }

    [Fact]
    public void LiveSaveIdentityIncludesTheExactWorldStateFilename()
    {
        var modifiedAt = new DateTime(2026, 8, 24, 12, 34, 0);
        var save = new SaveGameInfo(
            "Rest",
            Path.Combine("/game", "DARKRUN.GFF"),
            Path.Combine("/game", "DARKRUN.CHR"),
            modifiedAt,
            true);

        Assert.Equal("DARKRUN.GFF · Live state", save.TargetLabel);
        Assert.StartsWith("DARKRUN.GFF · Live state · ", save.Subtitle);
        Assert.StartsWith("Rest, DARKRUN.GFF · Live state, modified ", save.AccessibleName);
    }

    [Fact]
    public void BackpackSlotsPreserveTheGamesTwoColumnOrdering()
    {
        var rawSlots = Enumerable.Range(14, 12).ToArray();
        Assert.Equal(
            [0, 2, 4, 6, 8, 10, 1, 3, 5, 7, 9, 11],
            rawSlots.Select(MainViewModel.BackpackVisualSlot));
        Assert.All(rawSlots, rawSlot =>
            Assert.Equal(rawSlot, MainViewModel.BackpackRawSlot(MainViewModel.BackpackVisualSlot(rawSlot))));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 11)]
    [InlineData(2, 12)]
    [InlineData(3, 5)]
    [InlineData(10, 5)]
    [InlineData(13, 4)]
    public void ItemPickerCompatibilityMatchesEquipmentPlacement(int slotIndex, byte placement)
    {
        var entry = new ItemCatalogEntry
        {
            Id = 1,
            OriginalName = "Compatible item",
            DisplayName = "Compatible item",
            Subtitle = string.Empty,
            DefaultPayload = [],
            Definition = new ItemDefinition(
                ItemWeaponKind.None, 0, null, 0, placement, 0, 0, 0, 0, 0, 0, 0, 0),
        };
        var slot = new ItemSlot
        {
            Index = slotIndex,
            Name = "Equipment",
            IsEquipment = true,
        };

        Assert.True(entry.IsCompatibleWith(slot));
        Assert.False(entry.IsCompatibleWith(new ItemSlot
        {
            Index = slotIndex == 0 ? 1 : 0,
            Name = "Other equipment",
            IsEquipment = true,
        }));
        Assert.True(entry.IsCompatibleWith(new ItemSlot
        {
            Index = 0,
            Name = "Backpack 1",
            IsEquipment = false,
        }));
    }

    [Fact]
    public void CharacterRelationshipValidationNamesTheInvalidPair()
    {
        var member = new PartyMember
        {
            Name = "Clk'whrr",
            CurrentHitPoints = 68,
            MaximumHitPoints = 67,
            CurrentPsionicPoints = 138,
            MaximumPsionicPoints = 137,
            Wire = new PartyMemberWireLocation(0, 0, 0, 0, 0, 0, false),
        };

        Assert.True(member.HasValidationErrors);
        Assert.Equal("Current HP cannot exceed maximum HP.", member.HitPointValidationMessage);
        Assert.Equal("Current PSP cannot exceed maximum PSP.", member.PsionicPointValidationMessage);

        member.CurrentHitPoints = 67;
        member.CurrentPsionicPoints = 137;

        Assert.False(member.HasValidationErrors);
        Assert.Empty(member.HitPointValidationMessage);
        Assert.Empty(member.PsionicPointValidationMessage);
    }

    [Fact]
    public void ItemSlotAccessibleNameIncludesPositionOccupancyAndSelection()
    {
        var item = new InventoryItem
        {
            DisplayName = "Bone sword",
            Wire = new ItemWireLocation
            {
                Storage = ItemStorageKind.ActiveWorld,
                BodyOffset = 0,
                BodyLength = 23,
                OriginalRecordIndex = 0,
                BonusOffset = 22,
            },
        };
        var slot = new ItemSlot
        {
            Index = 0,
            Name = "Backpack 1",
            IsEquipment = false,
            Item = item,
            IsSelected = true,
        };

        Assert.Equal("Backpack 1, contains Bone sword, selected", slot.AccessibleName);
    }

    [Fact]
    public void StoredCharacterInventoryOnlyAllowsReplacingOccupiedSlots()
    {
        var item = new InventoryItem
        {
            DisplayName = "Bone sword",
            SlotIndex = 14,
            Wire = new ItemWireLocation
            {
                Storage = ItemStorageKind.CharacterRdff,
                BodyOffset = 0,
                BodyLength = 21,
                OriginalRecordIndex = -1,
                BonusOffset = 19,
            },
        };
        var member = new PartyMember
        {
            Name = "Sadira",
            Wire = new PartyMemberWireLocation(15, 0, 58, 0, 71, 0, false),
        };
        member.Inventory.Add(item);
        var viewModel = new MainViewModel
        {
            SelectedPartyMember = member,
        };

        Assert.True(viewModel.HasFixedInventoryShape);
        Assert.Same(item, viewModel.SelectedItemSlot?.Item);
        Assert.True(viewModel.CanChooseItemForSelectedSlot);
        Assert.False(viewModel.CanRemoveSelectedItem);

        viewModel.SelectedItemSlot = viewModel.BackpackSlots.First(slot => slot.Item is null);

        Assert.False(viewModel.CanChooseItemForSelectedSlot);
        Assert.False(viewModel.CanRemoveSelectedItem);
    }

    [Fact]
    public void ActiveWorldInventoryAllowsAddingAndRemovingSlots()
    {
        var item = new InventoryItem
        {
            DisplayName = "Bone sword",
            SlotIndex = 14,
            Wire = new ItemWireLocation
            {
                Storage = ItemStorageKind.ActiveWorld,
                BodyOffset = 0,
                BodyLength = 21,
                OriginalRecordIndex = 0,
                BonusOffset = 19,
                RecordIndex = 0,
                Chain = InventoryChainKind.Backpack,
            },
        };
        var member = new PartyMember
        {
            Name = "Sadira",
            ActiveInventory = new ActiveInventoryWire(9999, 9999, 9999, new HashSet<int> { 0 }),
            Wire = new PartyMemberWireLocation(15, 0, 58, 0, 71, 0, false),
        };
        member.Inventory.Add(item);
        var viewModel = new MainViewModel
        {
            SelectedPartyMember = member,
        };

        Assert.False(viewModel.HasFixedInventoryShape);
        Assert.True(viewModel.CanChooseItemForSelectedSlot);
        Assert.True(viewModel.CanRemoveSelectedItem);

        viewModel.SelectedItemSlot = viewModel.BackpackSlots.First(slot => slot.Item is null);

        Assert.True(viewModel.CanChooseItemForSelectedSlot);
        Assert.False(viewModel.CanRemoveSelectedItem);
    }

    [Fact]
    public void ItemSpriteScalingPreservesRelativeSourceDimensions()
    {
        Assert.Equal((32d, 32d), GameAssetService.CalculateItemSpriteSize(128, 128));
        Assert.Equal((16d, 16d), GameAssetService.CalculateItemSpriteSize(64, 64));
        Assert.Equal((16d, 8d), GameAssetService.CalculateItemSpriteSize(64, 32));
        Assert.Equal((0d, 0d), GameAssetService.CalculateItemSpriteSize(0, 64));
    }

    [Fact]
    public void SpellAndPsionicGroupingFollowsClassProgressionAndSchools()
    {
        Assert.Equal(1, GameDataCatalog.PreserverSpellLevel(0));
        Assert.Equal(3, GameDataCatalog.PreserverSpellLevel(38));
        Assert.Equal(9, GameDataCatalog.PreserverSpellLevel(114));
        Assert.Equal(1, GameDataCatalog.ClericSpellLevel(115));
        Assert.Equal(7, GameDataCatalog.ClericSpellLevel(232));
        Assert.Equal(1, GameDataCatalog.ShatteredLandsSpellLevel(0));
        Assert.Equal(1, GameDataCatalog.ShatteredLandsSpellLevel(11));
        Assert.Equal(2, GameDataCatalog.ShatteredLandsSpellLevel(12));
        Assert.Equal(4, GameDataCatalog.ShatteredLandsSpellLevel(55));
        Assert.Equal(5, GameDataCatalog.ShatteredLandsSpellLevel(56));
        Assert.Equal(5, GameDataCatalog.ShatteredLandsSpellLevel(68));
        Assert.Equal(1, GameDataCatalog.ShatteredLandsSpellLevel(69));
        Assert.Equal(1, GameDataCatalog.ShatteredLandsSpellLevel(79));
        Assert.Equal(2, GameDataCatalog.ShatteredLandsSpellLevel(80));
        Assert.Equal(2, GameDataCatalog.ShatteredLandsSpellLevel(89));
        Assert.Equal(3, GameDataCatalog.ShatteredLandsSpellLevel(90));
        Assert.Equal(3, GameDataCatalog.ShatteredLandsSpellLevel(107));
        Assert.Equal(4, GameDataCatalog.ShatteredLandsSpellLevel(108));
        Assert.Equal(4, GameDataCatalog.ShatteredLandsSpellLevel(126));
        Assert.Equal(5, GameDataCatalog.ShatteredLandsSpellLevel(127));
        Assert.Equal(5, GameDataCatalog.ShatteredLandsSpellLevel(137));
        Assert.Equal("Fire", GameDataCatalog.DivineSphereForClass(15));
        Assert.Equal(3, GameDataCatalog.MaximumDivineSpellLevel(15, 12));
        Assert.Equal(6, GameDataCatalog.MaximumDivineSpellLevel(3, 11));
        Assert.Equal("Psychokinesis", GameDataCatalog.PsionicCategory(0));
        Assert.Equal("Psychometabolism", GameDataCatalog.PsionicCategory(19));
        Assert.Equal("Telepathy", GameDataCatalog.PsionicCategory(20));
    }

    [Fact]
    public void MultiFrameSpriteDecoderReadsEveryAnimationFrame()
    {
        var bitmap = TwoFramePlanBitmap();
        var palette = new byte[768];
        palette[3] = 63;

        Assert.Equal(2, GameSpriteDecoder.FrameCount(bitmap));
        Assert.Equal(0, Assert.Single(GameSpriteDecoder.Decode(bitmap, palette, 0).ArgbPixels));
        Assert.Equal(unchecked((int)0xfffc0000),
            Assert.Single(GameSpriteDecoder.Decode(bitmap, palette, 1).ArgbPixels));
    }

    [Fact]
    public void RleSpriteDecoderSupportsBothGameRowOrientations()
    {
        var bitmap = TwoRowRleBitmap();
        var palette = new byte[768];
        palette[3] = 63;
        palette[7] = 63;
        var red = unchecked((int)0xfffc0000);
        var green = unchecked((int)0xff00fc00);

        Assert.Equal(
            [green, red],
            GameSpriteDecoder.Decode(bitmap, palette, flipRleRows: true).ArgbPixels);
        Assert.Equal(
            [red, green],
            GameSpriteDecoder.Decode(bitmap, palette, flipRleRows: false).ArgbPixels);
    }

    [Fact]
    public void ItemAnimationAdvancesOnlyWhileSlotIsHoveredAndResetsOnExit()
    {
        var item = new InventoryItem
        {
            IconFrames = [null!, null!],
            Wire = new ItemWireLocation
            {
                Storage = ItemStorageKind.ActiveWorld,
                BodyOffset = 0,
                BodyLength = 23,
                OriginalRecordIndex = 0,
                RecordIndex = 0,
                BonusOffset = 22,
                Chain = InventoryChainKind.Backpack,
            },
        };
        var slot = new ItemSlot
        {
            Index = 0,
            Name = "Pack 1",
            IsEquipment = false,
            Item = item,
        };

        slot.AdvanceAnimation();
        Assert.Equal(0, slot.AnimationFrame);

        slot.IsPointerOver = true;
        slot.AdvanceAnimation();
        Assert.Equal(1, slot.AnimationFrame);

        slot.IsPointerOver = false;
        Assert.Equal(0, slot.AnimationFrame);
        slot.AdvanceAnimation();
        Assert.Equal(0, slot.AnimationFrame);
    }

    [Fact]
    public void RavagerCatalogInventoryAndCharacterStatsSupportAddRemoveRoundTrips()
    {
        using var directory = new TempDirectory();
        var worldCombat = new byte[4 * 49];
        var worldCharacters = new byte[4 * 66];
        var characterChunks = new List<Chunk>();
        var names = new[] { "Borzak", "Meggyn", "Zontorra", "Clk'whrr" };
        for (var index = 0; index < 4; index++)
        {
            var reference = checked((short)(-32744 - index));
            var combat = RavagerCombat(names[index], 50 + index, (short)index);
            WriteInt16(combat, 8, 9999);
            WriteInt16(combat, 10, index == 0 ? (short)0 : (short)9999);
            WriteInt16(combat, 12, 9999);
            var character = RavagerCharacter((uint)(1_000 + index), (ushort)(100 + index), reference);
            combat.CopyTo(worldCombat, index * 49);
            character.CopyTo(worldCharacters, index * 66);
            characterChunks.Add(new Chunk("CHAR", 36 + index, BuildRdff(combat, character)));
            characterChunks.Add(new Chunk("CACT", 36 + index, Int16Bytes(reference)));
        }
        var handles = new byte[12];
        handles[0] = 1;
        WriteUInt16(handles, 1, 0);
        var itemPool = new byte[23 * 4];
        RavagerItem(-633, 1, 10, bonus: 1).CopyTo(itemPool, 0);

        var worldPath = directory.WriteGff(
            "SAVE01.SAV",
            new Chunk("SAVE", 3, handles),
            new Chunk("SAVE", 5, worldCombat),
            new Chunk("SAVE", 6, worldCharacters),
            new Chunk("SAVE", 7, itemPool),
            new Chunk("SAVE", 39, UInt32Bytes(100)));
        var characterPath = directory.WriteGff("CHARSAVE.GFF", [.. characterChunks]);
        directory.WriteGff(
            "RESOURCE.GFF",
            new Chunk("TEXT", 1000, Encoding.Latin1.GetBytes("Longsword\r\nAxe")));
        directory.WriteGff(
            "OBJEX.GFF",
            new Chunk("RDFF", 633, BuildRdffBlocks(
                ((short)1, RavagerItem(-633, 1, 10, bonus: 1)),
                ((short)4, RavagerDefinition(ItemWeaponKind.Melee, 4, 5, 8, 1)))),
            new Chunk("RDFF", 651, BuildRdffBlocks(
                ((short)1, RavagerItem(-651, 2, 10, bonus: 2)),
                ((short)4, RavagerDefinition(ItemWeaponKind.Melee, 4, 5, 8, 1)))));

        GameInstall install = new RavagerInstall(directory.Path);
        var info = new SaveGameInfo("Save 01", worldPath, characterPath, DateTime.Now, false);
        var codec = new GameSaveCodec(new AtomicFileWriter());
        var session = codec.Load(install, info);

        Assert.Equal(2, session.ItemCatalog.Count);
        Assert.Equal(4, session.PartyMembers.Count);
        var member = session.PartyMembers[0];
        var existing = Assert.Single(member.Inventory);
        Assert.Equal("Longsword", existing.OriginalName);
        Assert.Equal("+1 Metal Longsword", existing.DisplayName);
        Assert.Equal("1D8+1", existing.Damage);
        Assert.Equal("Off hand", existing.Location);

        member.Name = "Edited Borzak";
        member.Stats.Strength = 18;
        member.Stats.Dexterity = 17;
        member.Stats.Constitution = 16;
        member.Stats.Intelligence = 15;
        member.Stats.Wisdom = 14;
        member.Stats.Charisma = 13;
        member.Inventory.Remove(existing);
        var axeEntry = Assert.Single(session.ItemCatalog, entry => entry.OriginalName.Contains("Axe", StringComparison.Ordinal));
        var axe = new GameDataCatalog(install).CreateItem(axeEntry, 14, ItemStorageKind.ActiveWorld);
        member.Inventory.Add(axe);
        codec.Save(session);

        var reloaded = codec.Load(install, info);
        var edited = reloaded.PartyMembers[0];
        Assert.Equal("Edited Borzak", edited.Name);
        Assert.Equal([18, 17, 16, 15, 14, 13],
            new[]
            {
                edited.Stats.Strength, edited.Stats.Dexterity, edited.Stats.Constitution,
                edited.Stats.Intelligence, edited.Stats.Wisdom, edited.Stats.Charisma,
            });
        var added = Assert.Single(edited.Inventory);
        Assert.Equal("Axe", added.OriginalName);
        Assert.Equal("+2 Metal Axe", added.DisplayName);
        Assert.Equal(14, added.SlotIndex);
        Assert.Equal("1D8+2", added.Damage);

        var savedWorld = GffDocument.Open(worldPath);
        var savedHandles = savedWorld.ReadChunk("SAVE", 3);
        var savedItems = savedWorld.ReadChunk("SAVE", 7);
        var savedCombat = savedWorld.ReadChunk("SAVE", 5);
        Assert.Equal(unchecked((ushort)-651), ReadUInt16(savedItems, 0));
        Assert.Equal((short)3, BinaryPrimitives.ReadInt16LittleEndian(savedCombat[12..]));
        Assert.Equal(1, savedHandles[9]);
        Assert.Equal(0, ReadUInt16(savedHandles, 10));

        edited.Inventory.Clear();
        codec.Save(reloaded);
        Assert.Empty(codec.Load(install, info).PartyMembers[0].Inventory);
        Assert.Equal(0, GffDocument.Open(worldPath).ReadChunk("SAVE", 3)[9]);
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

    [Fact]
    public void MacApplicationDiscoveryFiltersNamesAndVerifiesNestedGameDirectories()
    {
        using var directory = new TempDirectory();
        var applications = Path.Combine(directory.Path, "Applications");
        var game = Path.Combine(
            applications,
            "Games",
            "dArK sUn - wAkE oF tHe RaVaGeR.APP",
            "Contents",
            "Resources",
            "dos",
            "game");
        CreateDetectedGameFiles(game, GameKind.WakeOfTheRavager);
        CreateDetectedGameFiles(
            Path.Combine(applications, "Unrelated Adventure.app", "Contents", "Resources", "game"),
            GameKind.ShatteredLands);
        Directory.CreateDirectory(Path.Combine(
            applications,
            "Dark Sun Shattered Lands Demo.app",
            "Contents",
            "Resources"));

        var discovered = new GameDirectoryService().DiscoverMacApplications([applications]);

        var location = Assert.Single(discovered);
        Assert.Equal("Dark Sun: Wake of the Ravager", location.GameTitle);
        Assert.Equal(Path.GetFullPath(game), location.DirectoryPath);
    }

    [Fact]
    public void WindowsShortcutDiscoveryFollowsLaunchersAndDeduplicatesVerifiedGames()
    {
        using var directory = new TempDirectory();
        var desktop = Path.Combine(directory.Path, "Desktop");
        var startMenu = Path.Combine(directory.Path, "Start Menu", "Programs", "Dark Sun");
        Directory.CreateDirectory(desktop);
        Directory.CreateDirectory(startMenu);
        var desktopShortcut = Path.Combine(desktop, "DARK SUN SHATTERED LANDS.lnk");
        var menuShortcut = Path.Combine(startMenu, "Dark Sun - Shattered Lands.LNK");
        var ignoredShortcut = Path.Combine(desktop, "Dark Sun Collection.lnk");
        File.WriteAllBytes(desktopShortcut, []);
        File.WriteAllBytes(menuShortcut, []);
        File.WriteAllBytes(ignoredShortcut, []);

        var launcherDirectory = Path.Combine(directory.Path, "Publisher", "Shattered Lands");
        Directory.CreateDirectory(launcherDirectory);
        var launcher = Path.Combine(launcherDirectory, "launcher.exe");
        File.WriteAllBytes(launcher, []);
        var game = Path.Combine(launcherDirectory, "dos", "game");
        CreateDetectedGameFiles(game, GameKind.ShatteredLands);
        var resolved = new List<string>();

        var discovered = new GameDirectoryService().DiscoverWindowsShortcuts(
            [desktop, Path.Combine(directory.Path, "Start Menu")],
            shortcut =>
            {
                resolved.Add(shortcut);
                return launcher;
            });

        var location = Assert.Single(discovered);
        Assert.Equal("Dark Sun: Shattered Lands", location.GameTitle);
        Assert.Equal(Path.GetFullPath(game), location.DirectoryPath);
        Assert.Equal(2, resolved.Count);
        Assert.DoesNotContain(ignoredShortcut, resolved);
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

    private static byte[] RavagerItem(short id, ushort nameNumber, byte slot, sbyte bonus)
    {
        var bytes = new byte[23];
        WriteInt16(bytes, 0, id);
        WriteUInt16(bytes, 2, 1);
        WriteInt16(bytes, 4, 9999);
        WriteUInt16(bytes, 6, 100);
        WriteInt16(bytes, 8, 9999);
        WriteInt16(bytes, 10, checked((short)Math.Abs(id)));
        bytes[19] = slot;
        WriteUInt16(bytes, 20, nameNumber);
        bytes[22] = unchecked((byte)bonus);
        return bytes;
    }

    private static byte[] RavagerDefinition(
        ItemWeaponKind weaponKind,
        byte material,
        byte placement,
        byte damageSides,
        byte damageDice)
    {
        var bytes = new byte[15];
        bytes[0] = checked((byte)weaponKind);
        WriteUInt16(bytes, 1, 4);
        bytes[4] = material;
        bytes[5] = placement;
        bytes[8] = damageSides;
        bytes[9] = damageDice;
        return bytes;
    }

    private static byte[] TwoFramePlanBitmap()
    {
        var bytes = new byte[40];
        WriteUInt16(bytes, 4, 2);
        WriteUInt32(bytes, 6, 14);
        WriteUInt32(bytes, 10, 27);
        for (var frame = 0; frame < 2; frame++)
        {
            var offset = frame == 0 ? 14 : 27;
            WriteUInt16(bytes, offset, 1);
            WriteUInt16(bytes, offset + 2, 1);
            "PLAN"u8.CopyTo(bytes.AsSpan(offset + 5));
            bytes[offset + 9] = 1;
            bytes[offset + 10] = 0;
            bytes[offset + 11] = 1;
            bytes[offset + 12] = frame == 0 ? (byte)0 : (byte)0x80;
        }
        return bytes;
    }

    private static byte[] TwoRowRleBitmap()
    {
        var bytes = new byte[29];
        WriteUInt16(bytes, 4, 1);
        WriteUInt32(bytes, 6, 10);
        WriteUInt16(bytes, 10, 1);
        WriteUInt16(bytes, 12, 2);
        bytes[14] = 0;
        bytes[15] = 0;
        bytes[16] = 0x80;
        bytes[18] = 2;
        bytes[19] = 0;
        bytes[20] = 1;
        bytes[21] = 1;
        bytes[22] = 0;
        bytes[23] = 0x80;
        bytes[25] = 2;
        bytes[26] = 0;
        bytes[27] = 2;
        bytes[28] = 0xff;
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

    private static byte[] BuildRdffBlocks(params (short Type, byte[] Body)[] blocks)
    {
        using var stream = new MemoryStream();
        for (short index = 0; index < blocks.Length; index++)
        {
            var header = new byte[10];
            header[1] = checked((byte)blocks.Length);
            WriteInt16(header, 2, blocks[index].Type);
            WriteInt16(header, 4, index);
            WriteInt16(header, 8, checked((short)blocks[index].Body.Length));
            stream.Write(header);
            stream.Write(blocks[index].Body);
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

    private static ItemCatalogEntry ReadableCandidate(int objectId, string name) => new()
    {
        Id = -objectId,
        OriginalName = name,
        DisplayName = name,
        Subtitle = string.Empty,
        DefaultPayload = [],
        Definition = null,
    };
    private static void WriteReadableGameData(string root, int objectId, params string[] pages)
    {
        var master = new byte[]
        {
            0x6d,
            0x00, 0x01,
            0x00, 0x07,
            0x91, checked((byte)(objectId >> 8)), (byte)(objectId & 0xff),
        };
        var script = new List<byte> { 0x19 };
        foreach (var page in pages)
        {
            script.AddRange([0x4f, 0x00, 0x62, 0x92, 0x05]);
            script.AddRange(CompressGplString(page));
            script.AddRange([0x4f, 0x00, 0x62, 0x86, 0x02]);
        }
        script.Add(0x31);
        File.WriteAllBytes(
            Path.Combine(root, "GPLDATA.GFF"),
            BuildGff(new Chunk("MAS ", 1, master), new Chunk("GPL ", 7, script.ToArray())));
    }

    private static void WriteMenuReadableGameData(
        string root,
        int objectId,
        string page,
        bool openLast = false)
    {
        var master = new byte[]
        {
            0x6d,
            0x00, 0x01,
            0x00, 0x07,
            0x91, checked((byte)(objectId >> 8)), (byte)(objectId & 0xff),
        };
        var script = new List<byte> { 0x19 };
        script.AddRange([0x4f, 0x00, 0x62, 0x92, 0x05]);
        script.AddRange(CompressGplString("Journal."));
        script.Add(0x48);
        AddMenuText(script, "Choose an action.");
        AddMenuText(script, "Open it.");
        var openTargetOffset = script.Count;
        script.AddRange([0x00, 0x00, 0x00, 0x01]);
        AddMenuText(script, "Leave it.");
        var leaveTargetOffset = script.Count;
        script.AddRange([0x00, 0x00, 0x00, 0x01]);
        script.AddRange([0x4f, 0x00, 0x62, 0x86, 0x03, 0x31]);

        int openTarget;
        int leaveTarget;
        if (openLast)
        {
            leaveTarget = script.Count;
            script.Add(0x15);
            openTarget = script.Count;
            script.AddRange([0x4f, 0x00, 0x62, 0x92, 0x05]);
            script.AddRange(CompressGplString(page));
            script.AddRange([0x4f, 0x00, 0x62, 0x86, 0x02, 0x15]);
        }
        else
        {
            openTarget = script.Count;
            script.AddRange([0x4f, 0x00, 0x62, 0x92, 0x05]);
            script.AddRange(CompressGplString(page));
            script.AddRange([0x4f, 0x00, 0x62, 0x86, 0x02, 0x15]);
            leaveTarget = script.Count;
            script.Add(0x15);
        }
        BinaryPrimitives.WriteUInt16BigEndian(
            CollectionsMarshal.AsSpan(script).Slice(openTargetOffset, 2),
            checked((ushort)openTarget));
        BinaryPrimitives.WriteUInt16BigEndian(
            CollectionsMarshal.AsSpan(script).Slice(leaveTargetOffset, 2),
            checked((ushort)leaveTarget));
        File.WriteAllBytes(
            Path.Combine(root, "GPLDATA.GFF"),
            BuildGff(new Chunk("MAS ", 1, master), new Chunk("GPL ", 7, script.ToArray())));
    }

    private static void AddMenuText(List<byte> script, string value)
    {
        script.AddRange([0x92, 0x05]);
        script.AddRange(CompressGplString(value));
    }

    private static byte[] CompressGplString(string value)
    {
        var bits = new List<byte>();
        foreach (var character in Encoding.ASCII.GetBytes(value).Append((byte)0x03))
            for (var bit = 6; bit >= 0; bit--)
                bits.Add((byte)((character >> bit) & 1));
        while (bits.Count % 8 != 0)
            bits.Add(0);
        return bits
            .Chunk(8)
            .Select(chunk => chunk
                .Select((bit, index) => (byte)(bit << (7 - index)))
                .Aggregate((byte)0, (result, bit) => (byte)(result | bit)))
            .ToArray();
    }

    private static void CreateDetectedGameFiles(string root, GameKind kind)
    {
        Directory.CreateDirectory(root);
        foreach (var file in new[] { "DSUN.EXE", "RESOURCE.GFF", "GPLDATA.GFF", "CHARSAVE.GFF" })
            File.WriteAllBytes(Path.Combine(root, file), []);
        var gameSpecificFiles = kind == GameKind.WakeOfTheRavager
            ? new[] { "OBJEX.GFF", "ITEMS.BIN" }
            : new[] { "SEGOBJEX.GFF", "CINE.GFF" };
        foreach (var file in gameSpecificFiles)
            File.WriteAllBytes(Path.Combine(root, file), []);
    }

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
