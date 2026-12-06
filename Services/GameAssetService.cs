using System.Buffers.Binary;
using System.Collections.Concurrent;
using Avalonia.Media.Imaging;
using DarkSunSaveEditor.Models;
using SkiaSharp;
using Xbrz;

namespace DarkSunSaveEditor.Services;

public sealed class GameAssetService
{
    public const int MaxItemSpriteWidth = 32;
    public const int MaxItemSpriteHeight = 32;
    private const int SpriteUpscaleFactor = 4;
    private const int SlotArtCropInset = 2;
    private readonly GameInstall _install;
    private readonly GameAssetCache _cache;
    private readonly Lazy<GffDocument> _resource;
    private readonly Lazy<GffDocument> _gameplay;
    private readonly Lazy<GffDocument> _objects;
    private readonly Lazy<Dictionary<int, int[]>> _itemIcons;
    private readonly Lazy<Dictionary<string, int>> _portraitIds;
    private readonly ConcurrentDictionary<int, int> _selectedItemIcons = new();
    private readonly bool _flipRleRows;

    public GameAssetService(GameInstall install)
    {
        _install = install;
        _flipRleRows = install.Kind() == GameKind.WakeOfTheRavager;
        _cache = new GameAssetCache(install);
        _resource = new(() => GffDocument.Open(Resolve("RESOURCE.GFF")));
        _gameplay = new(() => GffDocument.Open(Resolve("GPLDATA.GFF")));
        _objects = new(() => GffDocument.Open(Resolve(
            install.Kind() == GameKind.WakeOfTheRavager ? "OBJEX.GFF" : "SEGOBJEX.GFF")));
        _itemIcons = new(LoadItemIconMap);
        _portraitIds = new(LoadPortraitIds);
    }

    public async Task EnrichAsync(EditorSession session)
    {
        foreach (var member in session.PartyMembers)
        {
            if (_install.Kind() == GameKind.ShatteredLands)
            {
                member.BodyAvatar = await Task.Run(() => LoadBodyAvatar(member.BodyAvatarIndex));
                member.Portrait = member.BodyAvatar;
            }
            else
            {
                member.Portrait = await Task.Run(() => LoadPortrait(member.Name));
                member.BodyAvatar = await Task.Run(() => LoadBodyAvatar(member.BodyAvatarIndex));
            }
            foreach (var item in member.Inventory)
            {
                var frames = await Task.Run(() => LoadItemFrames(item.Id, item.SourceIconId));
                item.IconFrames = frames;
                item.Icon = frames.FirstOrDefault();
                ConfigureItemSpriteMetrics(item);
            }
            foreach (var ability in member.Abilities)
                ability.Icon = await Task.Run(() => LoadAbilityIcon(ability.GlobalIndex));
        }
    }

    public async Task EnrichCatalogEntriesAsync(IEnumerable<ItemCatalogEntry> entries)
    {
        foreach (var entry in entries.Where(entry => entry.Icon is null))
        {
            var sourceIconId = entry.DefaultPayload.Length >= 14
                ? BinaryPrimitives.ReadInt16LittleEndian(entry.DefaultPayload.AsSpan(12, 2))
                : 0;
            entry.Icon = (await Task.Run(() => LoadItemFrames(entry.Id, sourceIconId))).FirstOrDefault();
        }
    }
    public void ConfigureItemSpriteMetrics(InventoryItem item)
    {
        item.SpriteCanvasWidth = MaxItemSpriteWidth;
        item.SpriteCanvasHeight = MaxItemSpriteHeight;
        if (item.IconFrames.Count == 0)
        {
            item.SpriteWidth = 0;
            item.SpriteHeight = 0;
            return;
        }

        var size = CalculateItemSpriteSize(
            item.IconFrames.Max(frame => frame.PixelSize.Width),
            item.IconFrames.Max(frame => frame.PixelSize.Height));
        item.SpriteWidth = size.Width;
        item.SpriteHeight = size.Height;
    }

