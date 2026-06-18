namespace NeoIceChat.Infrastructure.Persistence;

internal static class AtomicFile
{
    public static async Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var directory = Path.GetDirectoryName(path) ?? throw new ArgumentException("A directory is required.", nameof(path));
        Directory.CreateDirectory(directory);

        var temporaryPath = path + ".tmp";
        var backupPath = path + ".bak";
        await File.WriteAllTextAsync(temporaryPath, content, cancellationToken).ConfigureAwait(false);

        if (File.Exists(path))
        {
            File.Replace(temporaryPath, path, backupPath, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(temporaryPath, path);
        }
    }
}

