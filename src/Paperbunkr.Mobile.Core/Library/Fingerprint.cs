using System.Security.Cryptography;

namespace Paperbunkr.Mobile.Core.Library;

public sealed record FileFingerprint(long Size, string Sha256);

public static class Fingerprint
{
    public const int HeadBytes = 1024 * 1024;
    public const int TailBytes = 64 * 1024;

    public static async Task<FileFingerprint> ComputeAsync(Stream seekable, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(seekable);
        if (!seekable.CanSeek)
            throw new ArgumentException("Fingerprint needs a seekable stream.", nameof(seekable));

        long origin = seekable.Position;
        try
        {
            long size = seekable.Length;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[64 * 1024];
            await HashRangeAsync(seekable, 0, Math.Min(size, HeadBytes), hash, buffer, cancellationToken).ConfigureAwait(false);
            long tail = Math.Min(size, TailBytes);
            await HashRangeAsync(seekable, size - tail, tail, hash, buffer, cancellationToken).ConfigureAwait(false);
            return new FileFingerprint(size, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        finally
        {
            seekable.Position = origin;
        }
    }

    private static async Task HashRangeAsync(Stream s, long start, long count, IncrementalHash hash, byte[] buffer, CancellationToken ct)
    {
        s.Position = start;
        while (count > 0)
        {
            int n = await s.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, count)), ct).ConfigureAwait(false);
            if (n == 0)
                throw new EndOfStreamException("The file ended before its reported length.");
            hash.AppendData(buffer, 0, n);
            count -= n;
        }
    }
}
