using System.Reflection;
using System.Text.Json;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public static class ReadableItemCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly Lazy<IReadOnlyDictionary<int, ReadableItemText>> ShatteredLands =
        new(() => Load("shattered-lands-readable-items.json"));
    private static readonly Lazy<IReadOnlyDictionary<int, ReadableItemText>> WakeOfTheRavager =
        new(() => Load("wake-of-the-ravager-readable-items.json"));

    public static IReadOnlyDictionary<int, ReadableItemText> For(GameKind gameKind) => gameKind switch
    {
        GameKind.ShatteredLands => ShatteredLands.Value,
        GameKind.WakeOfTheRavager => WakeOfTheRavager.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(gameKind), gameKind, null),
    };

    public static ReadableItemText? Find(GameKind gameKind, int objectId) =>
        For(gameKind).GetValueOrDefault(Math.Abs(objectId));

    private static IReadOnlyDictionary<int, ReadableItemText> Load(string fileName)
    {
        var assembly = typeof(ReadableItemCatalog).Assembly;
        var resourceName = $"{assembly.GetName().Name}.Data.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Embedded readable-item catalogue {resourceName} is missing.");
        var catalogue = JsonSerializer.Deserialize<ReadableItemCatalogFile>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Embedded readable-item catalogue {resourceName} is empty.");
        return catalogue.Items.ToDictionary(item => item.ObjectId);
    }

    private sealed record ReadableItemCatalogFile(
        string GameKind,
        string Game,
        IReadOnlyList<ReadableItemText> Items);
}
