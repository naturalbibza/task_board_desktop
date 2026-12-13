using System.Windows;
using System.Windows.Input;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop;

public partial class MainWindow : Window
{
    private readonly UiPreferencesStore _preferences;

    public MainWindow(ShellViewModel viewModel, UiPreferencesStore preferences)
    {
        InitializeComponent();
        DataContext = viewModel;
        _preferences = preferences;

        WindowPlacement.Apply(this, preferences.Current);
        Closing += OnClosing;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        WindowPlacement.Capture(this, _preferences.Current);
        _preferences.Save();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not ShellViewModel shell)
        {
            return;
        }

        if (e.Key == Key.F1)
        {
            shell.About.Open();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && shell.HandleEscape())
        {
            e.Handled = true;
        }
    }
}
