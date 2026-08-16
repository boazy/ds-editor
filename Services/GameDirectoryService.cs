using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class GameDirectoryService
{
    private static readonly string[] CommonFiles = ["DSUN.EXE", "RESOURCE.GFF", "GPLDATA.GFF", "CHARSAVE.GFF"];

    public GameInstall Detect(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new DirectoryNotFoundException("Choose a Dark Sun game directory or macOS app.");

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"Directory does not exist: {root}");

        if (root.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            return DetectMacApplicationBundle(root);
        return DetectGameDirectory(root);
    }

    private static GameInstall DetectMacApplicationBundle(string appBundle)
    {
        var resources = Path.Combine(appBundle, "Contents", "Resources");
        if (!Directory.Exists(resources))
            throw new InvalidDataException($"{appBundle} is not a macOS application bundle with Contents/Resources.");

        var matches = Directory.EnumerateDirectories(resources, "*", SearchOption.AllDirectories)
            .Prepend(resources)
            .Select(TryDetectGameDirectory)
            .Where(install => install is not null)
            .Cast<GameInstall>()
            .ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new InvalidDataException(
                $"{appBundle} does not contain a complete Dark Sun installation below Contents/Resources."),
            _ => throw new InvalidDataException(
                $"{appBundle} contains multiple Dark Sun installations below Contents/Resources. Select one game directory directly."),
        };
    }

    private static GameInstall DetectGameDirectory(string root) =>
        TryDetectGameDirectory(root) ?? throw CreateNotGameDirectoryException(root);

    private static GameInstall? TryDetectGameDirectory(string root)
    {
        var files = Directory.EnumerateFiles(root)
            .ToDictionary(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
        if (CommonFiles.Any(file => !files.ContainsKey(file)))
            return null;
        if (files.ContainsKey("OBJEX.GFF") && files.ContainsKey("ITEMS.BIN"))
            return new RavagerInstall(root);
        if (files.ContainsKey("SEGOBJEX.GFF") && files.ContainsKey("CINE.GFF"))
            return new ShatteredLandsInstall(root);
        return null;
    }

    private static InvalidDataException CreateNotGameDirectoryException(string root)
    {
        var files = Directory.EnumerateFiles(root)
            .ToDictionary(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
        var missing = CommonFiles.Where(file => !files.ContainsKey(file)).ToArray();
        return missing.Length != 0
            ? new InvalidDataException(
                $"Not a complete Dark Sun installation. Missing: {string.Join(", ", missing)}.")
            : new InvalidDataException(
                "The folder contains Dark Sun data, but it does not match Shattered Lands or Wake of the Ravager.");
    }
}
