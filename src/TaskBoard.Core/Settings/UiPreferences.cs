namespace TaskBoard.Core.Settings;

/// <summary>Допустимые режимы темы. Хранится в настройках строкой для совместимости.</summary>
public static class ThemeModes
{
    public const string System = "System";
    public const string Light = "Light";
    public const string Dark = "Dark";

    public static string Normalize(string? value) => value switch
    {
        Light => Light,
        Dark => Dark,
        _ => System,
    };
}

/// <summary>
/// Пользовательские настройки, которые переживают перезапуск: тема и геометрия окна.
/// </summary>
public sealed class UiPreferences
{
    public string Theme { get; set; } = ThemeModes.System;

    public double? WindowWidth { get; set; }

    public double? WindowHeight { get; set; }

    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    public bool WindowMaximized { get; set; }
}
