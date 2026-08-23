namespace DarkSunSaveEditor.Models;

public sealed record SaveGameInfo(
    string DisplayName,
    string WorldStatePath,
    string CharacterStatePath,
    DateTime ModifiedAt,
    bool IsLiveState)
{
    public string TargetLabel => IsLiveState
        ? $"{Path.GetFileName(WorldStatePath)} · Live state"
        : Path.GetFileName(WorldStatePath);
    public string Subtitle => $"{TargetLabel} · {ModifiedAt:g}";
    public string AccessibleName =>
        $"{DisplayName}, {TargetLabel}, modified {ModifiedAt:g}";
}
