using System.Globalization;
using System.Windows.Data;
using TaskBoard.Core.Models;

namespace TaskBoard.Desktop.Converters;

public sealed class BoardRoleToLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is BoardRole role
            ? role switch
            {
                BoardRole.OWNER => "владелец",
                BoardRole.ADMIN => "администратор",
                BoardRole.EDITOR => "редактор",
                BoardRole.VIEWER => "наблюдатель",
                _ => string.Empty,
            }
            : string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
