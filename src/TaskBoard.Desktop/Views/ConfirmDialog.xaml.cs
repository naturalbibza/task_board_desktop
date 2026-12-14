using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TaskBoard.Desktop.Views;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
    }

    public static bool Show(string title, string message, Window? owner)
    {
        var dialog = new ConfirmDialog(title, message);
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
        }

        return dialog.ShowDialog() == true;
    }

    private void Header_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            FindAncestor<Button>(source) is not null)
        {
            return;
        }

        DragMove();
    }

    private void Close_OnClick(object sender, RoutedEventArgs e) => Close();

    private void Confirm_OnClick(object sender, RoutedEventArgs e) => DialogResult = true;

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T result)
            {
                return result;
            }

            node = node is System.Windows.Media.Visual
                ? System.Windows.Media.VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }
}
