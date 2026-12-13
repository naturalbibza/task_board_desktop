using TaskBoard.Core;
using TaskBoard.Core.Settings;

namespace TaskBoard.Desktop.ViewModels;

/// <summary>Временный стартовый экран фазы 2: показывает состояние каркаса.</summary>
public sealed class WelcomeViewModel
{
    public WelcomeViewModel(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Version = typeof(WelcomeViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
        ServerUrl = settings.ServerUrl;
    }

    public string Title => AppInfo.Name;

    public string Subtitle => "Десктоп-клиент · каркас приложения";

    public string Version { get; }

    public string ApiVersion => AppInfo.ApiVersion;

    public string ServerUrl { get; }
}
