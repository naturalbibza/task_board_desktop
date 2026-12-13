using System.Windows;
using System.Windows.Controls;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Views;

public partial class ProfileView : UserControl
{
    public ProfileView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel)
        {
            await viewModel.InitializeAsync();
        }
    }

    private void CurrentPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.CurrentPassword = box.Password;
        }
    }

    private void NewPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.NewPassword = box.Password;
        }
    }

    private void ConfirmPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel viewModel && sender is PasswordBox box)
        {
            viewModel.ConfirmPassword = box.Password;
        }
    }
}
