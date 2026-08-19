using System.Collections.ObjectModel;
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

    [ObservableProperty] private string gameDirectory = string.Empty;
    [ObservableProperty] private string saveDirectory = string.Empty;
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

    public MainViewModel()
    {
    }

    public ObservableCollection<SaveGameInfo> Saves { get; } = [];
    public ObservableCollection<PartyMember> PartyMembers { get; } = [];
    public ObservableCollection<ItemSlot> TopEquipmentSlots { get; } = [];
    public ObservableCollection<ItemSlot> LeftEquipmentSlots { get; } = [];
    public ObservableCollection<ItemSlot> RightEquipmentSlots { get; } = [];
    public ObservableCollection<ItemSlot> BackpackSlots { get; } = [];
    public ObservableCollection<AbilityGroup> AbilityGroups { get; } = [];
    public ObservableCollection<ItemCatalogEntry> ItemChoices { get; } = [];
    public ObservableCollection<ItemCatalogEntry> FilteredItemChoices { get; } = [];

    [RelayCommand]
    private void DetectGame()
    {
        try
        {
            _install = _directoryService.Detect(GameDirectory);
            _assets = new GameAssetService(_install.Value);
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
        GameDirectory = string.Empty;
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
        Status = "Choose a save to load.";
    }

    [RelayCommand]
    private void SelectItemSlot(ItemSlot? slot)
    {
        if (SelectedItemSlot is not null)
            SelectedItemSlot.IsSelected = false;
        SelectedItemSlot = slot;
        if (slot is not null)
        {
            slot.IsSelected = true;
            Status = slot.Item is null ? $"{slot.Name}: empty." : $"{slot.Name}: {slot.Item.Name}.";
        }
    }

    [RelayCommand]
    private void OpenItemPicker()
    {
        if (SelectedItemSlot?.Item is null)
        {
            Status = "Choose an occupied item slot before replacing its item.";
            return;
        }
        ItemSearch = string.Empty;
        IsItemPickerOpen = true;
    }

    [RelayCommand]
    private void SelectItemChoice(ItemCatalogEntry? choice)
    {
        var slot = SelectedItemSlot;
        if (choice is null || slot?.Item is not { } item)
            return;
        item.Id = choice.Id;
        item.ItemIndex = choice.ItemIndex;
        item.SourceIconId = choice.SourceIconId;
        item.ShatteredLandsNameIndex = choice.ShatteredLandsNameIndex;
        item.RavagerNameNumber = choice.RavagerNameNumber;
        item.Name = choice.Name;
        item.Icon = choice.Icon;
        slot.Item = null;
        slot.Item = item;
        IsItemPickerOpen = false;
        Status = $"{slot.Name}: replaced with {item.Name}.";
    }

    [RelayCommand]
    private void CloseItemPicker() => IsItemPickerOpen = false;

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
        foreach (var group in member.Abilities
                     .GroupBy(ability => ability.Category)
                     .OrderBy(group => group.Key))
            AbilityGroups.Add(new AbilityGroup(group.Key, group.OrderBy(ability => ability.Name).ToArray()));
    }

    private void BuildItemChoices(EditorSession session)
    {
        ItemChoices.Clear();
        foreach (var item in session.PartyMembers.SelectMany(member => member.Inventory)
                     .GroupBy(item => (item.Id, item.ItemIndex, item.SourceIconId,
                         item.ShatteredLandsNameIndex, item.RavagerNameNumber))
                     .Select(group => group.First())
                     .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
            ItemChoices.Add(new ItemCatalogEntry(
                item.Id, item.ItemIndex, item.SourceIconId, item.ShatteredLandsNameIndex,
                item.RavagerNameNumber, item.Name, item.Icon));
        RefreshFilteredItemChoices();
    }

    partial void OnItemSearchChanged(string value) => RefreshFilteredItemChoices();

    private void RefreshFilteredItemChoices()
    {
        FilteredItemChoices.Clear();
        var search = ItemSearch.Trim();
        foreach (var item in ItemChoices.Where(item => search.Length == 0 ||
                     item.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     item.Id.ToString().Contains(search, StringComparison.Ordinal)))
            FilteredItemChoices.Add(item);
    }

    private void BuildItemSlots(PartyMember? member)
    {
        TopEquipmentSlots.Clear();
        LeftEquipmentSlots.Clear();
        RightEquipmentSlots.Clear();
        BackpackSlots.Clear();
        if (member is null)
            return;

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
            Item = equipped.GetValueOrDefault(index),
        }).ToArray();
        foreach (var index in new[] { 1, 7, 8 })
            TopEquipmentSlots.Add(slots[index]);
        foreach (var index in new[] { 2, 0, 3, 4, 5 })
            LeftEquipmentSlots.Add(slots[index]);
        foreach (var index in new[] { 12, 9, 10, 11, 6, 13 })
            RightEquipmentSlots.Add(slots[index]);

        var backpack = member.Inventory.Where(item => item.SlotIndex is < 0 or >= 14)
            .OrderBy(item => item.Wire.RecordIndex)
            .Take(12)
            .ToArray();
        for (var index = 0; index < 12; index++)
            BackpackSlots.Add(new ItemSlot
            {
                Index = index,
                Name = $"Pack {index + 1}",
                IsEquipment = false,
                PlaceholderIcon = _assets?.LoadSlotPlaceholder(false, index),
                Item = index < backpack.Length ? backpack[index] : null,
            });
        SelectItemSlot(TopEquipmentSlots.Concat(LeftEquipmentSlots).Concat(RightEquipmentSlots)
            .FirstOrDefault(slot => !slot.IsEmpty) ?? BackpackSlots.FirstOrDefault(slot => !slot.IsEmpty));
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
