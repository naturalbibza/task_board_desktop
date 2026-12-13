using System.Windows;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(ShellViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
