using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace TaskBoard.DragSpike;

/// <summary>
/// Прототип drag-n-drop для десктопа: карточка следует за курсором,
/// в целевой колонке показывается пунктирная «тень» на месте будущего дропа.
/// Данные не сохраняются — это spike, чтобы проверить подход в WPF.
/// </summary>
public partial class MainWindow : Window
{
    private readonly BoardColumn[] _columns;

    private CardItem? _dragged;
    private ObservableCollection<CardItem>? _draggedCards;
    private FrameworkElement? _draggedElement;
    private int _draggedIndex = -1;
    private bool _isRemoved;
    private Point _startPoint;
    private bool _isDragging;

    private Border? _ghost;
    private CardItem? _placeholder;
    private ItemsControl? _placeholderHost;
    private int _targetIndex = -1;

    public MainWindow()
    {
        InitializeComponent();

        _columns =
        [
            new BoardColumn(
                "To Do",
                "Согласовать макет доски",
                "Проверить роли участников",
                "Настроить шаблоны колонок"),
            new BoardColumn(
                "In Progress",
                "Подключить SMTP",
                "Проверить мобильную вёрстку"),
            new BoardColumn(
                "Done",
                "Деплой на bibza.ru"),
        ];

        Col0.ItemsSource = _columns[0].Cards;
        Col1.ItemsSource = _columns[1].Cards;
        Col2.ItemsSource = _columns[2].Cards;

        PreviewMouseMove += OnPreviewMouseMove;
        PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
    }

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element ||
            element.DataContext is not CardItem card ||
            card.IsPlaceholder)
        {
            return;
        }

        _dragged = card;
        _draggedElement = element;
        _draggedCards = _columns.FirstOrDefault(c => c.Cards.Contains(card))?.Cards;
        if (_draggedCards is null) return;

        _startPoint = e.GetPosition(this);
        card.IsDragging = true;
        _isDragging = false;
        e.Handled = true;
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragged is null) return;

        var position = e.GetPosition(this);
        if (!_isDragging)
        {
            if (Math.Abs(position.X - _startPoint.X) < 5 &&
                Math.Abs(position.Y - _startPoint.Y) < 5)
            {
                return;
            }

            _isDragging = true;

            // Убираем исходную карточку из коллекции: иначе в колонке остаётся её слот,
            // и placeholder выглядит как «лишняя» карточка. Теперь виден только target-слот.
            var width = _draggedElement?.ActualWidth ?? 260;
            _draggedIndex = _draggedCards!.IndexOf(_dragged!);
            if (_draggedIndex >= 0)
            {
                _draggedCards.RemoveAt(_draggedIndex);
                _isRemoved = true;
            }

            CreateGhost(width);
            Mouse.Capture(this);
        }

        MoveGhost(position);
        UpdatePlaceholder(position);
    }

    private void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragged is null) return;

        if (_isDragging)
        {
            FinishDrop();
        }
        else
        {
            ResetDrag();
        }
    }

    private void CreateGhost(double width)
    {
        if (_dragged is null) return;

        _ghost = new Border
        {
            Width = width,
            Padding = new Thickness(10),
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0xE7, 0xEB)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Opacity = 0.95,
            Child = new TextBlock
            {
                Text = _dragged.Title,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(0x11, 0x18, 0x27)),
            },
            Effect = new DropShadowEffect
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
        if (_ghost is null) return;
        Canvas.SetLeft(_ghost, position.X - _ghost.Width / 2);
        Canvas.SetTop(_ghost, position.Y - 18);
    }

    private void UpdatePlaceholder(Point position)
    {
        if (_dragged is null) return;

        var target = FindTargetColumn(position);
        if (target is null)
        {
            RemovePlaceholder();
            return;
        }

        var index = ComputeInsertIndex(target, position);
        if (index < 0)
        {
            RemovePlaceholder();
            return;
        }

        if (ReferenceEquals(target, _placeholderHost) && index == _targetIndex)
        {
            return;
        }

        RemovePlaceholder();

        if (target.ItemsSource is not ObservableCollection<CardItem> cards) return;
        _placeholder = new CardItem(string.Empty, isPlaceholder: true);
        cards.Insert(Math.Clamp(index, 0, cards.Count), _placeholder);
        _placeholderHost = target;
        _targetIndex = index;
    }

    private ItemsControl? FindTargetColumn(Point position)
    {
        var hit = InputHitTest(position) as DependencyObject;
        while (hit is not null)
        {
            if (hit is Border { Tag: ItemsControl target })
            {
                return target;
            }
            hit = VisualTreeHelper.GetParent(hit);
        }
        return null;
    }

    private int ComputeInsertIndex(ItemsControl target, Point position)
    {
        if (target.ItemsSource is not ObservableCollection<CardItem> cards) return -1;

        var index = 0;
        for (var i = 0; i < cards.Count; i += 1)
        {
            if (cards[i].IsPlaceholder) continue;
            if (target.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container) continue;

            var top = container.TranslatePoint(new Point(0, 0), this).Y;
            if (position.Y < top + container.ActualHeight / 2)
            {
                return index;
            }
            index += 1;
        }
        return index;
    }

    private void FinishDrop()
    {
        var target = _placeholderHost;
        var index = _targetIndex;
        var dragged = _dragged;
        var source = _draggedCards;
        var originalIndex = _draggedIndex;
        var removed = _isRemoved;

        RemovePlaceholder();

        if (dragged is not null)
        {
            if (target?.ItemsSource is ObservableCollection<CardItem> targetCards)
            {
                targetCards.Insert(Math.Clamp(index, 0, targetCards.Count), dragged);
            }
            else if (removed && source is not null)
            {
                // Бросили вне колонок — возвращаем карточку на прежнее место.
                source.Insert(Math.Clamp(originalIndex, 0, source.Count), dragged);
            }
        }

        ResetDragVisuals();
    }

    private void RemovePlaceholder()
    {
        if (_placeholder is not null &&
            _placeholderHost?.ItemsSource is ObservableCollection<CardItem> cards)
        {
            cards.Remove(_placeholder);
        }
        _placeholder = null;
        _placeholderHost = null;
        _targetIndex = -1;
    }

    private void ResetDrag()
    {
        if (_isRemoved && _dragged is not null && _draggedCards is not null)
        {
            // Отмена: возвращаем карточку на исходное место.
            _draggedCards.Insert(Math.Clamp(_draggedIndex, 0, _draggedCards.Count), _dragged);
            _isRemoved = false;
        }

        RemovePlaceholder();
        ResetDragVisuals();
    }

    private void ResetDragVisuals()
    {
        if (_dragged is not null) _dragged.IsDragging = false;
        _dragged = null;
        _draggedCards = null;
        _draggedElement = null;
        _draggedIndex = -1;
        _isRemoved = false;
        _isDragging = false;

        if (_ghost is not null)
        {
            DragLayer.Children.Remove(_ghost);
            _ghost = null;
        }

        Mouse.Capture(null);
    }
}
