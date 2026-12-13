namespace TaskBoard.Core.Settings;

/// <summary>
/// Настройки приложения. ServerUrl можно переопределить в appsettings.json рядом с exe
/// или переменной окружения TASKBOARD_SERVER_URL.
/// </summary>
public sealed class AppSettings
{
    public const string DefaultServerUrl = "https://bibza.ru";

    public string ServerUrl { get; set; } = DefaultServerUrl;

    public string Theme { get; set; } = "System";
}
