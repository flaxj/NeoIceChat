using NeoIceChat.Core.Settings;
using NeoIceChat.Infrastructure.Migration;

namespace NeoIceChat.Infrastructure.Tests;

public sealed class LegacyImporterTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "NeoIceChat.LegacyTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Import_ReadsServerWithoutChangingSource()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "Settings"));
        var source = Path.Combine(_directory, "Settings", "IceChatServer.xml");
        const string xml = """
            <IceChatServers>
              <IceChatServer>
                <NetworkName>ExampleNet</NetworkName>
                <ServerName>irc.example.net</ServerName>
                <ServerPort>6697</ServerPort>
                <UseSSL>true</UseSSL>
                <NickName>NeoTester</NickName>
                <SASLUser>account</SASLUser>
                <SASLPassword>secret</SASLPassword>
                <AutoJoin><Channel>#neo</Channel></AutoJoin>
              </IceChatServer>
            </IceChatServers>
            """;
        File.WriteAllText(source, xml);
        var original = File.ReadAllBytes(source);

        var result = new IceChatLegacyImporter().Import(_directory, new AppSettings());

        var server = Assert.Single(result.Settings.Servers);
        Assert.Equal("ExampleNet", server.Name);
        Assert.Equal("irc.example.net", server.Host);
        Assert.Equal("#neo", Assert.Single(server.AutoJoinChannels));
        Assert.Equal("secret", result.Credentials[server.Id].SaslPassword);
        Assert.Equal(original, File.ReadAllBytes(source));
    }

    [Fact]
    public void Import_IsRepeatableWithoutDuplicateServers()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            Path.Combine(_directory, "IceChatServer.xml"),
            "<Root><ServerSetting><ServerName>irc.example.net</ServerName><Port>6667</Port><Nick>neo</Nick></ServerSetting></Root>");
        var importer = new IceChatLegacyImporter();

        var first = importer.Import(_directory, new AppSettings());
        var second = importer.Import(_directory, first.Settings);

        Assert.Single(second.Settings.Servers);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

