// The state token codec is available on net10.0 and later only: it
// uses Brotli (and BrotliCompressionOptions / System.Threading.Lock)
// that netstandard2.0/2.1 do not provide, and a netstandard build
// that could not decode
// Brotli-compressed tokens would silently diverge from the shared
// format. The consumers (the per-language MCP servers and CLIs) run
// on net10.0 or later. StateTokenLanguage itself has no such
// dependency and is available on every target framework.
#if NET10_0_OR_GREATER
using System.Buffers;
using System.IO.Compression;

namespace Esolang.Processor;

/// <summary>Why a state token could not be decoded.</summary>
public enum StateTokenError
{
    /// <summary>Decoding succeeded.</summary>
    None,

    /// <summary>
    /// The token is not a well-formed state token (bad base58, magic,
    /// flags, CRC, compression stream, or payload structure). A
    /// corrupted token reports as malformed even when the corruption
    /// hit the version or language byte, because the CRC is verified
    /// before the header is interpreted.
    /// </summary>
    Malformed,

    /// <summary>The token format version is not supported by this reader.</summary>
    VersionMismatch,

    /// <summary>The token was issued for a different language.</summary>
    LanguageMismatch,

    /// <summary>The token or its expanded payload exceeds the size limits.</summary>
    LimitExceeded,
}

/// <summary>
/// The state token envelope shared by the Esolang-NET language
/// implementations (MCP servers and CLIs): a binary form
/// <c>[magic 'E' 'S'][version][language tag][flags][payload][CRC32]</c>
/// whose payload is compressed with the smallest of no compression,
/// raw Deflate, and Brotli, then encoded as base58 (Bitcoin alphabet,
/// see <see cref="StateTokenBase58"/>) so it can be copied as a plain
/// string. Flags bits 0-1 select the compression (0 = none,
/// 1 = Deflate, 2 = Brotli) and bit 2 records whether the payload
/// embeds the source; all other bits, and compression value 3, are
/// rejected. The CRC32 (IEEE, little-endian) covers the header and
/// the compressed payload and detects corruption or copy truncation;
/// it is not a signature, so a decoded payload must still be
/// validated structurally and semantically by the language processor
/// as if the token were hand-crafted, and a decoded state is only
/// ever executed inside the usual limits. (A hand-crafted token
/// whose compression stream is truncated but whose CRC is valid can
/// decompress to a prefix of the intended payload, because the BCL
/// decompressors do not report a missing stream end; the language
/// payload validation is what rejects such a prefix. Trailing bytes
/// after the compression stream are rejected here.) Only the payload differs
/// per language; it is written and read with
/// <see cref="StateTokenPayloadWriter"/> and
/// <see cref="StateTokenPayloadReader"/> by each
/// <c>Esolang.*.Processor</c>.
/// </summary>
public static class StateTokenFormat
{
    /// <summary>Current envelope format version.</summary>
    public const byte CurrentVersion = 1;

    /// <summary>Maximum accepted state token length in characters.</summary>
    public const int MaxTokenLength = 1_000_000;

    /// <summary>Maximum expanded payload length in bytes.</summary>
    public const int MaxPayloadLength = 16 * 1024 * 1024;

    /// <summary>
    /// Envelope bytes around the (compressed) payload: the 5-byte
    /// header plus the 4-byte CRC32. Lets a caller with an issuance
    /// cap on the compressed payload length check it against
    /// <see cref="EncodeEnvelope(StateTokenLanguage, bool, ReadOnlySpan{byte}, CancellationToken)"/>'s result length.
    /// </summary>
    public const int EnvelopeOverhead = HeaderLength + CrcLength;

    const byte Magic0 = (byte)'E';
    const byte Magic1 = (byte)'S';
    const int HeaderLength = 5;
    const int CrcLength = 4;
    const byte CompressionMask = 0b0000_0011;
    const byte SourceEmbeddedFlag = 0b0000_0100;
    const byte KnownFlagsMask = 0b0000_0111;

