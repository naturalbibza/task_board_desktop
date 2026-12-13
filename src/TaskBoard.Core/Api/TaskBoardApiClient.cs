using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TaskBoard.Core.Models;

namespace TaskBoard.Core.Api;

/// <summary>
/// REST-клиент Task Board. Не хранит бизнес-логику: только запросы, разбор ответов
/// и ошибки. Cookie-сессия живёт в переданном CookieContainer.
/// </summary>
public sealed class TaskBoardApiClient
{
    private const string SessionCookieName = "token";

    private readonly HttpClient _http;
    private readonly CookieContainer _cookies;

    public TaskBoardApiClient(HttpClient httpClient, Uri baseUri, CookieContainer? cookies = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(baseUri);

        _http = httpClient;
        _cookies = cookies ?? new CookieContainer();
        BaseUri = baseUri.AbsoluteUri.EndsWith('/')
            ? baseUri
            : new Uri(baseUri.AbsoluteUri + "/");
    }

    public Uri BaseUri { get; }

    /// <summary>
    /// Срабатывает при 401 от защищённого эндпоинта (не от login/register):
    /// сессия истекла, UI должен вернуться на экран входа.
    /// </summary>
    public event EventHandler? Unauthorized;

    // --- Сессионная cookie ---

    public Cookie? GetSessionCookie()
    {
        var collection = _cookies.GetCookies(BaseUri);
        return collection.Cast<Cookie>().FirstOrDefault(c => c.Name == SessionCookieName && !c.Expired);
    }

    public void SetSessionCookie(string token, DateTimeOffset? expiresAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var cookie = new Cookie(SessionCookieName, token, "/")
        {
            HttpOnly = true,
            Secure = BaseUri.Scheme == Uri.UriSchemeHttps,
        };
        if (expiresAt is not null)
        {
            cookie.Expires = expiresAt.Value.UtcDateTime;
        }

        _cookies.Add(BaseUri, cookie);
    }

    public void ClearSessionCookie()
    {
        foreach (Cookie cookie in _cookies.GetAllCookies())
        {
            cookie.Expired = true;
            _cookies.Add(BaseUri, cookie);
        }
    }

    // --- Health ---

