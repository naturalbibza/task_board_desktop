using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TaskBoard.Core;
using TaskBoard.Core.Api;
using TaskBoard.Core.Session;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Logging;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.State;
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
            builder.Services.AddSingleton<UiPreferencesStore>();
            builder.Services.AddSingleton<ThemeService>();
            builder.Services.AddSingleton<ToastService>();
            builder.Services.AddSingleton<IToastService>(sp => sp.GetRequiredService<ToastService>());
            builder.Services.AddSingleton<AboutViewModel>();
            builder.Services.AddSingleton<IAboutService>(sp => sp.GetRequiredService<AboutViewModel>());
            builder.Services.AddSingleton<CookieContainer>();
            builder.Services.AddSingleton(sp =>
            {
                var cookies = sp.GetRequiredService<CookieContainer>();
                var handler = new HttpClientHandler
                {
                    CookieContainer = cookies,
                    UseCookies = true,
                };
                return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            });
            builder.Services.AddSingleton(sp => new TaskBoardApiClient(
                sp.GetRequiredService<HttpClient>(),
                new Uri(settings.ServerUrl),
                sp.GetRequiredService<CookieContainer>()));
            builder.Services.AddSingleton<ISessionStore>(_ => new DpapiSessionStore());
            builder.Services.AddSingleton<SessionService>();
            builder.Services.AddSingleton<CurrentUserState>();
            builder.Services.AddSingleton<ViewModelFactory>();
            builder.Services.AddSingleton<IDialogService, DialogService>();
            builder.Services.AddSingleton<IClipboardService, ClipboardService>();
            builder.Services.AddTransient<LoginViewModel>();
            builder.Services.AddTransient<RegisterViewModel>();
            builder.Services.AddTransient<BoardsViewModel>();
            builder.Services.AddTransient<ProfileViewModel>();
            builder.Services.AddSingleton<INavigationService, NavigationService>();
            builder.Services.AddSingleton<WelcomeViewModel>();
            builder.Services.AddSingleton<ShellViewModel>();
            builder.Services.AddSingleton<MainWindow>();

            builder.Logging.ClearProviders();
            builder.Logging.SetMinimumLevel(LogLevel.Information);
            builder.Logging.AddProvider(new FileLoggerProvider(AppPaths.LogsDirectory));

            _host = builder.Build();
            await _host.StartAsync();

            _host.Services.GetRequiredService<ThemeService>().Initialize();
            _host.Services.GetRequiredService<TaskBoardApiClient>().Unauthorized += OnApiUnauthorized;

            Logger?.LogInformation(
                "Запуск {App} {Version}; сервер: {ServerUrl}; API: {ApiVersion}",
                AppInfo.Name,
                typeof(App).Assembly.GetName().Version,
                settings.ServerUrl,
                AppInfo.ApiVersion);

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();

            await InitializeAsync(_host.Services);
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

    /// <summary>
    /// После показа окна: проверяем версию API, затем восстанавливаем сессию
    /// и ведём на список досок или на вход.
    /// </summary>
    private async Task InitializeAsync(IServiceProvider services)
    {
        var api = services.GetRequiredService<TaskBoardApiClient>();
        var navigation = services.GetRequiredService<INavigationService>();
        var currentUser = services.GetRequiredService<CurrentUserState>();
        var factory = services.GetRequiredService<ViewModelFactory>();
        var session = services.GetRequiredService<SessionService>();

        try
        {
            var health = await api.GetHealthAsync();
            currentUser.EmailVerificationRequired = health.EmailVerificationRequired;

            if (!ApiVersionPolicy.IsCompatible(health.ApiVersion))
            {
                Logger?.LogWarning("Несовместимая версия API: {ApiVersion}", health.ApiVersion);
                navigation.Navigate(factory.CreateIncompatible(health.ApiVersion, api.BaseUri.ToString()));
                return;
            }
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "Не удалось проверить /api/health");
            var login = factory.CreateLogin();
            login.SetError("Не удалось подключиться к серверу. Проверьте интернет и адрес сервера.");
            navigation.Navigate(login);
            return;
        }

        try
        {
            var user = await session.RestoreAsync();
            if (user is null)
            {
                navigation.Navigate(factory.CreateLogin());
                return;
            }

            currentUser.SetUser(user);
            navigation.Navigate(factory.CreateBoards());
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "Не удалось восстановить сессию");
            var login = factory.CreateLogin();
            login.SetError(UiErrorText.From(ex));
            navigation.Navigate(login);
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

    private bool _handlingUnauthorized;

    private void OnApiUnauthorized(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnApiUnauthorized(sender, e));
            return;
        }

        if (_handlingUnauthorized || _host is null)
        {
            return;
        }

        // Во время восстановления сессии 401 — это нормальный «нет сессии».
        var currentUser = _host.Services.GetRequiredService<CurrentUserState>();
        if (!currentUser.IsAuthenticated)
        {
            return;
        }

        _handlingUnauthorized = true;
        _ = HandleUnauthorizedAsync(_host.Services);
    }

    private async Task HandleUnauthorizedAsync(IServiceProvider services)
    {
        try
        {
            Logger?.LogInformation("Сессия истекла — выход на экран входа");
            await services.GetRequiredService<SessionService>().ClearAsync();
            services.GetRequiredService<CurrentUserState>().Clear();

            var login = services.GetRequiredService<ViewModelFactory>().CreateLogin();
            login.SetError("Сессия истекла — войдите снова.");
            services.GetRequiredService<INavigationService>().Navigate(login);
            services.GetRequiredService<IToastService>().Show("Сессия истекла", ToastKind.Info);
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "Не удалось корректно завершить истёкшую сессию");
        }
        finally
        {
            _handlingUnauthorized = false;
        }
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
