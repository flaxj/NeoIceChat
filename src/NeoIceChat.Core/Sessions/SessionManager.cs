using NeoIceChat.Core.Settings;

namespace NeoIceChat.Core.Sessions;

public sealed class SessionManager(ICredentialStore credentialStore, IChatLog chatLog) : IAsyncDisposable
{
    private readonly Dictionary<Guid, IrcSession> _sessions = [];

    public event EventHandler<IrcSession>? SessionAdded;

    public event EventHandler<IrcSession>? SessionRemoved;

    public IReadOnlyCollection<IrcSession> Sessions => _sessions.Values;

    public IrcSession Create(ServerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var session = new IrcSession(profile, credentialStore, chatLog);
        _sessions.Add(session.Id, session);
        SessionAdded?.Invoke(this, session);
        return session;
    }

    public async Task RemoveAsync(Guid sessionId)
    {
        if (!_sessions.Remove(sessionId, out var session))
        {
            return;
        }

        await session.DisposeAsync().ConfigureAwait(false);
        SessionRemoved?.Invoke(this, session);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions.Values.ToArray())
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }

        _sessions.Clear();
    }
}
