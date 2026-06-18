using NeoIceChat.Protocol.Irc;

namespace NeoIceChat.Protocol.Irc.Tests;

public sealed class IrcUtilityTests
{
    [Fact]
    public void Rfc1459Comparer_HandlesSpecialCasePairs()
    {
        var comparer = new IrcStringComparer(IrcCaseMapping.Rfc1459);

        Assert.True(comparer.Equals("Nick[One]\\~", "nick{one}|^"));
    }

    [Fact]
    public void StripFormatting_RemovesMircAndHexColors()
    {
        var formatted = $"{IrcFormatting.Bold}bold{IrcFormatting.Bold} {IrcFormatting.Color}04,02red {IrcFormatting.HexColor}FF00AAgreen{IrcFormatting.Reset}";

        Assert.Equal("bold red green", IrcFormatting.Strip(formatted));
    }

    [Fact]
    public void CtcpAction_RoundTrips()
    {
        var original = new CtcpMessage("ACTION", "waves hello");

        Assert.True(CtcpMessage.TryParse(original.ToString(), out var parsed));
        Assert.Equal(original, parsed);
    }

    [Fact]
    public void DccOffer_ParsesQuotedFileAndPackedIpv4Address()
    {
        var message = new CtcpMessage("DCC", "SEND \"photo one.png\" 2130706433 5000 1024 token");

        Assert.True(DccFileOffer.TryParse(message, out var offer));
        Assert.Equal("photo one.png", offer.FileName);
        Assert.Equal("127.0.0.1", offer.Address.ToString());
        Assert.Equal(5000, offer.Port);
        Assert.Equal(1024, offer.Size);
        Assert.Equal("token", offer.Token);
    }
}