    /// <summary>
    /// Encodes a payload into a base58 state token, trying no
    /// compression, raw Deflate, and Brotli and keeping the smallest
    /// (ties keep the simpler form).
    /// </summary>
    /// <param name="language">Language the token is issued for.</param>
    /// <param name="sourceEmbedded">Whether the payload embeds the source.</param>
    /// <param name="payload">Language payload bytes.</param>
    /// <param name="cancellationToken">
    /// Checked during compression and the base58 conversion, which
    /// can take noticeable time for large payloads.
    /// </param>
    /// <returns>The base58 state token.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="language"/> is not a defined
    /// <see cref="StateTokenLanguage"/> value, <paramref name="payload"/>
    /// is longer than <see cref="MaxPayloadLength"/>, or the encoded
    /// token would exceed <see cref="MaxTokenLength"/> characters, so
    /// no reader would accept it. Callers that give up issuance
    /// instead of failing, or have a stricter issuance cap, should
    /// check the payload and the envelope length from
    /// <see cref="EncodeEnvelope(StateTokenLanguage, bool, ReadOnlySpan{byte}, CancellationToken)"/> before base58-encoding it
    /// themselves.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static string Encode(
        StateTokenLanguage language,
        bool sourceEmbedded,
        byte[] payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return Encode(language, sourceEmbedded, payload.AsSpan(), cancellationToken);
    }

    /// <summary>
    /// Encodes a payload into a base58 state token, trying no
    /// compression, raw Deflate, and Brotli and keeping the smallest
    /// (ties keep the simpler form). Span form of the
    /// <c>byte[]</c> overload, so a payload can be issued straight
    /// from <see cref="StateTokenPayloadWriter.WrittenSpan"/>
    /// without copying it into an array first.
    /// </summary>
    /// <param name="language">Language the token is issued for.</param>
    /// <param name="sourceEmbedded">Whether the payload embeds the source.</param>
    /// <param name="payload">Language payload bytes.</param>
    /// <param name="cancellationToken">
    /// Checked during compression and the base58 conversion, which
    /// can take noticeable time for large payloads.
    /// </param>
    /// <returns>The base58 state token.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="language"/> is not a defined
    /// <see cref="StateTokenLanguage"/> value, <paramref name="payload"/>
    /// is longer than <see cref="MaxPayloadLength"/>, or the encoded
    /// token would exceed <see cref="MaxTokenLength"/> characters, so
    /// no reader would accept it.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static string Encode(
        StateTokenLanguage language,
        bool sourceEmbedded,
        ReadOnlySpan<byte> payload,
        CancellationToken cancellationToken = default)
    {
        var token = StateTokenBase58.Encode(
            EncodeEnvelope(language, sourceEmbedded, payload, cancellationToken).AsSpan(),
            cancellationToken);
        if (token.Length > MaxTokenLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payload), payload.Length,
                $"Encoded state token exceeds the maximum length of {MaxTokenLength} characters.");
        }
        return token;
    }

    /// <summary>
    /// Builds the binary envelope (header, compressed payload, CRC32)
    /// without the base58 step, so callers can apply their own
    /// issuance size cap on the envelope length before paying for the
    /// base conversion, then pass the result to
    /// <see cref="StateTokenBase58.Encode(ReadOnlySpan{byte}, CancellationToken)"/>.
    /// </summary>
    /// <param name="language">Language the token is issued for.</param>
    /// <param name="sourceEmbedded">Whether the payload embeds the source.</param>
    /// <param name="payload">Language payload bytes.</param>
    /// <param name="cancellationToken">Checked during compression.</param>
    /// <returns>The binary envelope bytes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="payload"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="language"/> is not a defined
    /// <see cref="StateTokenLanguage"/> value, or
    /// <paramref name="payload"/> is longer than
    /// <see cref="MaxPayloadLength"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static byte[] EncodeEnvelope(
        StateTokenLanguage language,
        bool sourceEmbedded,
        byte[] payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return EncodeEnvelope(
            language, sourceEmbedded, payload.AsSpan(), cancellationToken);
    }

    /// <summary>
    /// Builds the binary envelope (header, compressed payload, CRC32)
    /// without the base58 step. Span form of the <c>byte[]</c>
    /// overload, so a payload can be enveloped straight from
    /// <see cref="StateTokenPayloadWriter.WrittenSpan"/> without
    /// copying it into an array first.
    /// </summary>
    /// <param name="language">Language the token is issued for.</param>
    /// <param name="sourceEmbedded">Whether the payload embeds the source.</param>
    /// <param name="payload">Language payload bytes.</param>
    /// <param name="cancellationToken">Checked during compression.</param>
    /// <returns>The binary envelope bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="language"/> is not a defined
    /// <see cref="StateTokenLanguage"/> value, or
    /// <paramref name="payload"/> is longer than
    /// <see cref="MaxPayloadLength"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static byte[] EncodeEnvelope(
        StateTokenLanguage language,
        bool sourceEmbedded,
        ReadOnlySpan<byte> payload,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (language is not (StateTokenLanguage.Brainfuck
            or StateTokenLanguage.Piet or StateTokenLanguage.Funge
            or StateTokenLanguage.Whitespace))
        {
            throw new ArgumentOutOfRangeException(
                nameof(language), language,
                "Language is not a defined state token language.");
        }
        if (payload.Length > MaxPayloadLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payload), payload.Length,
                $"Payload exceeds the maximum state token payload length of {MaxPayloadLength} bytes.");
        }

        var best = payload;
        var bestCompression = 0;
        var deflated = Compress(payload, method: 1, cancellationToken);
        if (deflated.Length < best.Length)
        {
            best = deflated;
            bestCompression = 1;
        }
        var brotlied = Compress(payload, method: 2, cancellationToken);
        if (brotlied.Length < best.Length)
        {
            best = brotlied;
            bestCompression = 2;
        }

        var flags = (byte)(bestCompression | (sourceEmbedded ? SourceEmbeddedFlag : 0));
        var bytes = new byte[HeaderLength + best.Length + CrcLength];
        bytes[0] = Magic0;
        bytes[1] = Magic1;
        bytes[2] = CurrentVersion;
        bytes[3] = (byte)language;
        bytes[4] = flags;
        best.CopyTo(bytes.AsSpan(HeaderLength));
        var crc = Crc32(bytes.AsSpan(0, HeaderLength + best.Length));
        bytes[^4] = (byte)crc;
        bytes[^3] = (byte)(crc >> 8);
        bytes[^2] = (byte)(crc >> 16);
        bytes[^1] = (byte)(crc >> 24);
        return bytes;
    }

    /// <summary>
    /// Decodes and validates a state token envelope for the expected
    /// language, returning the decompressed payload. The CRC is
    /// verified before the header is interpreted, so a corrupted
    /// token reports <see cref="StateTokenError.Malformed"/> rather
    /// than a version or language mismatch, while a genuine
    /// other-version or other-language token (which carries a valid
    /// CRC) still reports distinctly.
    /// </summary>
    /// <param name="token">State token to decode.</param>
    /// <param name="expectedLanguage">Language the token must have been issued for.</param>
    /// <param name="payload">Decompressed payload, or empty when decoding fails.</param>
    /// <param name="sourceEmbedded">Whether the payload embeds the source.</param>
    /// <param name="actualLanguage">
    /// Language tag found in the token once its CRC and version have
    /// verified (possibly an undefined
    /// <see cref="StateTokenLanguage"/> value for a token from a
    /// newer language), or 0 when the token did not get that far.
    /// Lets callers name the actual language in a
    /// <see cref="StateTokenError.LanguageMismatch"/> message.
    /// </param>
    /// <param name="error">Why decoding failed, or <see cref="StateTokenError.None"/> on success.</param>
    /// <param name="cancellationToken">
    /// Checked during the base58 conversion and decompression of a
    /// long token.
    /// </param>
    /// <returns><see langword="true"/> when the envelope decoded and validated.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="token"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static bool TryDecode(
        string token,
        StateTokenLanguage expectedLanguage,
        out byte[] payload,
        out bool sourceEmbedded,
        out StateTokenLanguage actualLanguage,
        out StateTokenError error,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);
        return TryDecode(
            token.AsSpan(), expectedLanguage,
            out payload, out sourceEmbedded, out actualLanguage, out error,
            cancellationToken);
    }

    /// <summary>
    /// Decodes and validates a state token envelope for the expected
    /// language, returning the decompressed payload. Span form of
    /// the <c>string</c> overload, so a token embedded in a larger
    /// string can be decoded from a slice without a substring copy;
    /// the CRC-before-header reporting is the same.
    /// </summary>
    /// <param name="token">State token to decode.</param>
    /// <param name="expectedLanguage">Language the token must have been issued for.</param>
    /// <param name="payload">Decompressed payload, or empty when decoding fails.</param>
    /// <param name="sourceEmbedded">Whether the payload embeds the source.</param>
    /// <param name="actualLanguage">
    /// Language tag found in the token once its CRC and version have
    /// verified, or 0 when the token did not get that far.
    /// </param>
    /// <param name="error">Why decoding failed, or <see cref="StateTokenError.None"/> on success.</param>
    /// <param name="cancellationToken">
    /// Checked during the base58 conversion and decompression of a
    /// long token.
    /// </param>
    /// <returns><see langword="true"/> when the envelope decoded and validated.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static bool TryDecode(
        ReadOnlySpan<char> token,
        StateTokenLanguage expectedLanguage,
        out byte[] payload,
        out bool sourceEmbedded,
        out StateTokenLanguage actualLanguage,
        out StateTokenError error,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        payload = [];
        sourceEmbedded = false;
        actualLanguage = 0;
        error = StateTokenError.None;

        if (token.Length > MaxTokenLength)
        {
            error = StateTokenError.LimitExceeded;
            return false;
        }
        if (!StateTokenBase58.TryDecode(token, out var bytes, cancellationToken)
            || bytes.Length < HeaderLength + CrcLength)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        if (bytes[0] != Magic0 || bytes[1] != Magic1)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        var expectedCrc = (uint)(bytes[^4] | (bytes[^3] << 8) | (bytes[^2] << 16) | (bytes[^1] << 24));
        if (Crc32(bytes.AsSpan(0, bytes.Length - CrcLength)) != expectedCrc)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        if (bytes[2] != CurrentVersion)
        {
            error = StateTokenError.VersionMismatch;
            return false;
        }
        actualLanguage = (StateTokenLanguage)bytes[3];
        if (actualLanguage != expectedLanguage)
        {
            error = StateTokenError.LanguageMismatch;
            return false;
        }
        var flags = bytes[4];
        var compression = flags & CompressionMask;
        if ((flags & ~KnownFlagsMask) != 0 || compression == 3)
        {
            error = StateTokenError.Malformed;
            return false;
        }

        var compressedLength = bytes.Length - HeaderLength - CrcLength;
        bool decoded;
        switch (compression)
        {
            case 0:
                // The token length cap already bounds this well below
                // MaxPayloadLength.
                payload = bytes.AsSpan(HeaderLength, compressedLength).ToArray();
                decoded = true;
                break;
            case 1:
                decoded = TryDecompress(
                    bytes, compressedLength, method: 1, cancellationToken, out payload, out error);
                break;
            default:
                decoded = TryDecompress(
                    bytes, compressedLength, method: 2, cancellationToken, out payload, out error);
                break;
        }
        if (decoded)
            sourceEmbedded = (flags & SourceEmbeddedFlag) != 0;
        return decoded;
    }

    static byte[] Compress(
        ReadOnlySpan<byte> payload, int method, CancellationToken cancellationToken)
    {
        using var output = new MemoryStream();
        using (Stream stream = method == 1
            ? new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true)
            : new BrotliStream(
                output,
                new BrotliCompressionOptions
                {
                    // Brotli quality trades token size against
                    // issuance time: maximum quality for typical
                    // small states, less for the rare huge payload
                    // where it would stall the call.
                    Quality = payload.Length <= 64 * 1024 ? 11
                        : payload.Length <= 512 * 1024 ? 9 : 6,
                },
                leaveOpen: true))
        {
            for (var offset = 0; offset < payload.Length; offset += 65536)
            {
                cancellationToken.ThrowIfCancellationRequested();
                stream.Write(payload.Slice(
                    offset, Math.Min(65536, payload.Length - offset)));
            }
            cancellationToken.ThrowIfCancellationRequested();
        }
        return output.ToArray();
    }

    static bool TryDecompress(
        byte[] envelope,
        int compressedLength,
        int method,
        CancellationToken cancellationToken,
        out byte[] payload,
        out StateTokenError error)
    {
        payload = [];
        error = StateTokenError.None;
        cancellationToken.ThrowIfCancellationRequested();
        // Rented instead of allocated per call: an 80 KiB buffer
        // would otherwise dominate the decode allocation of every
        // compressed token, however small the payload.
        var buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            using var input = new MemoryStream(
                envelope, HeaderLength, compressedLength, writable: false);
            using Stream decompressor = method == 1
                ? new DeflateStream(input, CompressionMode.Decompress)
                : new BrotliStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            int read;
            while ((read = decompressor.Read(buffer.AsSpan())) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (output.Length + read > MaxPayloadLength)
                {
                    error = StateTokenError.LimitExceeded;
                    return false;
                }
                output.Write(buffer.AsSpan(0, read));
            }
            payload = output.ToArray();
            return true;
        }
        // DeflateStream reports corrupt input as
        // InvalidDataException; BrotliStream uses
        // InvalidOperationException.
        catch (InvalidDataException)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        catch (InvalidOperationException)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    static readonly uint[] CrcTable = BuildCrcTable();

    static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (var i = 0u; i < table.Length; i++)
        {
            var crc = i;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            table[i] = crc;
        }
        return table;
    }

    /// <summary>Computes the IEEE CRC32 used by the envelope.</summary>
    /// <param name="bytes">Bytes to checksum.</param>
    /// <returns>The CRC32 value.</returns>
    public static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }
}
#endif
