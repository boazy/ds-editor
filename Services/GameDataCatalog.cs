using System.Text;
using System.Text.Json;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class GameDataCatalog
{
    private readonly GameInstall _install;
    private readonly GameAssetCache _cache;
    private readonly Lazy<GffDocument> _resource;
    private readonly Lazy<GffDocument> _gameplay;
    private readonly Lazy<string[]> _ds1ItemNames;
    private readonly Lazy<string[]> _ds2ItemNames;
    private readonly Lazy<string[]> _spellNames;
    private readonly Lazy<string[]> _psionicNames;

    public GameDataCatalog(GameInstall install)
    {
        _install = install;
        _cache = new GameAssetCache(install);
        _resource = new(() => GffDocument.Open(Path.Combine(install.RootPath(), "RESOURCE.GFF")));
        _gameplay = new(() => GffDocument.Open(Path.Combine(install.RootPath(), "GPLDATA.GFF")));
        _ds1ItemNames = new(LoadDs1ItemNames);
        _ds2ItemNames = new(LoadDs2ItemNames);
        _spellNames = new(LoadSpellNames);
        _psionicNames = new(LoadPsionicNames);
    }

    public IReadOnlyList<string> SpellNames => _spellNames.Value;
    public IReadOnlyList<string> PsionicNames => _psionicNames.Value;

    public string SpellCategory(int index) =>
        _install.Kind() == GameKind.WakeOfTheRavager && index >= 115 ? "Cleric" : "Preserver";

    public static string PsionicCategory(int index) => index switch
    {
        < 6 => "Psionic · Psychokinesis",
        < 20 => "Psionic · Psychometabolism",
        _ => "Psionic · Telepathy",
    };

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
