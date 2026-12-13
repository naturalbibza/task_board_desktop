using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TaskBoard.DragSpike;

/// <summary>Модель карточки для spike. Placeholder — временная «тень» на месте будущего дропа.</summary>
public sealed class CardItem : INotifyPropertyChanged
{
    private bool _isPlaceholder;
    private bool _isDragging;

    public CardItem(string title, bool isPlaceholder = false)
    {
        Title = title;
        _isPlaceholder = isPlaceholder;
    }

    public string Title { get; }

    public bool IsPlaceholder
    {
        get => _isPlaceholder;
        set
        {
            if (_isPlaceholder == value) return;
            _isPlaceholder = value;
            OnPropertyChanged();
        }
    }

    public bool IsDragging
    {
        get => _isDragging;
        set
        {
            if (_isDragging == value) return;
            _isDragging = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class BoardColumn
{
    public BoardColumn(string title, params string[] cards)
    {
        Title = title;
        Cards = new ObservableCollection<CardItem>(cards.Select(c => new CardItem(c)));
    }

    public string Title { get; }
    public ObservableCollection<CardItem> Cards { get; }
}
