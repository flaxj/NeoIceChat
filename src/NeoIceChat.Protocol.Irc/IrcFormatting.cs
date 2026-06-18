using System.Text;

namespace NeoIceChat.Protocol.Irc;

public static class IrcFormatting
{
    public const char Bold = '\u0002';
    public const char Color = '\u0003';
    public const char HexColor = '\u0004';
    public const char Monospace = '\u0011';
    public const char Reverse = '\u0016';
    public const char Italic = '\u001d';
    public const char StrikeThrough = '\u001e';
    public const char Underline = '\u001f';
    public const char Reset = '\u000f';

    public static string Strip(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (character == Color)
            {
                SkipDigits(value, ref index, 2);
                if (index + 1 < value.Length && value[index + 1] == ',')
                {
                    index++;
                    SkipDigits(value, ref index, 2);
                }

                continue;
            }

            if (character == HexColor)
            {
                SkipHex(value, ref index);
                if (index + 1 < value.Length && value[index + 1] == ',')
                {
                    index++;
                    SkipHex(value, ref index);
                }

                continue;
            }

            if (character is Bold or Monospace or Reverse or Italic or StrikeThrough or Underline or Reset)
            {
                continue;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static void SkipDigits(string value, ref int index, int maximum)
    {
        var consumed = 0;
        while (index + 1 < value.Length && consumed < maximum && char.IsAsciiDigit(value[index + 1]))
        {
            index++;
            consumed++;
        }
    }

    private static void SkipHex(string value, ref int index)
    {
        var consumed = 0;
        while (index + 1 < value.Length && consumed < 6 && char.IsAsciiHexDigit(value[index + 1]))
        {
            index++;
            consumed++;
        }
    }
}

