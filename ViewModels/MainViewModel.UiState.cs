using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkSunSaveEditor.Models;

namespace DarkSunSaveEditor.ViewModels;

public sealed partial class MainViewModel
{
    private enum PendingNavigation
    {
        None,
        SaveSelection,
        GameSelection,
        CloseWindow,
    }

    private sealed record ItemUndoState(
        PartyMember Member,
        ItemSlot Slot,
        InventoryItem? PreviousItem,
        InventoryItem? CurrentItem,
        int InventoryIndex,
        string Description);

    private sealed record SessionSnapshot(int PartyMoney, MemberSnapshot[] Members);
    private sealed record MemberSnapshot(
        string Name,
        int CurrentHitPoints,
        int MaximumHitPoints,
        int CurrentPsionicPoints,
        int MaximumPsionicPoints,
        uint Experience,
        StatsSnapshot Stats,
        ItemSnapshot[] Items,
        AbilitySnapshot[] Abilities);
    private sealed record StatsSnapshot(
        int Strength,
        int Dexterity,
        int Constitution,
        int Intelligence,
        int Wisdom,
        int Charisma);
    private sealed record ItemSnapshot(
        int Id,
        int Quantity,
        int Value,
        int Charges,
        int Special,
        int Priority,
        int Bonus,
        int SourceIconId,
        int ItemIndex,
        int PackIndex,
        int SlotIndex,
        int StoredNameIndex);
    private sealed record AbilitySnapshot(bool Learned, int Mastery);

    private readonly List<INotifyPropertyChanged> _trackedEditSources = [];
    private SessionSnapshot? _pristineSnapshot;
    private PendingNavigation _pendingNavigation;
    private ItemUndoState? _itemUndo;

    [ObservableProperty] private bool isDirty;
    [ObservableProperty] private bool isUnsavedChangesDialogOpen;
    [ObservableProperty] private string busyMessage = string.Empty;
    [ObservableProperty] private string errorStatus = string.Empty;
    [ObservableProperty] private bool hasValidationErrors;
    [ObservableProperty] private string validationSummary = string.Empty;
    [ObservableProperty] private bool showIncompatibleItems;
    [ObservableProperty] private ItemCatalogEntry? selectedItemChoice;
    [ObservableProperty] private AbilityReference? selectedAbilityChoice;
    [ObservableProperty] private bool canUndoItemChange;
    [ObservableProperty] private string undoItemChangeLabel = "Undo item change";

    public event EventHandler? CloseWindowRequested;

    public bool ShowBrandHeader => !IsEditing;
    public bool HasErrorStatus => ErrorStatus.Length != 0;
    public bool IsNotBusy => !IsBusy;
    public bool CanEditMoney => MoneyEditable && IsNotBusy;
    public bool HasSelectedItemChoice => SelectedItemChoice is not null;
    public bool HasSelectedAbilityChoice => SelectedAbilityChoice is not null;
    public bool HasFixedInventoryShape =>
        SelectedPartyMember is not null && SelectedPartyMember.ActiveInventory is null;
    public bool CanChooseItemForSelectedSlot =>
        SelectedItemSlot is not null &&
        (SelectedItemSlot.Item is not null || !HasFixedInventoryShape);
    public bool CanRemoveSelectedItem =>
        SelectedItemSlot?.Item?.Wire.Storage == ItemStorageKind.ActiveWorld;
    public string FixedInventoryShapeMessage =>
        "Stored-character inventory supports replacing occupied slots. Adding or removing slots is disabled because it would change the save's record structure.";
    public string CurrentSaveTarget => SelectedSave?.TargetLabel ?? "No save selected";
    public string SessionIdentity => SelectedSave is null
        ? DetectedGame
        : $"{SelectedSave.DisplayName} · {SelectedSave.TargetLabel} · {DetectedGame}";
    public string SaveButtonAutomationName => SelectedSave is null
        ? "Save changes"
        : $"Save changes to {SelectedSave.TargetLabel}";
    public string LoadButtonLabel => SelectedSave is null
        ? "Load selected save"
        : $"Load {SelectedSave.DisplayName} — {SelectedSave.TargetLabel}";
    public string DirtyStateLabel => IsDirty ? "Unsaved changes" : "No unsaved changes";
    public string ItemPickerContext
    {
        get
        {
            if (SelectedItemSlot is null)
                return "Choose a destination slot first.";
            var current = SelectedItemSlot.Item?.DisplayName ?? "Empty";
            return $"{SelectedItemSlot.Name}: {current} → choose replacement";
        }
    }
    public string ItemReplacementPreview => SelectedItemChoice is null
        ? "Select a compatible item to preview the replacement."
        : $"Replace with {SelectedItemChoice.DisplayName} (object #{SelectedItemChoice.ResourceId}).";
    public string ItemResultCount =>
        $"{FilteredItemChoices.Count} matching item{(FilteredItemChoices.Count == 1 ? string.Empty : "s")}";
    public string AbilityResultCount =>
        $"{FilteredAbilityChoices.Count} matching abilit{(FilteredAbilityChoices.Count == 1 ? "y" : "ies")}";

