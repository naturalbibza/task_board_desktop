using TaskBoard.Core.Api;
using TaskBoard.Core.Models;

namespace TaskBoard.Core.Session;

/// <summary>
/// Управляет жизненным циклом сессии: вход/регистрация, восстановление при старте,
/// сохранение cookie в DPAPI и выход. 401 при восстановлении означает, что сессия
/// устарела — локальные данные очищаются.
/// </summary>
public sealed class SessionService
{
    private readonly TaskBoardApiClient _api;
    private readonly ISessionStore _store;

    public SessionService(TaskBoardApiClient api, ISessionStore store)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(store);

        _api = api;
        _store = store;
    }

    public TaskBoardApiClient Api => _api;

    public async Task<UserDto?> RestoreAsync(CancellationToken cancellationToken = default)
    {
        var stored = await _store.LoadAsync(cancellationToken);
        if (stored is null)
        {
            return null;
        }

        if (!SameServer(stored.BaseUrl) ||
            (stored.ExpiresAt is { } expiresAt && expiresAt <= DateTimeOffset.UtcNow))
        {
            await ClearAsync(cancellationToken);
            return null;
        }

        _api.SetSessionCookie(stored.Token, stored.ExpiresAt);

        try
        {
            var me = await _api.GetMeAsync(cancellationToken);
            return me.User;
        }
        catch (ApiException ex) when (ex.StatusCode == 401)
        {
            await ClearAsync(cancellationToken);
            return null;
        }
    }

    public async Task<UserDto> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var response = await _api.LoginAsync(new LoginRequest(email, password), cancellationToken);
        await PersistAsync(cancellationToken);
        return response.User;
    }

    public async Task<UserDto> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _api.RegisterAsync(request, cancellationToken);
        await PersistAsync(cancellationToken);
        return response.User;
    }

    public async Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _api.LogoutAsync(cancellationToken);
        }
        finally
        {
            await ClearAsync(cancellationToken);
        }
    }

    public async Task LogoutAllAsync(CancellationToken cancellationToken = default)
    {
        // Сервер выдаёт новую cookie для текущей сессии — сохраняем её.
        await _api.LogoutAllAsync(cancellationToken);
        await PersistAsync(cancellationToken);
    }

    public async Task ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        // Сервер перевыпускает cookie текущей сессии после смены пароля.
        await _api.ChangePasswordAsync(request, cancellationToken);
        await PersistAsync(cancellationToken);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        _api.ClearSessionCookie();
        await _store.ClearAsync(cancellationToken);
    }

    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        var cookie = _api.GetSessionCookie();
        if (cookie is null)
        {
            throw new ApiException(500, "NO_SESSION", "Сервер не выдал cookie сессии");
        }

        var expiresAt = cookie.Expires == DateTime.MinValue
            ? (DateTimeOffset?)null
            : new DateTimeOffset(cookie.Expires.ToUniversalTime());

        await _store.SaveAsync(
            new StoredSession
            {
                BaseUrl = _api.BaseUri.ToString(),
                Token = cookie.Value,
                ExpiresAt = expiresAt,
            },
            cancellationToken);
    }

    private bool SameServer(string baseUrl)
    {
        return string.Equals(
            baseUrl.TrimEnd('/'),
            _api.BaseUri.ToString().TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase);
    }
}
