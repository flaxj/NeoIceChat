using System.Globalization;
using System.Net;
using System.Text;

namespace NeoIceChat.Protocol.Irc;

public sealed record DccFileOffer(string FileName, IPAddress Address, int Port, long Size, string? Token)
{
    public static bool TryParse(CtcpMessage message, out DccFileOffer offer)
    {
        offer = null!;
        if (message.Command != "DCC" || string.IsNullOrWhiteSpace(message.Payload))
        {
            return false;
        }

        var tokens = Tokenize(message.Payload);
        if (tokens.Count < 5 || !tokens[0].Equals("SEND", StringComparison.OrdinalIgnoreCase) ||
            !TryParseAddress(tokens[2], out var address) ||
            !int.TryParse(tokens[3], NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
            port is < 1 or > 65535 ||
            !long.TryParse(tokens[4], NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size < 0)
        {
            return false;
        }

        var safeName = Path.GetFileName(tokens[1]);
        if (string.IsNullOrWhiteSpace(safeName))
        {
            return false;
        }

        offer = new DccFileOffer(safeName, address, port, size, tokens.Count > 5 ? tokens[5] : null);
        return true;
    }

    private static bool TryParseAddress(string value, out IPAddress address)
    {
        if (IPAddress.TryParse(value, out address!))
        {
            return true;
        }

        if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var packed))
        {
            address = null!;
            return false;
        }

        address = new IPAddress(
        [
            (byte)(packed >> 24),
            (byte)(packed >> 16),
            (byte)(packed >> 8),
            (byte)packed,
        ]);
        return true;
    }

    private static IReadOnlyList<string> Tokenize(string value)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        foreach (var character in value)
        {
            if (character == '"')
            {
                quoted = !quoted;
                continue;
            }

            if (character == ' ' && !quoted)
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(character);
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }
}
