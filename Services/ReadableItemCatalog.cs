using System.Text.Json;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class ReadableItemCatalog
{
    private const int CacheVersion = 22;
    private readonly GameAssetCache _cache;
    private readonly Lazy<GffDocument> _gameplay;

    public ReadableItemCatalog(GameInstall install, string? cacheRoot = null)
        : this(
            install,
            cacheRoot is null ? new GameAssetCache(install) : new GameAssetCache(install, cacheRoot))
    {
    }

    internal ReadableItemCatalog(GameInstall install, GameAssetCache cache)
    {
        _cache = cache;
        _gameplay = new(() => GffDocument.Open(Resolve(install, "GPLDATA.GFF")));
    }

    public IReadOnlyDictionary<int, ReadableItemText> Load(IEnumerable<ItemCatalogEntry> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var candidates = items
            .Where(item => IsReadableItemName(item.OriginalName))
            .GroupBy(item => item.ResourceId)
            .Select(group => group.First())
            .OrderBy(item => item.ResourceId)
            .ToArray();
        if (candidates.Length == 0)
            return new Dictionary<int, ReadableItemText>();

        var candidateIds = candidates.Select(item => item.ResourceId).ToArray();
        var cachePath = _cache.FilePathFor($"readable-items-v{CacheVersion}", ".json");
        var cached = ReadCache(cachePath, candidateIds);
        if (cached is not null)
            return cached;

        var extracted = GplReadableItemExtractor.Extract(_gameplay.Value, candidates);
        WriteCache(cachePath, candidateIds, extracted.Values);
        return extracted;
    }

    private static IReadOnlyDictionary<int, ReadableItemText>? ReadCache(
        string path,
        IReadOnlyList<int> candidateIds)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var file = JsonSerializer.Deserialize<ReadableItemCacheFile>(File.ReadAllText(path));
            if (file is null || file.Version != CacheVersion ||
                !file.CandidateIds.SequenceEqual(candidateIds))
                return null;
            return file.Items.ToDictionary(item => item.ObjectId);
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
            return null;
        }
    }

    private static void WriteCache(
        string path,
        IReadOnlyList<int> candidateIds,
        IEnumerable<ReadableItemText> items)
    {
        var file = new ReadableItemCacheFile(CacheVersion, candidateIds.ToArray(), items.ToArray());
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(file));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static bool IsReadableItemName(string name) =>
        ContainsWord(name, "Book") || ContainsWord(name, "Scroll");

    private static bool ContainsWord(string value, string word)
    {
        var start = 0;
        while ((start = value.IndexOf(word, start, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var end = start + word.Length;
            if ((start == 0 || !char.IsLetter(value[start - 1])) &&
                (end == value.Length || !char.IsLetter(value[end])))
                return true;
            start = end;
        }
        return false;
    }

    private static string Resolve(GameInstall install, string name) =>
        Directory.EnumerateFiles(install.RootPath())
            .First(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));

    private sealed record ReadableItemCacheFile(
        int Version,
        int[] CandidateIds,
        ReadableItemText[] Items);
}