    public bool RequestWindowClose()
    {
        if (IsBusy)
        {
            SetStatus($"{BusyMessage} Finish this operation before closing.");
            return false;
        }
        if (!IsDirty)
            return true;
        RequestNavigation(PendingNavigation.CloseWindow);
        return false;
    }

    private void RequestNavigation(PendingNavigation navigation)
    {
        if (IsBusy)
            return;
        if (!IsDirty)
        {
            ExecuteNavigation(navigation);
            return;
        }
        _pendingNavigation = navigation;
        IsUnsavedChangesDialogOpen = true;
    }

    private void ExecuteNavigation(PendingNavigation navigation)
    {
        _pendingNavigation = PendingNavigation.None;
        IsUnsavedChangesDialogOpen = false;
        switch (navigation)
        {
            case PendingNavigation.SaveSelection:
                LoadAnotherSaveCore();
                break;
            case PendingNavigation.GameSelection:
                SelectAnotherGameCore();
                break;
            case PendingNavigation.CloseWindow:
                CloseWindowRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    [RelayCommand]
    private void KeepEditing()
    {
        _pendingNavigation = PendingNavigation.None;
        IsUnsavedChangesDialogOpen = false;
    }

    [RelayCommand]
    private void DiscardAndContinue()
    {
        var navigation = _pendingNavigation;
        IsDirty = false;
        ExecuteNavigation(navigation);
    }

    [RelayCommand(CanExecute = nameof(CanSaveChanges))]
    private async Task SaveAndContinueAsync()
    {
        var navigation = _pendingNavigation;
        if (await SaveChangesCoreAsync())
            ExecuteNavigation(navigation);
    }

    [RelayCommand(CanExecute = nameof(CanDiscardChanges))]
    private async Task DiscardChangesAsync()
    {
        ClearItemUndo();
        await LoadSelectedSaveCommand.ExecuteAsync(null);
    }

    private bool CanDiscardChanges() => HasSession && IsDirty && !IsBusy;
    private bool CanSaveChanges() => HasSession && IsDirty && !IsBusy && !HasValidationErrors;
    private bool CanNavigate() => !IsBusy;
    private bool CanLoadSelectedSave() => SelectedSave is not null && !IsBusy;

    private void SetStatus(string message, bool isError = false)
    {
        Status = message;
        ErrorStatus = isError ? message : string.Empty;
    }

    private void TrackLoadedSession()
    {
        StopTrackingSession();
        if (_session is null)
            return;
        foreach (var member in _session.PartyMembers)
        {
            TrackEditSource(member);
            TrackEditSource(member.Stats);
            foreach (var item in member.Inventory)
                TrackEditSource(item);
            foreach (var ability in member.Abilities)
                TrackEditSource(ability);
        }
        _pristineSnapshot = CaptureSnapshot();
        UpdateEditState();
    }

    private void StopTrackingSession()
    {
        foreach (var source in _trackedEditSources)
            source.PropertyChanged -= OnTrackedEditChanged;
        _trackedEditSources.Clear();
        _pristineSnapshot = null;
        IsDirty = false;
        HasValidationErrors = false;
        ValidationSummary = string.Empty;
        ClearItemUndo();
    }

    private void TrackEditSource(INotifyPropertyChanged source)
    {
        if (_trackedEditSources.Contains(source))
            return;
        source.PropertyChanged += OnTrackedEditChanged;
        _trackedEditSources.Add(source);
    }

    private void UntrackEditSource(INotifyPropertyChanged source)
    {
        source.PropertyChanged -= OnTrackedEditChanged;
        _trackedEditSources.Remove(source);
    }

    private void OnTrackedEditChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is InventoryItem && args.PropertyName is
            nameof(InventoryItem.Icon) or nameof(InventoryItem.DisplayName) or
            nameof(InventoryItem.OriginalName) or nameof(InventoryItem.Definition) or
            nameof(InventoryItem.EffectName) or nameof(InventoryItem.ReadableText))
            return;
        if (sender is PartyMember && args.PropertyName is
            nameof(PartyMember.Portrait) or nameof(PartyMember.BodyAvatar) or
            nameof(PartyMember.AccessibleName) or nameof(PartyMember.HasHitPointValidationError) or
            nameof(PartyMember.HasPsionicPointValidationError) or nameof(PartyMember.HasValidationErrors) or
            nameof(PartyMember.HitPointValidationMessage) or nameof(PartyMember.PsionicPointValidationMessage))
            return;
        if (sender is CharacterAbility && args.PropertyName == nameof(CharacterAbility.Icon))
            return;
        UpdateEditState();
    }

