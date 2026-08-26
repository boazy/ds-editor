using DarkSunSaveEditor.Models;
using DarkSunSaveEditor.Services;

namespace DarkSunSaveEditor.IntegrationTests;

public sealed class InstalledGameCatalogTests
{
    [Theory]
    [InlineData("DARK_SUN_RAVAGER_DIR", GameKind.WakeOfTheRavager)]
    [InlineData("DARK_SUN_SHATTERED_LANDS_DIR", GameKind.ShatteredLands)]
    [Trait("Category", "Integration")]
    public async Task ColdItemCatalogLoadCompletesWithinThirtySeconds(
        string directoryVariable,
        GameKind kind)
    {
        var directory = Environment.GetEnvironmentVariable(directoryVariable);
        Assert.False(
            string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory),
            $"Set {directoryVariable} to an installed Dark Sun game directory.");

        var cacheRoot = Path.Combine(Path.GetTempPath(), $"ds-editor-integration-{Guid.NewGuid():N}");
        try
        {
            GameInstall install = kind == GameKind.WakeOfTheRavager
                ? new RavagerInstall(directory!)
                : new ShatteredLandsInstall(directory!);
            var catalog = new GameDataCatalog(install, cacheRoot);
            var load = Task.Run(() => catalog.ItemCatalog);
            var completed = await Task.WhenAny(load, Task.Delay(TimeSpan.FromSeconds(30)));

            Assert.Same(load, completed);
            var items = await load;
            Assert.NotEmpty(items);
        }
        finally
        {
            if (Directory.Exists(cacheRoot))
                Directory.Delete(cacheRoot, recursive: true);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void InstalledShatteredLandsSaveLoadsActivePartyInventoryAbilitiesAndPortraitIndexes()
    {
        var directory = Environment.GetEnvironmentVariable("DARK_SUN_SHATTERED_LANDS_DIR");
        Assert.False(
            string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory),
            "Set DARK_SUN_SHATTERED_LANDS_DIR to an installed Dark Sun: Shattered Lands directory.");

        GameInstall install = new ShatteredLandsInstall(directory!);
        var saves = new SaveGameService().Discover(install, null);
        var save = Assert.Single(
            saves,
            candidate => string.Equals(
                Path.GetFileName(candidate.WorldStatePath),
                "SAVE01.SAV",
                StringComparison.OrdinalIgnoreCase));
        var session = new GameSaveCodec(new AtomicFileWriter()).Load(install, save);

        Assert.Equal(4, session.PartyMembers.Count);
        Assert.All(session.PartyMembers, member =>
        {
            Assert.NotNull(member.ActiveInventory);
            Assert.NotEmpty(member.Inventory);
            Assert.All(member.Inventory, item => Assert.Equal(ItemStorageKind.ActiveWorld, item.Wire.Storage));
            Assert.Contains(member.Abilities, ability => ability.Kind == AbilityKind.Spell);
            Assert.Contains(member.Abilities, ability => ability.Kind == AbilityKind.Psionic);
            Assert.True(member.PortraitIndex >= 0);
        });
    }
}
