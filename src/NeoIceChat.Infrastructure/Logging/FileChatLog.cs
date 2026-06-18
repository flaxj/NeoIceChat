using System.Text;
using NeoIceChat.Core.Chat;
using NeoIceChat.Core.Settings;

namespace NeoIceChat.Infrastructure.Logging;

public sealed class FileChatLog(AppPaths paths) : IChatLog
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async ValueTask WriteAsync(ChatEvent chatEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(chatEvent);
        var safeTarget = string.Concat(chatEvent.Target.Select(static character =>
            Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));
        var directory = Path.Combine(paths.LogsDirectory, chatEvent.Timestamp.ToString("yyyy-MM-dd"));
        var file = Path.Combine(directory, $"{chatEvent.SessionId:N}-{safeTarget}.log");
        var nick = string.IsNullOrWhiteSpace(chatEvent.Nick) ? string.Empty : $"<{chatEvent.Nick}> ";
        var line = $"{chatEvent.Timestamp:O} [{chatEvent.Kind}] {nick}{chatEvent.Text}{Environment.NewLine}";

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(directory);
            await File.AppendAllTextAsync(file, line, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}

