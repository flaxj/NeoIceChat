using NeoIceChat.Protocol.Irc;

namespace NeoIceChat.Protocol.Irc.Tests;

public sealed class IrcParserTests
{
    [Fact]
    public void Parse_ReadsTagsPrefixCommandAndTrailingParameter()
    {
        var message = IrcParser.Parse("@time=2026-06-18T12:00:00.000Z;example=hello\\sworld :nick!user@host PRIVMSG #neo :hello there");

        Assert.Equal("2026-06-18T12:00:00.000Z", message.Tags["time"]);
        Assert.Equal("hello world", message.Tags["example"]);
        Assert.Equal("nick!user@host", message.Prefix);
        Assert.Equal("nick", message.Nick);
        Assert.Equal("PRIVMSG", message.Command);
        Assert.Equal(["#neo", "hello there"], message.Parameters);
    }

    [Theory]
    [InlineData("")]
    [InlineData("@tag")]
    [InlineData(":prefix")]
    [InlineData("PRIV@MSG target")]
    public void TryParse_RejectsMalformedLines(string line)
    {
        Assert.False(IrcParser.TryParse(line, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Serialize_RoundTripsMessage()
    {
        var original = new IrcMessage(
            new Dictionary<string, string?> { ["label"] = "a;b c", ["flag"] = null },
            "server.example",
            "notice",
            ["nick", "hello world"]);

        var serialized = IrcParser.Serialize(original);
        var parsed = IrcParser.Parse(serialized);

        Assert.Equal("a;b c", parsed.Tags["label"]);
        Assert.True(parsed.Tags.ContainsKey("flag"));
        Assert.Equal(original.Prefix, parsed.Prefix);
        Assert.Equal("NOTICE", parsed.Command);
        Assert.Equal(original.Parameters, parsed.Parameters);
    }

    [Fact]
    public void Parse_RejectsMoreThanFifteenParameters()
    {
        var line = "COMMAND " + string.Join(' ', Enumerable.Range(1, 16));

        Assert.False(IrcParser.TryParse(line, out _, out var error));
        Assert.Contains("15", error, StringComparison.Ordinal);
    }
}

