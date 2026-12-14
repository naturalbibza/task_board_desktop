using System.Windows;
using TaskBoard.Desktop.Views;

namespace TaskBoard.Desktop.Services;

public interface IDialogService
{
    bool Confirm(string title, string message);
}

public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message)
        => ConfirmDialog.Show(title, message, Application.Current?.MainWindow);
}