    private void UpdateEditState()
    {
        UpdateValidation();
        IsDirty = _pristineSnapshot is not null && !MatchesSnapshot(_pristineSnapshot);
    }

    private void UpdateValidation()
    {
        var invalidMember = PartyMembers.FirstOrDefault(member => member.HasValidationErrors);
        HasValidationErrors = invalidMember is not null;
        ValidationSummary = invalidMember switch
        {
            { HasHitPointValidationError: true } => $"{invalidMember.Name}: current HP exceeds maximum HP.",
            { HasPsionicPointValidationError: true } => $"{invalidMember.Name}: current PSP exceeds maximum PSP.",
            _ => string.Empty,
        };
    }

    private SessionSnapshot CaptureSnapshot() => new(
        PartyMoney,
        PartyMembers.Select(member => new MemberSnapshot(
            member.Name,
            member.CurrentHitPoints,
            member.MaximumHitPoints,
            member.CurrentPsionicPoints,
            member.MaximumPsionicPoints,
            member.Experience,
            new StatsSnapshot(
                member.Stats.Strength,
                member.Stats.Dexterity,
                member.Stats.Constitution,
                member.Stats.Intelligence,
                member.Stats.Wisdom,
                member.Stats.Charisma),
            member.Inventory.Select(item => new ItemSnapshot(
                item.Id,
                item.Quantity,
                item.Value,
                item.Charges,
                item.Special,
                item.Priority,
                item.Bonus,
                item.SourceIconId,
                item.ItemIndex,
                item.PackIndex,
                item.SlotIndex,
                item.StoredNameIndex)).ToArray(),
            member.Abilities.Select(ability => new AbilitySnapshot(ability.Learned, ability.Mastery)).ToArray()))
            .ToArray());

    private bool MatchesSnapshot(SessionSnapshot snapshot)
    {
        if (PartyMoney != snapshot.PartyMoney || PartyMembers.Count != snapshot.Members.Length)
            return false;
        for (var memberIndex = 0; memberIndex < PartyMembers.Count; memberIndex++)
        {
            var member = PartyMembers[memberIndex];
            var expected = snapshot.Members[memberIndex];
            if (member.Name != expected.Name ||
                member.CurrentHitPoints != expected.CurrentHitPoints ||
                member.MaximumHitPoints != expected.MaximumHitPoints ||
                member.CurrentPsionicPoints != expected.CurrentPsionicPoints ||
                member.MaximumPsionicPoints != expected.MaximumPsionicPoints ||
                member.Experience != expected.Experience ||
                new StatsSnapshot(
                    member.Stats.Strength,
                    member.Stats.Dexterity,
                    member.Stats.Constitution,
                    member.Stats.Intelligence,
                    member.Stats.Wisdom,
                    member.Stats.Charisma) != expected.Stats ||
                member.Inventory.Count != expected.Items.Length ||
                member.Abilities.Count != expected.Abilities.Length)
                return false;
            for (var itemIndex = 0; itemIndex < member.Inventory.Count; itemIndex++)
            {
                var item = member.Inventory[itemIndex];
                if (new ItemSnapshot(
                        item.Id,
                        item.Quantity,
                        item.Value,
                        item.Charges,
                        item.Special,
                        item.Priority,
                        item.Bonus,
                        item.SourceIconId,
                        item.ItemIndex,
                        item.PackIndex,
                        item.SlotIndex,
                        item.StoredNameIndex) != expected.Items[itemIndex])
                    return false;
            }
            for (var abilityIndex = 0; abilityIndex < member.Abilities.Count; abilityIndex++)
            {
                var ability = member.Abilities[abilityIndex];
                if (new AbilitySnapshot(ability.Learned, ability.Mastery) != expected.Abilities[abilityIndex])
                    return false;
            }
        }
        return true;
    }

