using NeoIceChat.Core.Settings;

namespace NeoIceChat.Infrastructure.Migration;

public sealed record LegacyImportResult(
    AppSettings Settings,
    IReadOnlyDictionary<Guid, ConnectionCredentials> Credentials,
    IReadOnlyList<string> ImportedItems,
    IReadOnlyList<string> Warnings);

