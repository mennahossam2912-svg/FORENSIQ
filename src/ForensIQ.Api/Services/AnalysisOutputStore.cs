using System.Security.Cryptography;
using System.Text;
using ForensIQ.Core.Storage;

namespace ForensIQ.Api.Services;

/// <summary>
/// Writes small retained analysis JSON outputs and hashes them incrementally while streaming. It is
/// never used for raw memory dumps, which have their own upload path.
/// </summary>
internal static class AnalysisOutputStore
{
    private const int BufferSize = 81_920;

    internal static async Task<(string Sha256, long SizeBytes)> WriteJsonAsync(
        IEvidenceStorage storage,
        string relativePath,
        string json,
        CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        await using var stream = await storage.OpenWriteAsync(relativePath, cancellationToken).ConfigureAwait(false);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        for (var offset = 0; offset < bytes.Length; offset += BufferSize)
        {
            var length = Math.Min(BufferSize, bytes.Length - offset);
            var segment = bytes.AsMemory(offset, length);
            await stream.WriteAsync(segment, cancellationToken).ConfigureAwait(false);
            hash.AppendData(segment.Span);
        }

        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        return (Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), bytes.LongLength);
    }

    internal static async Task<string> ReadJsonAsync(
        IEvidenceStorage storage,
        string relativePath,
        CancellationToken cancellationToken)
    {
        await using var stream = await storage.OpenReadAsync(relativePath, cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }
}
