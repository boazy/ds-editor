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

    public MainViewModel()
    {
    }

    public ObservableCollection<SaveGameInfo> Saves { get; } = [];
    public ObservableCollection<PartyMember> PartyMembers { get; } = [];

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
