using System.Text.Json.Serialization;

namespace NeoIceChat.PluginHost;

public sealed record PluginManifest
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("version")]
    public required string Version { get; init; }

    [JsonPropertyName("apiVersion")]
    public required string ApiVersion { get; init; }

    [JsonPropertyName("entryAssembly")]
    public required string EntryAssembly { get; init; }

    [JsonPropertyName("entryType")]
    public required string EntryType { get; init; }

    [JsonPropertyName("minimumHostVersion")]
    public string MinimumHostVersion { get; init; } = "0.1.0";

    [JsonPropertyName("authors")]
    public IReadOnlyList<string> Authors { get; init; } = [];

    [JsonPropertyName("requestedFeatures")]
    public IReadOnlyList<string> RequestedFeatures { get; init; } = [];

    [JsonPropertyName("files")]
    public IReadOnlyDictionary<string, string> Files { get; init; } = new Dictionary<string, string>();
}

public static class PluginManifestValidator
{
    private static readonly System.Text.RegularExpressions.Regex IdPattern =
        new("^[a-z0-9]+(?:[.-][a-z0-9]+)*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public static IReadOnlyList<string> Validate(PluginManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var errors = new List<string>();
        if (manifest.SchemaVersion != PluginManifest.CurrentSchemaVersion)
        {
            errors.Add($"Unsupported manifest schema {manifest.SchemaVersion}.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Id) || !IdPattern.IsMatch(manifest.Id))
        {
            errors.Add("Plugin ID must be lowercase and use dot/dash-separated identifiers.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            errors.Add("Plugin name is required.");
        }

        if (!System.Version.TryParse(manifest.Version.Split('-', 2)[0], out _))
        {
            errors.Add("Plugin version must be a semantic version.");
        }

        if (!System.Version.TryParse(manifest.ApiVersion, out _))
        {
            errors.Add("API version must be a version number.");
        }

        ValidateRelativePath(manifest.EntryAssembly, "Entry assembly", errors);
        if (string.IsNullOrWhiteSpace(manifest.EntryType))
        {
            errors.Add("Entry type is required.");
        }

        foreach (var file in manifest.Files)
        {
            ValidateRelativePath(file.Key, "Package file", errors);
            if (file.Value.Length != 64 || !file.Value.All(char.IsAsciiHexDigit))
            {
                errors.Add($"File '{file.Key}' does not have a valid SHA-256 hash.");
            }
        }

        return errors;
    }

    internal static void ValidateRelativePath(string path, string label, ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains("..", StringComparison.Ordinal) ||
            path.Contains(':', StringComparison.Ordinal))
        {
            errors.Add($"{label} must be a safe relative path.");
        }
    }
}

