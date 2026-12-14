using System.Windows;
using System.Windows.Input;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop;

public partial class MainWindow : Window
{
    private readonly UiPreferencesStore _preferences;
    private readonly ThemeService _theme;

    public MainWindow(ShellViewModel viewModel, UiPreferencesStore preferences, ThemeService theme)
    {
        InitializeComponent();
        DataContext = viewModel;
        _preferences = preferences;
        _theme = theme;

        WindowPlacement.Apply(this, preferences.Current);
        SourceInitialized += (_, _) => DwmTitleBar.Apply(this);
        ContentRendered += (_, _) => DwmTitleBar.Apply(this);
        Activated += (_, _) => DwmTitleBar.Apply(this);
        StateChanged += (_, _) => Dispatcher.BeginInvoke(() => DwmTitleBar.Apply(this));
        _theme.EffectiveThemeChanged += OnThemeChanged;
        Closing += OnClosing;
        Closed += (_, _) => _theme.EffectiveThemeChanged -= OnThemeChanged;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
        => Dispatcher.BeginInvoke(() => DwmTitleBar.Apply(this));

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
