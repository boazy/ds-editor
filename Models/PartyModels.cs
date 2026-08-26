using System.ComponentModel;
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

[Flags]
public enum ItemWeaponKind
{
    None = 0,
    Melee = 1,
    Missile = 2,
    Shield = 4,
    UsesAmmunition = 8,
    Thrown = 16,
    Armor = 128,
}

public enum ItemStorageKind
{
    CharacterRdff,
    ActiveWorld,
}

public enum InventoryChainKind
{
    Ready,
    Weapon,
    Backpack,
}

public sealed record ItemDefinition(
    ItemWeaponKind WeaponKind,
    ushort DamageType,
    int? Weight,
    byte Material,
    byte Placement,
    byte Range,
    byte AttackCount,
    byte DamageSides,
    byte DamageDice,
    sbyte DamageModifier,
    byte Flags,
    ushort LegalClass,
    sbyte BaseArmorClass)
{
    private static readonly string[] Materials =
    [
        "Wooden", "Bone", "Stone", "Obsidian", "Metal", "Leather",
    ];

    private static readonly string[] Placements =
    [
        "None", "Chest", "Waist", "Arm", "Feet", "Hand", "Head", "Neck",
        "Cloak", "Finger", "Legs", "Ammunition", "Missile",
    ];

    public string MaterialName => Material < Materials.Length ? Materials[Material] : "Special";
    public string PlacementName => Placement < Placements.Length ? Placements[Placement] : "Inventory";
    public string ItemType => WeaponKind.HasFlag(ItemWeaponKind.Shield) ? "Shield"
        : WeaponKind.HasFlag(ItemWeaponKind.Missile) ? "Missile weapon"
        : WeaponKind.HasFlag(ItemWeaponKind.Melee) ? "Melee weapon"
        : BaseArmorClass != 0 || Placement is 1 or 3 or 4 or 6 or 8 or 9 or 10 ? "Armor"
        : "Item";
    public bool HasDamage => DamageDice > 0 && DamageSides > 0;
    public bool HasArmorClass => BaseArmorClass != 0;

    public string DamageText(int itemBonus)
    {
        if (!HasDamage)
            return "—";
        var modifier = DamageModifier + itemBonus;
        return $"{DamageDice}D{DamageSides}{(modifier == 0 ? string.Empty : modifier > 0 ? $"+{modifier}" : modifier)}";
    }

    public string ArmorClassText(int itemBonus) =>
        HasArmorClass ? (BaseArmorClass - Math.Max(0, itemBonus)).ToString() : "—";
}

public sealed record ReadableItemText(
    int ObjectId,
    string Category,
    string Title,
    string Source,
    IReadOnlyList<string> Pages);

public sealed partial class InventoryItem : ObservableObject
{
    [ObservableProperty] private int id;
    [ObservableProperty] private int quantity;
    [ObservableProperty] private int value;
    [ObservableProperty] private int charges;
    [ObservableProperty] private int special;
    [ObservableProperty] private int priority;
    [ObservableProperty] private int bonus;
    [ObservableProperty] private int sourceIconId;
    [ObservableProperty] private int itemIndex;
    [ObservableProperty] private string originalName = "Unknown item";
    [ObservableProperty] private string displayName = "Unknown item";
    [ObservableProperty] private string location = "Inventory";
    [ObservableProperty] private Bitmap? icon;
    [ObservableProperty] private ItemDefinition? definition;
    [ObservableProperty] private string effectName = "None";
    [ObservableProperty] private ReadableItemText? readableText;

    public int PackIndex { get; set; } = 9999;
    public int SlotIndex { get; set; } = -1;
    public byte ShatteredLandsNameIndex { get; set; }
    public int RavagerNameNumber { get; set; }
    public IReadOnlyList<Bitmap> IconFrames { get; set; } = [];
    public double SpriteCanvasWidth { get; set; } = 32;
    public double SpriteCanvasHeight { get; set; } = 32;
    public double SpriteWidth { get; set; }
    public double SpriteHeight { get; set; }
    public int StoredNameIndex
    {
        get => Wire.BodyLength == 23 ? RavagerNameNumber : ShatteredLandsNameIndex;
        set
        {
            if (Wire.BodyLength == 23)
                RavagerNameNumber = value;
            else
                ShatteredLandsNameIndex = checked((byte)value);
            OnPropertyChanged();
        }
    }