    public Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default)
        => SendAsync<HealthResponse>(Create(HttpMethod.Get, "api/health"), cancellationToken);

    // --- Auth ---

    public Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
        => SendAsync<AuthResponse>(Create(HttpMethod.Post, "api/auth/register", request), cancellationToken);

    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
        => SendAsync<AuthResponse>(Create(HttpMethod.Post, "api/auth/login", request), cancellationToken);

    public Task<OkResponse> LogoutAsync(CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(Create(HttpMethod.Post, "api/auth/logout"), cancellationToken);

    public Task<OkResponse> LogoutAllAsync(CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(Create(HttpMethod.Post, "api/auth/logout-all"), cancellationToken);

    public Task<AuthResponse> GetMeAsync(CancellationToken cancellationToken = default)
        => SendAsync<AuthResponse>(Create(HttpMethod.Get, "api/auth/me"), cancellationToken);

    public Task<OkResponse> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(Create(HttpMethod.Post, "api/auth/verify-email", request), cancellationToken);

    public Task<OkResponse> ResendVerificationAsync(CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(Create(HttpMethod.Post, "api/auth/resend-verification"), cancellationToken);

    // --- Профиль ---

    public Task<UserProfileResponse> GetProfileAsync(CancellationToken cancellationToken = default)
        => SendAsync<UserProfileResponse>(Create(HttpMethod.Get, "api/users/me"), cancellationToken);

    public Task<UserProfileResponse> UpdateProfileAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<UserProfileResponse>(Create(HttpMethod.Patch, "api/users/me", request), cancellationToken);

    public Task<OkResponse> ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(Create(HttpMethod.Post, "api/users/me/password", request), cancellationToken);

    // --- Доски ---

    public Task<BoardsResponse> GetBoardsAsync(bool archived, CancellationToken cancellationToken = default)
        => SendAsync<BoardsResponse>(
            Create(HttpMethod.Get, archived ? "api/boards?archived=1" : "api/boards"),
            cancellationToken);

    public Task<CreateBoardResponse> CreateBoardAsync(
        CreateBoardRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<CreateBoardResponse>(Create(HttpMethod.Post, "api/boards", request), cancellationToken);

    public Task<BoardSnapshot> GetBoardAsync(string boardId, CancellationToken cancellationToken = default)
        => SendAsync<BoardSnapshot>(
            Create(HttpMethod.Get, $"api/boards/{Escape(boardId)}"),
            cancellationToken);

    public Task<BoardSnapshot> RenameBoardAsync(
        string boardId,
        RenameBoardRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<BoardSnapshot>(
            Create(HttpMethod.Patch, $"api/boards/{Escape(boardId)}", request),
            cancellationToken);

    public Task<OkResponse> DeleteBoardAsync(string boardId, CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(
            Create(HttpMethod.Delete, $"api/boards/{Escape(boardId)}"),
            cancellationToken);

    public Task<BoardSnapshot> ArchiveBoardAsync(string boardId, CancellationToken cancellationToken = default)
        => SendAsync<BoardSnapshot>(
            Create(HttpMethod.Post, $"api/boards/{Escape(boardId)}/archive"),
            cancellationToken);

    public Task<BoardSnapshot> RestoreBoardAsync(string boardId, CancellationToken cancellationToken = default)
        => SendAsync<BoardSnapshot>(
            Create(HttpMethod.Post, $"api/boards/{Escape(boardId)}/restore"),
            cancellationToken);

    public Task<FavoriteResponse> SetFavoriteAsync(
        string boardId,
        bool favorite,
        CancellationToken cancellationToken = default)
        => SendAsync<FavoriteResponse>(
            Create(HttpMethod.Patch, $"api/boards/{Escape(boardId)}/favorite", new FavoriteRequest(favorite)),
            cancellationToken);

    // --- Участники ---

    public Task<MembersResponse> GetMembersAsync(string boardId, CancellationToken cancellationToken = default)
        => SendAsync<MembersResponse>(
            Create(HttpMethod.Get, $"api/boards/{Escape(boardId)}/members"),
            cancellationToken);

    public Task<MemberResponse> UpdateMemberAsync(
        string boardId,
        string userId,
        BoardRole role,
        CancellationToken cancellationToken = default)
        => SendAsync<MemberResponse>(
            Create(
                HttpMethod.Patch,
                $"api/boards/{Escape(boardId)}/members/{Escape(userId)}",
                new UpdateMemberRequest(role)),
            cancellationToken);

    public Task<RemoveMemberResponse> RemoveMemberAsync(
        string boardId,
        string userId,
        CancellationToken cancellationToken = default)
        => SendAsync<RemoveMemberResponse>(
            Create(HttpMethod.Delete, $"api/boards/{Escape(boardId)}/members/{Escape(userId)}"),
            cancellationToken);

    // --- Приглашения ---

    public Task<InvitesResponse> GetInvitesAsync(string boardId, CancellationToken cancellationToken = default)
        => SendAsync<InvitesResponse>(
            Create(HttpMethod.Get, $"api/boards/{Escape(boardId)}/invites"),
            cancellationToken);

    public Task<CreateInviteResponse> CreateInviteAsync(
        string boardId,
        CreateInviteRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<CreateInviteResponse>(
            Create(HttpMethod.Post, $"api/boards/{Escape(boardId)}/invites", request),
            cancellationToken);

    public Task<InviteResponse> RevokeInviteAsync(string inviteId, CancellationToken cancellationToken = default)
        => SendAsync<InviteResponse>(
            Create(HttpMethod.Patch, $"api/invites/{Escape(inviteId)}"),
            cancellationToken);

    public Task<JoinResponse> JoinByTokenAsync(string token, CancellationToken cancellationToken = default)
        => SendAsync<JoinResponse>(
            Create(HttpMethod.Get, $"api/join/{Escape(token)}"),
            cancellationToken);

    // --- Шаблоны ---

    public Task<ColumnTemplatesResponse> GetColumnTemplatesAsync(CancellationToken cancellationToken = default)
        => SendAsync<ColumnTemplatesResponse>(Create(HttpMethod.Get, "api/column-templates"), cancellationToken);

    public Task<ColumnTemplateResponse> SaveColumnTemplateAsync(
        SaveColumnTemplateRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<ColumnTemplateResponse>(
            Create(HttpMethod.Post, "api/column-templates", request),
            cancellationToken);

    public Task<OkResponse> DeleteColumnTemplateAsync(string templateId, CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(
            Create(HttpMethod.Delete, $"api/column-templates/{Escape(templateId)}"),
            cancellationToken);

    public Task<BoardTemplatesResponse> GetBoardTemplatesAsync(CancellationToken cancellationToken = default)
        => SendAsync<BoardTemplatesResponse>(Create(HttpMethod.Get, "api/board-templates"), cancellationToken);

    public Task<BoardTemplateResponse> SaveBoardTemplateAsync(
        SaveBoardTemplateRequest request,
        CancellationToken cancellationToken = default)
        => SendAsync<BoardTemplateResponse>(
            Create(HttpMethod.Post, "api/board-templates", request),
            cancellationToken);

    public Task<OkResponse> DeleteBoardTemplateAsync(string templateId, CancellationToken cancellationToken = default)
        => SendAsync<OkResponse>(
            Create(HttpMethod.Delete, $"api/board-templates/{Escape(templateId)}"),
            cancellationToken);

    // --- Внутреннее ---

    private HttpRequestMessage Create(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, new Uri(BaseUri, path));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: ApiJson.Options);
        }

        return request;
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        using (var response = await _http.SendAsync(
                   request,
                   HttpCompletionOption.ResponseHeadersRead,
                   cancellationToken))
        {
            if (!response.IsSuccessStatusCode)
            {
                var exception = await CreateExceptionAsync(response, cancellationToken);
                if (response.StatusCode == HttpStatusCode.Unauthorized &&
                    !IsCredentialEndpoint(request.RequestUri))
                {
                    Unauthorized?.Invoke(this, EventArgs.Empty);
                }

                throw exception;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var value = await JsonSerializer.DeserializeAsync<T>(stream, ApiJson.Options, cancellationToken);
            return value ?? throw new ApiException(
                (int)response.StatusCode,
                "INVALID_RESPONSE",
                "Сервер вернул пустой ответ");
        }
    }

    private static async Task<ApiException> CreateExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;

        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var body = await JsonSerializer.DeserializeAsync<ApiErrorBody>(
                stream,
                ApiJson.Options,
                cancellationToken);
            if (body?.Error is { } error)
            {
                return new ApiException(
                    status,
                    string.IsNullOrWhiteSpace(error.Code) ? $"HTTP_{status}" : error.Code,
                    string.IsNullOrWhiteSpace(error.Message) ? "Ошибка сервера" : error.Message);
            }
        }
        catch (JsonException)
        {
            // Ниже вернём запасную ошибку по HTTP-статусу.
        }

        return new ApiException(status, $"HTTP_{status}", response.ReasonPhrase ?? "Ошибка сервера");
    }

    private static string Escape(string value) => Uri.EscapeDataString(value);

    /// <summary>Неверный пароль при входе/регистрации — это не истёкшая сессия.</summary>
    private static bool IsCredentialEndpoint(Uri? uri)
    {
        var path = uri?.AbsolutePath.TrimEnd('/') ?? string.Empty;
        return path.EndsWith("/api/auth/login", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith("/api/auth/register", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ApiErrorBody
    {
        public ApiError? Error { get; init; }
    }

    private sealed class ApiError
    {
        public string? Code { get; init; }
        public string? Message { get; init; }
    }
}
