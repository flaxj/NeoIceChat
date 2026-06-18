using System.Net;
using System.Net.Sockets;
using System.Text;
using NeoIceChat.Protocol.Irc;

namespace NeoIceChat.Protocol.Irc.Tests;

public sealed class IrcClientIntegrationTests
{
    [Fact(Timeout = 10_000)]
    public async Task Client_RegistersRespondsToPingAndReceivesMessage()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var serverTask = RunServerAsync(listener, cancellation.Token);

        await using var client = new IrcClient();
        var registered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var messageReceived = new TaskCompletionSource<IrcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.StateChanged += (_, eventArgs) =>
        {
            if (eventArgs.Current == IrcConnectionState.Registered)
            {
                registered.TrySetResult();
            }
        };
        client.MessageReceived += (_, eventArgs) =>
        {
            if (eventArgs.Message.Command == "PRIVMSG")
            {
                messageReceived.TrySetResult(eventArgs.Message);
            }
        };

        await client.ConnectAsync(
            new IrcConnectionOptions
            {
                Host = "127.0.0.1",
                Port = endpoint.Port,
                UseTls = false,
                Nickname = "neo",
                SendInterval = TimeSpan.Zero,
            },
            cancellation.Token);

        await registered.Task.WaitAsync(cancellation.Token);
        var message = await messageReceived.Task.WaitAsync(cancellation.Token);
        var receivedLines = await serverTask;

        Assert.Contains(receivedLines, static line => line == "PONG :token");
        Assert.Equal("hello from test server", message.Trailing);
    }

    private static async Task<IReadOnlyList<string>> RunServerAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
        var lines = new List<string>();
        while (lines.Count < 3)
        {
            lines.Add((await reader.ReadLineAsync(cancellationToken))!);
        }

        await writer.WriteLineAsync(":test CAP * LS :message-tags server-time");
        var capRequest = await reader.ReadLineAsync(cancellationToken);
        lines.Add(capRequest!);
        await writer.WriteLineAsync(":test CAP neo ACK :message-tags server-time");
        var capEnd = await reader.ReadLineAsync(cancellationToken);
        lines.Add(capEnd!);
        await writer.WriteLineAsync(":test 001 neo :welcome");
        await writer.WriteLineAsync("PING :token");
        lines.Add((await reader.ReadLineAsync(cancellationToken))!);
        await writer.WriteLineAsync(":friend!u@h PRIVMSG #neo :hello from test server");
        return lines;
    }
}

