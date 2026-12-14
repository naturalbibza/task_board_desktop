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
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not BoardsViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Escape && !string.IsNullOrWhiteSpace(viewModel.SearchText))
        {
            viewModel.SearchText = string.Empty;
            e.Handled = true;
        }
        else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
        {
            NewBoardBox.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.F5)
        {
            viewModel.RefreshCommand.Execute(null);
            e.Handled = true;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is BoardsViewModel viewModel)
        {
            await viewModel.LoadAsync();
            NewBoardBox.Focus();
        }
    }

    private void TemplateButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not BoardsViewModel viewModel)
        {
            return;
        }

        var dialog = new BoardTemplateDialog(viewModel.BoardTemplates)
        {
            Owner = Window.GetWindow(this),
        };

        if (dialog.ShowDialog() == true && dialog.SelectedTemplate is { } template)
        {
            viewModel.CreateFromTemplateCommand.Execute(template);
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