    public static (double Width, double Height) CalculateItemSpriteSize(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0)
            return (0, 0);
        var sourceWidth = pixelWidth / (double)SpriteUpscaleFactor;
        var sourceHeight = pixelHeight / (double)SpriteUpscaleFactor;
        var fitScale = Math.Min(
            1,
            Math.Min(MaxItemSpriteWidth / sourceWidth, MaxItemSpriteHeight / sourceHeight));
        return (sourceWidth * fitScale, sourceHeight * fitScale);
    }


    public void ClearCache() => _cache.Clear();

    public Bitmap? LoadSlotPlaceholder(bool equipment, int slotIndex)
    {
        var frame = equipment ? 9 + slotIndex : 0;
        return LoadSprite(
            _resource.Value,
            "BMP ",
            13_007,
            $"slot-content-v2-{frame}",
            frame,
            SlotArtCropInset);
    }

    private Bitmap? LoadPortrait(string name)
    {
        if (!_portraitIds.Value.TryGetValue(NormalizeName(name), out var id))
            return null;
        return LoadSprite(_gameplay.Value, "PORT", id, $"portrait-{id}");
    }

    private Bitmap? LoadBodyAvatar(int index)
    {
        if (index is < 0 or > 13)
            return null;
        return LoadSprite(_resource.Value, "BMP ", 20_000 + index, $"body-{index}");
    }

    private IReadOnlyList<Bitmap> LoadItemFrames(int itemId, int sourceIconId)
    {
        var bitmapId = ResolveItemBitmapId(itemId, sourceIconId);
        if (bitmapId <= 0 || !_objects.Value.TryGetChunk("BMP ", bitmapId, out var chunk))
            return [];
        try
        {
            var bytes = _objects.Value.ReadChunk(chunk);
            var frameCount = GameSpriteDecoder.FrameCount(bytes);
            var frames = new List<Bitmap>(frameCount);
            for (var frame = 0; frame < frameCount; frame++)
                if (LoadSprite(_objects.Value, "BMP ", bitmapId, $"item-{bitmapId}-{frame}", frame) is { } bitmap)
                    frames.Add(bitmap);
            return frames;
        }
        catch (InvalidDataException)
        {
            return [];
        }
    }

    private int ResolveItemBitmapId(int itemId, int sourceIconId)
    {
        if (sourceIconId > 0 && _objects.Value.TryGetChunk("BMP ", sourceIconId, out _))
            return sourceIconId;
        if (_objects.Value.TryGetChunk("OJFF", Math.Abs(itemId), out var objectEntry))
        {
            var bytes = _objects.Value.ReadChunk(objectEntry);
            if (bytes.Length >= 14)
            {
                var objectBitmapId = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(12, 2));
                if (_objects.Value.TryGetChunk("BMP ", objectBitmapId, out _))
                    return objectBitmapId;
            }
        }
        if (_itemIcons.Value.TryGetValue(Math.Abs(itemId), out var candidates))
            return _selectedItemIcons.GetOrAdd(Math.Abs(itemId), _ => FindBestItemIcon(candidates));
        return 0;
    }

    private Bitmap? LoadAbilityIcon(int globalIndex)
    {
        var id = 21_000 + globalIndex;
        return _resource.Value.TryGetChunk("ICON", id, out _)
            ? LoadSprite(_resource.Value, "ICON", id, $"ability-{id}")
            : null;
    }

    private int FindBestItemIcon(IEnumerable<int> candidates)
    {
        var source = _objects.Value;
        var palette = FindPalette(source);
        var bestId = 0;
        var bestMagenta = 0;
        var bestTotal = 1;
        var bestOpaque = -1;
        foreach (var candidate in candidates)
        {
            if (!source.TryGetChunk("BMP ", candidate, out var chunk))
                continue;
            try
            {
                var pixels = GameSpriteDecoder.Decode(
                    source.ReadChunk(chunk),
                    palette,
                    flipRleRows: _flipRleRows).ArgbPixels;
                var magenta = pixels.Count(pixel => (pixel & 0x00ff_ffff) == 0x00fc_00fc);
                var opaque = pixels.Count(pixel => (pixel >>> 24) != 0);
                var betterRatio = bestId == 0 ||
                                  (long)magenta * bestTotal < (long)bestMagenta * pixels.Length;
                var sameRatio = bestId != 0 &&
                                (long)magenta * bestTotal == (long)bestMagenta * pixels.Length;
                if (!betterRatio && !(sameRatio && opaque > bestOpaque))
                    continue;
                bestId = candidate;
                bestMagenta = magenta;
                bestTotal = pixels.Length;
                bestOpaque = opaque;
            }
            catch (InvalidDataException)
            {
                // Ignore malformed candidates; another object view may still be a valid inventory icon.
            }
        }
        return bestId;
    }


    private Bitmap? LoadSprite(
        GffDocument source,
        string kind,
        int id,
        string cacheKey,
        int frame = 0,
        int cropInset = 0)
    {
        try
        {
            var orientedCacheKey = _flipRleRows ? cacheKey : $"ds1-top-down-v1-{cacheKey}";
            var cachePath = _cache.PathFor(orientedCacheKey);
            if (File.Exists(cachePath))
                return new Bitmap(cachePath);

            var palette = FindPalette(source);
            var decoded = GameSpriteDecoder.Decode(
                source.ReadChunk(kind, id),
                palette,
                frame,
                _flipRleRows);
            var width = decoded.Width;
            var height = decoded.Height;
            var sourcePixels = decoded.ArgbPixels;
            if (cropInset > 0)
            {
                width = checked(width - cropInset * 2);
                height = checked(height - cropInset * 2);
                if (width <= 0 || height <= 0)
                    throw new InvalidDataException("Sprite crop removes the entire frame.");
                sourcePixels = CropPixels(decoded, cropInset, width, height);
            }

            var scaler = new XbrzScaler(SpriteUpscaleFactor, withAlpha: true);
            var target = new int[checked(width * height * SpriteUpscaleFactor * SpriteUpscaleFactor)];
            var pixels = scaler.ScaleImage(sourcePixels, target, width, height);
            WritePng(
                cachePath,
                width * SpriteUpscaleFactor,
                height * SpriteUpscaleFactor,
                pixels);
            return new Bitmap(cachePath);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or ArgumentException)
        {
            return null;
        }
    }

    private static int[] CropPixels(DecodedSprite sprite, int inset, int width, int height)
    {
        var cropped = new int[checked(width * height)];
        for (var row = 0; row < height; row++)
            Array.Copy(
                sprite.ArgbPixels,
                (row + inset) * sprite.Width + inset,
                cropped,
                row * width,
                width);
        return cropped;
    }

    private ReadOnlySpan<byte> FindPalette(GffDocument source)
    {
        var palette = source.Chunks
            .Where(chunk => chunk.Kind is "PAL " or "CPAL")
            .OrderByDescending(chunk => chunk.Id == 1000)
            .ThenBy(chunk => chunk.Id)
            .FirstOrDefault();
        if (palette is not null)
            return source.ReadChunk(palette);

        palette = _resource.Value.Chunks
            .Where(chunk => chunk.Kind is "PAL " or "CPAL")
            .OrderByDescending(chunk => chunk.Id == 1000)
            .ThenBy(chunk => chunk.Id)
            .FirstOrDefault();
        if (palette is null)
            throw new InvalidDataException("The game data contains no VGA palette.");
        return _resource.Value.ReadChunk(palette);
    }

    private Dictionary<int, int[]> LoadItemIconMap()
    {
        if (_install.Kind() != GameKind.WakeOfTheRavager)
            return [];

        var candidates = new Dictionary<int, List<int>>();
        var bytes = File.ReadAllBytes(Resolve("ITEMS.BIN"));
        for (var offset = 0; offset + 4 <= bytes.Length; offset += 4)
        {
            var bitmapId = BitConverter.ToUInt16(bytes, offset);
            var itemId = BitConverter.ToUInt16(bytes, offset + 2);
            if (!candidates.TryGetValue(itemId, out var icons))
            {
                icons = [];
                candidates.Add(itemId, icons);
            }
            icons.Add(bitmapId);
        }
        return candidates.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
    }

    private Dictionary<string, int> LoadPortraitIds()
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in _resource.Value.Chunks.Where(chunk => chunk.Kind == "TEXT"))
        {
            var text = System.Text.Encoding.Latin1.GetString(_resource.Value.ReadChunk(chunk));
            var terminator = text.IndexOf('\0');
            if (terminator >= 0)
                text = text[..terminator];
            var normalized = NormalizeName(text);
            if (normalized.Length != 0 && _gameplay.Value.TryGetChunk("PORT", chunk.Id, out _))
                result.TryAdd(normalized, chunk.Id);
        }
        return result;
    }

    private string Resolve(string name) => Directory.EnumerateFiles(_install.RootPath())
        .First(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));

    private static string NormalizeName(string value) =>
        value.Trim().Replace("’", "'", StringComparison.Ordinal).ToUpperInvariant();

    private static void WritePng(string path, int width, int height, IReadOnlyList<int> pixels)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        var colors = new SKColor[pixels.Count];
        for (var index = 0; index < pixels.Count; index++)
        {
            var pixel = pixels[index];
            colors[index] = new SKColor(
                (byte)(pixel >> 16),
                (byte)(pixel >> 8),
                (byte)pixel,
                (byte)(pixel >> 24));
        }
        bitmap.Pixels = colors;
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        encoded.SaveTo(stream);
    }
}
