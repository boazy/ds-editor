using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class GameDataCatalog
{
    [Flags]
    private enum ClericSphere
    {
        Cosmos = 1,
        Air = 2,
        Earth = 4,
        Fire = 8,
        Water = 16,
    }
    private static readonly string[] SlotNamesForCatalog =
    [
        "Arm", "Ammunition", "Missile", "Main hand", "Finger", "Waist", "Legs",
        "Head", "Neck", "Chest", "Off hand", "Finger", "Cloak", "Feet",
    ];


    private readonly GameInstall _install;
    private readonly GameAssetCache _cache;
    private readonly Lazy<GffDocument> _resource;
    private readonly Lazy<GffDocument> _gameplay;
    private readonly Lazy<GffDocument> _objects;
    private readonly Lazy<string[]> _ds1ItemNames;
    private readonly Lazy<string[]> _ds2ItemNames;
    private readonly Lazy<string[]> _spellNames;
    private readonly Lazy<string[]> _psionicNames;
    private readonly Lazy<IReadOnlyList<ItemCatalogEntry>> _itemCatalog;
    private IReadOnlyDictionary<int, ReadableItemText> _readableItems =
        new Dictionary<int, ReadableItemText>();

    public GameDataCatalog(GameInstall install, string? cacheRoot = null)
    {
        _install = install;
        _cache = cacheRoot is null ? new GameAssetCache(install) : new GameAssetCache(install, cacheRoot);
        _resource = new(() => GffDocument.Open(Resolve("RESOURCE.GFF")));
        _gameplay = new(() => GffDocument.Open(Resolve("GPLDATA.GFF")));
        _objects = new(() => GffDocument.Open(Resolve(
            install.Kind() == GameKind.WakeOfTheRavager ? "OBJEX.GFF" : "SEGOBJEX.GFF")));
        _ds1ItemNames = new(LoadDs1ItemNames);
        _ds2ItemNames = new(LoadDs2ItemNames);
        _spellNames = new(LoadSpellNames);
        _psionicNames = new(LoadPsionicNames);
        _itemCatalog = new(LoadItemCatalog);
    }

    public IReadOnlyList<string> SpellNames => _spellNames.Value;
    public IReadOnlyList<string> PsionicNames => _psionicNames.Value;
    public IReadOnlyList<ItemCatalogEntry> ItemCatalog => _itemCatalog.Value;
    public IReadOnlyList<AbilityReference> AbilityCatalog =>
        SpellNames.Select(CreateSpellReference)
            .Concat(PsionicNames.Select((name, index) =>
                new AbilityReference(
                    SpellNames.Count + index,
                    name,
                    "Psionic",
                    PsionicCategory(index),
                    null)))
            .ToArray();

    public GameKind GameKind => _install.Kind();

    public bool IsPreserverSpell(int index) =>
        index < (_install.Kind() == GameKind.ShatteredLands ? 69 : 115);

    public int SpellLevel(int index) =>
        _install.Kind() == GameKind.ShatteredLands
            ? ShatteredLandsSpellLevel(index)
            : IsPreserverSpell(index)
                ? PreserverSpellLevel(index)
                : ClericSpellLevel(index);

    public string SpellCategory(int index)
    {
        if (IsPreserverSpell(index))
            return "Preserver";
        return _install.Kind() == GameKind.ShatteredLands
            ? SphereName(ShatteredLandsClericSpheres(index))
            : ClericCategory(index);
    }

    private AbilityReference CreateSpellReference(string name, int index) =>
        IsPreserverSpell(index)
            ? new AbilityReference(index, name, "Preserver", string.Empty, SpellLevel(index))
            : new AbilityReference(index, name, "Cleric", SpellCategory(index), SpellLevel(index));

    public ItemCatalogEntry? FindItem(int id) => ItemCatalog.FirstOrDefault(item => item.Id == id);
    public ReadableItemText? FindReadableItem(int id)
    {
        _ = ItemCatalog;
        return _readableItems.GetValueOrDefault(Math.Abs(id));
    }

    public string DisplayItemName(
        int id,
        int shatteredLandsNameIndex,
        int ravagerNameNumber,
        ItemDefinition? definition,
        int bonus)
    {
        var originalName = ItemName(id, shatteredLandsNameIndex, ravagerNameNumber);
        return MapDisplayItemName(id, originalName, definition, bonus);
    }

    public string MapDisplayItemName(int id, string originalName, ItemDefinition? definition, int bonus) =>
        _install.Kind() == GameKind.WakeOfTheRavager
            ? MapRavagerDisplayName(id, originalName, definition, bonus)
            : MapShatteredLandsDisplayName(id, originalName, definition, bonus);
    public InventoryItem CreateItem(ItemCatalogEntry entry, int slotIndex, ItemStorageKind storage)
    {
        var bytes = entry.DefaultPayload;
        if (bytes.Length is not (21 or 23))
            throw new InvalidDataException($"Item {entry.Id} has an unsupported {bytes.Length}-byte record.");
        var ravager = bytes.Length == 23;
        var bonus = unchecked((sbyte)bytes[ravager ? 22 : 19]);
        var special = ravager ? ReadUInt16(bytes, 16) : bytes[16];
        var nameNumber = ravager ? ReadUInt16(bytes, 20) : 0;
        var originalName = ItemName(entry.Id, ravager ? 0 : bytes[18], nameNumber);
        return new InventoryItem
        {
            Id = ReadInt16(bytes, 0),
            Quantity = ReadUInt16(bytes, 2),
            Value = ReadUInt16(bytes, 6),
            PackIndex = ReadInt16(bytes, 8),
            ItemIndex = ReadInt16(bytes, 10),
            SourceIconId = ReadInt16(bytes, 12),
            Charges = ReadUInt16(bytes, 14),
            Special = special,
            Priority = ravager ? bytes[18] : bytes[20],
            SlotIndex = slotIndex,
            ShatteredLandsNameIndex = ravager ? (byte)0 : bytes[18],
            RavagerNameNumber = nameNumber,
            Bonus = bonus,
            Definition = entry.Definition,
            ReadableText = entry.ReadableText,
            OriginalName = originalName,
            DisplayName = MapDisplayItemName(entry.Id, originalName, entry.Definition, bonus),
            EffectName = ItemEffectName(entry.Id, special, ReadUInt16(bytes, 14)),
            Location = slotIndex < 14 && slotIndex >= 0 ? SlotNamesForCatalog[slotIndex] : "Backpack",
            Wire = new ItemWireLocation
            {
                Storage = storage,
                BodyOffset = -1,
                BodyLength = bytes.Length,
                OriginalRecordIndex = -1,
                RecordIndex = -1,
                BonusOffset = ravager ? 22 : 19,
                Chain = slotIndex is 1 or 2 or 3 or 10 ? InventoryChainKind.Weapon
                    : slotIndex < 14 ? InventoryChainKind.Ready
                    : InventoryChainKind.Backpack,
            },
        };
    }

    public static int PreserverSpellLevel(int index) => index switch
    {
        <= 11 => 1,
        <= 24 => 2,
        <= 38 => 3,
        <= 55 => 4,
        <= 67 => 5,
        <= 80 => 6,
        <= 91 => 7,
        <= 101 => 8,
        _ => 9,
    };

    public static int ClericSpellLevel(int globalIndex) => globalIndex switch
    {
        <= 126 => 1,
        <= 142 => 2,
        <= 164 => 3,
        <= 188 => 4,
        <= 207 => 5,
        <= 215 => 6,
        _ => 7,
    };

    public static int ShatteredLandsSpellLevel(int index) => index switch
    {
        <= 11 => 1,
        <= 24 => 2,
        <= 38 => 3,
        <= 55 => 4,
        <= 68 => 5,
        <= 79 => 1,
        <= 89 => 2,
        <= 107 => 3,
        <= 126 => 4,
        _ => 5,
    };

    public static string PsionicCategory(int index) => index switch
    {
        < 6 => "Psychokinesis",
        < 20 => "Psychometabolism",
        _ => "Telepathy",
    };

    public static string? DivineSphereForClass(int classId) => classId switch
    {
        1 or 5 or 13 => "Air",
        2 or 6 or 14 => "Earth",
        3 or 7 or 15 => "Fire",
        4 or 8 or 16 => "Water",
        _ => null,
    };

    public static int MaximumDivineSpellLevel(int classId, int level)
    {
        if (classId is >= 13 and <= 16)
            return level switch { >= 12 => 3, >= 10 => 2, >= 8 => 1, _ => 0 };
        if (classId is not (>= 1 and <= 8) and not 19)
            return 0;
        return level switch
        {
            >= 13 => 7,
            >= 11 => 6,
            >= 9 => 5,
            >= 7 => 4,
            >= 5 => 3,
            >= 3 => 2,
            >= 1 => 1,
            _ => 0,
        };
    }

    public string ClericCategory(int globalIndex) => SphereName(ClericSpheres(globalIndex));

    public bool ClericSpellMatchesSphere(int globalIndex, string sphere)
    {
        var flags = ClericSpheres(globalIndex);
        var requested = sphere switch
        {
            "Air" => ClericSphere.Air,
            "Earth" => ClericSphere.Earth,
            "Fire" => ClericSphere.Fire,
            "Water" => ClericSphere.Water,
            _ => ClericSphere.Cosmos,
        };
        return flags.HasFlag(ClericSphere.Cosmos) || flags.HasFlag(requested);
    }

    public string AbilityName(int globalIndex)
    {
        if (globalIndex >= 0 && globalIndex < SpellNames.Count)
            return SpellNames[globalIndex];
        var psionicIndex = globalIndex - SpellNames.Count;
        return psionicIndex >= 0 && psionicIndex < PsionicNames.Count
            ? PsionicNames[psionicIndex]
            : "None";
    }

    public string ItemEffectName(int id, int special, int charges)
    {
        if (special == 0 && charges == 0)
            return "None";
        var originalName = FindItem(id)?.OriginalName ?? string.Empty;
        return CanHaveAbility(originalName, charges) ? AbilityName(special) : "None";
    }

    public string ItemName(int id, int shatteredLandsNameIndex, int ravagerNameNumber)
    {
        if (_install.Kind() == GameKind.ShatteredLands &&
            shatteredLandsNameIndex >= 0 &&
            shatteredLandsNameIndex < _ds1ItemNames.Value.Length)
            return _ds1ItemNames.Value[shatteredLandsNameIndex];

        var ravagerIndex = ravagerNameNumber - 1;
        if (_install.Kind() == GameKind.WakeOfTheRavager &&
            ravagerIndex >= 0 &&
            ravagerIndex < _ds2ItemNames.Value.Length)
            return _ds2ItemNames.Value[ravagerIndex];
        return $"Item {Math.Abs(id)}";
    }

    private string[] LoadDs1ItemNames() => Cached("item-labels", ExtractDs1ItemNames);

    private string[] ExtractDs1ItemNames()
    {
        if (_install.Kind() != GameKind.ShatteredLands || !_gameplay.Value.TryGetChunk("NAME", 1, out var chunk))
            return [];
        var bytes = _gameplay.Value.ReadChunk(chunk);
        var names = new string[bytes.Length / 25];
        for (var index = 0; index < names.Length; index++)
            names[index] = ReadFixedString(bytes.Slice(index * 25, 25));
        return names;
    }
    private string[] LoadDs2ItemNames() => Cached("item-labels", ExtractDs2ItemNames);

    private string[] ExtractDs2ItemNames()
    {
        if (_install.Kind() != GameKind.WakeOfTheRavager ||
            !_resource.Value.TryGetChunk("TEXT", 1000, out var chunk))
            return [];
        return Encoding.Latin1.GetString(_resource.Value.ReadChunk(chunk))
            .TrimEnd('\0')
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }


    private string[] LoadSpellNames() => Cached("spell-labels", ExtractSpellNames);

    private string[] ExtractSpellNames()
    {
        if (_install.Kind() == GameKind.WakeOfTheRavager)
            return _resource.Value.Chunks
                .Where(chunk => chunk.Kind == "DATA" && chunk.Id is >= 0 and < 235 && chunk.Length >= 64)
                .OrderBy(chunk => chunk.Id)
                .Select(chunk => ReadFixedString(_resource.Value.ReadChunk(chunk).Slice(32, 32)))
                .ToArray();

        return _resource.Value.Chunks
            .Where(chunk => chunk.Kind == "SPIN" && chunk.Id is >= 1 and <= 138)
            .OrderBy(chunk => chunk.Id)
            .Select(chunk => DescriptionTitle(_resource.Value.ReadChunk(chunk)))
            .ToArray();
    }

    private string[] LoadPsionicNames() => Cached("psionic-labels", ExtractPsionicNames);

    private string[] ExtractPsionicNames()
    {
        if (_install.Kind() == GameKind.WakeOfTheRavager)
            return _resource.Value.Chunks
                .Where(chunk => chunk.Kind == "DATA" && chunk.Id is >= 235 and <= 268 && chunk.Length >= 64)
                .OrderBy(chunk => chunk.Id)
                .Select(chunk => ReadFixedString(_resource.Value.ReadChunk(chunk).Slice(32, 32)))
                .ToArray();

        return _resource.Value.Chunks
            .Where(chunk => chunk.Kind == "SPIN" && chunk.Id is >= 139 and <= 172)
            .OrderBy(chunk => chunk.Id)
            .Select(chunk => DescriptionTitle(_resource.Value.ReadChunk(chunk)))
            .ToArray();
    }

    private IReadOnlyList<ItemCatalogEntry> LoadItemCatalog()
    {
        var catalog = _install.Kind() == GameKind.WakeOfTheRavager
            ? LoadRavagerItemCatalog()
            : LoadShatteredLandsItemCatalog();
        _readableItems = new ReadableItemCatalog(_install, _cache).Load(catalog);
        foreach (var item in catalog)
            item.ReadableText = _readableItems.GetValueOrDefault(item.ResourceId);
        return catalog;
    }

    private IReadOnlyList<ItemCatalogEntry> LoadRavagerItemCatalog()
    {
        var result = new List<ItemCatalogEntry>();
        foreach (var chunk in _objects.Value.Chunks.Where(chunk => chunk.Kind == "RDFF"))
        {
            var payload = _objects.Value.ReadChunk(chunk);
            if (!RdffReader.TryRead(payload, out var blocks))
                continue;
            var instance = blocks.FirstOrDefault(block => block.Type == 1 && block.Length == 23);
            var definitionBlock = blocks.FirstOrDefault(block => block.Type == 4 && block.Length == 15);
            if (instance is null)
                continue;

            var bytes = payload.Slice(instance.BodyOffset, instance.Length).ToArray();
            var id = ReadInt16(bytes, 0);
            if (id == 0)
                continue;
            var nameNumber = ReadUInt16(bytes, 20);
            var definition = definitionBlock is null
                ? null
                : ParseRavagerDefinition(payload.Slice(definitionBlock.BodyOffset, definitionBlock.Length));
            result.Add(BuildCatalogEntry(id, bytes, definition, ItemName(id, 0, nameNumber), bytes[22]));
        }
        var catalog = result
            .GroupBy(item => item.Id)
            .Select(group => group.OrderByDescending(item => item.Definition is not null).First())
            .OrderBy(item => item.OriginalName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.ResourceId)
            .ToArray();
        DisambiguateDuplicateTitles(catalog);
        return catalog;
    }

    private IReadOnlyList<ItemCatalogEntry> LoadShatteredLandsItemCatalog()
    {
        var definitionChunk = _gameplay.Value.Chunks.FirstOrDefault(chunk => chunk.Kind == "IT1R");
        var definitions = definitionChunk is null
            ? ReadOnlySpan<byte>.Empty
            : _gameplay.Value.ReadChunk(definitionChunk);
        var result = new List<ItemCatalogEntry>();
        foreach (var chunk in _objects.Value.Chunks.Where(chunk => chunk.Kind == "RDFF"))
        {
            var payload = _objects.Value.ReadChunk(chunk);
            if (!RdffReader.TryRead(payload, out var blocks))
                continue;
            var instance = blocks.FirstOrDefault(block => block.Type == 1 && block.Length == 21);
            if (instance is null)
                continue;

            var bytes = payload.Slice(instance.BodyOffset, instance.Length).ToArray();
            var id = ReadInt16(bytes, 0);
            if (id == 0)
                continue;
            var definitionIndex = ReadInt16(bytes, 10);
            ItemDefinition? definition = null;
            var definitionOffset = definitionIndex * 20;
            if (definitionOffset >= 0 && definitionOffset + 20 <= definitions.Length)
                definition = ParseShatteredLandsDefinition(definitions.Slice(definitionOffset, 20));
            result.Add(BuildCatalogEntry(id, bytes, definition, ItemName(id, bytes[18], 0), unchecked((sbyte)bytes[19])));
        }
        var catalog = result
            .GroupBy(item => item.Id)
            .Select(group => group.OrderByDescending(item => item.Definition is not null).First())
            .OrderBy(item => item.OriginalName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.ResourceId)
            .ToArray();
        DisambiguateDuplicateTitles(catalog);
        return catalog;
    }

    private ItemCatalogEntry BuildCatalogEntry(
        int id,
        byte[] payload,
        ItemDefinition? definition,
        string baseName,
        int bonus)
    {
        var displayName = MapDisplayItemName(id, baseName, definition, bonus);
        var details = new List<string>();
        if (definition is not null)
        {
            details.Add(definition.ItemType);
            if (definition.Material < 6 && definition.ItemType != "Item")
                details.Add(definition.MaterialName);
            if (definition.HasDamage)
                details.Add(definition.DamageText(bonus));
            if (definition.HasArmorClass)
                details.Add($"AC {definition.ArmorClassText(bonus)}");
        }
        var charges = ReadUInt16(payload, 14);
        var special = payload.Length == 23 ? ReadUInt16(payload, 16) : payload[16];
        if ((special != 0 || charges > 0) && CanHaveAbility(baseName, charges))
        {
            var effect = AbilityName(special);
            if (effect != "None")
                details.Add(effect);
        }
        details.Add($"object #{Math.Abs(id)}");
        return new ItemCatalogEntry
        {
            Id = id,
            OriginalName = baseName,
            DisplayName = displayName,
            Subtitle = string.Join(" · ", details),
            DefaultPayload = payload,
            Definition = definition,
        };
    }

    private void DisambiguateDuplicateTitles(IEnumerable<ItemCatalogEntry> entries)
    {
        foreach (var group in entries.GroupBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
                     .Where(group => group.Count() > 1))
        {
            foreach (var entry in group)
            {
                var distinctions = new List<string>();
                if (entry.Definition is { } definition)
                {
                    if (!entry.DisplayName.Contains(definition.MaterialName, StringComparison.OrdinalIgnoreCase))
                        distinctions.Add(definition.MaterialName);
                    if (definition.PlacementName is not ("None" or "Inventory") &&
                        !entry.DisplayName.Contains(definition.PlacementName, StringComparison.OrdinalIgnoreCase))
                        distinctions.Add(definition.PlacementName);
                    if (!entry.DisplayName.Contains(definition.ItemType, StringComparison.OrdinalIgnoreCase))
                        distinctions.Add(definition.ItemType);
                }
                var charges = ReadUInt16(entry.DefaultPayload, 14);
                var special = entry.DefaultPayload.Length == 23
                    ? ReadUInt16(entry.DefaultPayload, 16)
                    : entry.DefaultPayload[16];
                if ((special != 0 || charges > 0) && CanHaveAbility(entry.OriginalName, charges))
                {
                    var effect = AbilityName(special);
                    if (effect != "None")
                        distinctions.Add(effect);
                }
                distinctions.Add($"#{entry.ResourceId}");
                entry.DisplayName = $"{entry.DisplayName} — {string.Join(" · ", distinctions.Distinct())}";
            }
        }
    }

    private static bool CanHaveAbility(string name, int charges) =>
        charges > 0 ||
        new[] { "Scroll", "Spellbook", "Fruit", "Ring", "Gem", "Bracelet", "Amulet", "Medallion", "Pendant" }
            .Any(token => name.Contains(token, StringComparison.OrdinalIgnoreCase));

    private static string MapShatteredLandsDisplayName(
        int id,
        string originalName,
        ItemDefinition? definition,
        int bonus) =>
        DecoratePhysicalItemName(originalName, definition, bonus);

    private static string MapRavagerDisplayName(
        int id,
        string originalName,
        ItemDefinition? definition,
        int bonus)
    {
        var mappedName = id switch
        {
            -30032 => "Red book",
            -30038 => "Brown book",
            _ => originalName,
        };
        return DecoratePhysicalItemName(mappedName, definition, bonus);
    }

    private static string DecoratePhysicalItemName(
        string displayName,
        ItemDefinition? definition,
        int bonus)
    {
        if (definition is null)
            return displayName;
        if (displayName.EndsWith(" Armor", StringComparison.OrdinalIgnoreCase) &&
            definition.PlacementName is "Chest" or "Arm" or "Legs")
            displayName = $"{displayName} ({definition.PlacementName})";

        var physical = definition.ItemType is "Melee weapon" or "Missile weapon" or "Shield" or "Armor";
        if (!physical)
            return displayName;
        var bonusPrefix = bonus switch
        {
            > 0 => $"+{bonus} ",
            < 0 => $"{bonus} ",
            _ => string.Empty,
        };
        var materialPrefix = definition.Material < 6 ? $"{definition.MaterialName} " : string.Empty;
        return $"{bonusPrefix}{materialPrefix}{displayName}";
    }

    private static ItemDefinition ParseRavagerDefinition(ReadOnlySpan<byte> bytes) => new(
        (ItemWeaponKind)bytes[0],
        ReadUInt16(bytes, 1),
        null,
        bytes[4],
        bytes[5],
        bytes[6],
        bytes[7],
        bytes[8],
        bytes[9],
        unchecked((sbyte)bytes[10]),
        bytes[11],
        ReadUInt16(bytes, 12),
        unchecked((sbyte)bytes[14]));

    private static ItemDefinition ParseShatteredLandsDefinition(ReadOnlySpan<byte> bytes) => new(
        (ItemWeaponKind)bytes[0],
        ReadUInt16(bytes, 2),
        bytes[4],
        (byte)(bytes[8] & 0x7f),
        bytes[9],
        bytes[10],
        bytes[11],
        bytes[12],
        bytes[13],
        unchecked((sbyte)bytes[14]),
        bytes[15],
        ReadUInt16(bytes, 16),
        unchecked((sbyte)bytes[18]));

    private static ClericSphere ClericSpheres(int globalIndex) => globalIndex switch
    {
        121 or 160 or 162 or 169 or 186 or 191 or 200 or 206 or 219 or 223 =>
            ClericSphere.Earth,
        130 or 131 or 132 or 142 or 143 or 183 or 189 or 196 or 199 or 205 or 217 or 226 or 231 =>
            ClericSphere.Air,
        134 or 138 or 139 or 151 or 156 or 174 or 177 or 180 or 181 or 190 or 198 or 207 or 209 or 218 or 222 =>
            ClericSphere.Fire,
        166 or 172 or 176 or 187 or 192 or 215 or 220 =>
            ClericSphere.Water,
        144 or 188 or 193 or 202 or 212 =>
            ClericSphere.Earth | ClericSphere.Water,
        145 => ClericSphere.Air | ClericSphere.Fire,
        173 => ClericSphere.Air | ClericSphere.Earth,
        184 or 185 => ClericSphere.Air | ClericSphere.Water,
        _ => ClericSphere.Cosmos,
    };

    private static ClericSphere ShatteredLandsClericSpheres(int globalIndex) => globalIndex switch
    {
        75 or 92 or 111 or 125 or 133 =>
            ClericSphere.Earth,
        82 or 83 or 90 or 122 or 123 or 129 or 132 =>
            ClericSphere.Air,
        85 or 87 or 88 or 91 or 102 or 116 or 120 or 124 or 131 or 137 =>
            ClericSphere.Fire,
        93 or 108 or 114 or 126 =>
            ClericSphere.Water,
        134 => ClericSphere.Earth | ClericSphere.Water,
        115 => ClericSphere.Air | ClericSphere.Earth,
        _ => ClericSphere.Cosmos,
    };

    private static string SphereName(ClericSphere sphere)
    {
        if (sphere == ClericSphere.Cosmos)
            return "Cosmos";
        var names = new List<string>(2);
        foreach (var (flag, name) in new[]
                 {
                     (ClericSphere.Air, "Air"),
                     (ClericSphere.Earth, "Earth"),
                     (ClericSphere.Fire, "Fire"),
                     (ClericSphere.Water, "Water"),
                 })
            if (sphere.HasFlag(flag))
                names.Add(name);
        return string.Join(" / ", names);
    }

    private string Resolve(string name) => Directory.EnumerateFiles(_install.RootPath())
        .First(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));

    private static short ReadInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadInt16LittleEndian(bytes.Slice(offset, 2));

    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(offset, 2));

    private string[] Cached(string key, Func<string[]> extract)
    {
        var path = _cache.FilePathFor(key, ".json");
        if (File.Exists(path))
        {
            try
            {
                return JsonSerializer.Deserialize<string[]>(File.ReadAllText(path)) ?? [];
            }
            catch (JsonException)
            {
                File.Delete(path);
            }
        }
        var labels = extract();
        File.WriteAllText(path, JsonSerializer.Serialize(labels));
        return labels;
    }

    private static string DescriptionTitle(ReadOnlySpan<byte> bytes)
    {
        var separator = bytes.IndexOf((byte)':');
        if (separator >= 0)
            bytes = bytes[..separator];
        return Encoding.Latin1.GetString(bytes).Trim();
    }

    private static string ReadFixedString(ReadOnlySpan<byte> bytes)
    {
        var terminator = bytes.IndexOf((byte)0);
        if (terminator >= 0)
            bytes = bytes[..terminator];
        return Encoding.Latin1.GetString(bytes).Trim();
    }
}
