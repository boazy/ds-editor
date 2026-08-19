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
            member.Inventory.AddRange(template.Inventory);
            member.Abilities.AddRange(template.Abilities);
            party.Add(member);
        }
        return party;
    }

    private static PartyMember? TryReadRavagerCharacter(
        GffDocument document,
        GffChunk chunk,
        GameDataCatalog catalog)
    {
        var payload = document.ReadChunk(chunk);
        if (!TryReadRdffBlocks(payload, out var blocks) || blocks.Count < 2)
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

        AddInventory(payload, blocks, combatBytes, member, catalog, GameKind.WakeOfTheRavager);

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
        var party = new List<PartyMember>();
        for (var index = 0; index < 8; index++)
        {
            var combatOffset = index * 58;
            var characterOffset = index * 72;
            if (combatOffset + 58 > combat.Length || characterOffset + 71 > characters.Length)
                break;
            var combatRecord = combat.Slice(combatOffset, 58);
            var name = ReadFixedString(combatRecord.Slice(40, 18));
            if (name.Length == 0)
                break;
            var characterLength = Math.Min(72, characters.Length - characterOffset);
            var characterRecord = characters.Slice(characterOffset, characterLength);
            companions.TryGetValue(name, out var companion);
            var member = new PartyMember
            {
                Name = name,
                CurrentHitPoints = ReadInt16(combatRecord, 0),
                CurrentPsionicPoints = ReadInt16(combatRecord, 2),
                MaximumHitPoints = ReadUInt16(characterRecord, 8),
                MaximumPsionicPoints = ReadUInt16(characterRecord, 12),
                Experience = ReadUInt32(characterRecord, 0),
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
            if (companion is not null)
            {
                member.Inventory.AddRange(companion.Inventory);
                member.Abilities.AddRange(companion.Abilities);
            }
            party.Add(member);
        }
        return party;
    }

    private static PartyMember? TryReadShatteredLandsCompanion(
        GffDocument document,
        GffChunk chunk,
        GameDataCatalog catalog)
    {
        var payload = document.ReadChunk(chunk);
        if (!TryReadRdffBlocks(payload, out var blocks) || blocks.Count < 2)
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
        AddInventory(payload, blocks, combatBytes, member, catalog, GameKind.ShatteredLands);
        AddShatteredLandsAbilities(document, member, catalog);
        return member;
    }

    private static void AddInventory(
        ReadOnlySpan<byte> payload,
        IReadOnlyList<RdffBlock> blocks,
        ReadOnlySpan<byte> combat,
        PartyMember member,
        GameDataCatalog catalog,
        GameKind gameKind)
    {
        var readyIndex = ReadInt16(combat, 8);
        var weaponIndex = ReadInt16(combat, 10);
        var packIndex = ReadInt16(combat, 12);
        var itemLength = gameKind == GameKind.WakeOfTheRavager ? 23 : 21;
        var slotOffset = gameKind == GameKind.WakeOfTheRavager ? 19 : 17;
        var bonusOffset = gameKind == GameKind.WakeOfTheRavager ? 21 : 19;
        foreach (var block in blocks.Skip(2))
        {
            if (block.Length != itemLength)
                continue;
            var itemBytes = payload.Slice(block.BodyOffset, block.Length);
            var recordIndex = block.RecordIndex;
            var location = recordIndex == weaponIndex ? "Equipped weapon"
                : recordIndex == readyIndex ? "Ready item"
                : recordIndex == packIndex ? "Backpack"
                : itemBytes[slotOffset] < SlotNames.Length ? SlotNames[itemBytes[slotOffset]]
                : "Inventory";
            var id = ReadInt16(itemBytes, 0);
            member.Inventory.Add(new InventoryItem
            {
                Id = id,
                Quantity = ReadUInt16(itemBytes, 2),
                Charges = ReadUInt16(itemBytes, 14),
                Bonus = unchecked((sbyte)itemBytes[bonusOffset]),
                Name = catalog.ItemName(id, itemBytes[18], itemBytes[20]),
                Location = location,
                SourceIconId = ReadInt16(itemBytes, 12),
                SlotIndex = itemBytes[slotOffset],
                ItemIndex = ReadInt16(itemBytes, 10),
                ShatteredLandsNameIndex = itemBytes[18],
                RavagerNameNumber = itemBytes[20],
                Wire = new ItemWireLocation(block.BodyOffset, block.Length, recordIndex, bonusOffset),
            });
        }
    }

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
                Name = catalog.PsionicNames[index],
                Kind = AbilityKind.Psionic,
                Category = GameDataCatalog.PsionicCategory(index),
                Learned = payload[index] != 0,
                Mastery = payload[index],
            });
    }

    private static void AddShatteredLandsAbilities(
        GffDocument document,
        PartyMember member,
        GameDataCatalog catalog)
    {
        AddSpellAbilities(document, member, catalog);
        var id = member.Wire.CharacterChunkId;
        if (!document.TryGetChunk("PSIN", id, out var psionics))
            return;

        var payload = document.ReadChunk(psionics);
        var count = Math.Min(payload.Length * 8, catalog.PsionicNames.Count);
        for (var index = 0; index < count; index++)
        {
            var learned = (payload[index / 8] & (1 << (index % 8))) != 0;
            member.Abilities.Add(new CharacterAbility
            {
                Index = index,
                Name = catalog.PsionicNames[index],
                Kind = AbilityKind.Psionic,
                Category = GameDataCatalog.PsionicCategory(index),
                Learned = learned,
                Mastery = learned ? 1 : 0,
            });
        }
    }

    private static void AddSpellAbilities(
        GffDocument document,
        PartyMember member,
        GameDataCatalog catalog)
    {
        var id = member.Wire.CharacterChunkId;
        if (!document.TryGetChunk("SPST", id, out var spells))
            return;

        var payload = document.ReadChunk(spells);
        var count = Math.Min(payload.Length * 8, catalog.SpellNames.Count);
        for (var index = 0; index < count; index++)
            member.Abilities.Add(new CharacterAbility
            {
                Index = index,
                Name = catalog.SpellNames[index],
                Kind = AbilityKind.Spell,
                Category = catalog.SpellCategory(index),
                Learned = (payload[index / 8] & (1 << (index % 8))) != 0,
                Mastery = 0,
            });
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
            if (!TryReadRdffBlocks(payload, out var blocks) ||
                blocks.Count < 2 ||
                blocks[0].Length != 49 ||
                blocks[1].Length != 66)
                throw new InvalidDataException(
                    $"CHAR/{wire.CharacterChunkId} no longer has the expected Wake of the Ravager layout.");

            var templateCombat = payload.AsSpan(blocks[0].BodyOffset, blocks[0].Length);
            var templateCharacter = payload.AsSpan(blocks[1].BodyOffset, blocks[1].Length);
            WriteRavagerFields(templateCombat, templateCharacter, member);
            WriteInventory(payload, member.Inventory);
            characterState.ReplaceChunk("CHAR", wire.CharacterChunkId, payload);
            WriteRavagerAbilities(characterState, member);
        }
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
            if (!TryReadRdffBlocks(payload, out var blocks) ||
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
            WriteInventory(payload, member.Inventory);
            characterState.ReplaceChunk("CHAR", wire.CharacterChunkId, payload);
            WriteShatteredLandsAbilities(characterState, member);
        }
        world.ReplaceChunk("SAVE", 5, combat);
        world.ReplaceChunk("SAVE", 6, characters);
    }

    private static void WriteInventory(byte[] payload, IEnumerable<InventoryItem> inventory)
    {
        foreach (var item in inventory)
        {
            var body = payload.AsSpan(item.Wire.BodyOffset, item.Wire.BodyLength);
            WriteInt16(body, 0, item.Id);
            WriteUInt16(body, 2, item.Quantity);
            WriteInt16(body, 10, item.ItemIndex);
            WriteInt16(body, 12, item.SourceIconId);
            WriteUInt16(body, 14, item.Charges);
            if (body.Length == 21)
                body[18] = item.ShatteredLandsNameIndex;
            else if (body.Length == 23)
                body[20] = item.RavagerNameNumber;
            body[item.Wire.BonusOffset] = unchecked((byte)(sbyte)item.Bonus);
        }
    }

    private static void WriteRavagerAbilities(GffDocument document, PartyMember member)
    {
        WriteSpellAbilities(document, member);
        var psionics = member.Abilities.Where(ability => ability.Kind == AbilityKind.Psionic).ToArray();
        if (psionics.Length == 0 ||
            !document.TryGetChunk("PSST", member.Wire.CharacterChunkId, out var psionicChunk))
            return;

        var payload = document.ReadChunk(psionicChunk).ToArray();
        foreach (var ability in psionics)
            payload[ability.Index] = ability.Learned ? (byte)Math.Max(1, ability.Mastery) : (byte)0;
        document.ReplaceChunk("PSST", member.Wire.CharacterChunkId, payload);
    }

    private static void WriteShatteredLandsAbilities(GffDocument document, PartyMember member)
    {
        WriteSpellAbilities(document, member);
        var psionics = member.Abilities.Where(ability => ability.Kind == AbilityKind.Psionic).ToArray();
        if (psionics.Length == 0 ||
            !document.TryGetChunk("PSIN", member.Wire.CharacterChunkId, out var psionicChunk))
            return;

        var payload = document.ReadChunk(psionicChunk).ToArray();
        foreach (var ability in psionics)
        {
            var mask = (byte)(1 << (ability.Index % 8));
            if (ability.Learned)
                payload[ability.Index / 8] |= mask;
            else
                payload[ability.Index / 8] &= unchecked((byte)~mask);
        }
        document.ReplaceChunk("PSIN", member.Wire.CharacterChunkId, payload);
    }

    private static void WriteSpellAbilities(GffDocument document, PartyMember member)
    {
        var spells = member.Abilities.Where(ability => ability.Kind == AbilityKind.Spell).ToArray();
        if (spells.Length == 0 ||
            !document.TryGetChunk("SPST", member.Wire.CharacterChunkId, out var spellChunk))
            return;

        var payload = document.ReadChunk(spellChunk).ToArray();
        foreach (var spell in spells)
        {
            var mask = (byte)(1 << (spell.Index % 8));
            if (spell.Learned)
                payload[spell.Index / 8] |= mask;
            else
                payload[spell.Index / 8] &= unchecked((byte)~mask);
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
                if (item.Id is < short.MinValue or > short.MaxValue || item.Quantity is < 0 or > ushort.MaxValue ||
                    item.Charges is < 0 or > ushort.MaxValue || item.Bonus is < sbyte.MinValue or > sbyte.MaxValue)
                    throw new InvalidDataException($"{member.Name}: an inventory value is outside the save format's range.");
            }
            if (member.Abilities.Any(ability => ability.Mastery is < 0 or > byte.MaxValue))
                throw new InvalidDataException($"{member.Name}: psionic mastery must be between 0 and 255.");
        }
    }

    private static bool TryReadRdffBlocks(ReadOnlySpan<byte> payload, out List<RdffBlock> blocks)
    {
        blocks = [];
        var position = 0;
        int? expected = null;
        while (position + 10 <= payload.Length)
        {
            var loadAction = unchecked((sbyte)payload[position]);
            var blockCount = unchecked((sbyte)payload[position + 1]);
            var recordIndex = ReadInt16(payload, position + 4);
            var length = ReadInt16(payload, position + 8);
            if (loadAction == -1)
                break;
            if (length < 0 || position + 10 + length > payload.Length)
                return false;
            expected ??= blockCount;
            blocks.Add(new RdffBlock(position + 10, length, recordIndex));
            position += 10 + length;
            if (blocks.Count >= expected)
                break;
        }
        return blocks.Count != 0;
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

    private sealed record RdffBlock(int BodyOffset, int Length, int RecordIndex);
}