    public int ResourceId => Math.Abs(Id);
    public string Damage => Definition?.DamageText(Bonus) ?? "—";
    public string ArmorClass => Definition?.ArmorClassText(Bonus) ?? "—";
    public string Material => Definition?.MaterialName ?? "—";
    public string Placement => Definition?.PlacementName ?? "—";
    public string ItemType => Definition?.ItemType ?? "Item";
    public string Weight => Definition?.Weight?.ToString() ?? "—";
    public bool HasMappedDisplayName =>
        !string.Equals(OriginalName, DisplayName, StringComparison.Ordinal);
    public bool IsReadable => ReadableText is { Pages.Count: > 0 };

    public required ItemWireLocation Wire { get; set; }

    partial void OnBonusChanged(int value)
    {
        OnPropertyChanged(nameof(Damage));
        OnPropertyChanged(nameof(ArmorClass));
    }
    partial void OnDefinitionChanged(ItemDefinition? value)
    {
        OnPropertyChanged(nameof(Damage));
        OnPropertyChanged(nameof(ArmorClass));
        OnPropertyChanged(nameof(Material));
        OnPropertyChanged(nameof(Placement));
        OnPropertyChanged(nameof(ItemType));
        OnPropertyChanged(nameof(Weight));
    }
    partial void OnOriginalNameChanged(string value) => OnPropertyChanged(nameof(HasMappedDisplayName));
    partial void OnDisplayNameChanged(string value) => OnPropertyChanged(nameof(HasMappedDisplayName));
    partial void OnReadableTextChanged(ReadableItemText? value) => OnPropertyChanged(nameof(IsReadable));


    partial void OnIdChanged(int value) => OnPropertyChanged(nameof(ResourceId));
}

public sealed partial class ItemSlot : ObservableObject
{
    private static readonly IBrush BlackFrame = new SolidColorBrush(Color.Parse("#FF000000"));
    private static readonly IBrush SandFrame = new SolidColorBrush(Color.Parse("#FFE2C79A"));
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private bool isPointerOver;
    [ObservableProperty] private InventoryItem? item;
    [ObservableProperty] private Bitmap? placeholderIcon;
    [ObservableProperty] private Bitmap? backgroundIcon;
    private InventoryItem? _observedItem;
    public int AnimationFrame { get; private set; }

    public required int Index { get; init; }
    public required string Name { get; init; }
    public required bool IsEquipment { get; init; }
    public bool IsEmpty => Item is null;
    public Bitmap? DisplayIcon => Item?.Icon;
    public Bitmap? SlotBackground =>
        Item is null && IsEquipment ? PlaceholderIcon : BackgroundIcon;
    public double DisplaySpriteCanvasWidth => Item?.SpriteCanvasWidth ?? 32;
    public double DisplaySpriteCanvasHeight => Item?.SpriteCanvasHeight ?? 32;
    public double DisplaySpriteWidth => Item?.SpriteWidth ?? 0;
    public double DisplaySpriteHeight => Item?.SpriteHeight ?? 0;
    public IBrush SlotFrameBrush => IsSelected ? SandFrame : BlackFrame;
    public string AccessibleName =>
        $"{Name}, {(Item is null ? "empty" : $"contains {Item.DisplayName}")}, {(IsSelected ? "selected" : "not selected")}";

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(SlotFrameBrush));
        OnPropertyChanged(nameof(AccessibleName));
    }
    partial void OnIsPointerOverChanged(bool value)
    {
        if (!value)
            ResetAnimation();
    }

    public void AdvanceAnimation()
    {
        if (!IsPointerOver || Item is not { IconFrames.Count: > 1 } item)
            return;
        AnimationFrame = (AnimationFrame + 1) % item.IconFrames.Count;
        item.Icon = item.IconFrames[AnimationFrame];
    }

    public void ResetAnimation()
    {
        AnimationFrame = 0;
        if (Item is { IconFrames.Count: > 0 } item)
            item.Icon = item.IconFrames[0];
    }


    partial void OnItemChanged(InventoryItem? oldValue, InventoryItem? newValue)
    {
        if (_observedItem is not null)
            _observedItem.PropertyChanged -= OnItemPropertyChanged;
        _observedItem = newValue;
        if (_observedItem is not null)
            _observedItem.PropertyChanged += OnItemPropertyChanged;
        OnPropertyChanged(nameof(DisplayIcon));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(SlotBackground));
        OnPropertyChanged(nameof(DisplaySpriteCanvasWidth));
        OnPropertyChanged(nameof(DisplaySpriteCanvasHeight));
        OnPropertyChanged(nameof(DisplaySpriteWidth));
        OnPropertyChanged(nameof(DisplaySpriteHeight));
        OnPropertyChanged(nameof(AccessibleName));
        ResetAnimation();
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(InventoryItem.Icon))
            OnPropertyChanged(nameof(DisplayIcon));
        if (args.PropertyName == nameof(InventoryItem.DisplayName))
            OnPropertyChanged(nameof(AccessibleName));
    }
    partial void OnPlaceholderIconChanged(Bitmap? value) => OnPropertyChanged(nameof(SlotBackground));
    partial void OnBackgroundIconChanged(Bitmap? value) => OnPropertyChanged(nameof(SlotBackground));
}

