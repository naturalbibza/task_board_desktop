using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Views;

public partial class ProfileView : UserControl
{
    public ProfileView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape &&
            DataContext is ProfileViewModel viewModel &&
            viewModel.BackCommand.CanExecute(null))
        {
            viewModel.BackCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void PageScroll_OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        var textBox = FindAncestor<TextBox>(source);
        var passwordBox = textBox is null ? FindAncestor<PasswordBox>(source) : null;
        if (textBox is null && passwordBox is null)
        {
            return;
        }

        if (textBox is { AcceptsReturn: true } &&
            FindVisualChild<ScrollViewer>(textBox) is { ScrollableHeight: > 0 })
        {
            return;
        }

        PageScroll.ScrollToVerticalOffset(PageScroll.VerticalOffset - e.Delta / 3.0);
        e.Handled = true;
    }

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T result)
            {
                return result;
            }

            node = node is Visual
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i += 1)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T result)
            {
                return result;
            }

            var nested = FindVisualChild<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel)
        {
            await viewModel.InitializeAsync();
        }
    }

    private void CurrentPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.CurrentPassword = box.Password;
        }
    }

    private void NewPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.NewPassword = box.Password;
        }
    }

    private void ConfirmPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.ConfirmPassword = box.Password;
        }
    }
}
