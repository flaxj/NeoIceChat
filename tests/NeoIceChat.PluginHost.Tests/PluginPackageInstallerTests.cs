using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using NeoIceChat.PluginHost;

namespace NeoIceChat.PluginHost.Tests;

public sealed class PluginPackageInstallerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "NeoIceChat.PluginTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Installer_ValidatesHashesAndInstallsAtomically()
    {
        Directory.CreateDirectory(_directory);
        var package = Path.Combine(_directory, "sample.neoplugin");
        var payload = "not a real assembly"u8.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        var manifest = new PluginManifest
        {
            Id = "org.neoicechat.test",
            Name = "Test",
            Version = "1.0.0",
            ApiVersion = "1.0",
            EntryAssembly = "test.dll",
            EntryType = "Test.Plugin",
            Files = new Dictionary<string, string> { ["test.dll"] = hash },
        };
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            await using (var manifestStream = archive.CreateEntry("plugin.json").Open())
            {
                await JsonSerializer.SerializeAsync(manifestStream, manifest);
            }

            await using var payloadStream = archive.CreateEntry("test.dll").Open();
            await payloadStream.WriteAsync(payload);
        }

        var pluginRoot = Path.Combine(_directory, "installed");
        var result = await new PluginPackageInstaller(pluginRoot).InstallAsync(package);

        Assert.Equal(manifest.Id, result.Manifest.Id);
        Assert.True(File.Exists(Path.Combine(result.InstallDirectory, "test.dll")));
        Assert.Equal(64, result.PackageSha256.Length);
        Assert.False(Directory.Exists(Path.Combine(pluginRoot, ".staging", Path.GetFileName(result.InstallDirectory))));
    }

    [Fact]
    public async Task Installer_RejectsUnlistedPayload()
    {
        Directory.CreateDirectory(_directory);
        var package = Path.Combine(_directory, "bad.neoplugin");
        var manifest = new PluginManifest
        {
            Id = "org.neoicechat.bad",
            Name = "Bad",
            Version = "1.0.0",
            ApiVersion = "1.0",
            EntryAssembly = "bad.dll",
            EntryType = "Bad.Plugin",
            Files = new Dictionary<string, string> { ["bad.dll"] = new string('0', 64) },
        };
        using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            await using (var manifestStream = archive.CreateEntry("plugin.json").Open())
            {
                await JsonSerializer.SerializeAsync(manifestStream, manifest);
            }

            await using var extra = archive.CreateEntry("extra.txt").Open();
            await extra.WriteAsync("unexpected"u8.ToArray());
        }

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new PluginPackageInstaller(Path.Combine(_directory, "installed")).InstallAsync(package));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
