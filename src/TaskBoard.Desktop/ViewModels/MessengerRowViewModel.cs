using CommunityToolkit.Mvvm.ComponentModel;

namespace TaskBoard.Desktop.ViewModels;

public sealed record MessengerTypeOption(string Value, string Label);

public sealed partial class MessengerRowViewModel : ObservableObject
{
    public MessengerRowViewModel(string type, string value)
    {
        SelectedType = type;
        Value = value;
    }

    [ObservableProperty]
    private string selectedType;

    [ObservableProperty]
    private string value;
}