public enum AbilityKind
{
    Spell,
    Psionic,
}

public enum AbilityStorageKind
{
    SpellBitset,
    SpellFlags,
    PsionicBitset,
    PsionicMastery,
    DerivedDivineSpell,
}

public sealed record AbilityReference(
    int Id,
    string Name,
    string ClassName,
    string Subcategory,
    int? Level)
{
    private static readonly IBrush PreserverBrush = new SolidColorBrush(Color.Parse("#FFC8A8FF"));
    private static readonly IBrush PsionicBrush = new SolidColorBrush(Color.Parse("#FF75D9D2"));
    private static readonly IBrush ClericBrush = new SolidColorBrush(Color.Parse("#FFE5BC67"));
    private static readonly IBrush CosmosBrush = new SolidColorBrush(Color.Parse("#FFFFF9EA"));
    private static readonly IBrush AirBrush = new SolidColorBrush(Color.Parse("#FF8FD8FF"));
    private static readonly IBrush EarthBrush = new SolidColorBrush(Color.Parse("#FFC89B62"));
    private static readonly IBrush FireBrush = new SolidColorBrush(Color.Parse("#FFFF7659"));
    private static readonly IBrush WaterBrush = new SolidColorBrush(Color.Parse("#FF5B93E8"));
    private static readonly IBrush PsionicKinesisBrush = new SolidColorBrush(Color.Parse("#FFE8A1B5"));
    private static readonly IBrush PsionicMetabolismBrush = new SolidColorBrush(Color.Parse("#FF9CD18B"));
    private static readonly IBrush PsionicTelepathyBrush = new SolidColorBrush(Color.Parse("#FFC0ADF2"));
    private static readonly IBrush MixedBrush = new SolidColorBrush(Color.Parse("#FFD8C1DD"));

    public string LevelLabel => Level is { } level ? $"Level {level}" : string.Empty;
    public string AccessibleName =>
        $"{Name}, {ClassName}, {Subcategory}{(Level is { } level ? $", level {level}" : string.Empty)}, ID {Id}";
    public IBrush ClassBrush => ClassName switch
    {
        "Preserver" => PreserverBrush,
        "Psionic" => PsionicBrush,
        "Cleric" => ClericBrush,
        _ => MixedBrush,
    };
    public IBrush SubcategoryBrush => Subcategory switch
    {
        "Cosmos" => CosmosBrush,
        "Air" => AirBrush,
        "Earth" => EarthBrush,
        "Fire" => FireBrush,
        "Water" => WaterBrush,
        "Psychokinesis" => PsionicKinesisBrush,
        "Psychometabolism" => PsionicMetabolismBrush,
        "Telepathy" => PsionicTelepathyBrush,
        _ => MixedBrush,
    };
}

public sealed partial class CharacterAbility : ObservableObject
{
    [ObservableProperty] private bool learned;
    [ObservableProperty] private int mastery;
    [ObservableProperty] private Bitmap? icon;

    public required int Index { get; init; }
    public required int GlobalIndex { get; init; }
    public required AbilityKind Kind { get; init; }
    public required AbilityStorageKind Storage { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public int Level { get; init; }
    public bool IsEditable => Storage != AbilityStorageKind.DerivedDivineSpell;
    public bool ShowsMastery => Storage == AbilityStorageKind.PsionicMastery;
}

public sealed class AbilityLevelGroup(int level, IReadOnlyList<CharacterAbility> abilities)
{
    public int Level { get; } = level;
    public string Title { get; } = $"Level {level}";
    public IReadOnlyList<CharacterAbility> Abilities { get; } = abilities;
}

public sealed class AbilityGroup(
    string title,
    int sortOrder,
    IReadOnlyList<CharacterAbility> abilities,
    IReadOnlyList<AbilityLevelGroup> levels)
{
    public string Title { get; } = title;
    public int SortOrder { get; } = sortOrder;
    public IReadOnlyList<CharacterAbility> Abilities { get; } = abilities;
    public IReadOnlyList<AbilityLevelGroup> Levels { get; } = levels;
}

public sealed partial class ItemCatalogEntry : ObservableObject
{
    [ObservableProperty] private Bitmap? icon;
    [ObservableProperty] private ReadableItemText? readableText;
    [ObservableProperty] private string displayName = string.Empty;

    public required int Id { get; init; }
    public required string OriginalName { get; init; }
    public required string Subtitle { get; init; }
    public required byte[] DefaultPayload { get; init; }
    public required ItemDefinition? Definition { get; init; }

