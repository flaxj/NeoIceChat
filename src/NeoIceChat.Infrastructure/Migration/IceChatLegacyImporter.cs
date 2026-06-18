using System.Globalization;
using System.Xml.Linq;
using NeoIceChat.Core.Settings;

namespace NeoIceChat.Infrastructure.Migration;

/// <summary>Reads IceChat 9 XML without changing the source directory.</summary>
public sealed class IceChatLegacyImporter
{
    private static readonly string[] KnownFiles =
    [
        "IceChatServer.xml", "IceChatOptions.xml", "IceChatMessages.xml", "IceChatFonts.xml",
        "IceChatColors.xml", "IceChatSounds.xml", "IceChatChannels.xml", "IceChatAliases.xml",
        "IceChatPopups.xml", "IceChatPlugins.xml", "ChannelSetting.xml", "ColorPalette.xml",
    ];

    public LegacyImportResult Import(string sourceDirectory, AppSettings currentSettings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        ArgumentNullException.ThrowIfNull(currentSettings);
        var root = Path.GetFullPath(sourceDirectory);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(root);
        }

        var imported = new List<string>();
        var warnings = new List<string>();
        var credentials = new Dictionary<Guid, ConnectionCredentials>();
        var servers = currentSettings.Servers.ToList();
        var aliases = new Dictionary<string, string>(currentSettings.Aliases, StringComparer.OrdinalIgnoreCase);

        var serverFile = FindLegacyFile(root, "IceChatServer.xml");
        if (serverFile is not null)
        {
            try
            {
                foreach (var serverElement in LoadDocument(serverFile).Descendants().Where(IsLikelyServerElement))
                {
                    var host = Value(serverElement, "ServerName", "Server", "Host", "ServerAddress");
                    if (string.IsNullOrWhiteSpace(host))
                    {
                        continue;
                    }

                    var name = Value(serverElement, "NetworkName", "Network", "Name") ?? host;
                    var nickname = Value(serverElement, "NickName", "Nickname", "Nick") ?? "NeoIceChatUser";
                    var profile = new ServerProfile
                    {
                        Name = name,
                        Host = host,
                        Port = IntValue(serverElement, 6697, "ServerPort", "Port"),
                        UseTls = BoolValue(serverElement, true, "UseSSL", "UseTls", "SSL"),
                        Nickname = nickname,
                        Username = Value(serverElement, "UserName", "Username") ?? nickname,
                        RealName = Value(serverElement, "FullName", "RealName") ?? nickname,
                        SaslUsername = Value(serverElement, "SASLUser", "SaslUsername", "SASLName"),
                        AutoJoinChannels = Values(serverElement, "AutoJoin", "Channel", "Channels"),
                    };

                    if (servers.Any(existing => existing.Host.Equals(profile.Host, StringComparison.OrdinalIgnoreCase) && existing.Port == profile.Port))
                    {
                        continue;
                    }

                    servers.Add(profile);
                    credentials[profile.Id] = new ConnectionCredentials(
                        Value(serverElement, "ServerPassword", "Password"),
                        Value(serverElement, "SASLPassword", "SaslPassword"));
                }

                imported.Add(Path.GetFileName(serverFile));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Xml.XmlException)
            {
                warnings.Add($"Could not import IceChatServer.xml: {error.Message}");
            }
        }

        var aliasFile = FindLegacyFile(root, "IceChatAliases.xml");
        if (aliasFile is not null)
        {
            try
            {
                foreach (var element in LoadDocument(aliasFile).Descendants())
                {
                    var name = Value(element, "Alias", "Name", "Command") ?? element.Attribute("name")?.Value;
                    var replacement = Value(element, "ReplaceWith", "Replacement", "Value") ?? element.Attribute("value")?.Value;
                    if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(replacement))
                    {
                        aliases[name.TrimStart('/')] = replacement;
                    }
                }

                imported.Add(Path.GetFileName(aliasFile));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Xml.XmlException)
            {
                warnings.Add($"Could not import IceChatAliases.xml: {error.Message}");
            }
        }

        foreach (var fileName in KnownFiles.Except(["IceChatServer.xml", "IceChatAliases.xml"], StringComparer.OrdinalIgnoreCase))
        {
            if (FindLegacyFile(root, fileName) is { } path)
            {
                imported.Add(Path.GetFileName(path));
                warnings.Add($"{fileName} was detected; unsupported values were left unchanged in the original file.");
            }
        }

        if (FindLegacyFile(root, "IceChatPlugins.xml") is not null)
        {
            warnings.Add("IceChat 9 plugins are not binary-compatible and were not enabled.");
        }

        var settings = currentSettings with { Servers = servers, Aliases = aliases };
        return new LegacyImportResult(settings, credentials, imported.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), warnings);
    }

    private static XDocument LoadDocument(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return XDocument.Load(stream, LoadOptions.None);
    }

    private static string? FindLegacyFile(string root, string fileName)
    {
        var candidates = new[] { Path.Combine(root, fileName), Path.Combine(root, "Settings", fileName) };
        return candidates.FirstOrDefault(File.Exists);
    }

    private static bool IsLikelyServerElement(XElement element)
    {
        var name = element.Name.LocalName;
        return name.Contains("Server", StringComparison.OrdinalIgnoreCase) &&
            element.Elements().Any(child => child.Name.LocalName is "ServerName" or "Host" or "ServerAddress");
    }

    private static string? Value(XElement element, params string[] names) => element.Elements()
        .FirstOrDefault(child => names.Contains(child.Name.LocalName, StringComparer.OrdinalIgnoreCase))?.Value?.Trim();

    private static int IntValue(XElement element, int fallback, params string[] names) =>
        int.TryParse(Value(element, names), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static bool BoolValue(XElement element, bool fallback, params string[] names) =>
        bool.TryParse(Value(element, names), out var value) ? value : fallback;

    private static IReadOnlyList<string> Values(XElement element, params string[] names) => element.Descendants()
        .Where(child => names.Contains(child.Name.LocalName, StringComparer.OrdinalIgnoreCase))
        .Select(child => child.Value.Trim())
        .Where(static value => value.StartsWith('#'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}

