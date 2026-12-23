using System.Globalization;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Logging;

/// <summary>
///     Tiny rotating file logger (512 KB, then <c>.old</c>). Logging must never break playback, so I/O failures are
///     swallowed. Optionally echoes to a writer (the console with --verbose).
/// </summary>
internal sealed class FileLoggerProvider(string path, TextWriter? echo = null) : ILoggerProvider
{
    internal const long MaxBytes = 512 * 1024;

    private readonly Lock gate = new();

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new FileLogger(this);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // Nothing to release: every write opens and closes the file.
    }

    private void Write(string message)
    {
        lock (gate)
        {
            TryAppendToFile(message);
            echo?.WriteLine(message);
        }
    }

    private void TryAppendToFile(string message)
    {
        try
        {
            var log = new FileInfo(path);
            log.Directory?.Create();
            if (log is { Exists: true, Length: > MaxBytes })
                log.MoveTo(path + ".old", overwrite: true);

            File.AppendAllText(path, $"{DateTime.UtcNow.ToString("s", CultureInfo.InvariantCulture)} {message}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging failures must never interrupt video playback.
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider) : ILogger
    {
        /// <inheritdoc />
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        /// <inheritdoc />
        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel != LogLevel.None;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                provider.Write(formatter(state, exception));
        }
    }
}
