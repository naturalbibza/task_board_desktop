using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TaskBoard.Core;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Logging;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop;

public partial class App : Application
{
    private IHost? _host;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private ILogger<App>? Logger => _host?.Services.GetService<ILogger<App>>();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            AppPaths.EnsureCreated();

            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
            {
                Args = e.Args,
                ContentRootPath = AppContext.BaseDirectory,
            });

            var settings = new AppSettings();
            builder.Configuration.GetSection("App").Bind(settings);
            var serverOverride = builder.Configuration["TASKBOARD_SERVER_URL"];
            if (!string.IsNullOrWhiteSpace(serverOverride))
            {
                settings.ServerUrl = serverOverride;
            }

            builder.Services.AddSingleton(settings);
            builder.Services.AddSingleton<INavigationService, NavigationService>();
            builder.Services.AddSingleton<WelcomeViewModel>();
            builder.Services.AddSingleton<ShellViewModel>();
            builder.Services.AddSingleton<MainWindow>();

            builder.Logging.ClearProviders();
            builder.Logging.SetMinimumLevel(LogLevel.Information);
            builder.Logging.AddProvider(new FileLoggerProvider(AppPaths.LogsDirectory));

            _host = builder.Build();
            await _host.StartAsync();

            Logger?.LogInformation(
                "Запуск {App} {Version}; сервер: {ServerUrl}; API: {ApiVersion}",
                AppInfo.Name,
                typeof(App).Assembly.GetName().Version,
                settings.ServerUrl,
                AppInfo.ApiVersion);

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            Logger?.LogCritical(ex, "Не удалось запустить приложение");
            MessageBox.Show(
                "Не удалось запустить Task Board.\n\n" + ex.Message,
                AppInfo.Name,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_host is not null)
        {
            Logger?.LogInformation("Завершение приложения");
            try
            {
                await _host.StopAsync(TimeSpan.FromSeconds(3));
            }
            finally
            {
                _host.Dispose();
                _host = null;
            }
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Logger?.LogError(e.Exception, "Необработанная ошибка UI");
        MessageBox.Show(
            "Произошла непредвиденная ошибка.\n\n" + e.Exception.Message,
            AppInfo.Name,
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Logger?.LogError(e.Exception, "Необработанная ошибка фоновой задачи");
        e.SetObserved();
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Logger?.LogCritical(e.ExceptionObject as Exception, "Необработанная ошибка приложения");
    }
}
