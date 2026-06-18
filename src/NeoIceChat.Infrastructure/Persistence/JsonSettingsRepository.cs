using System.Text.Json;
using System.Text.Json.Serialization;
using NeoIceChat.Core.Settings;

namespace NeoIceChat.Infrastructure.Persistence;

public sealed class JsonSettingsRepository(AppPaths paths) : ISettingsRepository
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.General)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(paths.SettingsFile))
            {
                return new AppSettings();
            }

            await using var stream = File.OpenRead(paths.SettingsFile);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, _options, cancellationToken).ConfigureAwait(false)
                ?? new AppSettings();
            return Migrate(settings);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Settings file '{paths.SettingsFile}' is not valid JSON.", error);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var normalized = settings with { SchemaVersion = AppSettings.CurrentSchemaVersion };
            var json = JsonSerializer.Serialize(normalized, _options);
            await AtomicFile.WriteAllTextAsync(paths.SettingsFile, json, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static AppSettings Migrate(AppSettings settings) => settings.SchemaVersion switch
    {
        AppSettings.CurrentSchemaVersion => settings,
        > AppSettings.CurrentSchemaVersion => throw new InvalidDataException(
            $"Settings schema {settings.SchemaVersion} is newer than this NeoIceChat version supports."),
        _ => settings with { SchemaVersion = AppSettings.CurrentSchemaVersion },
    };
}

