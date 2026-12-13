using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core.Models;

namespace TaskBoard.Desktop.ViewModels;

public sealed record CardViewModel(
    string Id,
    string ColumnId,
    string Title,
    string? Description,
    double Position,
    string? EditorName)
{
    public bool HasEditor => !string.IsNullOrWhiteSpace(EditorName);
}

public sealed partial class ColumnViewModel : ObservableObject
{
    private readonly BoardViewModel _owner;

    public ColumnViewModel(ColumnDto column, BoardViewModel owner)
    {
        Id = column.Id;
        Position = column.Position;
        Title = column.Title;
        TitleDraft = column.Title;
        _owner = owner;
    }

    public string Id { get; }

    public double Position { get; }

    public ObservableCollection<CardViewModel> Cards { get; } = [];

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string titleDraft;

    [ObservableProperty]
    private bool isEditingTitle;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCardCommand))]
    private string newCardTitle = string.Empty;

    public bool CanAddCard => !string.IsNullOrWhiteSpace(NewCardTitle);

    [RelayCommand(CanExecute = nameof(CanAddCard))]
    private async Task AddCardAsync()
    {
        await _owner.AddCardAsync(this);
    }

    [RelayCommand]
    private void BeginRename()
    {
        TitleDraft = Title;
        IsEditingTitle = true;
    }

    [RelayCommand]
    private async Task CommitRenameAsync()
    {
        await _owner.RenameColumnAsync(this, TitleDraft);
        IsEditingTitle = false;
    }

    [RelayCommand]
    private void CancelRename()
    {
        TitleDraft = Title;
        IsEditingTitle = false;
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        await _owner.DeleteColumnAsync(this);
    }

    [RelayCommand]
    private async Task MoveLeftAsync()
    {
        await _owner.MoveColumnAsync(this, -1);
    }

    [RelayCommand]
    private async Task MoveRightAsync()
    {
        await _owner.MoveColumnAsync(this, 1);
    }

    [RelayCommand]
    private async Task SaveAsTemplateAsync()
    {
        await _owner.SaveColumnAsTemplateAsync(this);
    }
}
