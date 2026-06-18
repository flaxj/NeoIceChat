using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace NeoIceChat.PluginHost;

public sealed record PluginInstallResult(PluginManifest Manifest, string InstallDirectory, string PackageSha256);

public sealed class PluginPackageInstaller(string pluginRoot)
{
    public const long MaximumPackageBytes = 100L * 1024 * 1024;
    public const long MaximumExpandedBytes = 250L * 1024 * 1024;

    public async Task<PluginInstallResult> InstallAsync(string packagePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packagePath);
        var package = new FileInfo(packagePath);
        if (!package.Exists)
        {
            throw new FileNotFoundException("Plugin package was not found.", packagePath);
        }

        if (!package.Extension.Equals(".neoplugin", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("NeoIceChat plugin packages must use the .neoplugin extension.");
        }

        if (package.Length > MaximumPackageBytes)
        {
            throw new InvalidDataException("Plugin package exceeds the 100 MB limit.");
        }

        var packageHash = await ComputeHashAsync(packagePath, cancellationToken).ConfigureAwait(false);
        using var archive = ZipFile.OpenRead(packagePath);
        var manifestEntry = archive.GetEntry("plugin.json") ?? throw new InvalidDataException("Package does not contain plugin.json.");
        PluginManifest manifest;
        await using (var stream = manifestEntry.Open())
        {
            manifest = await JsonSerializer.DeserializeAsync<PluginManifest>(stream, cancellationToken: cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidDataException("Plugin manifest is empty.");
        }

        var errors = PluginManifestValidator.Validate(manifest);
        if (errors.Count > 0)
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, errors));
        }

        if (manifest.Files.Count == 0)
        {
            throw new InvalidDataException("Packaged plugins must declare SHA-256 hashes for every payload file.");
        }

        var expandedSize = archive.Entries.Sum(static entry => entry.Length);
        if (expandedSize > MaximumExpandedBytes)
        {
            throw new InvalidDataException("Expanded plugin package exceeds the 250 MB limit.");
        }

        var staging = Path.Combine(pluginRoot, ".staging", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var normalized = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                var destination = Path.GetFullPath(Path.Combine(staging, normalized));
                var stagingRoot = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
                if (!destination.StartsWith(stagingRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Unsafe package path '{entry.FullName}'.");
                }

                if (entry.FullName.EndsWith('/', StringComparison.Ordinal))
                {
                    Directory.CreateDirectory(destination);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                await using var input = entry.Open();
                await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
            }

            var payloadFiles = Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(staging, path).Replace('\\', '/'))
                .Where(static path => !path.Equals("plugin.json", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (payloadFiles.Except(manifest.Files.Keys, StringComparer.OrdinalIgnoreCase).Any() ||
                manifest.Files.Keys.Except(payloadFiles, StringComparer.OrdinalIgnoreCase).Any())
            {
                throw new InvalidDataException("Package payload does not match the manifest file list.");
            }

            foreach (var file in manifest.Files)
            {
                var actual = await ComputeHashAsync(Path.Combine(staging, file.Key.Replace('/', Path.DirectorySeparatorChar)), cancellationToken).ConfigureAwait(false);
                if (!actual.Equals(file.Value, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"SHA-256 mismatch for '{file.Key}'.");
                }
            }

            var versionDirectory = Path.Combine(pluginRoot, manifest.Id, manifest.Version);
            if (Directory.Exists(versionDirectory))
            {
                throw new IOException($"Plugin {manifest.Id} version {manifest.Version} is already installed.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(versionDirectory)!);
            Directory.Move(staging, versionDirectory);
            return new PluginInstallResult(manifest, versionDirectory, packageHash);
        }
        catch
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }

            throw;
        }
    }

    private static async Task<string> ComputeHashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

