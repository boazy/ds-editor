using System.Security.Cryptography;
using System.Text;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class GameAssetCache
{
    private readonly string _cacheDirectory;

    public GameAssetCache(GameInstall install)
        : this(
            install,
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DarkSunSaveEditor",
                "cache"))
    {
    }

    internal GameAssetCache(GameInstall install, string cacheRoot)
    {
        Directory.CreateDirectory(cacheRoot);
        _cacheDirectory = Path.Combine(cacheRoot, Fingerprint(install));
        Directory.CreateDirectory(_cacheDirectory);
    }

    public string PathFor(string key) => FilePathFor(key, ".png");

    public string FilePathFor(string key, string extension)
    {
        var safe = string.Concat(key.Select(character => char.IsAsciiLetterOrDigit(character) ? character : '-'));
        return Path.Combine(_cacheDirectory, safe + extension);
    }

    public void Clear()
    {
        if (Directory.Exists(_cacheDirectory))
            Directory.Delete(_cacheDirectory, recursive: true);
        Directory.CreateDirectory(_cacheDirectory);
    }

    public static void ClearAll()
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DarkSunSaveEditor",
            "cache");
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    private static string Fingerprint(GameInstall install)
    {
        var root = install.RootPath();
        var builder = new StringBuilder(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar));
        foreach (var name in new[] { "RESOURCE.GFF", "GPLDATA.GFF", "OBJEX.GFF", "SEGOBJEX.GFF", "ITEMS.BIN" })
        {
            var path = Directory.EnumerateFiles(root)
                .FirstOrDefault(file => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase));
            if (path is null)
                continue;
            var info = new FileInfo(path);
            builder.Append('|').Append(name).Append(':').Append(info.Length).Append(':').Append(info.LastWriteTimeUtc.Ticks);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())))[..20].ToLowerInvariant();
    }
}
