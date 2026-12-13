namespace TaskBoard.Desktop.Navigation;

/// <summary>Навигация между экранами внутри одного окна.</summary>
public interface INavigationService
{
    object? CurrentViewModel { get; }

    event EventHandler? CurrentChanged;

    void Navigate(object viewModel);
}

public sealed class NavigationService : INavigationService
{
    public object? CurrentViewModel { get; private set; }

    public event EventHandler? CurrentChanged;

    public void Navigate(object viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        CurrentViewModel = viewModel;
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }
}
