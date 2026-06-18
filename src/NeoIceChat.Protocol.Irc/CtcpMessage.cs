namespace NeoIceChat.Protocol.Irc;

public sealed record CtcpMessage(string Command, string? Payload)
{
    public static bool TryParse(string? value, out CtcpMessage message)
    {
        message = null!;
        if (string.IsNullOrEmpty(value) || value.Length < 2 || value[0] != '\u0001' || value[^1] != '\u0001')
        {
            return false;
        }

        var content = value[1..^1];
        var separator = content.IndexOf(' ');
        message = separator < 0
            ? new CtcpMessage(content.ToUpperInvariant(), null)
            : new CtcpMessage(content[..separator].ToUpperInvariant(), content[(separator + 1)..]);
        return message.Command.Length > 0;
    }

    public override string ToString() => $"\u0001{Command}{(Payload is null ? string.Empty : $" {Payload}")}\u0001";
}
