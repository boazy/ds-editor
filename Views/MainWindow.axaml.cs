using Avalonia.Automation;
using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DarkSunSaveEditor.Models;
using DarkSunSaveEditor.Controls;
using DarkSunSaveEditor.ViewModels;

namespace DarkSunSaveEditor.Views;

public partial class MainWindow : Window
{
    private MainViewModel? _viewModel;
    private Control? _activeOverlay;
    private Control? _focusBeforeOverlay;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        BrowseGameApplicationButton.IsVisible = OperatingSystem.IsMacOS();
        DataContextChanged += OnDataContextChanged;
        SizeChanged += (_, _) => UpdateAdaptiveLayout();
        Closing += OnWindowClosing;
        Opened += (_, _) =>
        {
            AttachViewModel(DataContext as MainViewModel);
            UpdateAdaptiveLayout();
        };
    }

    private void OnDataContextChanged(object? sender, EventArgs eventArgs) =>
        AttachViewModel(DataContext as MainViewModel);

    private void AttachViewModel(MainViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
            return;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.CloseWindowRequested -= OnCloseWindowRequested;
        }
        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.CloseWindowRequested += OnCloseWindowRequested;
        }
        UpdateOverlayFocus();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName is nameof(MainViewModel.IsItemPickerOpen) or
            nameof(MainViewModel.IsAbilityPickerOpen) or nameof(MainViewModel.IsReaderOpen) or
            nameof(MainViewModel.IsUnsavedChangesDialogOpen))
            UpdateOverlayFocus();
        if (eventArgs.PropertyName == nameof(MainViewModel.IsEditing))
            Dispatcher.UIThread.Post(UpdateAdaptiveLayout, DispatcherPriority.Loaded);
        if (eventArgs.PropertyName is nameof(MainViewModel.IsGameSelection) or
            nameof(MainViewModel.IsSaveSelection) or nameof(MainViewModel.IsEditing) or
            nameof(MainViewModel.IsItemPickerOpen) or nameof(MainViewModel.IsAbilityPickerOpen) or
            nameof(MainViewModel.IsDirty) or nameof(MainViewModel.ItemSearch) or
            nameof(MainViewModel.AbilitySearch))
            Dispatcher.UIThread.Post(ApplyListItemAutomationNames, DispatcherPriority.Loaded);
    }

    private void UpdateOverlayFocus()
    {
        var nextOverlay = TopmostOverlay();
        if (ReferenceEquals(nextOverlay, _activeOverlay))
            return;
        if (_activeOverlay is null && nextOverlay is not null)
            _focusBeforeOverlay = FocusManager?.GetFocusedElement() as Control;
        _activeOverlay = nextOverlay;
        Dispatcher.UIThread.Post(() =>
        {
            if (_activeOverlay is not null)
            {
                InitialOverlayFocus()?.Focus();
                return;
            }
            if (_focusBeforeOverlay is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } previous)
                previous.Focus();
            _focusBeforeOverlay = null;
        }, DispatcherPriority.Input);
    }

    private Control? TopmostOverlay()
    {
        if (_viewModel is null)
            return null;
        if (_viewModel.IsUnsavedChangesDialogOpen)
            return UnsavedChangesOverlay;
        if (_viewModel.IsReaderOpen)
            return ReaderOverlay;
        if (_viewModel.IsAbilityPickerOpen)
            return AbilityPickerOverlay;
        return _viewModel.IsItemPickerOpen ? ItemPickerOverlay : null;
    }

    private Control? InitialOverlayFocus()
    {
        if (_viewModel is null)
            return null;
        if (_viewModel.IsUnsavedChangesDialogOpen)
            return KeepEditingButton;
        if (_viewModel.IsReaderOpen)
            return ReaderCloseButton;
        if (_viewModel.IsAbilityPickerOpen)
            return AbilitySearchBox;
        return _viewModel.IsItemPickerOpen ? ItemSearchBox : null;
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs eventArgs)
    {
        if (_allowClose || _viewModel is null || _viewModel.RequestWindowClose())
            return;
        eventArgs.Cancel = true;
    }

    private void OnCloseWindowRequested(object? sender, EventArgs eventArgs)
    {
        _allowClose = true;
        Close();
    }

    private void UpdateAdaptiveLayout()
    {
        var compact = ClientSize.Width < 1240;
        WidePartyPanel.IsVisible = !compact;
        CompactPartyPanel.IsVisible = compact;
        InlineChooseItemButton.IsVisible = !compact;
        CompactChooseItemButton.IsVisible = compact;
        if (compact)
        {
            EditorBodyGrid.ColumnDefinitions = new ColumnDefinitions("*");
            EditorBodyGrid.RowDefinitions = new RowDefinitions("Auto,*");
            Grid.SetRow(CompactPartyPanel, 0);
            Grid.SetColumn(CompactPartyPanel, 0);
            Grid.SetColumnSpan(CompactPartyPanel, 1);
            Grid.SetRow(EditorWorkspacePanel, 1);
            Grid.SetColumn(EditorWorkspacePanel, 0);
        }
        else
        {
            EditorBodyGrid.ColumnDefinitions = new ColumnDefinitions("230,*");
            EditorBodyGrid.RowDefinitions = new RowDefinitions("*");
            Grid.SetRow(WidePartyPanel, 0);
            Grid.SetColumn(WidePartyPanel, 0);
            Grid.SetRow(EditorWorkspacePanel, 0);
            Grid.SetColumn(EditorWorkspacePanel, 1);
        }
    }

    private void ApplyListItemAutomationNames()
    {
        foreach (var container in this.GetVisualDescendants().OfType<ListBoxItem>())
        {
            var name = container.DataContext switch
            {
                DetectedGameLocation game => game.AccessibleName,
                SaveGameInfo save => save.AccessibleName,
                PartyMember member => member.AccessibleName,
                ItemCatalogEntry item => item.AccessibleName,
                AbilityReference ability => ability.AccessibleName,
                _ => null,
            };
            if (name is not null)
                AutomationProperties.SetName(container, name);
        }
    }

    private async void BrowseGameDirectory(object? sender, RoutedEventArgs eventArgs)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose a Dark Sun game directory",
            AllowMultiple = false,
        });
        if (folders.Count == 0 || DataContext is not MainViewModel viewModel)
            return;
        viewModel.GameDirectory = folders[0].Path.LocalPath;
        viewModel.DetectGameCommand.Execute(null);
    }

    private async void BrowseGameApplication(object? sender, RoutedEventArgs eventArgs)
    {
        var startInfo = new ProcessStartInfo("osascript")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("-e");
        startInfo.ArgumentList.Add(
            "POSIX path of (choose file with prompt \"Choose a Dark Sun macOS app\" of type {\"com.apple.application-bundle\"})");
        using var chooser = Process.Start(startInfo);
        if (chooser is null)
            return;
        var applicationPath = (await chooser.StandardOutput.ReadToEndAsync()).Trim();
        await chooser.WaitForExitAsync();
        if (chooser.ExitCode != 0 || DataContext is not MainViewModel viewModel)
            return;

        viewModel.GameDirectory = applicationPath;
        viewModel.DetectGameCommand.Execute(null);
    }

    private async void BrowseSaveDirectory(object? sender, RoutedEventArgs eventArgs)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose an alternate save directory",
            AllowMultiple = false,
        });
        if (folders.Count == 0 || DataContext is not MainViewModel viewModel)
            return;
        viewModel.SaveDirectory = folders[0].Path.LocalPath;
        viewModel.RefreshSavesCommand.Execute(null);
    }

    private void SaveList_DoubleTapped(object? sender, TappedEventArgs eventArgs)
    {
        if (_viewModel?.LoadSelectedSaveCommand.CanExecute(null) == true)
            _viewModel.LoadSelectedSaveCommand.Execute(null);
        eventArgs.Handled = true;
    }

    private void ItemChoiceList_DoubleTapped(object? sender, TappedEventArgs eventArgs)
    {
        if (_viewModel?.SelectedItemChoice is { } choice)
            _viewModel.SelectItemChoiceCommand.Execute(choice);
        eventArgs.Handled = true;
    }

    private void AbilityChoiceList_DoubleTapped(object? sender, TappedEventArgs eventArgs)
    {
        if (_viewModel?.SelectedAbilityChoice is { } choice)
            _viewModel.SelectAbilityChoiceCommand.Execute(choice);
        eventArgs.Handled = true;
    }

    private void HandleKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (_viewModel is not { } viewModel)
            return;

        if (viewModel.IsUnsavedChangesDialogOpen)
        {
            if (eventArgs.Key == Key.Escape)
            {
                viewModel.KeepEditingCommand.Execute(null);
                eventArgs.Handled = true;
            }
            return;
        }

        if (viewModel.IsItemPickerOpen)
        {
            if (HandlePickerKeys(eventArgs, ItemSearchBox, ItemChoiceList,
                    viewModel.CloseItemPickerCommand,
                    () =>
                    {
                        if (viewModel.SelectedItemChoice is { } choice)
                            viewModel.SelectItemChoiceCommand.Execute(choice);
                    }))
                eventArgs.Handled = true;
            return;
        }

        if (viewModel.IsAbilityPickerOpen)
        {
            if (HandlePickerKeys(eventArgs, AbilitySearchBox, AbilityChoiceList,
                    viewModel.CloseAbilityPickerCommand,
                    () =>
                    {
                        if (viewModel.SelectedAbilityChoice is { } choice)
                            viewModel.SelectAbilityChoiceCommand.Execute(choice);
                    }))
                eventArgs.Handled = true;
            return;
        }

        if (viewModel.IsReaderOpen)
        {
            switch (eventArgs.Key)
            {
                case Key.Escape:
                    viewModel.CloseReaderCommand.Execute(null);
                    break;
                case Key.Left:
                case Key.PageUp:
                    viewModel.ReaderPreviousPageCommand.Execute(null);
                    break;
                case Key.Right:
                case Key.PageDown:
                    viewModel.ReaderNextPageCommand.Execute(null);
                    break;
                default:
                    return;
            }
            eventArgs.Handled = true;
            return;
        }

        var commandModifier = (eventArgs.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        if (commandModifier && eventArgs.Key == Key.S)
        {
            if (viewModel.SaveChangesCommand.CanExecute(null))
                viewModel.SaveChangesCommand.Execute(null);
            eventArgs.Handled = true;
            return;
        }
        if (commandModifier && eventArgs.Key == Key.F && SpellSearchBox.IsEffectivelyVisible)
        {
            SpellSearchBox.Focus();
            eventArgs.Handled = true;
            return;
        }
        if (viewModel.IsGameSelection && eventArgs.Key == Key.Enter && IsFocusWithin(DetectedGameList))
        {
            if (viewModel.UseDetectedGameCommand.CanExecute(null))
                viewModel.UseDetectedGameCommand.Execute(null);
            eventArgs.Handled = true;
            return;
        }
        if (viewModel.IsSaveSelection && eventArgs.Key == Key.Enter && IsFocusWithin(SaveList))
        {
            if (viewModel.LoadSelectedSaveCommand.CanExecute(null))
                viewModel.LoadSelectedSaveCommand.Execute(null);
            eventArgs.Handled = true;
            return;
        }
        if (eventArgs.Key is Key.Left or Key.Right or Key.Up or Key.Down && MoveItemSlotFocus(eventArgs.Key))
            eventArgs.Handled = true;
    }

    private bool HandlePickerKeys(
        KeyEventArgs eventArgs,
        TextBox search,
        ListBox results,
        System.Windows.Input.ICommand closeCommand,
        Action choose)
    {
        var commandModifier = (eventArgs.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        if (commandModifier && eventArgs.Key == Key.F)
        {
            search.Focus();
            return true;
        }
        switch (eventArgs.Key)
        {
            case Key.Escape:
                closeCommand.Execute(null);
                return true;
            case Key.Down when IsFocusWithin(search):
                results.Focus();
                return true;
            case Key.Enter when !FocusedControlIsButton():
                choose();
                return true;
            default:
                return false;
        }
    }

    private bool IsFocusWithin(Control control)
    {
        if (FocusManager?.GetFocusedElement() is not Visual focused)
            return false;
        return ReferenceEquals(focused, control) ||
               focused.GetVisualAncestors().Any(ancestor => ReferenceEquals(ancestor, control));
    }

    private bool FocusedControlIsButton()
    {
        if (FocusManager?.GetFocusedElement() is not Visual focused)
            return false;
        return focused is Button ||
               focused.GetVisualAncestors().Any(ancestor => ancestor is Button);
    }

    private bool MoveItemSlotFocus(Key key)
    {
        if (FocusManager?.GetFocusedElement() is not Visual focused)
            return false;
        var current = focused as ItemSlotControl ??
                      focused.GetVisualAncestors().OfType<ItemSlotControl>().FirstOrDefault();
        if (current is null || current.TranslatePoint(
                new Point(current.Bounds.Width / 2, current.Bounds.Height / 2), EditorWorkspacePanel) is not { } origin)
            return false;

        ItemSlotControl? best = null;
        var bestScore = double.MaxValue;
        foreach (var candidate in EditorWorkspacePanel.GetVisualDescendants().OfType<ItemSlotControl>())
        {
            if (ReferenceEquals(candidate, current) || candidate.TranslatePoint(
                    new Point(candidate.Bounds.Width / 2, candidate.Bounds.Height / 2), EditorWorkspacePanel) is not { } point)
                continue;
            var dx = point.X - origin.X;
            var dy = point.Y - origin.Y;
            var inDirection = key switch
            {
                Key.Left => dx < -1,
                Key.Right => dx > 1,
                Key.Up => dy < -1,
                Key.Down => dy > 1,
                _ => false,
            };
            if (!inDirection)
                continue;
            var score = key is Key.Left or Key.Right
                ? Math.Abs(dx) + Math.Abs(dy) * 2
                : Math.Abs(dy) + Math.Abs(dx) * 2;
            if (score >= bestScore)
                continue;
            bestScore = score;
            best = candidate;
        }
        var button = best?.GetVisualDescendants().OfType<ToggleButton>().FirstOrDefault();
        return button?.Focus() == true;
    }
}
