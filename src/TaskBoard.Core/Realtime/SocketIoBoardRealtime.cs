using System.Text.Json;
using SocketIOClient;

namespace TaskBoard.Core.Realtime;

/// <summary>
/// Socket.IO-транспорт. Cookie передаётся в handshake заголовком (проверено spike).
/// Авторизация — та же, что у REST; токен берётся из провайдера при подключении.
/// </summary>
public sealed class SocketIoBoardRealtime : IBoardRealtime
{
    private static readonly string[] EventNames =
    [
        "board:state",
        "board:updated",
        "board:archived",
        "board:restored",
        "column:created",
        "column:updated",
        "column:moved",
        "column:deleted",
        "card:created",
        "card:updated",
        "cards:created",
        "card:moved",
        "card:deleted",
        "member:updated",
        "member:removed",
        "presence:update",
        "presence:editing",
        "ws:error",
    ];

    private readonly Uri _baseUri;
    private readonly Func<string?> _tokenProvider;
    private readonly object _gate = new();

    private SocketIO? _socket;
    private RealtimeConnectionState _state = RealtimeConnectionState.Disconnected;
    private string? _currentBoardId;
    private bool _manualDisconnect;

    public SocketIoBoardRealtime(Uri baseUri, Func<string?> tokenProvider)
    {
        ArgumentNullException.ThrowIfNull(baseUri);
        ArgumentNullException.ThrowIfNull(tokenProvider);

        _baseUri = baseUri;
        _tokenProvider = tokenProvider;
    }

    public event EventHandler<RealtimeEvent>? EventReceived;

    public RealtimeConnectionState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public string? CurrentBoardId
    {
        get
        {
            lock (_gate)
            {
                return _currentBoardId;
            }
        }
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (State == RealtimeConnectionState.Connected)
        {
            return;
        }

        var token = _tokenProvider();
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Нет активной сессии для подключения");
        }

        _manualDisconnect = false;
        SetState(RealtimeConnectionState.Connecting);

        var socket = CreateSocket(token);
        lock (_gate)
        {
            _socket = socket;
        }

        try
        {
            await socket.ConnectAsync();
            if (State == RealtimeConnectionState.Connecting)
            {
                SetState(RealtimeConnectionState.Connected);
            }
        }
        catch
        {
            socket.Dispose();
            lock (_gate)
            {
                _socket = null;
            }

            SetState(RealtimeConnectionState.Disconnected);
            throw;
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _manualDisconnect = true;
        SocketIO? socket;
        lock (_gate)
        {
            socket = _socket;
            _socket = null;
        }

        try
        {
            if (socket is not null)
            {
                try
                {
                    await socket.DisconnectAsync();
                }
                finally
                {
                    socket.Dispose();
                }
            }
        }
        finally
        {
            SetState(RealtimeConnectionState.Disconnected);
            _manualDisconnect = false;
        }
    }

    public async Task JoinBoardAsync(string boardId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(boardId);
        lock (_gate)
        {
            _currentBoardId = boardId;
        }

        if (State == RealtimeConnectionState.Connected)
        {
            await EmitAsync("board:join", new { boardId }, cancellationToken);
        }
    }

    public async Task LeaveBoardAsync(string boardId, CancellationToken cancellationToken = default)
    {
        var current = CurrentBoardId;
        if (current == boardId && State == RealtimeConnectionState.Connected)
        {
            await EmitAsync("board:leave", new { boardId }, cancellationToken);
        }

        lock (_gate)
        {
            if (_currentBoardId == boardId)
            {
                _currentBoardId = null;
            }
        }
    }

    public Task CreateColumnAsync(
        string boardId,
        string title,
        CancellationToken cancellationToken = default)
        => EmitAsync("column:create", new { boardId, title }, cancellationToken);

    public Task CreateColumnFromTemplateAsync(
        string boardId,
        string templateId,
        string? title = null,
        CancellationToken cancellationToken = default)
        => EmitAsync(
            "column:create-from-template",
            string.IsNullOrWhiteSpace(title)
                ? new { boardId, templateId }
                : new { boardId, templateId, title },
            cancellationToken);

    public Task RenameColumnAsync(
        string columnId,
        string title,
        CancellationToken cancellationToken = default)
        => EmitAsync("column:rename", new { id = columnId, title }, cancellationToken);

    public Task MoveColumnAsync(
        string columnId,
        string? beforeId,
        string? afterId,
        CancellationToken cancellationToken = default)
        => EmitAsync("column:move", new { id = columnId, beforeId, afterId }, cancellationToken);

    public Task DeleteColumnAsync(string columnId, CancellationToken cancellationToken = default)
        => EmitAsync("column:delete", new { id = columnId }, cancellationToken);

