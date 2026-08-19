using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DarkSunSaveEditor.Models;

public sealed partial class CharacterStats : ObservableObject
{
    [ObservableProperty] private int strength;
    [ObservableProperty] private int dexterity;
    [ObservableProperty] private int constitution;
    [ObservableProperty] private int intelligence;
    [ObservableProperty] private int wisdom;
    [ObservableProperty] private int charisma;
}

public sealed partial class InventoryItem : ObservableObject
{
    [ObservableProperty] private int id;
    [ObservableProperty] private int quantity;
    [ObservableProperty] private int charges;
    [ObservableProperty] private int bonus;
    [ObservableProperty] private string name = "Unknown item";
    [ObservableProperty] private string location = "Inventory";
    [ObservableProperty] private Bitmap? icon;
    public int SourceIconId { get; set; }
    public int ItemIndex { get; set; }
    public int SlotIndex { get; init; } = -1;
    public byte ShatteredLandsNameIndex { get; set; }
    public byte RavagerNameNumber { get; set; }

    public required ItemWireLocation Wire { get; init; }
}

public sealed partial class ItemSlot : ObservableObject
{
    private static readonly IBrush BlackFrame = new SolidColorBrush(Color.Parse("#FF000000"));
    private static readonly IBrush SandFrame = new SolidColorBrush(Color.Parse("#FFE2C79A"));
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private InventoryItem? item;
    [ObservableProperty] private Bitmap? placeholderIcon;

    public required int Index { get; init; }
    public required string Name { get; init; }
    public required bool IsEquipment { get; init; }
    public bool IsEmpty => Item is null;
    public Bitmap? DisplayIcon => Item?.Icon ?? PlaceholderIcon;
    public IBrush SlotFrameBrush => IsSelected ? SandFrame : BlackFrame;

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(SlotFrameBrush));

    partial void OnItemChanged(InventoryItem? value) => OnPropertyChanged(nameof(DisplayIcon));
    partial void OnPlaceholderIconChanged(Bitmap? value) => OnPropertyChanged(nameof(DisplayIcon));
}

public enum AbilityKind
{
    Spell,
    Psionic,
}

public sealed partial class CharacterAbility : ObservableObject
{
    [ObservableProperty] private bool learned;
    [ObservableProperty] private int mastery;
    [ObservableProperty] private Bitmap? icon;

    public required int Index { get; init; }
    public required AbilityKind Kind { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
}

public sealed class AbilityGroup(string title, IReadOnlyList<CharacterAbility> abilities)
{
    public string Title { get; } = title;
    public IReadOnlyList<CharacterAbility> Abilities { get; } = abilities;
}

public sealed record ItemCatalogEntry(
    int Id,
    int ItemIndex,
    int SourceIconId,
    byte ShatteredLandsNameIndex,
    byte RavagerNameNumber,
    string Name,
    Bitmap? Icon);

public sealed partial class PartyMember : ObservableObject
{
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty] private int currentHitPoints;
    [ObservableProperty] private int maximumHitPoints;
    [ObservableProperty] private int currentPsionicPoints;
    [ObservableProperty] private int maximumPsionicPoints;
    [ObservableProperty] private uint experience;
    [ObservableProperty] private Bitmap? portrait;
    [ObservableProperty] private Bitmap? bodyAvatar;
    public int BodyAvatarIndex { get; init; } = -1;

    public CharacterStats Stats { get; } = new();
    public List<InventoryItem> Inventory { get; } = [];
    public List<CharacterAbility> Abilities { get; } = [];
    public required PartyMemberWireLocation Wire { get; init; }
}

public sealed record ItemWireLocation(int BodyOffset, int BodyLength, int RecordIndex, int BonusOffset);

public sealed record PartyMemberWireLocation(
    int CharacterChunkId,
    int CombatBodyOffset,
    int CombatBodyLength,
    int CharacterBodyOffset,
    int CharacterBodyLength,
    int PartyIndex,
    bool IsDarkRunRecord);

public sealed class EditorSession
{
    public required GameInstall Install { get; init; }
    public required SaveGameInfo SaveGame { get; init; }
    public required GffSessionDocument WorldState { get; init; }
    public required GffSessionDocument CharacterState { get; init; }
    public required List<PartyMember> PartyMembers { get; init; }
    public int PartyMoney { get; set; }
    public int? CurrencyChunkId { get; init; }
}

public sealed record GffSessionDocument(string Path, Services.GffDocument Document);
