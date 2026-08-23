namespace DarkSunSaveEditor.Models;

public enum GameKind
{
    ShatteredLands,
    WakeOfTheRavager,
}

public sealed record ShatteredLandsInstall(string RootPath);
public sealed record RavagerInstall(string RootPath);

public union GameInstall(ShatteredLandsInstall, RavagerInstall);

public sealed record DetectedGameLocation(GameInstall Install)
{
    public string GameTitle => Install.DisplayName();
    public string DirectoryPath => Install.RootPath();
    public string AccessibleName => $"{GameTitle}, {DirectoryPath}";
}

public static class GameInstallExtensions
{
    public static string RootPath(this GameInstall install) => install switch
    {
        ShatteredLandsInstall game => game.RootPath,
        RavagerInstall game => game.RootPath,
    };

    public static GameKind Kind(this GameInstall install) => install switch
    {
        ShatteredLandsInstall => GameKind.ShatteredLands,
        RavagerInstall => GameKind.WakeOfTheRavager,
    };

    public static string DisplayName(this GameInstall install) => install switch
    {
        ShatteredLandsInstall => "Dark Sun: Shattered Lands",
        RavagerInstall => "Dark Sun: Wake of the Ravager",
    };
}
