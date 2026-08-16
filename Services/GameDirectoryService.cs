using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class GameDirectoryService
{
    private static readonly string[] CommonFiles = ["DSUN.EXE", "RESOURCE.GFF", "GPLDATA.GFF", "CHARSAVE.GFF"];

    public GameInstall Detect(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new DirectoryNotFoundException("Choose a Dark Sun game directory.");

        var root = Path.GetFullPath(path.Trim());
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"Directory does not exist: {root}");

        var files = Directory.EnumerateFiles(root)
            .ToDictionary(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase);
        var missing = CommonFiles.Where(file => !files.ContainsKey(file)).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException($"Not a complete Dark Sun installation. Missing: {string.Join(", ", missing)}.");

        if (files.ContainsKey("OBJEX.GFF") && files.ContainsKey("ITEMS.BIN"))
            return new RavagerInstall(root);
        if (files.ContainsKey("SEGOBJEX.GFF") && files.ContainsKey("CINE.GFF"))
            return new ShatteredLandsInstall(root);

        throw new InvalidDataException(
            "The folder contains Dark Sun data, but it does not match Shattered Lands or Wake of the Ravager.");
    }
}
