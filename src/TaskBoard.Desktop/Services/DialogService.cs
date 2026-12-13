using System.Windows;

namespace TaskBoard.Desktop.Services;

public interface IDialogService
{
    bool Confirm(string title, string message);
}

public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message)
        => MessageBox.Show(
               message,
               title,
               MessageBoxButton.YesNo,
               MessageBoxImage.Question,
               MessageBoxResult.No) == MessageBoxResult.Yes;
}
