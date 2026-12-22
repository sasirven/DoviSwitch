using DoviSwitch.Logging;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Tests.Logging;

internal sealed class FileLoggerProviderTests : IDisposable
{
    private readonly TemporaryDirectory directory = new();
    private const string LogFileName = "doviswitch.log";

    public void Dispose()
    {
        directory.Dispose();
    }

    [Test]
    public async Task Appends_timestamped_lines_creating_the_directory_and_echoes_them()
    {
        var path = directory.Combine("nested", LogFileName);
        var echo = new StringWriter();
        using var provider = new FileLoggerProvider(path, echo);

        provider.CreateLogger("Any").LogInformation("Switched {Monitor}", "PG32UCDM");

        await Assert.That(await File.ReadAllTextAsync(path)).Matches(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d Switched PG32UCDM\r\n$");
        await Assert.That(echo.ToString()).IsEqualTo("Switched PG32UCDM" + Environment.NewLine);
    }

    [Test]
    public async Task Moves_a_full_log_to_old_before_writing()
    {
        var path = directory.Combine(LogFileName);
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllTextAsync(path, new string('x', (int)FileLoggerProvider.MaxBytes + 1));
        using var provider = new FileLoggerProvider(path);

        provider.CreateLogger("Any").LogWarning("fresh");

        await Assert.That(new FileInfo(path + ".old").Length).IsEqualTo(FileLoggerProvider.MaxBytes + 1);
        await Assert.That(await File.ReadAllTextAsync(path)).EndsWith(" fresh" + Environment.NewLine, StringComparison.Ordinal);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_log_path_that_is_a_directory_never_reaches_the_caller_but_still_echoes(bool driveRoot)
    {
        Directory.CreateDirectory(directory.Path);
        var path = driveRoot ? new DirectoryInfo(directory.Path).Root.FullName : directory.Path;
        var echo = new StringWriter();
        using var provider = new FileLoggerProvider(path, echo);

        provider.CreateLogger("Any").LogError("still here");

        await Assert.That(echo.ToString()).IsEqualTo("still here" + Environment.NewLine);
    }

    [Test]
    public async Task A_log_file_locked_by_another_writer_is_skipped()
    {
        var path = directory.Combine(LogFileName);
        Directory.CreateDirectory(directory.Path);
        using var provider = new FileLoggerProvider(path);

        await using (new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            provider.CreateLogger("Any").LogError("lost");

        await Assert.That(new FileInfo(path).Length).IsEqualTo(0);
    }

    [Test]
    public async Task Ignores_scopes_and_the_none_level()
    {
        var path = directory.Combine(LogFileName);
        using var provider = new FileLoggerProvider(path);
        var logger = provider.CreateLogger("Any");

        logger.Log(LogLevel.None, "ignored");

        await Assert.That(logger.BeginScope("scope")).IsNull();
        await Assert.That(logger.IsEnabled(LogLevel.Trace)).IsTrue();
        await Assert.That(File.Exists(path)).IsFalse();
    }
}
