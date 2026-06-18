using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using NeoIceChat.Plugin.Abstractions;

namespace NeoIceChat.Plugins.Scripting;

public sealed class ScriptingPlugin : INeoIceChatPlugin
{
    private IPluginContext? _context;
    private ScriptOptions? _scriptOptions;

    public Task InitializeAsync(IPluginContext context, CancellationToken cancellationToken)
    {
        _context = context;
        _scriptOptions = ScriptOptions.Default
            .AddReferences(typeof(IPluginContext).Assembly)
            .AddImports("System", "System.Linq", "System.Threading", "System.Threading.Tasks", "NeoIceChat.Plugin.Abstractions");
        context.Commands.Register("script", "Runs a trusted C# script file: /script path.csx", RunScriptAsync);
        context.Logger.Log(PluginLogLevel.Warning, "C# scripts are trusted code and have the same user permissions as NeoIceChat.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _context = null;
        _scriptOptions = null;
        return Task.CompletedTask;
    }

    private async ValueTask RunScriptAsync(PluginCommandContext command, CancellationToken cancellationToken)
    {
        if (_context is null || _scriptOptions is null)
        {
            throw new InvalidOperationException("The scripting plugin is not initialized.");
        }

        var path = command.Arguments.Trim().Trim('"');
        if (path.Length == 0 || !File.Exists(path))
        {
            throw new FileNotFoundException("Use /script with the path to an existing .csx file.", path);
        }

        if (!Path.GetExtension(path).Equals(".csx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("NeoIceChat scripts must use the .csx extension.");
        }

        var source = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var globals = new ScriptGlobals(_context, command.SessionId, command.Target);
        try
        {
            await CSharpScript.RunAsync(source, _scriptOptions, globals, typeof(ScriptGlobals), cancellationToken).ConfigureAwait(false);
        }
        catch (CompilationErrorException error)
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, error.Diagnostics), error);
        }
    }
}

public sealed record ScriptGlobals(IPluginContext Plugin, Guid SessionId, string Target)
{
    public ValueTask SendAsync(string message, CancellationToken cancellationToken = default) =>
        Plugin.Irc.SendMessageAsync(SessionId, Target, message, cancellationToken);

    public ValueTask RawAsync(string command, CancellationToken cancellationToken = default) =>
        Plugin.Irc.SendRawAsync(SessionId, command, cancellationToken);
}