    public bool IsCompatibleWith(ItemSlot slot)
    {
        if (!slot.IsEquipment)
            return true;
        var expectedPlacement = slot.Index switch
        {
            0 => 3,
            1 => 11,
            2 => 12,
            3 or 10 => 5,
            4 or 11 => 9,
            5 => 2,
            6 => 10,
            7 => 6,
            8 => 7,
            9 => 1,
            12 => 8,
            13 => 4,
            _ => -1,
        };
        return Definition is not null && Definition.Placement == expectedPlacement;
    }
    public int ResourceId => Math.Abs(Id);
    public string AccessibleName => $"{DisplayName}, object #{ResourceId}, {Subtitle}";
    public bool HasMappedDisplayName =>
        !string.Equals(OriginalName, DisplayName, StringComparison.Ordinal);
    public bool IsReadable => ReadableText is { Pages.Count: > 0 };
    partial void OnDisplayNameChanged(string value)
    {
        OnPropertyChanged(nameof(HasMappedDisplayName));
        OnPropertyChanged(nameof(AccessibleName));
    }
    partial void OnReadableTextChanged(ReadableItemText? value) => OnPropertyChanged(nameof(IsReadable));
}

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
    public int PortraitIndex { get; init; } = -1;

    public CharacterStats Stats { get; } = new();
    public List<InventoryItem> Inventory { get; } = [];
    public List<CharacterAbility> Abilities { get; } = [];
    public int[] RealClasses { get; init; } = [];
    public int[] ClassLevels { get; init; } = [];
    public ActiveInventoryWire? ActiveInventory { get; set; }
    public required PartyMemberWireLocation Wire { get; init; }

    public bool HasHitPointValidationError => CurrentHitPoints > MaximumHitPoints;
    public bool HasPsionicPointValidationError => CurrentPsionicPoints > MaximumPsionicPoints;
    public bool HasValidationErrors => HasHitPointValidationError || HasPsionicPointValidationError;
    public string HitPointValidationMessage =>
        HasHitPointValidationError ? "Current HP cannot exceed maximum HP." : string.Empty;
    public string PsionicPointValidationMessage =>
        HasPsionicPointValidationError ? "Current PSP cannot exceed maximum PSP." : string.Empty;
    public string AccessibleName =>
        $"{Name}, {CurrentHitPoints} of {MaximumHitPoints} hit points";

    partial void OnNameChanged(string value) => OnPropertyChanged(nameof(AccessibleName));
    partial void OnCurrentHitPointsChanged(int value)
    {
        OnPropertyChanged(nameof(HasHitPointValidationError));
        OnPropertyChanged(nameof(HasValidationErrors));
        OnPropertyChanged(nameof(HitPointValidationMessage));
        OnPropertyChanged(nameof(AccessibleName));
    }
    partial void OnMaximumHitPointsChanged(int value)
    {
        OnPropertyChanged(nameof(HasHitPointValidationError));
        OnPropertyChanged(nameof(HasValidationErrors));
        OnPropertyChanged(nameof(HitPointValidationMessage));
        OnPropertyChanged(nameof(AccessibleName));
    }
    partial void OnCurrentPsionicPointsChanged(int value)
    {
        OnPropertyChanged(nameof(HasPsionicPointValidationError));
        OnPropertyChanged(nameof(HasValidationErrors));
        OnPropertyChanged(nameof(PsionicPointValidationMessage));
    }
    partial void OnMaximumPsionicPointsChanged(int value)
    {
        OnPropertyChanged(nameof(HasPsionicPointValidationError));
        OnPropertyChanged(nameof(HasValidationErrors));
        OnPropertyChanged(nameof(PsionicPointValidationMessage));
    }
}

public sealed class ItemWireLocation
{
    public required ItemStorageKind Storage { get; init; }
    public required int BodyOffset { get; init; }
    public required int BodyLength { get; init; }
    public required int OriginalRecordIndex { get; init; }
    public required int BonusOffset { get; init; }
    public int RecordIndex { get; set; }
    public InventoryChainKind Chain { get; set; }
}

public sealed record ActiveInventoryWire(
    int ReadyHandle,
    int WeaponHandle,
    int BackpackHandle,
    IReadOnlySet<int> OriginalRecordIndices);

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
    public required IReadOnlyList<ItemCatalogEntry> ItemCatalog { get; init; }
    public int PartyMoney { get; set; }
    public required IReadOnlyList<AbilityReference> AbilityCatalog { get; init; }
    public int? CurrencyChunkId { get; init; }
}

public sealed record GffSessionDocument(string Path, Services.GffDocument Document);
