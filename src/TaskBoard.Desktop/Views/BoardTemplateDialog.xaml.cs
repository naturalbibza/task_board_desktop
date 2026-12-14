using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TaskBoard.Core.Models;

namespace TaskBoard.Desktop.Views;

public partial class BoardTemplateDialog : Window
{
    public BoardTemplateDialog(IEnumerable<BoardTemplateDto> templates)
    {
        InitializeComponent();
        TemplatesList.ItemsSource = templates;
        if (TemplatesList.Items.Count > 0)
        {
            TemplatesList.SelectedIndex = 0;
        }
    }

    public BoardTemplateDto? SelectedTemplate => TemplatesList.SelectedItem as BoardTemplateDto;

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

    private void Create_OnClick(object sender, RoutedEventArgs e)
    {
        if (SelectedTemplate is null)
        {
            return;
        }

        DialogResult = true;
    }

    private void TemplatesList_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SelectedTemplate is not null)
        {
            DialogResult = true;
        }
    }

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
