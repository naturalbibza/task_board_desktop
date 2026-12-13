using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;

namespace TaskBoard.Desktop.Logging;

/// <summary>
/// Простой файловый логгер без сторонних пакетов. Пишет в
/// %LocalAppData%\TaskBoard\logs\desktop-YYYYMMDD.log, не логирует секреты.
/// </summary>
internal sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly object _sync = new();

    public FileLoggerProvider(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(directory);
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        // Провайдер не держит открытых файлов: запись идёт через AppendAllText.
    }

    internal void Write(string line)
    {
        var fileName = $"desktop-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log";
        var path = Path.Combine(_directory, fileName);

        lock (_sync)
        {
            try
            {
                File.AppendAllText(path, line + Environment.NewLine);
            }
            catch (IOException)
            {
                // Логгер не должен ронять приложение.
            }
            catch (UnauthorizedAccessException)
            {
                // Логгер не должен ронять приложение.
            }
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var timestamp = DateTimeOffset.Now.ToString(
                "yyyy-MM-dd HH:mm:ss.fff zzz",
                CultureInfo.InvariantCulture);
            var message = formatter(state, exception);
            var line = $"{timestamp} [{logLevel}] {category}: {message}";
            if (exception is not null)
            {
                line += Environment.NewLine + exception;
            }

            provider.Write(line);
        }
    }
}
