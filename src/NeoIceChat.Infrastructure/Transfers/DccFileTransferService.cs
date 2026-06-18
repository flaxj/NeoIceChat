using System.Buffers.Binary;
using System.Net.Sockets;
using NeoIceChat.Protocol.Irc;

namespace NeoIceChat.Infrastructure.Transfers;

public sealed record DccTransferProgress(long BytesTransferred, long TotalBytes)
{
    public double Percentage => TotalBytes == 0 ? 100 : BytesTransferred * 100d / TotalBytes;
}

public sealed class DccFileTransferService
{
    public const long DefaultMaximumFileSize = 2L * 1024 * 1024 * 1024;

    public async Task ReceiveAsync(
        DccFileOffer offer,
        string destinationPath,
        IProgress<DccTransferProgress>? progress = null,
        long maximumFileSize = DefaultMaximumFileSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        if (offer.Size > maximumFileSize)
        {
            throw new InvalidDataException($"The offered file exceeds the configured {maximumFileSize:N0}-byte limit.");
        }

        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath) ?? throw new ArgumentException("A destination directory is required.", nameof(destinationPath));
        Directory.CreateDirectory(directory);
        var partialPath = fullPath + ".part";
        if (File.Exists(partialPath))
        {
            File.Delete(partialPath);
        }

        using var client = new TcpClient(offer.Address.AddressFamily) { NoDelay = true };
        await client.ConnectAsync(offer.Address, offer.Port, cancellationToken).ConfigureAwait(false);
        await using var network = client.GetStream();
        await using var output = new FileStream(
            partialPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.Read,
            64 * 1024,
            useAsync: true);

        var buffer = new byte[64 * 1024];
        var acknowledgement = new byte[4];
        long transferred = 0;
        while (transferred < offer.Size)
        {
            var wanted = (int)Math.Min(buffer.Length, offer.Size - transferred);
            var read = await network.ReadAsync(buffer.AsMemory(0, wanted), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException($"DCC sender closed after {transferred:N0} of {offer.Size:N0} bytes.");
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            transferred += read;
            BinaryPrimitives.WriteUInt32BigEndian(acknowledgement, unchecked((uint)transferred));
            await network.WriteAsync(acknowledgement, cancellationToken).ConfigureAwait(false);
            progress?.Report(new DccTransferProgress(transferred, offer.Size));
        }

        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        output.Close();
        File.Move(partialPath, fullPath, overwrite: true);
    }
}
