using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core;
using TaskBoard.Core.Settings;

namespace TaskBoard.Desktop.Services;

public interface IAboutService
{
    void Open();
}

public sealed record ShortcutInfo(string Keys, string Action);

/// <summary>Состояние окна «О программе»: версия, сервер, тема и горячие клавиши.</summary>
public sealed partial class AboutViewModel : ObservableObject, IAboutService
{
    public AboutViewModel(ThemeService theme, AppSettings settings)
    {
        Theme = theme;
        ServerUrl = settings.ServerUrl;
    }

    public ThemeService Theme { get; }

    public string AppName => AppInfo.Name;

    public string Version { get; } =
        typeof(AboutViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";

    public string ApiVersion => AppInfo.ApiVersion;

    public string ServerUrl { get; }

    public IReadOnlyList<ShortcutInfo> Shortcuts { get; } =
    [
        new("F1", "о программе"),
        new("Ctrl+N / Ctrl+F", "новая доска / поиск в списке"),
        new("F5", "обновить экран"),
        new("Enter", "открыть карточку или поле"),
        new("Space", "открыть карточку"),
        new("Стрелки", "перемещение по карточкам и колонкам"),
        new("Esc", "закрыть диалог"),
    ];

    [ObservableProperty]
    private bool isOpen;

    public void Open() => IsOpen = true;

    [RelayCommand]
    private void Close() => IsOpen = false;
}
