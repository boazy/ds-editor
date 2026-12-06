using System.Buffers.Binary;
using System.Text;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class GameSaveCodec
{
    private static readonly string[] SlotNames =
    [
        "Arm", "Ammunition", "Missile", "Main hand", "Finger", "Waist", "Legs",
        "Head", "Neck", "Chest", "Off hand", "Finger", "Cloak", "Feet",
    ];

    private readonly AtomicFileWriter _writer;

    public GameSaveCodec(AtomicFileWriter writer) => _writer = writer;

    public EditorSession Load(GameInstall install, SaveGameInfo save)
    {
        var world = GffDocument.Open(save.WorldStatePath);
        var characters = PathsEqual(save.WorldStatePath, save.CharacterStatePath)
            ? world
            : GffDocument.Open(save.CharacterStatePath);
        var catalog = new GameDataCatalog(install);
        var party = install.Kind() == GameKind.WakeOfTheRavager
            ? ReadRavagerParty(world, characters, catalog)
            : ReadShatteredLandsParty(world, characters, catalog);

        var currencyChunkId = install.Kind() == GameKind.WakeOfTheRavager ? 39 : 38;
        var money = 0;
        int? availableCurrencyChunk = null;
        if (world.TryGetChunk("SAVE", currencyChunkId, out var currency) && currency.Length == 4)
        {
            var value = BinaryPrimitives.ReadUInt32LittleEndian(world.ReadChunk(currency));
            if (value <= int.MaxValue)
            {
                money = (int)value;
                availableCurrencyChunk = currencyChunkId;
            }
        }

        return new EditorSession
        {
            Install = install,
            SaveGame = save,
            WorldState = new GffSessionDocument(save.WorldStatePath, world),
            CharacterState = new GffSessionDocument(save.CharacterStatePath, characters),
            PartyMembers = party,
            ItemCatalog = catalog.ItemCatalog,
            AbilityCatalog = catalog.AbilityCatalog,
            PartyMoney = money,
            CurrencyChunkId = availableCurrencyChunk,
        };
    }

    public IReadOnlyList<string> Save(EditorSession session)
    {
        Validate(session);
        if (session.Install.Kind() == GameKind.WakeOfTheRavager)
            WriteRavagerParty(session);
        else
            WriteShatteredLandsParty(session);

        if (session.CurrencyChunkId is int currencyChunkId)
        {
            Span<byte> currency = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(currency, checked((uint)session.PartyMoney));
            session.WorldState.Document.ReplaceChunk("SAVE", currencyChunkId, currency);
        }

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            [session.WorldState.Path] = session.WorldState.Document.ToArray(),
        };
        if (!PathsEqual(session.WorldState.Path, session.CharacterState.Path))
            files[session.CharacterState.Path] = session.CharacterState.Document.ToArray();
        return _writer.Write(files);
    }

    private static List<PartyMember> ReadRavagerParty(
        GffDocument world,
        GffDocument characterState,
        GameDataCatalog catalog)
    {
        if (!world.TryGetChunk("SAVE", 5, out var combatChunk) ||
            !world.TryGetChunk("SAVE", 6, out var characterChunk) ||
            combatChunk.Length < 4 * 49 ||
            characterChunk.Length < 4 * 66)
            return [];

        var characterIds = characterState.Chunks
            .Where(chunk => chunk.Kind == "CACT" && chunk.Length == 2)
            .Select(chunk => (Reference: ReadInt16(characterState.ReadChunk(chunk), 0), chunk.Id))
            .GroupBy(marker => marker.Reference)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Id);

        var combat = world.ReadChunk(combatChunk);
        var characters = world.ReadChunk(characterChunk);
        var party = new List<PartyMember>(4);
        for (var index = 0; index < 4; index++)
        {
            var combatOffset = index * 49;
            var characterOffset = index * 66;
            var characterRecord = characters.Slice(characterOffset, 66);
            var reference = ReadInt16(characterRecord, 14);
            if (!characterIds.TryGetValue(reference, out var characterId) ||
                !characterState.TryGetChunk("CHAR", characterId, out var characterTemplate) ||
                TryReadRavagerCharacter(characterState, characterTemplate, catalog) is not { } template)
                return [];

            var combatRecord = combat.Slice(combatOffset, 49);
            var member = new PartyMember
            {
                Name = template.Name,
                CurrentHitPoints = ReadInt16(combatRecord, 0),
                CurrentPsionicPoints = ReadInt16(combatRecord, 2),
                MaximumHitPoints = ReadUInt16(characterRecord, 8),
                MaximumPsionicPoints = ReadUInt16(characterRecord, 12),
                Experience = ReadUInt32(characterRecord, 0),
                BodyAvatarIndex = ReadUInt16(combatRecord, 16),
                RealClasses = ReadClasses(characterRecord),
                ClassLevels = ReadLevels(characterRecord),
                Wire = new PartyMemberWireLocation(
                    characterId,
                    combatOffset,
                    49,
                    characterOffset,
                    66,
                    index,
                    true),
            };
            ReadStats(member.Stats, combatRecord.Slice(25, 6));
            member.Abilities.AddRange(template.Abilities);
            party.Add(member);
        }
        AddActiveWorldInventory(world, party, catalog, GameKind.WakeOfTheRavager);
        return party;
    }

    private static PartyMember? TryReadRavagerCharacter(
        GffDocument document,
        GffChunk chunk,
        GameDataCatalog catalog)
    {
        var payload = document.ReadChunk(chunk);
        if (!RdffReader.TryRead(payload, out var blocks) || blocks.Count < 2)
            return null;
        var combat = blocks[0];
        var character = blocks[1];
        if (combat.Length != 49 || character.Length != 66)
            return null;

        var combatBytes = payload.Slice(combat.BodyOffset, combat.Length);
        var characterBytes = payload.Slice(character.BodyOffset, character.Length);
        var member = new PartyMember
        {
            Name = ReadFixedString(combatBytes.Slice(33, 16)),
            CurrentHitPoints = ReadInt16(combatBytes, 0),
            CurrentPsionicPoints = ReadInt16(combatBytes, 2),
            MaximumHitPoints = ReadUInt16(characterBytes, 8),
            MaximumPsionicPoints = ReadUInt16(characterBytes, 12),
            Experience = ReadUInt32(characterBytes, 0),
            RealClasses = ReadClasses(characterBytes),
            ClassLevels = ReadLevels(characterBytes),
            Wire = new PartyMemberWireLocation(
                chunk.Id,
                combat.BodyOffset,
                combat.Length,
                character.BodyOffset,
                character.Length,
                ReadInt16(combatBytes, 4),
                false),
            BodyAvatarIndex = ReadUInt16(combatBytes, 16),
        };
        ReadStats(member.Stats, combatBytes.Slice(25, 6));


        AddRavagerAbilities(document, member, catalog);
        return member;
    }

    private static List<PartyMember> ReadShatteredLandsParty(
        GffDocument world,
        GffDocument characterState,
        GameDataCatalog catalog)
    {
        if (!world.TryGetChunk("SAVE", 5, out var combatChunk) ||
            !world.TryGetChunk("SAVE", 6, out var characterChunk))
            return [];

        var companions = new Dictionary<string, PartyMember>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in characterState.Chunks.Where(chunk => chunk.Kind == "CHAR"))
        {
            var companion = TryReadShatteredLandsCompanion(characterState, chunk, catalog);
            if (companion is not null)
                companions.TryAdd(companion.Name, companion);
        }

        var combat = world.ReadChunk(combatChunk);
        var characters = world.ReadChunk(characterChunk);
        var partyCount = 0;
        while (partyCount < 8 && (partyCount + 1) * 58 <= combat.Length)
        {
            var record = combat.Slice(partyCount * 58, 58);
            if (ReadFixedString(record.Slice(40, 18)).Length == 0)
                break;
            partyCount++;
        }
        if (partyCount == 0)
            return [];

        var characterLength = ShatteredLandsCharacterRecordLength(characters, partyCount);
        var party = new List<PartyMember>(partyCount);
        var matchedCompanions = new PartyMember?[partyCount];
        for (var index = 0; index < partyCount; index++)
        {
            var combatOffset = index * 58;
            var characterOffset = index * characterLength;
            var combatRecord = combat.Slice(combatOffset, 58);
            var characterRecord = characters.Slice(characterOffset, characterLength);
            var name = ReadFixedString(combatRecord.Slice(40, 18));
            companions.TryGetValue(name, out var companion);
            matchedCompanions[index] = companion;
            var member = new PartyMember
            {
                Name = name,
                CurrentHitPoints = ReadInt16(combatRecord, 0),
                CurrentPsionicPoints = ReadInt16(combatRecord, 2),
                MaximumHitPoints = ReadUInt16(characterRecord, 8),
                MaximumPsionicPoints = ReadUInt16(characterRecord, 12),
                Experience = ReadUInt32(characterRecord, 0),
                BodyAvatarIndex = ReadInt16(combatRecord, 24),
                RealClasses = ReadClasses(characterRecord, 33),
                ClassLevels = ReadLevels(characterRecord, 36),
                Wire = new PartyMemberWireLocation(
                    companion?.Wire.CharacterChunkId ?? -1,
                    combatOffset,
                    58,
                    characterOffset,
                    characterLength,
                    index,
                    true),
            };
            ReadStats(member.Stats, combatRecord.Slice(34, 6));
            party.Add(member);
        }

        AddActiveWorldInventory(world, party, catalog, GameKind.ShatteredLands);
        var activeAbilities = AddShatteredLandsActiveAbilities(world, party, catalog);
        for (var index = 0; index < party.Count; index++)
        {
            var member = party[index];
            var companion = matchedCompanions[index];
            if (companion is null)
                continue;
            if (member.ActiveInventory is null)
                member.Inventory.AddRange(companion.Inventory);
            if (!activeAbilities.HasSpells)
                member.Abilities.AddRange(companion.Abilities.Where(ability => ability.Kind == AbilityKind.Spell));
            if (!activeAbilities.HasPsionics)
                member.Abilities.AddRange(companion.Abilities.Where(ability => ability.Kind == AbilityKind.Psionic));
        }
        return party;
    }

    private static PartyMember? TryReadShatteredLandsCompanion(
        GffDocument document,
        GffChunk chunk,
        GameDataCatalog catalog)
    {
        var payload = document.ReadChunk(chunk);
        if (!RdffReader.TryRead(payload, out var blocks) || blocks.Count < 2)
            return null;
        var combat = blocks[0];
        var character = blocks[1];
        if (combat.Length != 58 || character.Length is not (71 or 72))
            return null;

        var combatBytes = payload.Slice(combat.BodyOffset, combat.Length);
        var characterBytes = payload.Slice(character.BodyOffset, character.Length);
        var member = new PartyMember
        {
            Name = ReadFixedString(combatBytes.Slice(40, 18)),
            CurrentHitPoints = ReadInt16(combatBytes, 0),
            CurrentPsionicPoints = ReadInt16(combatBytes, 2),
            MaximumHitPoints = ReadUInt16(characterBytes, 8),
            MaximumPsionicPoints = ReadUInt16(characterBytes, 12),
            Experience = ReadUInt32(characterBytes, 0),
            BodyAvatarIndex = ReadInt16(combatBytes, 24),
            RealClasses = ReadClasses(characterBytes, 33),
            ClassLevels = ReadLevels(characterBytes, 36),
            Wire = new PartyMemberWireLocation(
                chunk.Id,
                combat.BodyOffset,
                combat.Length,
                character.BodyOffset,
                character.Length,
                combat.RecordIndex,
                false),
        };
        ReadStats(member.Stats, combatBytes.Slice(34, 6));
        AddCharacterRdffInventory(payload, blocks, member, catalog);
        AddShatteredLandsCompanionAbilities(document, member, catalog);
        return member;
    }

    private static void AddCharacterRdffInventory(
        ReadOnlySpan<byte> payload,
        IReadOnlyList<RdffBlock> blocks,
        PartyMember member,
        GameDataCatalog catalog)
    {
        const int itemLength = 21;
        foreach (var block in blocks.Skip(2).Where(block => block.Length == itemLength))
        {
            var itemBytes = payload.Slice(block.BodyOffset, block.Length);
            var id = ReadInt16(itemBytes, 0);
            if (id == 0)
                continue;
            var slot = itemBytes[17];
            var bonus = unchecked((sbyte)itemBytes[19]);
            var catalogItem = catalog.FindItem(id);
            var definition = catalogItem?.Definition;
            var originalName = catalog.ItemName(id, itemBytes[18], 0);
            member.Inventory.Add(new InventoryItem
            {
                Id = id,
                Quantity = ReadUInt16(itemBytes, 2),
                Value = ReadUInt16(itemBytes, 6),
                PackIndex = ReadInt16(itemBytes, 8),
                ItemIndex = ReadInt16(itemBytes, 10),
                SourceIconId = ReadInt16(itemBytes, 12),
                Charges = ReadUInt16(itemBytes, 14),
                Special = itemBytes[16],
                Priority = itemBytes[20],
                Bonus = bonus,
                OriginalName = originalName,
                DisplayName = catalog.MapDisplayItemName(id, originalName, definition, bonus),
                EffectName = catalog.ItemEffectName(id, itemBytes[16], ReadUInt16(itemBytes, 14)),
                Location = slot < SlotNames.Length ? SlotNames[slot] : "Backpack",
                SlotIndex = slot,
                ShatteredLandsNameIndex = itemBytes[18],
                Definition = definition,
                ReadableText = catalogItem?.ReadableText,
                Wire = new ItemWireLocation
                {
                    Storage = ItemStorageKind.CharacterRdff,
                    BodyOffset = block.BodyOffset,
                    BodyLength = block.Length,
                    OriginalRecordIndex = block.RecordIndex,
                    RecordIndex = block.RecordIndex,
                    BonusOffset = 19,
                    Chain = ChainForSlot(slot),
                },
            });
        }
    }

    private static (bool HasSpells, bool HasPsionics) AddShatteredLandsActiveAbilities(
        GffDocument world,
        IReadOnlyList<PartyMember> party,
        GameDataCatalog catalog)
    {
        var hasSpells = false;
        var spellCount = catalog.SpellNames.Count;
        if (spellCount > 0 &&
            world.TryGetChunk("SAVE", 19, out var spellChunk) &&
            spellChunk.Length >= party.Count * spellCount)
        {
            var payload = world.ReadChunk(spellChunk);
            foreach (var member in party)
                for (var index = 0; index < spellCount; index++)
                    member.Abilities.Add(new CharacterAbility
                    {
                        Index = index,
                        GlobalIndex = index,
                        Name = catalog.SpellNames[index],
                        Kind = AbilityKind.Spell,
                        Storage = AbilityStorageKind.SpellFlags,
                        Category = catalog.SpellCategory(index),
                        Level = catalog.SpellLevel(index),
                        Learned = payload[member.Wire.PartyIndex * spellCount + index] != 0,
                    });
            hasSpells = true;
        }

        var hasPsionics = false;
        var psionicCount = catalog.PsionicNames.Count;
        if (psionicCount > 0 &&
            world.TryGetChunk("SAVE", 20, out var psionicChunk) &&
            psionicChunk.Length >= party.Count * psionicCount)
        {
            var payload = world.ReadChunk(psionicChunk);
            foreach (var member in party)
                for (var index = 0; index < psionicCount; index++)
                {
                    var mastery = payload[member.Wire.PartyIndex * psionicCount + index];
                    member.Abilities.Add(new CharacterAbility
                    {
                        Index = index,
                        GlobalIndex = spellCount + index,
                        Name = catalog.PsionicNames[index],
                        Kind = AbilityKind.Psionic,
                        Storage = AbilityStorageKind.PsionicMastery,
                        Category = GameDataCatalog.PsionicCategory(index),
                        Learned = mastery != 0,
                        Mastery = mastery,
                    });
                }
            hasPsionics = true;
        }
        return (hasSpells, hasPsionics);
    }

    private static void AddShatteredLandsCompanionAbilities(
        GffDocument document,
        PartyMember member,
        GameDataCatalog catalog)
    {
        var id = member.Wire.CharacterChunkId;
        if (document.TryGetChunk("SPST", id, out var spells))
        {
            var payload = document.ReadChunk(spells);
            var count = Math.Min(payload.Length, catalog.SpellNames.Count);
            for (var index = 0; index < count; index++)
                member.Abilities.Add(new CharacterAbility
                {
                    Index = index,
                    GlobalIndex = index,
                    Name = catalog.SpellNames[index],
                    Kind = AbilityKind.Spell,
                    Storage = AbilityStorageKind.SpellFlags,
                    Category = catalog.SpellCategory(index),
                    Level = catalog.SpellLevel(index),
                    Learned = payload[index] != 0,
                });
        }

        if (document.TryGetChunk("PSST", id, out var psionics))
        {
            var payload = document.ReadChunk(psionics);
            var count = Math.Min(payload.Length, catalog.PsionicNames.Count);
            for (var index = 0; index < count; index++)
            {
                var mastery = payload[index];
                member.Abilities.Add(new CharacterAbility
                {
                    Index = index,
                    GlobalIndex = catalog.SpellNames.Count + index,
                    Name = catalog.PsionicNames[index],
                    Kind = AbilityKind.Psionic,
                    Storage = AbilityStorageKind.PsionicMastery,
                    Category = GameDataCatalog.PsionicCategory(index),
                    Learned = mastery != 0,
                    Mastery = mastery,
                });
            }
            return;
        }

        if (!document.TryGetChunk("PSIN", id, out var legacyPsionics))
            return;
        var legacyPayload = document.ReadChunk(legacyPsionics);
        var legacyCount = Math.Min(legacyPayload.Length * 8, catalog.PsionicNames.Count);
        for (var index = 0; index < legacyCount; index++)
        {
            var learned = (legacyPayload[index / 8] & (1 << (index % 8))) != 0;
            member.Abilities.Add(new CharacterAbility
            {
                Index = index,
                GlobalIndex = catalog.SpellNames.Count + index,
                Name = catalog.PsionicNames[index],
                Kind = AbilityKind.Psionic,
                Storage = AbilityStorageKind.PsionicBitset,
                Category = GameDataCatalog.PsionicCategory(index),
                Learned = learned,
                Mastery = learned ? 1 : 0,
            });
        }
    }

    private static int ShatteredLandsCharacterRecordLength(
        ReadOnlySpan<byte> characters,
        int partyCount)
    {
        var fits71 = characters.Length % 71 == 0 && characters.Length / 71 >= partyCount;
        var fits72 = characters.Length % 72 == 0 && characters.Length / 72 >= partyCount;
        if (fits71 != fits72)
            return fits71 ? 71 : 72;
        if (!fits71)
            throw new InvalidDataException(
                $"SAVE/6 length {characters.Length} is not a supported Shattered Lands character table.");

        var bestLength = 71;
        var bestScore = -1;
        foreach (var length in new[] { 71, 72 })
        {
            var score = 0;
            for (var index = 0; index < partyCount; index++)
            {
                var record = characters.Slice(index * length, length);
                var plausible = ReadUInt16(record, 8) is > 0 and < 10_000 &&
                                ReadUInt16(record, 12) < 10_000;
                for (var statIndex = 0; plausible && statIndex < 6; statIndex++)
                    plausible = record[27 + statIndex] is > 0 and <= 25;
                if (plausible)
                    score++;
            }
            if (score > bestScore)
            {
                bestLength = length;
                bestScore = score;
            }
        }
        return bestLength;
    }


    private static void AddActiveWorldInventory(
        GffDocument world,
        IReadOnlyList<PartyMember> party,
        GameDataCatalog catalog,
        GameKind gameKind)
    {
        var itemLength = gameKind == GameKind.WakeOfTheRavager ? 23 : 21;
        if (!world.TryGetChunk("SAVE", 3, out var handleChunk) ||
            !world.TryGetChunk("SAVE", 7, out var itemChunk) ||
            handleChunk.Length % 3 != 0 ||
            itemChunk.Length % itemLength != 0)
            return;

        var handles = world.ReadChunk(handleChunk);
        var items = world.ReadChunk(itemChunk);
        var combat = world.ReadChunk("SAVE", 5);
        foreach (var member in party)
        {
            var combatRecord = combat.Slice(member.Wire.CombatBodyOffset, member.Wire.CombatBodyLength);
            var readyHandle = ReadInt16(combatRecord, 8);
            var weaponHandle = ReadInt16(combatRecord, 10);
            var backpackHandle = ReadInt16(combatRecord, 12);
            var originalRecords = new HashSet<int>();
            AddActiveChain(
                readyHandle, InventoryChainKind.Ready, handles, items, itemLength,
                member, catalog, gameKind, originalRecords);
            AddActiveChain(
                weaponHandle, InventoryChainKind.Weapon, handles, items, itemLength,
                member, catalog, gameKind, originalRecords);
            AddActiveChain(
                backpackHandle, InventoryChainKind.Backpack, handles, items, itemLength,
                member, catalog, gameKind, originalRecords);
            member.ActiveInventory = new ActiveInventoryWire(
                readyHandle, weaponHandle, backpackHandle, originalRecords);
        }
    }

    private static void AddActiveChain(
        int handle,
        InventoryChainKind chain,
        ReadOnlySpan<byte> handles,
        ReadOnlySpan<byte> items,
        int itemLength,
        PartyMember member,
        GameDataCatalog catalog,
        GameKind gameKind,
        ISet<int> originalRecords)
    {
        if (handle == 9999)
            return;
        if (handle < 0 || handle * 3 + 3 > handles.Length || handles[handle * 3] != 1)
            throw new InvalidDataException($"{member.Name}: inventory handle {handle} is invalid.");

        var recordIndex = (int)ReadUInt16(handles, handle * 3 + 1);
        var seen = new HashSet<int>();
        while (recordIndex != 9999)
        {
            if (recordIndex < 0 ||
                recordIndex * itemLength + itemLength > items.Length ||
                !seen.Add(recordIndex))
                throw new InvalidDataException($"{member.Name}: inventory chain {handle} is invalid.");
            originalRecords.Add(recordIndex);
            var bytes = items.Slice(recordIndex * itemLength, itemLength);
            var id = ReadInt16(bytes, 0);
            if (id != 0)
                member.Inventory.Add(ReadActiveWorldItem(
                    bytes, recordIndex, chain, catalog, gameKind));
            recordIndex = ReadInt16(bytes, 4);
        }
    }

    private static InventoryItem ReadActiveWorldItem(
        ReadOnlySpan<byte> bytes,
        int recordIndex,
        InventoryChainKind chain,
        GameDataCatalog catalog,
        GameKind gameKind)
    {
        var ravager = gameKind == GameKind.WakeOfTheRavager;
        var id = ReadInt16(bytes, 0);
        var bonus = unchecked((sbyte)bytes[ravager ? 22 : 19]);
        var slot = bytes[ravager ? 19 : 17];
        var nameIndex = ravager ? (byte)0 : bytes[18];
        var nameNumber = ravager ? ReadUInt16(bytes, 20) : 0;
        var special = ravager ? ReadUInt16(bytes, 16) : bytes[16];
        var priority = bytes[ravager ? 18 : 20];
        var catalogItem = catalog.FindItem(id);
        var definition = catalogItem?.Definition;
        var originalName = catalog.ItemName(id, nameIndex, nameNumber);
        return new InventoryItem
        {
            Id = id,
            Quantity = ReadUInt16(bytes, 2),
            Value = ReadUInt16(bytes, 6),
            PackIndex = ReadInt16(bytes, 8),
            Charges = ReadUInt16(bytes, 14),
            Special = special,
            Priority = priority,
            Bonus = bonus,
            OriginalName = originalName,
            DisplayName = catalog.MapDisplayItemName(id, originalName, definition, bonus),
            EffectName = catalog.ItemEffectName(id, special, ReadUInt16(bytes, 14)),
            Location = slot < SlotNames.Length ? SlotNames[slot] : "Backpack",
            SourceIconId = ReadInt16(bytes, 12),
            SlotIndex = slot,
            ItemIndex = ReadInt16(bytes, 10),
            ShatteredLandsNameIndex = nameIndex,
            RavagerNameNumber = nameNumber,
            Definition = definition,
            ReadableText = catalogItem?.ReadableText,
            Wire = new ItemWireLocation
            {
                Storage = ItemStorageKind.ActiveWorld,
                BodyOffset = recordIndex * bytes.Length,
                BodyLength = bytes.Length,
                OriginalRecordIndex = recordIndex,
                RecordIndex = recordIndex,
                BonusOffset = ravager ? 22 : 19,
                Chain = chain,
            },
        };
    }

    private static InventoryChainKind ChainForSlot(int slot) => slot switch
    {
        1 or 2 or 3 or 10 => InventoryChainKind.Weapon,
        < 14 => InventoryChainKind.Ready,
        _ => InventoryChainKind.Backpack,
    };

    private static void AddRavagerAbilities(
        GffDocument document,
        PartyMember member,
        GameDataCatalog catalog)
    {
        AddSpellAbilities(document, member, catalog);
        var id = member.Wire.CharacterChunkId;
        if (!document.TryGetChunk("PSST", id, out var psionics))
            return;

        var payload = document.ReadChunk(psionics);
        var count = Math.Min(payload.Length, catalog.PsionicNames.Count);
        for (var index = 0; index < count; index++)
            member.Abilities.Add(new CharacterAbility
            {
                Index = index,
                GlobalIndex = catalog.SpellNames.Count + index,
                Name = catalog.PsionicNames[index],
                Kind = AbilityKind.Psionic,
                Storage = AbilityStorageKind.PsionicMastery,
                Category = GameDataCatalog.PsionicCategory(index),
                Learned = payload[index] != 0,
                Mastery = payload[index],
            });
    }


    private static void AddSpellAbilities(
        GffDocument document,
        PartyMember member,
        GameDataCatalog catalog)
    {
        var id = member.Wire.CharacterChunkId;
        if (catalog.GameKind == GameKind.WakeOfTheRavager)
        {
            var isArcaneCaster = member.RealClasses.Any(classId => classId is 11 or 18);
            if (isArcaneCaster && document.TryGetChunk("SPST", id, out var spells))
            {
                var payload = document.ReadChunk(spells);
                var count = Math.Min(Math.Min(payload.Length * 8, 115), catalog.SpellNames.Count);
                for (var index = 0; index < count; index++)
                    member.Abilities.Add(new CharacterAbility
                    {
                        Index = index,
                        GlobalIndex = index,
                        Name = catalog.SpellNames[index],
                        Kind = AbilityKind.Spell,
                        Storage = AbilityStorageKind.SpellBitset,
                        Category = "Preserver",
                        Level = GameDataCatalog.PreserverSpellLevel(index),
                        Learned = (payload[index / 8] & (1 << (index % 8))) != 0,
                    });
            }
            AddDivineSpells(member, catalog);
            return;
        }

        if (!document.TryGetChunk("SPST", id, out var shatteredLandsSpells))
            return;
        var values = document.ReadChunk(shatteredLandsSpells);
        var spellCount = Math.Min(values.Length, catalog.SpellNames.Count);
        for (var index = 0; index < spellCount; index++)
            member.Abilities.Add(new CharacterAbility
            {
                Index = index,
                GlobalIndex = index,
                Name = catalog.SpellNames[index],
                Kind = AbilityKind.Spell,
                Storage = AbilityStorageKind.SpellBitset,
                Category = "Spell",
                Learned = values[index] != 0,
            });
    }

    private static void AddDivineSpells(PartyMember member, GameDataCatalog catalog)
    {
        var spheres = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < Math.Min(member.RealClasses.Length, member.ClassLevels.Length); index++)
        {
            var sphere = GameDataCatalog.DivineSphereForClass(member.RealClasses[index]);
            var maximumLevel = GameDataCatalog.MaximumDivineSpellLevel(
                member.RealClasses[index], member.ClassLevels[index]);
            if (sphere is not null && maximumLevel > 0)
                spheres[sphere] = Math.Max(spheres.GetValueOrDefault(sphere), maximumLevel);
        }

        foreach (var (sphere, maximumLevel) in spheres)
        {
            for (var globalIndex = 115; globalIndex < catalog.SpellNames.Count; globalIndex++)
            {
                var level = GameDataCatalog.ClericSpellLevel(globalIndex);
                if (level > maximumLevel || !catalog.ClericSpellMatchesSphere(globalIndex, sphere) ||
                    member.Abilities.Any(ability =>
                        ability.Storage == AbilityStorageKind.DerivedDivineSpell &&
                        ability.GlobalIndex == globalIndex))
                    continue;
                member.Abilities.Add(new CharacterAbility
                {
                    Index = globalIndex,
                    GlobalIndex = globalIndex,
                    Name = catalog.SpellNames[globalIndex],
                    Kind = AbilityKind.Spell,
                    Storage = AbilityStorageKind.DerivedDivineSpell,
                    Category = catalog.ClericCategory(globalIndex),
                    Level = level,
                    Learned = true,
                });
            }
        }
    }

    private static void WriteRavagerParty(EditorSession session)
    {
        var world = session.WorldState.Document;
        var characterState = session.CharacterState.Document;
        var combatRecords = world.ReadChunk("SAVE", 5).ToArray();
        var characterRecords = world.ReadChunk("SAVE", 6).ToArray();
        foreach (var member in session.PartyMembers)
        {
            var wire = member.Wire;
            var combat = combatRecords.AsSpan(wire.CombatBodyOffset, wire.CombatBodyLength);
            var character = characterRecords.AsSpan(wire.CharacterBodyOffset, wire.CharacterBodyLength);
            WriteRavagerFields(combat, character, member);

            var chunk = characterState.GetChunk("CHAR", wire.CharacterChunkId);
            var payload = characterState.ReadChunk(chunk).ToArray();
            if (!RdffReader.TryRead(payload, out var blocks) ||
                blocks.Count < 2 ||
                blocks[0].Length != 49 ||
                blocks[1].Length != 66)
                throw new InvalidDataException(
                    $"CHAR/{wire.CharacterChunkId} no longer has the expected Wake of the Ravager layout.");

            var templateCombat = payload.AsSpan(blocks[0].BodyOffset, blocks[0].Length);
            var templateCharacter = payload.AsSpan(blocks[1].BodyOffset, blocks[1].Length);
            WriteRavagerFields(templateCombat, templateCharacter, member);
            characterState.ReplaceChunk("CHAR", wire.CharacterChunkId, payload);
            WriteRavagerAbilities(characterState, member);
        }
        WriteActiveWorldInventory(session, combatRecords);
        world.ReplaceChunk("SAVE", 5, combatRecords);
        world.ReplaceChunk("SAVE", 6, characterRecords);
    }

    private static void WriteRavagerFields(
        Span<byte> combat,
        Span<byte> character,
        PartyMember member)
    {
        WriteInt16(combat, 0, member.CurrentHitPoints);
        WriteInt16(combat, 2, member.CurrentPsionicPoints);
        WriteFixedString(combat.Slice(33, 16), member.Name);
        WriteStats(combat.Slice(25, 6), member.Stats);
        WriteUInt16(character, 8, member.MaximumHitPoints);
        WriteUInt16(character, 12, member.MaximumPsionicPoints);
        WriteUInt32(character, 0, member.Experience);
        WriteStats(character.Slice(21, 6), member.Stats);
    }

    private static void WriteShatteredLandsParty(EditorSession session)
    {
        var world = session.WorldState.Document;
        var characterState = session.CharacterState.Document;
        var combat = world.ReadChunk("SAVE", 5).ToArray();
        var characters = world.ReadChunk("SAVE", 6).ToArray();
        foreach (var member in session.PartyMembers)
        {
            var wire = member.Wire;
            var combatRecord = combat.AsSpan(wire.CombatBodyOffset, wire.CombatBodyLength);
            var characterRecord = characters.AsSpan(wire.CharacterBodyOffset, wire.CharacterBodyLength);
            WriteInt16(combatRecord, 0, member.CurrentHitPoints);
            WriteInt16(combatRecord, 2, member.CurrentPsionicPoints);
            WriteStats(combatRecord.Slice(34, 6), member.Stats);
            WriteFixedString(combatRecord.Slice(40, 18), member.Name);
            WriteUInt32(characterRecord, 0, member.Experience);
            WriteUInt16(characterRecord, 8, member.MaximumHitPoints);
            WriteUInt16(characterRecord, 12, member.MaximumPsionicPoints);
            WriteStats(characterRecord.Slice(27, 6), member.Stats);

            if (wire.CharacterChunkId < 0 ||
                !characterState.TryGetChunk("CHAR", wire.CharacterChunkId, out var companionChunk))
                continue;
            var payload = characterState.ReadChunk(companionChunk).ToArray();
            if (!RdffReader.TryRead(payload, out var blocks) ||
                blocks.Count < 2 ||
                blocks[0].Length != 58 ||
                blocks[1].Length is not (71 or 72))
                throw new InvalidDataException(
                    $"CHAR/{wire.CharacterChunkId} no longer has the expected Shattered Lands layout.");

            var companionCombat = payload.AsSpan(blocks[0].BodyOffset, blocks[0].Length);
            var companionCharacter = payload.AsSpan(blocks[1].BodyOffset, blocks[1].Length);
            WriteInt16(companionCombat, 0, member.CurrentHitPoints);
            WriteInt16(companionCombat, 2, member.CurrentPsionicPoints);
            WriteStats(companionCombat.Slice(34, 6), member.Stats);
            WriteFixedString(companionCombat.Slice(40, 18), member.Name);
            WriteUInt32(companionCharacter, 0, member.Experience);
            WriteUInt16(companionCharacter, 8, member.MaximumHitPoints);
            WriteUInt16(companionCharacter, 12, member.MaximumPsionicPoints);
            WriteStats(companionCharacter.Slice(27, 6), member.Stats);
            WriteCharacterRdffInventory(payload, member.Inventory);
            characterState.ReplaceChunk("CHAR", wire.CharacterChunkId, payload);
            WriteShatteredLandsCompanionAbilities(characterState, member);
        }
        WriteActiveWorldInventory(session, combat);
        WriteShatteredLandsActiveAbilities(session);
        world.ReplaceChunk("SAVE", 5, combat);
        world.ReplaceChunk("SAVE", 6, characters);
    }

    private static void WriteCharacterRdffInventory(
        byte[] payload,
        IEnumerable<InventoryItem> inventory)
    {
        foreach (var item in inventory.Where(item =>
                     item.Wire.Storage == ItemStorageKind.CharacterRdff))
        {
            var body = payload.AsSpan(item.Wire.BodyOffset, item.Wire.BodyLength);
            WriteInt16(body, 0, item.Id);
            WriteUInt16(body, 2, item.Quantity);
            WriteUInt16(body, 6, item.Value);
            WriteInt16(body, 8, item.PackIndex);
            WriteInt16(body, 10, item.ItemIndex);
            WriteInt16(body, 12, item.SourceIconId);
            WriteUInt16(body, 14, item.Charges);
            body[16] = checked((byte)item.Special);
            body[17] = checked((byte)item.SlotIndex);
            body[18] = item.ShatteredLandsNameIndex;
            body[19] = unchecked((byte)(sbyte)item.Bonus);
            body[20] = checked((byte)item.Priority);
        }
    }


    private static void WriteShatteredLandsActiveAbilities(EditorSession session)
    {
        var world = session.WorldState.Document;
        var spellCount = session.AbilityCatalog.Count(ability => ability.ClassName != "Psionic");
        if (spellCount > 0 && world.TryGetChunk("SAVE", 19, out var spellChunk))
        {
            var payload = world.ReadChunk(spellChunk).ToArray();
            var requiredLength = (session.PartyMembers.Max(member => member.Wire.PartyIndex) + 1) * spellCount;
            if (payload.Length < requiredLength)
                throw new InvalidDataException("The Shattered Lands active spell table has an unexpected size.");
            foreach (var member in session.PartyMembers)
                foreach (var ability in member.Abilities.Where(ability =>
                             ability.Kind == AbilityKind.Spell &&
                             ability.Storage != AbilityStorageKind.DerivedDivineSpell &&
                             ability.Index < spellCount))
                    payload[member.Wire.PartyIndex * spellCount + ability.Index] =
                        ability.Learned ? (byte)1 : (byte)0;
            world.ReplaceChunk("SAVE", 19, payload);
        }

        var psionicCount = session.AbilityCatalog.Count(ability => ability.ClassName == "Psionic");
        if (psionicCount == 0 || !world.TryGetChunk("SAVE", 20, out var psionicChunk))
            return;
        var psionicPayload = world.ReadChunk(psionicChunk).ToArray();
        var requiredPsionicLength =
            (session.PartyMembers.Max(member => member.Wire.PartyIndex) + 1) * psionicCount;
        if (psionicPayload.Length < requiredPsionicLength)
            throw new InvalidDataException("The Shattered Lands active psionic table has an unexpected size.");
        foreach (var member in session.PartyMembers)
            foreach (var ability in member.Abilities.Where(ability =>
                         ability.Kind == AbilityKind.Psionic &&
                         ability.Index < psionicCount))
                psionicPayload[member.Wire.PartyIndex * psionicCount + ability.Index] =
                    ability.Learned ? (byte)Math.Max(1, ability.Mastery) : (byte)0;
        world.ReplaceChunk("SAVE", 20, psionicPayload);
    }

    private static void WriteShatteredLandsCompanionAbilities(
        GffDocument document,
        PartyMember member)
    {
        var id = member.Wire.CharacterChunkId;
        var spells = member.Abilities
            .Where(ability => ability.Kind == AbilityKind.Spell &&
                              ability.Storage != AbilityStorageKind.DerivedDivineSpell)
            .ToArray();
        if (spells.Length > 0 && document.TryGetChunk("SPST", id, out var spellChunk))
        {
            var payload = document.ReadChunk(spellChunk).ToArray();
            foreach (var ability in spells.Where(ability => ability.Index < payload.Length))
                payload[ability.Index] = ability.Learned ? (byte)1 : (byte)0;
            document.ReplaceChunk("SPST", id, payload);
        }

        var psionics = member.Abilities
            .Where(ability => ability.Kind == AbilityKind.Psionic)
            .ToArray();
        if (psionics.Length == 0)
            return;
        if (document.TryGetChunk("PSST", id, out var psionicChunk))
        {
            var payload = document.ReadChunk(psionicChunk).ToArray();
            foreach (var ability in psionics.Where(ability => ability.Index < payload.Length))
                payload[ability.Index] =
                    ability.Learned ? (byte)Math.Max(1, ability.Mastery) : (byte)0;
            document.ReplaceChunk("PSST", id, payload);
            return;
        }
        if (!document.TryGetChunk("PSIN", id, out var legacyPsionicChunk))
            return;
        var legacyPayload = document.ReadChunk(legacyPsionicChunk).ToArray();
        foreach (var ability in psionics.Where(ability => ability.Index / 8 < legacyPayload.Length))
        {
            var mask = (byte)(1 << (ability.Index % 8));
            if (ability.Learned)
                legacyPayload[ability.Index / 8] |= mask;
            else
                legacyPayload[ability.Index / 8] &= unchecked((byte)~mask);
        }
        document.ReplaceChunk("PSIN", id, legacyPayload);
    }

    private static void WriteActiveWorldInventory(EditorSession session, byte[] combatRecords)
    {
        var world = session.WorldState.Document;
        if (!world.TryGetChunk("SAVE", 3, out var handleChunk) ||
            !world.TryGetChunk("SAVE", 7, out var itemChunk))
            return;

        var ravager = session.Install.Kind() == GameKind.WakeOfTheRavager;
        var itemLength = ravager ? 23 : 21;
        var slotOffset = ravager ? 19 : 17;
        var combatLength = ravager ? 49 : 58;
        var handles = world.ReadChunk(handleChunk).ToArray();
        var items = world.ReadChunk(itemChunk).ToArray();
        if (handles.Length % 3 != 0 || items.Length % itemLength != 0)
            throw new InvalidDataException("The active inventory tables have an unexpected size.");

        var reachable = CollectReachableItemRecords(handles, items, itemLength);
        var activeOriginal = session.PartyMembers
            .Where(member => member.ActiveInventory is not null)
            .SelectMany(member => member.ActiveInventory!.OriginalRecordIndices)
            .ToHashSet();
        var usedRecords = session.PartyMembers.SelectMany(member => member.Inventory)
            .Where(item => item.Wire.Storage == ItemStorageKind.ActiveWorld &&
                           item.Wire.RecordIndex >= 0)
            .Select(item => item.Wire.RecordIndex)
            .ToHashSet();
        var freeRecords = new Queue<int>(Enumerable.Range(0, items.Length / itemLength)
            .Where(index => !usedRecords.Contains(index) &&
                            (activeOriginal.Contains(index) ||
                             (!reachable.Contains(index) &&
                              ReadInt16(items, index * itemLength) == 0))));

        foreach (var item in session.PartyMembers.SelectMany(member => member.Inventory)
                     .Where(item => item.Wire.Storage == ItemStorageKind.ActiveWorld &&
                                    item.Wire.RecordIndex < 0))
        {
            if (item.Wire.BodyLength != itemLength)
                throw new InvalidDataException(
                    $"Item {item.DisplayName} has the wrong record size for this game.");
            if (!freeRecords.TryDequeue(out var recordIndex))
                throw new InvalidDataException("The save has no free active item records.");
            item.Wire.RecordIndex = recordIndex;
            usedRecords.Add(recordIndex);
        }

        foreach (var removed in activeOriginal.Except(usedRecords))
        {
            var body = items.AsSpan(removed * itemLength, itemLength);
            body.Clear();
            WriteInt16(body, 4, 9999);
            WriteInt16(body, 8, 9999);
            body[slotOffset] = 0xff;
        }

        var handleReferences = CountInventoryHandleReferences(combatRecords, combatLength);
        foreach (var member in session.PartyMembers)
        {
            if (member.ActiveInventory is not { } wire)
                continue;
            var memberCombat = combatRecords.AsSpan(
                member.Wire.CombatBodyOffset,
                member.Wire.CombatBodyLength);
            ReleaseEmptyHandle(
                wire.ReadyHandle, member.Inventory, InventoryChainKind.Ready,
                handles, handleReferences);
            ReleaseEmptyHandle(
                wire.WeaponHandle, member.Inventory, InventoryChainKind.Weapon,
                handles, handleReferences);
            ReleaseEmptyHandle(
                wire.BackpackHandle, member.Inventory, InventoryChainKind.Backpack,
                handles, handleReferences);

            var readyHandle = WriteActiveChain(
                wire.ReadyHandle, InventoryChainKind.Ready, member,
                handles, items, itemLength, ravager, handleReferences);
            var weaponHandle = WriteActiveChain(
                wire.WeaponHandle, InventoryChainKind.Weapon, member,
                handles, items, itemLength, ravager, handleReferences);
            var backpackHandle = WriteActiveChain(
                wire.BackpackHandle, InventoryChainKind.Backpack, member,
                handles, items, itemLength, ravager, handleReferences);
            WriteInt16(memberCombat, 8, readyHandle);
            WriteInt16(memberCombat, 10, weaponHandle);
            WriteInt16(memberCombat, 12, backpackHandle);
            member.ActiveInventory = new ActiveInventoryWire(
                readyHandle,
                weaponHandle,
                backpackHandle,
                member.Inventory.Where(item => item.Wire.Storage == ItemStorageKind.ActiveWorld)
                    .Select(item => item.Wire.RecordIndex)
                    .ToHashSet());
        }

        world.ReplaceChunk("SAVE", 3, handles);
        world.ReplaceChunk("SAVE", 7, items);
    }

    private static int WriteActiveChain(
        int originalHandle,
        InventoryChainKind chain,
        PartyMember member,
        byte[] handles,
        byte[] itemRecords,
        int itemLength,
        bool ravager,
        Dictionary<int, int> handleReferences)
    {
        var chainItems = member.Inventory
            .Where(item => item.Wire.Storage == ItemStorageKind.ActiveWorld &&
                           item.Wire.Chain == chain)
            .OrderBy(item => item.SlotIndex)
            .ThenBy(item => item.Wire.RecordIndex)
            .ToArray();
        if (chainItems.Length == 0)
            return 9999;

        var handle = originalHandle;
        if (handle == 9999)
        {
            handle = AllocateInventoryHandle(handles, handleReferences);
            handleReferences[handle] = 1;
        }
        handles[handle * 3] = 1;
        WriteUInt16(handles, handle * 3 + 1, chainItems[0].Wire.RecordIndex);
        for (var index = 0; index < chainItems.Length; index++)
        {
            var item = chainItems[index];
            item.Wire.Chain = chain;
            var next = index + 1 < chainItems.Length
                ? chainItems[index + 1].Wire.RecordIndex
                : 9999;
            WriteActiveWorldItem(
                itemRecords.AsSpan(item.Wire.RecordIndex * itemLength, itemLength),
                item,
                next,
                ravager);
        }
        return handle;
    }

    private static void WriteActiveWorldItem(
        Span<byte> body,
        InventoryItem item,
        int next,
        bool ravager)
    {
        WriteInt16(body, 0, item.Id);
        WriteUInt16(body, 2, item.Quantity);
        WriteInt16(body, 4, next);
        WriteUInt16(body, 6, item.Value);
        WriteInt16(body, 8, item.PackIndex);
        WriteInt16(body, 10, item.ItemIndex);
        WriteInt16(body, 12, item.SourceIconId);
        WriteUInt16(body, 14, item.Charges);
        if (ravager)
        {
            WriteUInt16(body, 16, item.Special);
            body[18] = checked((byte)item.Priority);
            body[19] = checked((byte)item.SlotIndex);
            WriteUInt16(body, 20, item.RavagerNameNumber);
            body[22] = unchecked((byte)(sbyte)item.Bonus);
            return;
        }

        body[16] = checked((byte)item.Special);
        body[17] = checked((byte)item.SlotIndex);
        body[18] = item.ShatteredLandsNameIndex;
        body[19] = unchecked((byte)(sbyte)item.Bonus);
        body[20] = checked((byte)item.Priority);
    }

    private static HashSet<int> CollectReachableItemRecords(
        ReadOnlySpan<byte> handles,
        ReadOnlySpan<byte> items,
        int itemLength)
    {
        var result = new HashSet<int>();
        for (var handle = 0; handle * 3 + 3 <= handles.Length; handle++)
        {
            if (handles[handle * 3] != 1)
                continue;
            var recordIndex = (int)ReadUInt16(handles, handle * 3 + 1);
            var seen = new HashSet<int>();
            while (recordIndex != 9999 &&
                   recordIndex >= 0 &&
                   recordIndex * itemLength + itemLength <= items.Length &&
                   seen.Add(recordIndex))
            {
                result.Add(recordIndex);
                recordIndex = ReadInt16(items, recordIndex * itemLength + 4);
            }
        }
        return result;
    }

    private static Dictionary<int, int> CountInventoryHandleReferences(
        ReadOnlySpan<byte> combat,
        int combatLength)
    {
        var result = new Dictionary<int, int>();
        for (var offset = 0; offset + combatLength <= combat.Length; offset += combatLength)
            foreach (var fieldOffset in new[] { 8, 10, 12 })
            {
                var handle = ReadInt16(combat, offset + fieldOffset);
                if (handle != 9999)
                    result[handle] = result.GetValueOrDefault(handle) + 1;
            }
        return result;
    }

    private static void ReleaseEmptyHandle(
        int handle,
        IEnumerable<InventoryItem> inventory,
        InventoryChainKind chain,
        byte[] handles,
        Dictionary<int, int> references)
    {
        if (handle == 9999 || inventory.Any(item =>
                item.Wire.Storage == ItemStorageKind.ActiveWorld &&
                item.Wire.Chain == chain))
            return;
        var count = references.GetValueOrDefault(handle);
        if (count > 1)
        {
            references[handle] = count - 1;
            return;
        }
        references.Remove(handle);
        handles.AsSpan(handle * 3, 3).Clear();
    }

    private static int AllocateInventoryHandle(
        byte[] handles,
        IReadOnlyDictionary<int, int> references)
    {
        for (var handle = handles.Length / 3 - 1; handle >= 0; handle--)
            if (!references.ContainsKey(handle) &&
                handles[handle * 3] == 0 &&
                handles[handle * 3 + 1] == 0 &&
                handles[handle * 3 + 2] == 0)
                return handle;
        throw new InvalidDataException("The save has no free active inventory handles.");
    }

    private static void WriteRavagerAbilities(GffDocument document, PartyMember member)
    {
        WriteSpellAbilities(document, member);
        var psionics = member.Abilities
            .Where(ability => ability.Storage == AbilityStorageKind.PsionicMastery)
            .ToArray();
        if (psionics.Length == 0 ||
            !document.TryGetChunk("PSST", member.Wire.CharacterChunkId, out var psionicChunk))
            return;

        var payload = document.ReadChunk(psionicChunk).ToArray();
        foreach (var ability in psionics.Where(ability => ability.Index < payload.Length))
            payload[ability.Index] = ability.Learned ? (byte)Math.Max(1, ability.Mastery) : (byte)0;
        document.ReplaceChunk("PSST", member.Wire.CharacterChunkId, payload);
    }


    private static void WriteSpellAbilities(GffDocument document, PartyMember member)
    {
        var spells = member.Abilities
            .Where(ability => ability.Storage == AbilityStorageKind.SpellBitset)
            .ToArray();
        if (spells.Length == 0 ||
            !document.TryGetChunk("SPST", member.Wire.CharacterChunkId, out var spellChunk))
            return;

        var payload = document.ReadChunk(spellChunk).ToArray();
        if (payload.Length > 32)
        {
            foreach (var spell in spells.Where(spell => spell.Index < payload.Length))
                payload[spell.Index] = spell.Learned ? (byte)1 : (byte)0;
        }
        else
        {
            foreach (var spell in spells.Where(spell => spell.Index / 8 < payload.Length))
            {
                var mask = (byte)(1 << (spell.Index % 8));
                if (spell.Learned)
                    payload[spell.Index / 8] |= mask;
                else
                    payload[spell.Index / 8] &= unchecked((byte)~mask);
            }
        }
        document.ReplaceChunk("SPST", member.Wire.CharacterChunkId, payload);
    }

    private static void Validate(EditorSession session)
    {
        if (session.PartyMoney < 0)
            throw new InvalidDataException("Party money cannot be negative.");
        foreach (var member in session.PartyMembers)
        {
            var maxName = session.Install.Kind() == GameKind.WakeOfTheRavager ? 16 : 18;
            if (Encoding.Latin1.GetByteCount(member.Name) > maxName)
                throw new InvalidDataException($"{member.Name}: names are limited to {maxName} bytes.");
            if (member.CurrentHitPoints is < short.MinValue or > short.MaxValue ||
                member.CurrentPsionicPoints is < short.MinValue or > short.MaxValue)
                throw new InvalidDataException($"{member.Name}: current HP and PSP must fit a signed 16-bit value.");
            if (member.MaximumHitPoints is < 0 or > ushort.MaxValue ||
                member.MaximumPsionicPoints is < 0 or > ushort.MaxValue)
                throw new InvalidDataException($"{member.Name}: maximum HP and PSP must be between 0 and 65535.");
            var stats = new[]
            {
                member.Stats.Strength, member.Stats.Dexterity, member.Stats.Constitution,
                member.Stats.Intelligence, member.Stats.Wisdom, member.Stats.Charisma,
            };
            if (stats.Any(value => value is < 1 or > 25))
                throw new InvalidDataException($"{member.Name}: ability scores must be between 1 and 25.");
            foreach (var item in member.Inventory)
            {
                if (item.Id is < short.MinValue or > short.MaxValue ||
                    item.Quantity is < 0 or > ushort.MaxValue ||
                    item.Value is < 0 or > ushort.MaxValue ||
                    item.Charges is < 0 or > ushort.MaxValue ||
                    item.Special is < 0 or > ushort.MaxValue ||
                    item.Priority is < 0 or > byte.MaxValue ||
                    item.Bonus is < sbyte.MinValue or > sbyte.MaxValue ||
                    item.ItemIndex is < short.MinValue or > short.MaxValue ||
                    item.SourceIconId is < short.MinValue or > short.MaxValue ||
                    item.PackIndex is < short.MinValue or > short.MaxValue ||
                    item.RavagerNameNumber is < 0 or > ushort.MaxValue)
                    throw new InvalidDataException($"{member.Name}: an inventory value is outside the save format's range.");
            }
            if (member.Abilities.Any(ability => ability.Mastery is < 0 or > byte.MaxValue))
                throw new InvalidDataException($"{member.Name}: psionic mastery must be between 0 and 255.");
        }
    }


    private static string ReadFixedString(ReadOnlySpan<byte> bytes)
    {
        var terminator = bytes.IndexOf((byte)0);
        if (terminator >= 0)
            bytes = bytes[..terminator];
        return Encoding.Latin1.GetString(bytes).TrimEnd();
    }

    private static void WriteFixedString(Span<byte> target, string value)
    {
        target.Clear();
        Encoding.Latin1.GetBytes(value, target);
    }

    private static int[] ReadClasses(ReadOnlySpan<byte> bytes, int offset = 27) =>
        [unchecked((sbyte)bytes[offset]), unchecked((sbyte)bytes[offset + 1]), unchecked((sbyte)bytes[offset + 2])];

    private static int[] ReadLevels(ReadOnlySpan<byte> bytes, int offset = 30) =>
        [bytes[offset], bytes[offset + 1], bytes[offset + 2]];

    private static void ReadStats(CharacterStats stats, ReadOnlySpan<byte> values)
    {
        stats.Strength = values[0];
        stats.Dexterity = values[1];
        stats.Constitution = values[2];
        stats.Intelligence = values[3];
        stats.Wisdom = values[4];
        stats.Charisma = values[5];
    }

    private static void WriteStats(Span<byte> target, CharacterStats stats)
    {
        target[0] = checked((byte)stats.Strength);
        target[1] = checked((byte)stats.Dexterity);
        target[2] = checked((byte)stats.Constitution);
        target[3] = checked((byte)stats.Intelligence);
        target[4] = checked((byte)stats.Wisdom);
        target[5] = checked((byte)stats.Charisma);
    }

    private static short ReadInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(offset, 2));
    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(offset, 2));
    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, 4));
    private static void WriteInt16(Span<byte> bytes, int offset, int value) =>
        BinaryPrimitives.WriteInt16LittleEndian(bytes.Slice(offset, 2), checked((short)value));
    private static void WriteUInt16(Span<byte> bytes, int offset, int value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.Slice(offset, 2), checked((ushort)value));
    private static void WriteUInt32(Span<byte> bytes, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.Slice(offset, 4), value);

    private static bool PathsEqual(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

}
