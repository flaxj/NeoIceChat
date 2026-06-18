using NeoIceChat.Core.Settings;
using NeoIceChat.Infrastructure;
using NeoIceChat.Infrastructure.Persistence;

namespace NeoIceChat.Infrastructure.Tests;

public sealed class SettingsRepositoryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "NeoIceChat.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task SaveAndLoad_RoundTripsVersionedSettingsAndCreatesBackup()
    {
        var paths = new AppPaths(_directory, portable: true);
        var repository = new JsonSettingsRepository(paths);
        var settings = new AppSettings
        {
            Theme = ThemeMode.Dark,
            Servers = [new ServerProfile { Name = "TestNet", Host = "irc.test", Nickname = "neo" }],
        };

        await repository.SaveAsync(settings);
        await repository.SaveAsync(settings with { Theme = ThemeMode.Light });
        var loaded = await repository.LoadAsync();

        Assert.Equal(AppSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Equal(ThemeMode.Light, loaded.Theme);
        Assert.Single(loaded.Servers);
        Assert.True(File.Exists(paths.SettingsFile + ".bak"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

