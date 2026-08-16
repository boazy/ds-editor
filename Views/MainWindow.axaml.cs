using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using DarkSunSaveEditor.ViewModels;
namespace DarkSunSaveEditor.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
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
}