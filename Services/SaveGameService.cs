using System.Text;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.Services;

public sealed class SaveGameService
{
    public IReadOnlyList<SaveGameInfo> Discover(GameInstall install, string? alternateSaveDirectory)
    {
        var gameRoot = install.RootPath();
        var kind = install.Kind();
        var saveRoot = string.IsNullOrWhiteSpace(alternateSaveDirectory)
            ? gameRoot
            : Path.GetFullPath(alternateSaveDirectory.Trim());
        if (!Directory.Exists(saveRoot))
            throw new DirectoryNotFoundException($"Save directory does not exist: {saveRoot}");

        var characterState = ResolveCaseInsensitive(saveRoot, "CHARSAVE.GFF");
        if (kind == GameKind.WakeOfTheRavager && characterState is null)
            throw new FileNotFoundException(
                "Wake of the Ravager saves require CHARSAVE.GFF in the selected save directory. " +
                "Copy it alongside DARKRUN.GFF and SAVE##.SAV before editing copied or cloud saves.");
        if (characterState is not null && !IsGff(characterState))
            throw new InvalidDataException($"{characterState} is not an SSI GFF save file.");


        var saves = new List<SaveGameInfo>();

        var live = ResolveCaseInsensitive(saveRoot, "DARKRUN.GFF");
        if (live is not null && IsEditableWorldState(kind, live))
            saves.Add(CreateInfo(live, characterState ?? live, "Live game", true));

        foreach (var file in Directory.EnumerateFiles(saveRoot)
                     .Where(path => IsNumberedSave(Path.GetFileName(path)))
                     .Where(path => IsEditableWorldState(kind, path))
                     .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            var fallback = stem.StartsWith("SAVE", StringComparison.OrdinalIgnoreCase)
                ? $"Save {stem[4..]}"
                : stem;
            saves.Add(CreateInfo(file, characterState ?? file, fallback, false));
        }

        return saves;
    }

    private static SaveGameInfo CreateInfo(
        string worldState,
        string characterState,
        string fallback,
        bool isLive)
    {
        var name = ReadSaveName(worldState) ?? fallback;
        return new SaveGameInfo(name, worldState, characterState, File.GetLastWriteTime(worldState), isLive);
    }

    private static string? ReadSaveName(string path)
    {
        try
        {
            var gff = GffDocument.Open(path);
            var chunk = gff.Chunks.FirstOrDefault(candidate => candidate.Kind == "STXT");
            if (chunk is null)
                return null;
            var bytes = gff.ReadChunk(chunk);
            var terminator = bytes.IndexOf((byte)0);
            if (terminator >= 0)
                bytes = bytes[..terminator];
            var name = Encoding.Latin1.GetString(bytes).Trim();
            return name.Length == 0 ? null : name;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static bool IsGff(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> magic = stackalloc byte[4];
            return stream.Read(magic) == 4 && magic.SequenceEqual("GFFI"u8);
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static bool IsEditableWorldState(GameKind kind, string path)
    {
        if (!IsGff(path))
            return false;
        if (kind == GameKind.WakeOfTheRavager)
            return true;

        try
        {
            var document = GffDocument.Open(path);
            return document.TryGetChunk("SAVE", 5, out _) &&
                   document.TryGetChunk("SAVE", 6, out _);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool IsNumberedSave(string name) =>
        name.Length == 10 &&
        name.StartsWith("SAVE", StringComparison.OrdinalIgnoreCase) &&
        char.IsAsciiDigit(name[4]) &&
        char.IsAsciiDigit(name[5]) &&
        name.EndsWith(".SAV", StringComparison.OrdinalIgnoreCase);

    private static string? ResolveCaseInsensitive(string directory, string name) =>
        Directory.EnumerateFiles(directory)
            .FirstOrDefault(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase));
}
