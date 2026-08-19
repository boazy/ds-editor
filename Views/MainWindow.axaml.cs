using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using DarkSunSaveEditor.ViewModels;
namespace DarkSunSaveEditor.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        BrowseGameApplicationButton.IsVisible = OperatingSystem.IsMacOS();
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


    private void HandleKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (DataContext is not MainViewModel { IsReaderOpen: true } viewModel)
            return;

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
    }

}