using System.Diagnostics;
using NeoIceChat.Plugin.Abstractions;

namespace NeoIceChat;

public interface IAppLogger
{
    void Write(PluginLogLevel level, string message, Exception? error = null);
}

public sealed class DebugAppLogger : IAppLogger
{
    public void Write(PluginLogLevel level, string message, Exception? error = null)
    {
        Debug.WriteLine($"[{DateTimeOffset.Now:O}] [{level}] {message}");
        if (error is not null)
        {
            Debug.WriteLine(error);
        }
    }
}

