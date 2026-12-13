using System.Windows;
using System.Windows.Controls;
using TaskBoard.Desktop.Services;

namespace TaskBoard.Desktop.Views;

public partial class ToastHost : UserControl
{
    public ToastHost()
    {
        InitializeComponent();
    }

    private void Dismiss_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ToastItem item } &&
            DataContext is ToastService service)
        {
            service.Dismiss(item);
        }
    }
}
