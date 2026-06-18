using NeoIceChat.Plugin.Abstractions;

namespace NeoIceChat.Plugins.Sample;

public sealed class SamplePlugin : INeoIceChatPlugin
{
    private IPluginContext? _context;

    public Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        _context = context;
        context.Commands.Register(
            "hello",
            "Sends a hello message to the active target.",
            async (command, token) =>
            {
                var suffix = string.IsNullOrWhiteSpace(command.Arguments) ? "from NeoIceChat" : command.Arguments;
                await context.Irc.SendMessageAsync(command.SessionId, command.Target, $"Hello {suffix}!", token);
            });
        context.Events.Subscribe<PluginConnectedEvent>((connected, _) =>
        {
            context.Logger.Log(PluginLogLevel.Information, $"Connected to {connected.Network} as {connected.Nickname}.");
            return ValueTask.CompletedTask;
        });
        context.Logger.Log(PluginLogLevel.Information, "Sample plugin initialized. Try /hello.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _context?.Logger.Log(PluginLogLevel.Information, "Sample plugin stopped.");
        _context = null;
        return Task.CompletedTask;
    }
}

