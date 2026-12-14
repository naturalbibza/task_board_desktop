using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Views;

public partial class BoardView : UserControl
{
    private CardViewModel? _dragCard;
    private FrameworkElement? _dragSource;
    private Point _dragStart;
    private bool _isDragging;
    private Border? _ghost;
    private Rectangle? _dropIndicator;
    private ColumnViewModel? _dropColumn;
    private int _dropIndex = -1;
    private ColumnViewModel? _dragColumn;
    private FrameworkElement? _dragColumnElement;
    private Point _columnDragStart;
    private bool _isColumnDragging;
    private Border? _columnGhost;
    private Rectangle? _columnIndicator;
    private int _columnInsertIndex = -1;
    private BoardViewModel? _viewModel;
    private FrameworkElement? _lastCardElement;

    public BoardView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        PreviewMouseMove += OnPreviewMouseMove;
        PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is BoardViewModel viewModel)
        {
            _viewModel = viewModel;
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
            await viewModel.InitializeAsync();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        CleanupColumnDrag();
        CleanupDrag();

        if (_viewModel is null)
        {
            return;
        }

        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        var viewModel = _viewModel;
        _viewModel = null;
        _ = viewModel.DisposeAsync();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not BoardViewModel viewModel)
        {
            return;
        }

        if (e.PropertyName == nameof(BoardViewModel.IsCardDialogOpen))
        {
            if (viewModel.IsCardDialogOpen)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    CardTitleBox.Focus();
                    CardTitleBox.SelectAll();
                });
            }
            else if (_lastCardElement is { IsVisible: true } element)
            {
                Dispatcher.BeginInvoke(() => element.Focus());
            }
        }
        else if (e.PropertyName == nameof(BoardViewModel.IsMembersDialogOpen))
        {
            if (viewModel.IsMembersDialogOpen)
            {
                Dispatcher.BeginInvoke(() => FocusFirst(MembersDialogHost));
            }
            else
            {
                Dispatcher.BeginInvoke(() => MembersButton.Focus());
            }
        }
    }

    private static bool FocusFirst(DependencyObject root)
    {
        foreach (var control in FindVisualChildren<Control>(root))
        {
            if (control.Focusable && control.IsVisible && control.IsEnabled && control.Focus())
            {
                return true;
            }
        }

        return false;
    }

    private void BoardTitleBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not BoardViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            viewModel.SaveBoardTitleCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.CancelRenameBoardCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void BoardTitleBox_OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (DataContext is BoardViewModel { IsEditingBoardTitle: true } viewModel)
        {
            viewModel.SaveBoardTitleCommand.Execute(null);
        }
    }

    private void BoardTitleBox_OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox { IsVisible: true } box)
        {
            box.Focus();
            box.SelectAll();
        }
    }

    private void ColumnTitleBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ColumnViewModel column })
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            column.CommitRenameCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            column.CancelRenameCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void ColumnTitleBox_OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ColumnViewModel { IsEditingTitle: true } column })
        {
            column.CommitRenameCommand.Execute(null);
        }
    }

    private void ColumnTitleBox_OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox { IsVisible: true } box)
        {
            box.Focus();
            box.SelectAll();
        }
    }

    private void ColumnTitle_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (FindAncestor<TextBox>(source) is not null ||
            FindAncestor<Menu>(source) is not null ||
            sender is not FrameworkElement { DataContext: ColumnViewModel column } element ||
            DataContext is not BoardViewModel viewModel ||
            !viewModel.CanEditContent)
        {
            return;
        }

        _dragColumn = column;
        _dragColumnElement = element;
        _columnDragStart = e.GetPosition(this);
        _isColumnDragging = false;
        e.Handled = true;
    }

    private void Card_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement source ||
            source.DataContext is not CardViewModel card ||
            DataContext is not BoardViewModel viewModel ||
            !viewModel.CanEditContent)
        {
            return;
        }

        _dragCard = card;
        _dragSource = source;
        _dragStart = e.GetPosition(this);
        _isDragging = false;
    }

    private void Card_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: CardViewModel card } element ||
            DataContext is not BoardViewModel viewModel)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
            case Key.Space:
                _lastCardElement = element;
                viewModel.OpenCard(card);
                e.Handled = true;
                break;
            case Key.Up:
                FocusSiblingCard(element, -1);
                e.Handled = true;
                break;
            case Key.Down:
                FocusSiblingCard(element, 1);
                e.Handled = true;
                break;
            case Key.Left:
                FocusAdjacentColumn(element, -1);
                e.Handled = true;
                break;
            case Key.Right:
                FocusAdjacentColumn(element, 1);
                e.Handled = true;
                break;
        }
    }

    private void Column_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not ColumnViewModel)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                var input = FindVisualChildren<TextBox>(element)
                    .FirstOrDefault(tb => System.Windows.Automation.AutomationProperties.GetName(tb) == "Новая карточка");
                if (input is not null)
                {
                    input.Focus();
                    e.Handled = true;
                }
                break;
            case Key.Left:
                FocusAdjacentColumn(element, -1);
                e.Handled = true;
                break;
            case Key.Right:
                FocusAdjacentColumn(element, 1);
                e.Handled = true;
                break;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not BoardViewModel viewModel)
        {
            return;
        }

        if (e.Key == Key.Escape && _dragColumn is not null)
        {
            CleanupColumnDrag();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F5)
        {
            viewModel.RetryCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Escape)
        {
            return;
        }

        if (viewModel.IsCardDialogOpen)
        {
            viewModel.CloseCardCommand.Execute(null);
            e.Handled = true;
        }
        else if (viewModel.IsEditingBoardTitle)
        {
            viewModel.CancelRenameBoardCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void FocusSiblingCard(FrameworkElement current, int delta)
    {
        var columnElement = FindAncestorWithTag<ColumnViewModel>(current);
        if (columnElement is null)
        {
            return;
        }

        var cards = FindVisualChildren<FrameworkElement>(columnElement)
            .Where(e => e.Tag is CardViewModel)
            .OrderBy(e => e.TransformToAncestor(this).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)).Y)
            .ToList();

        var index = cards.IndexOf(current);
        if (index < 0)
        {
            return;
        }

        var target = Math.Clamp(index + delta, 0, cards.Count - 1);
        cards[target].Focus();
    }

    private void FocusAdjacentColumn(FrameworkElement current, int delta)
    {
        var currentColumn = FindAncestorWithTag<ColumnViewModel>(current) ?? current;

        var columns = FindVisualChildren<FrameworkElement>(this)
            .Where(e => e.Tag is ColumnViewModel)
            .OrderBy(e => e.TransformToAncestor(this).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)).X)
            .ToList();

        var index = columns.IndexOf(currentColumn);
        if (index < 0)
        {
            return;
        }

        var targetIndex = Math.Clamp(index + delta, 0, columns.Count - 1);
        var target = columns[targetIndex];
        var firstCard = FindVisualChildren<FrameworkElement>(target)
            .Where(e => e.Tag is CardViewModel)
            .OrderBy(e => e.TransformToAncestor(this).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)).Y)
            .FirstOrDefault();

        (firstCard ?? target).Focus();
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragColumn is not null)
        {
            OnColumnDragMove(e);
            return;
        }

        if (_dragCard is null)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            CleanupDrag();
            return;
        }

        var position = e.GetPosition(this);
        if (!_isDragging)
        {
            if (Math.Abs(position.X - _dragStart.X) < 6 &&
                Math.Abs(position.Y - _dragStart.Y) < 6)
            {
                return;
            }

            _isDragging = true;
            if (DataContext is BoardViewModel viewModel)
            {
                viewModel.IsCardDragging = true;
            }

            if (_dragSource is not null)
            {
                _dragSource.Opacity = 0.35;
            }

            CreateGhost();
            Mouse.Capture(this);
        }

        MoveGhost(position);
        UpdateDropTarget(position);
    }

    private void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragColumn is not null)
        {
            FinishColumnDrag();
            return;
        }

        if (_dragCard is null)
        {
            return;
        }

        var card = _dragCard;
        var source = _dragSource;
        var dropped = _isDragging;
        var target = _dropColumn;
        var index = _dropIndex;

        CleanupDrag();

        if (DataContext is not BoardViewModel viewModel)
        {
            return;
        }

        if (!dropped)
        {
            _lastCardElement = source;
            viewModel.OpenCard(card);
            return;
        }

        if (target is null || index < 0)
        {
            return;
        }

        var cards = target.Cards.Where(c => c.Id != card.Id).OrderBy(c => c.Position).ToList();
        var insertIndex = Math.Clamp(index, 0, cards.Count);
        var beforeId = insertIndex < cards.Count ? cards[insertIndex].Id : null;
        var afterId = insertIndex > 0 ? cards[insertIndex - 1].Id : null;
        viewModel.MoveCard(card.Id, target.Id, beforeId, afterId);
    }

    private void OnColumnDragMove(MouseEventArgs e)
    {
        if (_dragColumn is null)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            CleanupColumnDrag();
            return;
        }

        var position = e.GetPosition(this);
        if (!_isColumnDragging)
        {
            if (Math.Abs(position.X - _columnDragStart.X) < 8 &&
                Math.Abs(position.Y - _columnDragStart.Y) < 8)
            {
                return;
            }

            _isColumnDragging = true;
            if (_dragColumnElement is not null)
            {
                _dragColumnElement.Opacity = 0.4;
            }

            CreateColumnGhost();
            Mouse.Capture(this);
        }

        MoveColumnGhost(position);
        UpdateColumnDropTarget(position);
    }

    private void FinishColumnDrag()
    {
        var column = _dragColumn;
        var dropped = _isColumnDragging;
        var insertIndex = _columnInsertIndex;

        CleanupColumnDrag();

        if (!dropped || insertIndex < 0 || column is null ||
            DataContext is not BoardViewModel viewModel)
        {
            return;
        }

        _ = viewModel.MoveColumnToAsync(column, insertIndex);
    }

    private void CreateColumnGhost()
    {
        if (_dragColumn is null)
        {
            return;
        }

        _columnGhost = new Border
        {
            Width = 220,
            Padding = new Thickness(12, 8, 12, 8),
            Background = ThemeBrush("Surface", Colors.White),
            BorderBrush = ThemeBrush("Primary", Color.FromRgb(0x25, 0x63, 0xEB)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Opacity = 0.95,
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = _dragColumn.Title,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = ThemeBrush("Foreground", Color.FromRgb(0x11, 0x18, 0x27)),
            },
        };

        DragLayer.Children.Add(_columnGhost);
    }

    private void MoveColumnGhost(Point position)
    {
        if (_columnGhost is null)
        {
            return;
        }

        Canvas.SetLeft(_columnGhost, position.X - 110);
        Canvas.SetTop(_columnGhost, position.Y - 16);
    }

    private void UpdateColumnDropTarget(Point position)
    {
        if (_dragColumn is null)
        {
            return;
        }

        var columns = FindVisualChildren<FrameworkElement>(this)
            .Where(e => e.Tag is ColumnViewModel column && column.Id != _dragColumn.Id)
            .Select(e => new
            {
                Bounds = e.TransformToAncestor(this)
                    .TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)),
            })
            .Where(x => x.Bounds.Width > 0)
            .OrderBy(x => x.Bounds.X)
            .ToList();

        var insertIndex = columns.Count;
        for (var i = 0; i < columns.Count; i += 1)
        {
            var bounds = columns[i].Bounds;
            if (position.X < bounds.X + bounds.Width / 2)
            {
                insertIndex = i;
                break;
            }
        }

        _columnInsertIndex = insertIndex;

        double x;
        if (columns.Count == 0)
        {
            x = position.X;
        }
        else if (insertIndex < columns.Count)
        {
            x = columns[insertIndex].Bounds.X - 8;
        }
        else
        {
            x = columns[^1].Bounds.Right + 4;
        }

        var top = columns.Count > 0 ? columns.Min(c => c.Bounds.Top) : position.Y;
        var height = columns.Count > 0
            ? Math.Max(120, columns.Max(c => c.Bounds.Bottom) - top)
            : 320;

        if (_columnIndicator is null)
        {
            _columnIndicator = new Rectangle
            {
                Width = 3,
                Fill = ThemeBrush("Primary", Color.FromRgb(0x25, 0x63, 0xEB)),
                RadiusX = 1.5,
                RadiusY = 1.5,
                IsHitTestVisible = false,
            };
            DragLayer.Children.Add(_columnIndicator);
        }

        _columnIndicator.Height = height;
        Canvas.SetLeft(_columnIndicator, x);
        Canvas.SetTop(_columnIndicator, top);
        _columnIndicator.Visibility = Visibility.Visible;
    }

    private void CleanupColumnDrag()
    {
        if (_dragColumnElement is not null)
        {
            _dragColumnElement.Opacity = 1;
        }

        _dragColumn = null;
        _dragColumnElement = null;
        _isColumnDragging = false;
        _columnInsertIndex = -1;

        if (_columnGhost is not null)
        {
            DragLayer.Children.Remove(_columnGhost);
            _columnGhost = null;
        }

        if (_columnIndicator is not null)
        {
            DragLayer.Children.Remove(_columnIndicator);
            _columnIndicator = null;
        }

        Mouse.Capture(null);
    }

    private void CreateGhost()
    {
        if (_dragCard is null)
        {
            return;
        }

        _ghost = new Border
        {
            Width = _dragSource?.ActualWidth ?? 250,
            Padding = new Thickness(10),
            Background = ThemeBrush("Surface", Colors.White),
            BorderBrush = ThemeBrush("Border", Color.FromRgb(0xE5, 0xE7, 0xEB)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Opacity = 0.96,
            Child = new TextBlock
            {
                Text = _dragCard.Title,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeBrush("Foreground", Color.FromRgb(0x11, 0x18, 0x27)),
            },
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 4,
                Opacity = 0.25,
            },
        };

        DragLayer.Children.Add(_ghost);
    }

    private void MoveGhost(Point position)
    {
        if (_ghost is null)
        {
            return;
        }

        Canvas.SetLeft(_ghost, position.X - _ghost.Width / 2);
        Canvas.SetTop(_ghost, position.Y - 18);
    }

    private void UpdateDropTarget(Point position)
    {
        var hit = InputHitTest(position) as DependencyObject;
        if (hit is null || !HasAncestorTag(hit, "cards"))
        {
            HideDropIndicator();
            return;
        }

        var columnElement = FindAncestorWithTag<ColumnViewModel>(hit);
        if (columnElement is null)
        {
            HideDropIndicator();
            return;
        }

        var column = columnElement.Tag as ColumnViewModel;
        if (column is null)
        {
            HideDropIndicator();
            return;
        }

        var cardElements = FindVisualChildren<FrameworkElement>(columnElement)
            .Where(e => e.Tag is CardViewModel card && card.Id != _dragCard?.Id)
            .Select(e => new
            {
                Element = e,
                Card = (CardViewModel)e.Tag,
                Bounds = e.TransformToAncestor(this).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight)),
            })
            .OrderBy(x => x.Bounds.Y)
            .ToList();

        var index = cardElements.Count;
        for (var i = 0; i < cardElements.Count; i += 1)
        {
            var bounds = cardElements[i].Bounds;
            if (position.Y < bounds.Y + bounds.Height / 2)
            {
                index = i;
                break;
            }
        }

        var columnBounds = columnElement.TransformToAncestor(this)
            .TransformBounds(new Rect(0, 0, columnElement.ActualWidth, columnElement.ActualHeight));

        var x = columnBounds.X + 8;
        var width = Math.Max(60, columnBounds.Width - 16);
        double y;
        if (index < cardElements.Count)
        {
            y = cardElements[index].Bounds.Y - 4;
        }
        else if (cardElements.Count > 0)
        {
            y = cardElements[^1].Bounds.Bottom + 4;
        }
        else
        {
            y = columnBounds.Y + 44;
        }

        _dropColumn = column;
        _dropIndex = index;

        if (_dropIndicator is null)
        {
            _dropIndicator = new Rectangle
            {
                Height = 44,
                Stroke = ThemeBrush("MutedForeground", Color.FromRgb(0x9C, 0xA3, 0xAF)),
                StrokeThickness = 2,
                StrokeDashArray = new DoubleCollection { 4, 3 },
                RadiusX = 8,
                RadiusY = 8,
                IsHitTestVisible = false,
            };
            DragLayer.Children.Add(_dropIndicator);
        }

        _dropIndicator.Width = width;
        Canvas.SetLeft(_dropIndicator, x);
        Canvas.SetTop(_dropIndicator, y);
        _dropIndicator.Visibility = Visibility.Visible;
    }

    private void HideDropIndicator()
    {
        _dropColumn = null;
        _dropIndex = -1;
        if (_dropIndicator is not null)
        {
            _dropIndicator.Visibility = Visibility.Collapsed;
        }
    }

    private void CleanupDrag()
    {
        if (_dragSource is not null)
        {
            _dragSource.Opacity = 1;
        }

        if (DataContext is BoardViewModel viewModel)
        {
            viewModel.IsCardDragging = false;
        }

        _dragCard = null;
        _dragSource = null;
        _isDragging = false;
        _dropColumn = null;
        _dropIndex = -1;

        if (_ghost is not null)
        {
            DragLayer.Children.Remove(_ghost);
            _ghost = null;
        }

        if (_dropIndicator is not null)
        {
            DragLayer.Children.Remove(_dropIndicator);
            _dropIndicator = null;
        }

        Mouse.Capture(null);
    }

    private static Brush ThemeBrush(string key, Color fallback)
        => Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);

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

    private static bool HasAncestorTag(DependencyObject? node, string tag)
    {
        while (node is not null)
        {
            if (node is FrameworkElement { Tag: string value } && value == tag)
            {
                return true;
            }

            node = node is Visual
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return false;
    }

    private static FrameworkElement? FindAncestorWithTag<T>(DependencyObject? node) where T : class
    {
        while (node is not null)
        {
            if (node is FrameworkElement { Tag: T } element)
            {
                return element;
            }

            node = node is Visual
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i += 1)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T result)
            {
                yield return result;
            }

            foreach (var nested in FindVisualChildren<T>(child))
            {
                yield return nested;
            }
        }
    }
}
