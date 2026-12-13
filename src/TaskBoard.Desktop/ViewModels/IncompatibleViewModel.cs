using System.Windows;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core;

namespace TaskBoard.Desktop.ViewModels;

public sealed partial class IncompatibleViewModel
{
    public IncompatibleViewModel(string? apiVersion, string serverUrl)
    {
        ServerApiVersion = string.IsNullOrWhiteSpace(apiVersion) ? "неизвестна" : apiVersion;
        ServerUrl = serverUrl;
    }

    public string ExpectedVersion => AppInfo.ApiVersion;

    public string ServerApiVersion { get; }

    public string ServerUrl { get; }

    [RelayCommand]
    private static void Close() => Application.Current.Shutdown();
}
