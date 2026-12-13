using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TaskBoard.Core.Models;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Views;

public partial class BoardsView : UserControl
{
    public BoardsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is BoardsViewModel viewModel)
        {
            await viewModel.LoadAsync();
        }
    }

    private void BoardCard_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        OpenBoard(sender);
    }

    private void BoardCard_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space) || sender != e.OriginalSource)
        {
            return;
        }

        OpenBoard(sender);
        e.Handled = true;
    }

    private void OpenBoard(object sender)
    {
        if (sender is FrameworkElement { DataContext: BoardDto board } &&
            DataContext is BoardsViewModel viewModel)
        {
            viewModel.OpenBoard(board);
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

            node = VisualTreeHelper.GetParent(node);
        }

        return null;
    }
}
