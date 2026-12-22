using DoviSwitch.Storage;

namespace DoviSwitch.Tests.Storage;

internal sealed class AppPathsTests
{
    [Test]
    public async Task Every_file_lives_in_the_data_directory()
    {
        var paths = new AppPaths(@"D:\Data");

        await Assert.That(paths.LogFile).IsEqualTo(@"D:\Data\doviswitch.log");
    }

    [Test]
    public async Task The_default_data_directory_is_in_roaming_app_data()
    {
        var roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        await Assert.That(AppPaths.Default.DataDirectory).IsEqualTo(Path.Combine(roamingAppData, "DoviSwitch"));
    }
}
