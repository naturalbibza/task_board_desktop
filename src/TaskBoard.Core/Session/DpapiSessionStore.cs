using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TaskBoard.Core.Settings;

namespace TaskBoard.Core.Session;

public sealed record StoredSession
{
    public required string BaseUrl { get; init; }
    public required string Token { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}

public interface ISessionStore
{
    Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Хранит cookie-сессию в файле, зашифрованном DPAPI под текущего пользователя Windows.
/// Приватный ключ не покидает машину, файл бесполезен для другого пользователя.
/// </summary>
public sealed class DpapiSessionStore : ISessionStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("TaskBoard.Desktop.Session.v1");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _filePath;

    public DpapiSessionStore(string? filePath = null)
    {
        _filePath = filePath ?? AppPaths.SessionFile;
    }

    public async Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            var encrypted = await File.ReadAllBytesAsync(_filePath, cancellationToken);
            var plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<StoredSession>(plain, JsonOptions);
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
        {
            // Повреждённая сессия не должна мешать запуску — считаем, что её нет.
            return null;
        }
    }

    public async Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("DPAPI доступен только в Windows");
        }

        var plain = JsonSerializer.SerializeToUtf8Bytes(session, JsonOptions);
        var encrypted = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _filePath + ".tmp";
        await File.WriteAllBytesAsync(tempPath, encrypted, cancellationToken);
        try
        {
            File.Move(tempPath, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }

        return Task.CompletedTask;
    }
}
