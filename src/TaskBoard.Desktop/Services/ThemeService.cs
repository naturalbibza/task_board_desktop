using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;
using TaskBoard.Core.Settings;

namespace TaskBoard.Desktop.Services;

public sealed record ThemeOption(string Key, string Label);

/// <summary>
/// Применяет светлую/тёмную/системную тему, следит за сменой темы Windows
/// и сохраняет выбор в settings.json.
/// </summary>
public sealed partial class ThemeService : ObservableObject, IDisposable
{
    private const string PersonalizeKey =
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly UiPreferencesStore _store;
    private bool _initialized;
    private bool? _appliedDark;

    public event EventHandler? EffectiveThemeChanged;

    public ThemeService(UiPreferencesStore store)
    {
        _store = store;
        currentMode = ThemeModes.Normalize(store.Current.Theme);
        Options =
        [
            new(ThemeModes.System, "Системная"),
            new(ThemeModes.Light, "Светлая"),
            new(ThemeModes.Dark, "Тёмная"),
        ];
    }

    public IReadOnlyList<ThemeOption> Options { get; }

    public bool IsSystemInDarkMode => ReadSystemDarkMode();

    public bool IsDarkEffective => _appliedDark ?? false;

    [ObservableProperty]
    private string currentMode;

    partial void OnCurrentModeChanged(string value)
    {
        var normalized = ThemeModes.Normalize(value);
        if (!string.Equals(normalized, value, StringComparison.Ordinal))
        {
            CurrentMode = normalized;
            return;
        }

        _store.Current.Theme = normalized;
        _store.Save();
        ApplyEffectiveTheme();
    }

    /// <summary>Вызывается один раз после старта приложения, когда Application.Resources готовы.</summary>
    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ApplyEffectiveTheme();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    private void ApplyEffectiveTheme()
    {
        if (!_initialized)
        {
            return;
        }

        var dark = CurrentMode switch
        {
            ThemeModes.Light => false,
            ThemeModes.Dark => true,
            _ => IsSystemInDarkMode,
        };

        if (_appliedDark == dark)
        {
            return;
        }

        var application = Application.Current;
        if (application is null)
        {
            return;
        }

        var dictionary = new ResourceDictionary
        {
            Source = new Uri(
                dark ? "Themes/Tokens.Dark.xaml" : "Themes/Tokens.Light.xaml",
                UriKind.Relative),
        };

        var merged = application.Resources.MergedDictionaries;
        var index = -1;
        for (var i = 0; i < merged.Count; i += 1)
        {
            var source = merged[i].Source?.OriginalString ?? string.Empty;
            if (source.Contains("Tokens.", StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            merged[index] = dictionary;
        }
        else
        {
            merged.Insert(0, dictionary);
        }

        _appliedDark = dark;
        EffectiveThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (CurrentMode != ThemeModes.System || _appliedDark == IsSystemInDarkMode)
        {
            return;
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            return;
        }

        if (dispatcher.CheckAccess())
        {
            ApplyEffectiveTheme();
        }
        else
        {
            dispatcher.BeginInvoke(ApplyEffectiveTheme);
        }
    }

    private static bool ReadSystemDarkMode()
    {
        try
        {
            return Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 1) is int value && value == 0;
        }
        catch
        {
            // Нет доступа к реестру — считаем, что системная тема светлая.
            return false;
        }
    }

    public void Dispose()
    {
        if (_initialized)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }
    }
}
