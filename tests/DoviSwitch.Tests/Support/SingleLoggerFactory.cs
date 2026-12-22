using Microsoft.Extensions.Logging;

namespace DoviSwitch.Tests.Support;

/// <summary>Hands out the same logger for every category so one test can verify logs from several classes.</summary>
internal sealed class SingleLoggerFactory(ILogger logger) : ILoggerFactory
{
    public ILogger CreateLogger(string categoryName)
    {
        return logger;
    }

    public void AddProvider(ILoggerProvider provider)
    {
        throw new NotSupportedException();
    }

    public void Dispose()
    {
        // The logger belongs to the test.
    }
}
