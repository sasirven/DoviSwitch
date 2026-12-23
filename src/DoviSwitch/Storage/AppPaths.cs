namespace DoviSwitch.Storage;

/// <summary>Where DoviSwitch keeps its files (<c>%APPDATA%\DoviSwitch</c> by default).</summary>
internal sealed class AppPaths(string dataDirectory)
{
    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DoviSwitch"));

    public string DataDirectory { get; } = dataDirectory;

    public string LogFile => Path.Combine(DataDirectory, "doviswitch.log");
}
