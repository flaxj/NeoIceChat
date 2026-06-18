namespace NeoIceChat.Core.Settings;

public interface ISettingsRepository
{
    Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public interface ICredentialStore
{
    Task<ConnectionCredentials> GetAsync(Guid serverId, CancellationToken cancellationToken = default);

    Task SetAsync(Guid serverId, ConnectionCredentials credentials, CancellationToken cancellationToken = default);

    Task RemoveAsync(Guid serverId, CancellationToken cancellationToken = default);
}

public interface IChatLog
{
    ValueTask WriteAsync(Chat.ChatEvent chatEvent, CancellationToken cancellationToken = default);
}

