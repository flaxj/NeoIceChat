using System.Collections.ObjectModel;

namespace NeoIceChat.Protocol.Irc;

/// <summary>Represents one parsed IRC protocol message.</summary>
public sealed record IrcMessage
{
    public IrcMessage(
        IReadOnlyDictionary<string, string?>? tags,
        string? prefix,
        string command,
        IReadOnlyList<string>? parameters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        Tags = tags is null
            ? EmptyTags
            : new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>(tags, StringComparer.Ordinal));
        Prefix = prefix;
        Command = command.ToUpperInvariant();
        Parameters = parameters is null ? [] : [.. parameters];
    }

    private static IReadOnlyDictionary<string, string?> EmptyTags { get; } =
        new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>());

    public IReadOnlyDictionary<string, string?> Tags { get; }

    public string? Prefix { get; }

    public string Command { get; }

    public IReadOnlyList<string> Parameters { get; }

    public string? Trailing => Parameters.Count == 0 ? null : Parameters[^1];

    public bool IsNumeric => Command.Length == 3 && Command.All(char.IsAsciiDigit);

    public int? Numeric => IsNumeric && int.TryParse(Command, out var value) ? value : null;

    public string? Nick
    {
        get
        {
            if (Prefix is null)
            {
                return null;
            }

            var separator = Prefix.IndexOfAny(['!', '@']);
            return separator < 0 ? Prefix : Prefix[..separator];
        }
    }
}

