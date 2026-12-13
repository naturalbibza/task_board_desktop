namespace TaskBoard.Core.Settings;

/// <summary>Пути пользовательских данных. Всё portable-приложение пишет только в LocalAppData.</summary>
public static class AppPaths
{
    public static string RootDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskBoard");

    public static string LogsDirectory => Path.Combine(RootDirectory, "logs");

    public static string SettingsFile => Path.Combine(RootDirectory, "settings.json");

    public static string SessionFile => Path.Combine(RootDirectory, "session.dat");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
