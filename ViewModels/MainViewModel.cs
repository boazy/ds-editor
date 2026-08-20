using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkSunSaveEditor.Models;
using DarkSunSaveEditor.Services;

namespace DarkSunSaveEditor.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    private readonly GameDirectoryService _directoryService = new();
    private readonly SaveGameService _saveGameService = new();
    private readonly GameSaveCodec _codec = new(new AtomicFileWriter());
    private GameInstall? _install;
    private static readonly string[] EquipmentSlotNames =
    [
        "Arm", "Ammunition", "Missile", "Main hand", "Finger", "Waist", "Legs",
        "Head", "Neck", "Chest", "Off hand", "Finger", "Cloak", "Feet",
    ];
    private EditorSession? _session;
    private GameAssetService? _assets;
    private GameDataCatalog? _catalog;
    private readonly DispatcherTimer _spriteTimer;

    [ObservableProperty] private string gameDirectory = string.Empty;
    [ObservableProperty] private string saveDirectory = string.Empty;
    [ObservableProperty] private DetectedGameLocation? selectedDetectedGame;
    [ObservableProperty] private bool isDiscoveringGames;
    [ObservableProperty] private string gameDiscoveryStatus = "Searching standard locations…";
    [ObservableProperty] private string detectedGame = "No game selected";
    [ObservableProperty] private string status = "Choose a game directory to begin.";
    [ObservableProperty] private SaveGameInfo? selectedSave;
    [ObservableProperty] private PartyMember? selectedPartyMember;
    [ObservableProperty] private int partyMoney;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool hasGame;
    [ObservableProperty] private bool hasSession;
    [ObservableProperty] private bool moneyEditable;
    [ObservableProperty] private bool isGameSelection = true;
    [ObservableProperty] private bool isSaveSelection;
    [ObservableProperty] private bool isEditing;
    [ObservableProperty] private bool rebuildCache;
    [ObservableProperty] private ItemSlot? selectedItemSlot;
    [ObservableProperty] private bool isItemPickerOpen;
    [ObservableProperty] private string itemSearch = string.Empty;
    [ObservableProperty] private bool isAbilityPickerOpen;
    [ObservableProperty] private string abilitySearch = string.Empty;
    [ObservableProperty] private string spellSearch = string.Empty;
    [ObservableProperty] private bool isReaderOpen;
    [ObservableProperty] private ReadableItemText? readerText;
    [ObservableProperty] private int readerPageIndex;
    [ObservableProperty] private string readerTitle = string.Empty;

    public MainViewModel()
    {
        _spriteTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _spriteTimer.Tick += (_, _) => AdvanceItemAnimations();
        _spriteTimer.Start();
    }

    public ObservableCollection<SaveGameInfo> Saves { get; } = [];
    public ObservableCollection<DetectedGameLocation> DetectedGames { get; } = [];
    public ObservableCollection<PartyMember> PartyMembers { get; } = [];
    public ObservableCollection<ItemSlot> TopEquipmentSlots { get; } = [];
    public ObservableCollection<ItemSlot> LeftEquipmentSlots { get; } = [];
    public ObservableCollection<ItemSlot> RightEquipmentSlots { get; } = [];
    public ObservableCollection<ItemSlot> BackpackSlots { get; } = [];
    public ObservableCollection<AbilityGroup> AbilityGroups { get; } = [];
    public ObservableCollection<ItemCatalogEntry> ItemChoices { get; } = [];
    public ObservableCollection<ItemCatalogEntry> FilteredItemChoices { get; } = [];
    public ObservableCollection<AbilityReference> AbilityChoices { get; } = [];
    public ObservableCollection<AbilityReference> FilteredAbilityChoices { get; } = [];

    public string ReaderPageText =>
        ReaderText is { Pages.Count: > 0 } && ReaderPageIndex >= 0 && ReaderPageIndex < ReaderText.Pages.Count
            ? ReaderText.Pages[ReaderPageIndex]
            : string.Empty;
    public string ReaderPageIndicator =>
        ReaderText is { Pages.Count: > 0 } ? $"Page {ReaderPageIndex + 1} of {ReaderText.Pages.Count}" : string.Empty;
    public string ReaderObjectLabel =>
        ReaderText is null ? string.Empty : $"{ReaderText.Category} · object #{ReaderText.ObjectId}";
    public bool CanReaderPreviousPage => ReaderText is not null && ReaderPageIndex > 0;
    public bool CanReaderNextPage =>
        ReaderText is not null && ReaderPageIndex + 1 < ReaderText.Pages.Count;

    [RelayCommand]
    private async Task FindInstalledGamesAsync()
    {
        IsDiscoveringGames = true;
        SelectedDetectedGame = null;
        DetectedGames.Clear();
        GameDiscoveryStatus = "Searching standard locations…";
        try
        {
            var games = await Task.Run(_directoryService.DiscoverInstalledGames);
            foreach (var game in games)
                DetectedGames.Add(game);
            GameDiscoveryStatus = games.Count == 0
                ? "No verified installations found automatically. Choose a location below."
                : $"Found {games.Count} verified game installation{(games.Count == 1 ? string.Empty : "s")}.";
        }
        catch (Exception exception)
        {
            GameDiscoveryStatus = $"Automatic search could not complete: {exception.Message}";
        }
        finally
        {
            IsDiscoveringGames = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseDetectedGame))]
    private void UseDetectedGame()
    {
        if (SelectedDetectedGame is null)
            return;
        GameDirectory = SelectedDetectedGame.DirectoryPath;
        DetectGame();
    }

    private bool CanUseDetectedGame() => SelectedDetectedGame is not null && !IsDiscoveringGames;

    partial void OnSelectedDetectedGameChanged(DetectedGameLocation? value) =>
        UseDetectedGameCommand.NotifyCanExecuteChanged();

    partial void OnIsDiscoveringGamesChanged(bool value) =>
        UseDetectedGameCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void DetectGame()
    {
        try
        {
            _install = _directoryService.Detect(GameDirectory);
            _assets = new GameAssetService(_install.Value);
            _catalog = new GameDataCatalog(_install.Value);
            DetectedGame = _install.Value.DisplayName();
            HasGame = true;
            HasSession = false;
            IsGameSelection = false;
            IsSaveSelection = true;
            IsEditing = false;
            PartyMembers.Clear();
            RefreshSaves();
            if (Saves.Count != 0)
                Status = $"Detected {DetectedGame}. Choose a save to load.";
        }
        catch (Exception exception) when (exception is DirectoryNotFoundException or InvalidDataException or IOException)
        {
            _install = null;
            _assets = null;
            _catalog = null;
            HasGame = false;
            HasSession = false;
            IsGameSelection = true;
            IsSaveSelection = false;
            IsEditing = false;
            DetectedGame = "Game not detected";
            Saves.Clear();
            PartyMembers.Clear();
            Status = exception.Message;
        }
    }

    [RelayCommand]
    private void RefreshSaves()
    {
        if (_install is null)
            return;
        try
        {
            var saves = _saveGameService.Discover(_install.Value, SaveDirectory);
            Saves.Clear();
            foreach (var save in saves)
                Saves.Add(save);
            SelectedSave = Saves.FirstOrDefault(save => !save.IsLiveState) ?? Saves.FirstOrDefault();
            Status = saves.Count == 0
                ? "No editable save states were found. Shattered Lands creates SAVE/5 and SAVE/6 after the first in-game save."
                : $"Found {saves.Count} save state{(saves.Count == 1 ? string.Empty : "s")}.";
        }
        catch (Exception exception) when (exception is DirectoryNotFoundException or IOException)
        {
            Status = exception.Message;
        }
    }

    [RelayCommand]
    private void UseGameSaveDirectory()
    {
        SaveDirectory = string.Empty;
        RefreshSaves();
    }


    [RelayCommand]
    private void SelectAnotherGame()
    {
        _install = null;
        _session = null;
        _assets = null;
        _catalog = null;
        GameDirectory = string.Empty;
        SelectedDetectedGame = null;
        SaveDirectory = string.Empty;
        DetectedGame = "No game selected";
        HasGame = false;
        HasSession = false;
        MoneyEditable = false;
        IsGameSelection = true;
        IsSaveSelection = false;
        IsEditing = false;
        Saves.Clear();
        PartyMembers.Clear();
        SelectedSave = null;
        SelectedPartyMember = null;
        IsReaderOpen = false;
        Status = "Choose a game directory to begin.";
    }

    [RelayCommand]
    private void LoadAnotherSave()
    {
        if (_install is null)
            return;
        HasSession = false;
        IsEditing = false;
        IsSaveSelection = true;
        PartyMembers.Clear();
        IsReaderOpen = false;
        Status = "Choose a save to load.";
    }

    [RelayCommand]
    private void SelectItemSlot(ItemSlot? slot)
    {
        if (SelectedItemSlot is not null)
            SelectedItemSlot.IsSelected = false;
        SelectedItemSlot = slot;
        if (slot is null)
            return;
        slot.IsSelected = true;
        Status = slot.Item is null
            ? $"{slot.Name}: empty."
            : DescribeItem(slot.Name, slot.Item);
    }

    [RelayCommand]
    private void OpenItemPicker()
    {
        if (SelectedItemSlot is null)
        {
            Status = "Choose an item slot first.";
            return;
        }
        if (SelectedItemSlot.Item is null && _install?.Kind() != GameKind.WakeOfTheRavager)
        {
            Status = "Adding a new item to an empty Shattered Lands record is not supported by this save.";
            return;
        }
        ItemSearch = string.Empty;
        IsItemPickerOpen = true;
    }

    [RelayCommand]
    private void SelectItemChoice(ItemCatalogEntry? choice)
    {
        var slot = SelectedItemSlot;
        if (choice is null || slot is null || _catalog is null || SelectedPartyMember is null)
            return;
        if (slot.Item is { } item)
        {
            item.Id = choice.Id;
            item.Definition = choice.Definition;
            item.ReadableText = choice.ReadableText;
            item.OriginalName = choice.OriginalName;
            item.DisplayName = _catalog.MapDisplayItemName(choice.Id, choice.OriginalName, choice.Definition, item.Bonus);
            item.Icon = choice.Icon;
            item.IconFrames = choice.Icon is null ? [] : [choice.Icon];
            _assets?.ConfigureItemSpriteMetrics(item);
            slot.Item = null;
            slot.Item = item;
            Status = $"{slot.Name}: object ID changed to #{choice.ResourceId}. Other stored properties were preserved.";
        }
        else
        {
            var rawSlot = slot.IsEquipment ? slot.Index : BackpackRawSlot(slot.Index);
            item = _catalog.CreateItem(choice, rawSlot, ItemStorageKind.RavagerWorld);
            item.Icon = choice.Icon;
            item.IconFrames = choice.Icon is null ? [] : [choice.Icon];
            _assets?.ConfigureItemSpriteMetrics(item);
            SelectedPartyMember.Inventory.Add(item);
            slot.Item = item;
            Status = $"{slot.Name}: added {item.DisplayName}.";
        }
        IsItemPickerOpen = false;
    }

    [RelayCommand]
    private void RemoveSelectedItem()
    {
        if (SelectedItemSlot?.Item is not { } item || SelectedPartyMember is null)
            return;
        SelectedPartyMember.Inventory.Remove(item);
        var slotName = SelectedItemSlot.Name;
        SelectedItemSlot.Item = null;
        Status = $"{slotName}: item removed.";
    }

    [RelayCommand]
    private void CloseItemPicker() => IsItemPickerOpen = false;

    [RelayCommand]
    private void OpenAbilityPicker()
    {
        if (SelectedItemSlot?.Item is null)
            return;
        AbilitySearch = string.Empty;
        IsAbilityPickerOpen = true;
    }

    [RelayCommand]
    private void SelectAbilityChoice(AbilityReference? choice)
    {
        if (choice is null || SelectedItemSlot?.Item is not { } item)
            return;
        item.Special = choice.Id;
        item.EffectName = choice.Name;
        IsAbilityPickerOpen = false;
        Status = $"{SelectedItemSlot.Name}: associated ability changed to {choice.Name}.";
    }

    [RelayCommand]
    private void CloseAbilityPicker() => IsAbilityPickerOpen = false;

    [RelayCommand]
    private void OpenReader()
    {
        if (SelectedItemSlot?.Item is not { ReadableText.Pages.Count: > 0 } item)
            return;
        ReaderText = item.ReadableText;
        ReaderTitle = item.DisplayName;
        ReaderPageIndex = 0;
        IsReaderOpen = true;
        Status = $"Reading {item.DisplayName}.";
    }

    [RelayCommand]
    private void CloseReader() => IsReaderOpen = false;

    [RelayCommand]
    private void ReaderPreviousPage()
    {
        if (CanReaderPreviousPage)
            ReaderPageIndex--;
    }

    [RelayCommand]
    private void ReaderNextPage()
    {
        if (CanReaderNextPage)
            ReaderPageIndex++;
    }

    partial void OnReaderTextChanged(ReadableItemText? value) => NotifyReaderPageChanged();
    partial void OnReaderPageIndexChanged(int value) => NotifyReaderPageChanged();

    private void NotifyReaderPageChanged()
    {
        OnPropertyChanged(nameof(ReaderPageText));
        OnPropertyChanged(nameof(ReaderPageIndicator));
        OnPropertyChanged(nameof(ReaderObjectLabel));
        OnPropertyChanged(nameof(CanReaderPreviousPage));
        OnPropertyChanged(nameof(CanReaderNextPage));
    }

    partial void OnSelectedPartyMemberChanged(PartyMember? value)
    {
        BuildItemSlots(value);
        BuildAbilityGroups(value);
    }

    private void BuildAbilityGroups(PartyMember? member)
    {
        AbilityGroups.Clear();
        if (member is null)
            return;

        var search = SpellSearch.Trim();
        var matching = member.Abilities.Where(ability =>
            search.Length == 0 ||
            ability.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            ability.Category.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            AbilityGroupTitle(ability).Contains(search, StringComparison.OrdinalIgnoreCase) ||
            (ability.Level > 0 &&
             $"Level {ability.Level}".Contains(search, StringComparison.OrdinalIgnoreCase)));
        foreach (var group in matching
                     .GroupBy(ability => (Title: AbilityGroupTitle(ability), Sort: AbilityGroupSort(ability)))
                     .OrderBy(group => group.Key.Sort)
                     .ThenBy(group => group.Key.Title, StringComparer.OrdinalIgnoreCase))
        {
            var abilities = group
                .Where(ability => ability.Level <= 0)
                .OrderBy(ability => ability.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var levels = group
                .Where(ability => ability.Level > 0)
                .GroupBy(ability => ability.Level)
                .OrderBy(level => level.Key)
                .Select(level => new AbilityLevelGroup(
                    level.Key,
                    level.OrderBy(ability => ability.Name, StringComparer.OrdinalIgnoreCase).ToArray()))
                .ToArray();
            AbilityGroups.Add(new AbilityGroup(group.Key.Title, group.Key.Sort, abilities, levels));
        }
    }

    private static string AbilityGroupTitle(CharacterAbility ability) => ability switch
    {
        { Kind: AbilityKind.Psionic } => $"Psionic · {ability.Category}",
        { Storage: AbilityStorageKind.DerivedDivineSpell } => $"Cleric · {ability.Category}",
        _ => ability.Category,
    };

    private static int AbilityGroupSort(CharacterAbility ability) => ability switch
    {
        { Kind: AbilityKind.Psionic } => 200 + AbilityCategorySort(ability.Category),
        { Storage: AbilityStorageKind.DerivedDivineSpell } => 100 + AbilityCategorySort(ability.Category),
        { Category: "Preserver" } => 0,
        _ => 300,
    };

    private static int AbilityCategorySort(string category) => category switch
    {
        "Cosmos" => 0,
        "Air" => 1,
        "Earth" => 2,
        "Fire" => 3,
        "Water" => 4,
        "Psychokinesis" => 0,
        "Psychometabolism" => 1,
        "Telepathy" => 2,
        _ => 10,
    };

    private void BuildItemChoices(EditorSession session)
    {
        ItemChoices.Clear();
        foreach (var item in session.ItemCatalog)
            ItemChoices.Add(item);
        AbilityChoices.Clear();
        foreach (var ability in session.AbilityCatalog)
            AbilityChoices.Add(ability);
        RefreshFilteredItemChoices();
        RefreshFilteredAbilityChoices();
    }

    partial void OnItemSearchChanged(string value) => RefreshFilteredItemChoices();
    partial void OnAbilitySearchChanged(string value) => RefreshFilteredAbilityChoices();
    partial void OnSpellSearchChanged(string value) => BuildAbilityGroups(SelectedPartyMember);

    private void RefreshFilteredItemChoices()
    {
        FilteredItemChoices.Clear();
        var search = ItemSearch.Trim();
        foreach (var item in ItemChoices.Where(item => search.Length == 0 ||
                     item.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     item.OriginalName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     item.Subtitle.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     item.ResourceId.ToString().Contains(search, StringComparison.Ordinal)))
            FilteredItemChoices.Add(item);
        _ = EnrichVisibleItemChoicesAsync();
    }

    private async Task EnrichVisibleItemChoicesAsync()
    {
        if (_assets is not null)
            await _assets.EnrichCatalogEntriesAsync(FilteredItemChoices.Take(64).ToArray());
    }

    private void RefreshFilteredAbilityChoices()
    {
        FilteredAbilityChoices.Clear();
        var search = AbilitySearch.Trim();
        foreach (var ability in AbilityChoices.Where(ability => search.Length == 0 ||
                     ability.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     ability.ClassName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     ability.Subcategory.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     ability.LevelLabel.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     ability.Id.ToString().Contains(search, StringComparison.Ordinal)))
            FilteredAbilityChoices.Add(ability);
    }

    private void BuildItemSlots(PartyMember? member)
    {
        TopEquipmentSlots.Clear();
        LeftEquipmentSlots.Clear();
        RightEquipmentSlots.Clear();
        BackpackSlots.Clear();
        if (member is null)
            return;

        var slotBackground = _assets?.LoadSlotPlaceholder(false, 0);
        var equipped = member.Inventory
            .Where(item => item.SlotIndex is >= 0 and < 14)
            .GroupBy(item => item.SlotIndex)
            .ToDictionary(group => group.Key, group => group.First());
        var slots = EquipmentSlotNames.Select((name, index) => new ItemSlot
        {
            Index = index,
            Name = name,
            IsEquipment = true,
            PlaceholderIcon = _assets?.LoadSlotPlaceholder(true, index),
            BackgroundIcon = slotBackground,
            Item = equipped.GetValueOrDefault(index),
        }).ToArray();
        foreach (var index in new[] { 1, 7, 8 })
            TopEquipmentSlots.Add(slots[index]);
        foreach (var index in new[] { 2, 0, 3, 4, 5 })
            LeftEquipmentSlots.Add(slots[index]);
        foreach (var index in new[] { 12, 9, 10, 11, 6, 13 })
            RightEquipmentSlots.Add(slots[index]);

        var backpack = member.Inventory
            .Where(item => item.SlotIndex is >= 14 and <= 25)
            .GroupBy(item => BackpackVisualSlot(item.SlotIndex))
            .ToDictionary(group => group.Key, group => group.First());
        for (var index = 0; index < 12; index++)
            BackpackSlots.Add(new ItemSlot
            {
                Index = index,
                Name = $"Pack {index + 1}",
                IsEquipment = false,
                BackgroundIcon = slotBackground,
                Item = backpack.GetValueOrDefault(index),
            });
        SelectItemSlot(TopEquipmentSlots.Concat(LeftEquipmentSlots).Concat(RightEquipmentSlots)
            .FirstOrDefault(slot => !slot.IsEmpty) ?? BackpackSlots.FirstOrDefault(slot => !slot.IsEmpty));
    }

    public static int BackpackVisualSlot(int rawSlot) =>
        rawSlot < 20 ? (rawSlot - 14) * 2 : (rawSlot - 20) * 2 + 1;

    public static int BackpackRawSlot(int visualSlot) =>
        visualSlot % 2 == 0 ? 14 + visualSlot / 2 : 20 + visualSlot / 2;

    private static string DescribeItem(string slotName, InventoryItem item)
    {
        var properties = new[] { item.Material, item.Damage == "—" ? null : item.Damage,
            item.ArmorClass == "—" ? null : $"AC {item.ArmorClass}",
            item.EffectName == "None" ? null : item.EffectName }
            .Where(value => !string.IsNullOrWhiteSpace(value) && value != "—");
        return $"{slotName}: {item.DisplayName} · {string.Join(" · ", properties)}.";
    }

    private void AdvanceItemAnimations()
    {
        foreach (var slot in TopEquipmentSlots
                     .Concat(LeftEquipmentSlots)
                     .Concat(RightEquipmentSlots)
                     .Concat(BackpackSlots))
            slot.AdvanceAnimation();
    }
    [RelayCommand]
    private async Task LoadSelectedSaveAsync()
    {
        if (_install is null || SelectedSave is null || _assets is null)
            return;
        IsBusy = true;
        try
        {
            if (RebuildCache)
                _assets.ClearCache();
            _session = _codec.Load(_install.Value, SelectedSave);
            PartyMembers.Clear();
            foreach (var member in _session.PartyMembers)
                PartyMembers.Add(member);
            SelectedPartyMember = PartyMembers.FirstOrDefault();
            PartyMoney = _session.PartyMoney;
            MoneyEditable = _session.CurrencyChunkId is not null;
            HasSession = true;
            IsGameSelection = false;
            IsSaveSelection = false;
            IsEditing = true;
            Status = PartyMembers.Count == 0
                ? "This state has no decoded active-party records. A new Shattered Lands game does not contain SAVE/5 and SAVE/6 yet."
                : $"Loaded {SelectedSave.DisplayName}. Extracting game artwork…";
            await _assets.EnrichAsync(_session);
            BuildItemChoices(_session);
            BuildItemSlots(SelectedPartyMember);
            if (PartyMembers.Count != 0)
                Status = $"Loaded {PartyMembers.Count} party members from {SelectedSave.DisplayName}.";
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _session = null;
            HasSession = false;
            IsEditing = false;
            IsSaveSelection = true;
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SaveChanges()
    {
        if (_session is null)
            return;
        IsBusy = true;
        try
        {
            _session.PartyMoney = PartyMoney;
            var backups = _codec.Save(_session);
            Status = $"Changes saved. {backups.Count} timestamped backup{(backups.Count == 1 ? string.Empty : "s")} created.";
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException or OverflowException)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClearCurrentCacheAsync()
    {
        if (_assets is null || _session is null)
            return;
        _assets.ClearCache();
        Status = "Sprite and label cache cleared. Rebuilding artwork…";
        await _assets.EnrichAsync(_session);
        Status = "Sprite and label cache rebuilt from the selected game folder.";
    }

    [RelayCommand]
    private void ClearAllCaches()
    {
        GameAssetCache.ClearAll();
        Status = "All Dark Sun sprite and label caches cleared.";
    }
}
