using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DarkSunSaveEditor.ViewModels;
using DarkSunSaveEditor.Views;

namespace DarkSunSaveEditor;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var viewModel = new MainViewModel();
            var mainWindow = new MainWindow { DataContext = viewModel };
            mainWindow.Opened += (_, _) => viewModel.FindInstalledGamesCommand.Execute(null);
            desktop.MainWindow = mainWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}