    public Task CreateCardAsync(
        string columnId,
        string title,
        string? description = null,
        CancellationToken cancellationToken = default)
        => EmitAsync(
            "card:create",
            string.IsNullOrWhiteSpace(description)
                ? new { columnId, title }
                : new { columnId, title, description },
            cancellationToken);

    public Task UpdateCardAsync(
        string cardId,
        string title,
        string? description,
        CancellationToken cancellationToken = default)
        => EmitAsync("card:update", new { id = cardId, title, description }, cancellationToken);

    public Task MoveCardAsync(
        string cardId,
        string toColumnId,
        string? beforeId,
        string? afterId,
        CancellationToken cancellationToken = default)
        => EmitAsync(
            "card:move",
            new { id = cardId, toColumnId, beforeId, afterId },
            cancellationToken);

    public Task DeleteCardAsync(string cardId, CancellationToken cancellationToken = default)
        => EmitAsync("card:delete", new { id = cardId }, cancellationToken);

    public Task RenameBoardAsync(
        string boardId,
        string title,
        CancellationToken cancellationToken = default)
        => EmitAsync("board:rename", new { boardId, title }, cancellationToken);

    public Task StartEditingAsync(string cardId, CancellationToken cancellationToken = default)
        => EmitAsync("card:editing-start", new { cardId }, cancellationToken);

    public Task StopEditingAsync(string cardId, CancellationToken cancellationToken = default)
        => EmitAsync("card:editing-stop", new { cardId }, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        try
        {
            await DisconnectAsync();
        }
        catch
        {
            // При закрытии приложения не мешаем завершению.
        }
    }

    private SocketIO CreateSocket(string token)
    {
        var options = new SocketIOOptions
        {
            Reconnection = true,
            ReconnectionAttempts = 10,
            ExtraHeaders = new Dictionary<string, string>
            {
                ["Cookie"] = $"token={token}",
            },
        };

        var socket = new SocketIO(_baseUri, options);

        foreach (var eventName in EventNames)
        {
            var name = eventName;
            socket.On(name, context => HandleSocketEvent(name, context));
        }

        socket.OnConnected += async (_, _) =>
        {
            SetState(RealtimeConnectionState.Connected);
            await RejoinCurrentBoardAsync(socket);
        };

        socket.OnReconnectAttempt += (_, attempt) =>
        {
            // На первичном подключении состояние уже Connecting — не перебиваем его.
            if (State is RealtimeConnectionState.Connected or RealtimeConnectionState.Reconnecting)
            {
                SetState(RealtimeConnectionState.Reconnecting, $"Попытка {attempt}");
            }
        };

        socket.OnDisconnected += (_, reason) =>
        {
            SetState(
                _manualDisconnect ? RealtimeConnectionState.Disconnected : RealtimeConnectionState.Reconnecting,
                reason);
        };

        socket.OnError += (_, error) =>
        {
            Raise(new RealtimeErrorEvent("SOCKET_ERROR", error?.ToString() ?? "Ошибка соединения"));
        };

        return socket;
    }

    private async Task RejoinCurrentBoardAsync(SocketIO socket)
    {
        var boardId = CurrentBoardId;
        if (boardId is null)
        {
            return;
        }

        try
        {
            await socket.EmitAsync("board:join", new object[] { new { boardId } });
        }
        catch (Exception ex)
        {
            Raise(new RealtimeErrorEvent("JOIN_FAILED", ex.Message));
        }
    }

    private Task HandleSocketEvent(string eventName, IEventContext context)
    {
        try
        {
            var payload = context.GetValue<JsonElement>(0);
            var evt = RealtimeEventMapper.Map(eventName, payload);
            if (evt is not null)
            {
                Raise(evt);
            }
        }
        catch (Exception ex)
        {
            Raise(new RealtimeErrorEvent("PARSE_ERROR", ex.Message));
        }

        return Task.CompletedTask;
    }

    private async Task EmitAsync(string eventName, object payload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        SocketIO? socket;
        lock (_gate)
        {
            socket = _socket;
        }

        if (socket?.Connected != true)
        {
            throw new InvalidOperationException("Нет соединения с сервером");
        }

        await socket.EmitAsync(eventName, new object[] { payload });
    }

    private void SetState(RealtimeConnectionState state, string? reason = null)
    {
        lock (_gate)
        {
            if (_state == state)
            {
                return;
            }

            _state = state;
        }

        Raise(new ConnectionStateChangedEvent(state, reason));
    }

    private void Raise(RealtimeEvent evt) => EventReceived?.Invoke(this, evt);
}
