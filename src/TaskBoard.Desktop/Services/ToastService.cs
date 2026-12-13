using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TaskBoard.Desktop.Services;

public enum ToastKind
{
    Info,
    Success,
    Error,
}

public interface IToastService
{
    void Show(string message, ToastKind kind = ToastKind.Info);
}

public sealed class ToastItem(string message, ToastKind kind, DateTimeOffset createdAt)
{
    public string Message { get; } = message;

    public ToastKind Kind { get; } = kind;

    public string Glyph => Kind switch
    {
        ToastKind.Success => "✓",
        ToastKind.Error => "!",
        _ => "i",
    };

    public DateTimeOffset CreatedAt { get; } = createdAt;
}

/// <summary>Небольшие всплывающие уведомления в правом нижнем углу окна.</summary>
public sealed partial class ToastService : ObservableObject, IToastService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);
    private const int MaxVisible = 4;

    private readonly DispatcherTimer _timer;

    public ToastService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) => RemoveExpired();
        _timer.Start();
    }

    public ObservableCollection<ToastItem> Items { get; } = [];

    public void Show(string message, ToastKind kind = ToastKind.Info)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        Items.Add(new ToastItem(message.Trim(), kind, DateTimeOffset.UtcNow));
        while (Items.Count > MaxVisible)
        {
            Items.RemoveAt(0);
        }
    }

    public void Dismiss(ToastItem item) => Items.Remove(item);

    private void RemoveExpired()
    {
        var threshold = DateTimeOffset.UtcNow - Lifetime;
        for (var i = Items.Count - 1; i >= 0; i -= 1)
        {
            if (Items[i].CreatedAt < threshold)
            {
                Items.RemoveAt(i);
            }
        }
    }
}