    private void SetItemUndo(
        PartyMember member,
        ItemSlot slot,
        InventoryItem? previous,
        InventoryItem? current,
        int inventoryIndex,
        string description)
    {
        _itemUndo = new ItemUndoState(member, slot, previous, current, inventoryIndex, description);
        CanUndoItemChange = true;
        UndoItemChangeLabel = $"Undo {description}";
    }

    private void ClearItemUndo()
    {
        _itemUndo = null;
        CanUndoItemChange = false;
        UndoItemChangeLabel = "Undo item change";
    }

    [RelayCommand(CanExecute = nameof(CanUndoItemChangeCommand))]
    private void UndoItemChange()
    {
        if (_itemUndo is not { } undo)
            return;
        if (undo.CurrentItem is not null)
        {
            undo.Member.Inventory.Remove(undo.CurrentItem);
            UntrackEditSource(undo.CurrentItem);
        }
        if (undo.PreviousItem is not null)
        {
            var insertionIndex = Math.Clamp(undo.InventoryIndex, 0, undo.Member.Inventory.Count);
            undo.Member.Inventory.Insert(insertionIndex, undo.PreviousItem);
            TrackEditSource(undo.PreviousItem);
        }
        undo.Slot.Item = undo.PreviousItem;
        SelectedItemSlot = undo.Slot;
        NotifyInventoryStructureActions();
        SetStatus($"{undo.Slot.Name}: {undo.Description} undone.");
        ClearItemUndo();
        UpdateEditState();
    }

    private bool CanUndoItemChangeCommand() => CanUndoItemChange && !IsBusy;

    partial void OnPartyMoneyChanged(int value) => UpdateEditState();
    partial void OnMoneyEditableChanged(bool value) => OnPropertyChanged(nameof(CanEditMoney));

    partial void OnSelectedSaveChanged(SaveGameInfo? value)
    {
        OnPropertyChanged(nameof(CurrentSaveTarget));
        OnPropertyChanged(nameof(SessionIdentity));
        OnPropertyChanged(nameof(SaveButtonAutomationName));
        OnPropertyChanged(nameof(LoadButtonLabel));
        LoadSelectedSaveCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedItemSlotChanged(ItemSlot? value)
    {
        SelectedItemChoice = null;
        ShowIncompatibleItems = false;
        OnPropertyChanged(nameof(ItemPickerContext));
        NotifyInventoryStructureActions();
        RefreshFilteredItemChoices();
    }

    private void NotifyInventoryStructureActions()
    {
        OnPropertyChanged(nameof(HasFixedInventoryShape));
        OnPropertyChanged(nameof(CanChooseItemForSelectedSlot));
        OnPropertyChanged(nameof(CanRemoveSelectedItem));
    }

    partial void OnSelectedItemChoiceChanged(ItemCatalogEntry? value)
    {
        OnPropertyChanged(nameof(ItemReplacementPreview));
        OnPropertyChanged(nameof(HasSelectedItemChoice));
    }

    partial void OnSelectedAbilityChoiceChanged(AbilityReference? value) =>
        OnPropertyChanged(nameof(HasSelectedAbilityChoice));

    partial void OnShowIncompatibleItemsChanged(bool value) => RefreshFilteredItemChoices();

    partial void OnErrorStatusChanged(string value) => OnPropertyChanged(nameof(HasErrorStatus));

    partial void OnIsEditingChanged(bool value) => OnPropertyChanged(nameof(ShowBrandHeader));

    partial void OnIsDirtyChanged(bool value)
    {
        OnPropertyChanged(nameof(DirtyStateLabel));
        SaveChangesCommand.NotifyCanExecuteChanged();
        SaveAndContinueCommand.NotifyCanExecuteChanged();
        DiscardChangesCommand.NotifyCanExecuteChanged();
    }

    partial void OnHasValidationErrorsChanged(bool value)
    {
        SaveChangesCommand.NotifyCanExecuteChanged();
        SaveAndContinueCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotBusy));
        OnPropertyChanged(nameof(CanEditMoney));
        SaveChangesCommand.NotifyCanExecuteChanged();
        SaveAndContinueCommand.NotifyCanExecuteChanged();
        DiscardChangesCommand.NotifyCanExecuteChanged();
        LoadSelectedSaveCommand.NotifyCanExecuteChanged();
        SelectAnotherGameCommand.NotifyCanExecuteChanged();
        LoadAnotherSaveCommand.NotifyCanExecuteChanged();
        UndoItemChangeCommand.NotifyCanExecuteChanged();
    }

    partial void OnCanUndoItemChangeChanged(bool value) => UndoItemChangeCommand.NotifyCanExecuteChanged();
}
