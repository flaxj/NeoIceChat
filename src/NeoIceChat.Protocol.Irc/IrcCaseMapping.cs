namespace NeoIceChat.Protocol.Irc;

public enum IrcCaseMapping
{
    Ascii,
    Rfc1459,
    StrictRfc1459,
}

public sealed class IrcStringComparer(IrcCaseMapping mapping) : StringComparer
{
    public override int Compare(string? x, string? y) =>
        string.Compare(Normalize(x), Normalize(y), StringComparison.Ordinal);

    public override bool Equals(string? x, string? y) =>
        string.Equals(Normalize(x), Normalize(y), StringComparison.Ordinal);

    public override int GetHashCode(string obj)
    {
        ArgumentNullException.ThrowIfNull(obj);
        return StringComparer.Ordinal.GetHashCode(Normalize(obj)!);
    }

    private string? Normalize(string? value)
    {
        if (value is null)
        {
            return null;
        }

        return string.Create(value.Length, (value, mapping), static (destination, state) =>
        {
            for (var index = 0; index < state.value.Length; index++)
            {
                var character = char.ToLowerInvariant(state.value[index]);
                destination[index] = state.mapping switch
                {
                    IrcCaseMapping.Rfc1459 => character switch
                    {
                        '[' => '{',
                        ']' => '}',
                        '\\' => '|',
                        '~' => '^',
                        _ => character,
                    },
                    IrcCaseMapping.StrictRfc1459 => character switch
                    {
                        '[' => '{',
                        ']' => '}',
                        '\\' => '|',
                        _ => character,
                    },
                    _ => character,
                };
            }
        });
    }
}

