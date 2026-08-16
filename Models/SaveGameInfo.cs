namespace DarkSunSaveEditor.Models;

public sealed record SaveGameInfo(
    string DisplayName,
    string WorldStatePath,
    string CharacterStatePath,
    DateTime ModifiedAt,
    bool IsLiveState)
{
    public string Subtitle => IsLiveState
        ? $"Live state · {ModifiedAt:g}"
        : $"{Path.GetFileName(WorldStatePath)} · {ModifiedAt:g}";
}
