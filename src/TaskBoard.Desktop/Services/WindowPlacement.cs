using System.Windows;
using TaskBoard.Core.Settings;

namespace TaskBoard.Desktop.Services;

/// <summary>Сохраняет и восстанавливает размер/позицию окна, не уводя его за пределы экрана.</summary>
public static class WindowPlacement
{
    private const double MinVisible = 120;

    public static void Apply(Window window, UiPreferences preferences)
    {
        if (preferences.WindowWidth is > 0 and var width)
        {
            window.Width = width;
        }

        if (preferences.WindowHeight is > 0 and var height)
        {
            window.Height = height;
        }

        if (preferences.WindowLeft is { } left &&
            preferences.WindowTop is { } top &&
            IsVisibleOnScreen(new Rect(left, top, window.Width, window.Height)))
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = left;
            window.Top = top;
        }

        if (preferences.WindowMaximized)
        {
            window.WindowState = WindowState.Maximized;
        }
    }

    public static void Capture(Window window, UiPreferences preferences)
    {
        var bounds = window.WindowState == WindowState.Normal
            ? new Rect(window.Left, window.Top, window.Width, window.Height)
            : window.RestoreBounds;

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        preferences.WindowWidth = bounds.Width;
        preferences.WindowHeight = bounds.Height;
        preferences.WindowLeft = bounds.Left;
        preferences.WindowTop = bounds.Top;
        preferences.WindowMaximized = window.WindowState == WindowState.Maximized;
    }

    private static bool IsVisibleOnScreen(Rect window)
    {
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        var intersection = Rect.Intersect(window, virtualScreen);
        return !intersection.IsEmpty &&
               intersection.Width >= MinVisible &&
               intersection.Height >= MinVisible;
    }
}
