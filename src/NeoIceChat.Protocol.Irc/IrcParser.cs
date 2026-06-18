using System.Text;

namespace NeoIceChat.Protocol.Irc;

/// <summary>Parses and serializes RFC 1459/2812 and IRCv3 protocol lines.</summary>
public static class IrcParser
{
    public const int TraditionalMaximumLineBytes = 512;

    public static IrcMessage Parse(string line)
    {
        if (!TryParse(line, out var message, out var error))
        {
            throw new FormatException(error);
        }

        return message;
    }

    public static bool TryParse(string? line, out IrcMessage message, out string? error)
    {
        message = null!;
        error = null;

        if (string.IsNullOrWhiteSpace(line))
        {
            error = "IRC line cannot be empty.";
            return false;
        }

        var span = line.AsSpan();
        while (!span.IsEmpty && span[^1] is '\r' or '\n')
        {
            span = span[..^1];
        }
        var tags = new Dictionary<string, string?>(StringComparer.Ordinal);
        string? prefix = null;

        if (span[0] == '@')
        {
            var end = span.IndexOf(' ');
            if (end <= 1)
            {
                error = "IRCv3 tags must be followed by a command.";
                return false;
            }

            ParseTags(span[1..end], tags);
            span = span[(end + 1)..].TrimStart();
        }

        if (!span.IsEmpty && span[0] == ':')
        {
            var end = span.IndexOf(' ');
            if (end <= 1)
            {
                error = "IRC prefix must be followed by a command.";
                return false;
            }

            prefix = span[1..end].ToString();
            span = span[(end + 1)..].TrimStart();
        }

        if (span.IsEmpty)
        {
            error = "IRC command is missing.";
            return false;
        }

        var commandEnd = span.IndexOf(' ');
        string command;
        if (commandEnd < 0)
        {
            command = span.ToString();
            span = [];
        }
        else
        {
            command = span[..commandEnd].ToString();
            span = span[(commandEnd + 1)..].TrimStart();
        }

        if (!IsValidCommand(command))
        {
            error = $"Invalid IRC command '{command}'.";
            return false;
        }

        var parameters = new List<string>(capacity: 4);
        while (!span.IsEmpty)
        {
            if (span[0] == ':')
            {
                parameters.Add(span[1..].ToString());
                span = [];
                break;
            }

            var end = span.IndexOf(' ');
            if (end < 0)
            {
                parameters.Add(span.ToString());
                break;
            }

            parameters.Add(span[..end].ToString());
            span = span[(end + 1)..].TrimStart();
        }

        if (parameters.Count > 15)
        {
            error = "IRC messages may contain at most 15 parameters.";
            return false;
        }

        message = new IrcMessage(tags, prefix, command, parameters);
        return true;
    }

    public static string Serialize(IrcMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var builder = new StringBuilder();
        if (message.Tags.Count > 0)
        {
            builder.Append('@');
            var first = true;
            foreach (var pair in message.Tags)
            {
                if (!first)
                {
                    builder.Append(';');
                }

                builder.Append(pair.Key);
                if (pair.Value is not null)
                {
                    builder.Append('=').Append(EscapeTagValue(pair.Value));
                }

                first = false;
            }

            builder.Append(' ');
        }

        if (!string.IsNullOrEmpty(message.Prefix))
        {
            builder.Append(':').Append(message.Prefix).Append(' ');
        }

        builder.Append(message.Command);
        for (var index = 0; index < message.Parameters.Count; index++)
        {
            var parameter = message.Parameters[index];
            var isLast = index == message.Parameters.Count - 1;
            builder.Append(' ');
            if (isLast && (parameter.Length == 0 || parameter[0] == ':' || parameter.Contains(' ')))
            {
                builder.Append(':');
            }

            builder.Append(parameter);
        }

        return builder.ToString();
    }

    public static string EscapeTagValue(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace(";", "\\:", StringComparison.Ordinal)
        .Replace(" ", "\\s", StringComparison.Ordinal)
        .Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal);

    public static string UnescapeTagValue(ReadOnlySpan<char> value)
    {
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '\\' || index == value.Length - 1)
            {
                builder.Append(value[index]);
                continue;
            }

            index++;
            builder.Append(value[index] switch
            {
                ':' => ';',
                's' => ' ',
                'r' => '\r',
                'n' => '\n',
                '\\' => '\\',
                var unknown => unknown,
            });
        }

        return builder.ToString();
    }

    private static void ParseTags(ReadOnlySpan<char> tagSpan, IDictionary<string, string?> destination)
    {
        foreach (var range in tagSpan.Split(';'))
        {
            var tag = tagSpan[range];
            if (tag.IsEmpty)
            {
                continue;
            }

            var separator = tag.IndexOf('=');
            if (separator < 0)
            {
                destination[tag.ToString()] = null;
            }
            else
            {
                destination[tag[..separator].ToString()] = UnescapeTagValue(tag[(separator + 1)..]);
            }
        }
    }

    private static bool IsValidCommand(string command) =>
        command.Length > 0 && command.All(static character => char.IsAsciiLetterOrDigit(character));
}
