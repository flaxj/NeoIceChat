using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NeoIceChat.Core.Settings;

namespace NeoIceChat.Infrastructure.Persistence;

public sealed class ProtectedCredentialStore(AppPaths paths) : ICredentialStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("NeoIceChat.Credentials.v1");
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<ConnectionCredentials> GetAsync(Guid serverId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await LoadEntriesAsync(cancellationToken).ConfigureAwait(false);
            if (!entries.TryGetValue(serverId, out var entry))
            {
                return new ConnectionCredentials(null, null);
            }

            return new ConnectionCredentials(Unprotect(entry.ServerPassword), Unprotect(entry.SaslPassword));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetAsync(Guid serverId, ConnectionCredentials credentials, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await LoadEntriesAsync(cancellationToken).ConfigureAwait(false);
            entries[serverId] = new ProtectedEntry(Protect(credentials.ServerPassword), Protect(credentials.SaslPassword));
            await SaveEntriesAsync(entries, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RemoveAsync(Guid serverId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = await LoadEntriesAsync(cancellationToken).ConfigureAwait(false);
            if (entries.Remove(serverId))
            {
                await SaveEntriesAsync(entries, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<Guid, ProtectedEntry>> LoadEntriesAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(paths.CredentialsFile))
        {
            return [];
        }

        await using var stream = File.OpenRead(paths.CredentialsFile);
        return await JsonSerializer.DeserializeAsync<Dictionary<Guid, ProtectedEntry>>(stream, cancellationToken: cancellationToken).ConfigureAwait(false) ?? [];
    }

    private Task SaveEntriesAsync(Dictionary<Guid, ProtectedEntry> entries, CancellationToken cancellationToken) =>
        AtomicFile.WriteAllTextAsync(
            paths.CredentialsFile,
            JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }),
            cancellationToken);

    private static string? Protect(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(protectedBytes);
    }

    private static string? Unprotect(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var clearBytes = ProtectedData.Unprotect(Convert.FromBase64String(value), Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(clearBytes);
    }

    private sealed record ProtectedEntry(string? ServerPassword, string? SaslPassword);
}

