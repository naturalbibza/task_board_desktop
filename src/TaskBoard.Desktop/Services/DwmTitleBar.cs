using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TaskBoard.Desktop.Services;

/// <summary>Красит системный заголовок окна под текущую тему (Windows 10/11).</summary>
public static class DwmTitleBar
{
    public static void Apply(Window window)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var dark = IsDarkTheme();
        var value = dark ? 1 : 0;
        var result = DwmSetWindowAttribute(handle, 20, ref value, sizeof(int));
        if (result != 0)
        {
            // Windows 10 1809–1909 используют атрибут 19.
            DwmSetWindowAttribute(handle, 19, ref value, sizeof(int));
        }

        // Windows 11: явные цвета заголовка, чтобы не было белой вспышки.
        if (TryGetThemeColor("AppBackground", out var background) &&
            TryGetThemeColor("Foreground", out var foreground))
        {
            var caption = ToColorRef(background);
            var text = ToColorRef(foreground);
            if (DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int)) == 0)
            {
                DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
            }
        }
    }

    private static bool TryGetThemeColor(string key, out Color color)
    {
        if (Application.Current?.TryFindResource(key) is SolidColorBrush brush)
        {
            color = brush.Color;
            return true;
        }

        color = default;
        return false;
    }

    private static int ToColorRef(Color color)
        => color.R | (color.G << 8) | (color.B << 16);

    private static bool IsDarkTheme()
    {
        if (Application.Current?.TryFindResource("AppBackground") is SolidColorBrush brush)
        {
            var color = brush.Color;
            var luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            return luminance < 128;
        }

        return false;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
