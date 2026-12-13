using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace TaskBoard.Desktop.Converters;

/// <summary>Показывает элемент, когда bool-значение равно false (для режимов редактирования).</summary>
public sealed class InverseBooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
