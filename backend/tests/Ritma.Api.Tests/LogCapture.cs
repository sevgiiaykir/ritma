using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Ritma.Api.Tests;

public sealed record CapturedLog(string Category, LogLevel Level, string Message);

/// <summary>Test sunucusunun loglarını toplar. İstisna loga verilmişse metnine eklenir, böylece sızıntı testlerinde görünür.</summary>
public sealed class LogCapture : ILoggerProvider
{
    public ConcurrentQueue<CapturedLog> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Logger(LogCapture owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (exception is not null)
            {
                message += Environment.NewLine + exception;
            }

            owner.Entries.Enqueue(new CapturedLog(category, logLevel, message));
        }
    }
}
