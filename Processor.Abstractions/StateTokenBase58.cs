// See StateToken.cs for why the state token codec is net10.0+ only.
#if NET10_0_OR_GREATER
using System.Numerics;

namespace Esolang.Processor;

/// <summary>
/// Base58 (Bitcoin alphabet) encoding for state tokens, implemented
/// locally so consumers stay Native AOT safe without an extra
/// dependency. Leading zero bytes map to leading <c>'1'</c>
/// characters. Conversion is divide-and-conquer over
/// <see cref="BigInteger"/>: the naive digit-by-digit conversion is
/// quadratic with a large constant and would take seconds on the
/// largest tokens. Splits are at chunk sizes 10 * 2^k digits, so the
/// only powers needed are the fixed 58^(10 * 2^k) sequence (computed
/// by squaring): a caller-controlled token length cannot pin
/// unbounded memory in a cache keyed by arbitrary exponents.
/// </summary>
public static class StateTokenBase58
{
    const string Alphabet =
        "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";

    static readonly sbyte[] AlphabetValues = BuildAlphabetValues();

    // 58^(10 * 2^k) for k = 0..27, filled lazily under a lock.
    // ChunkDigits never returns more than 10 * 2^27 (the next chunk
    // would exceed any int digit count), so the table covers every
    // input length, including envelopes past the token length cap
    // that Encode rejects only after encoding them.
    static readonly BigInteger?[] ChunkPowers = new BigInteger?[28];
    static readonly Lock ChunkPowersLock = new();

    static sbyte[] BuildAlphabetValues()
    {
        var values = new sbyte[128];
        Array.Fill(values, (sbyte)-1);
        for (var i = 0; i < Alphabet.Length; i++)
            values[Alphabet[i]] = (sbyte)i;
        return values;
    }

    /// <summary>
    /// Encodes bytes as base58; leading zero bytes become leading
    /// <c>'1'</c> characters. An empty input encodes to an empty
    /// string.
    /// </summary>
    /// <param name="bytes">Bytes to encode.</param>
    /// <param name="cancellationToken">Checked during the conversion of a large input.</param>
    /// <returns>The base58 string.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="bytes"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static string Encode(byte[] bytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return Encode(bytes.AsSpan(), cancellationToken);
    }

    /// <summary>
    /// Encodes bytes as base58; leading zero bytes become leading
    /// <c>'1'</c> characters. An empty input encodes to an empty
    /// string. Span form of the <c>byte[]</c> overload, so a caller
    /// holding a slice does not copy it into an array first.
    /// </summary>
    /// <param name="bytes">Bytes to encode.</param>
    /// <param name="cancellationToken">Checked during the conversion of a large input.</param>
    /// <returns>The base58 string.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static string Encode(
        ReadOnlySpan<byte> bytes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var zeros = 0;
        while (zeros < bytes.Length && bytes[zeros] == 0)
            zeros++;
        if (zeros == bytes.Length)
            return new string('1', zeros);

        var number = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
        // The bit-length estimate is the exact digit count or one
        // over (58^digits always exceeds the number), never under.
        var digits = (int)(number.GetBitLength() / Math.Log2(58)) + 1;
        while (digits > 1 && PowerOf58(digits - 1, cancellationToken) > number)
            digits--;

        // Write straight into the result string instead of a
        // temporary char[] that new string(buffer) would copy.
        return string.Create(
            zeros + digits,
            (number, zeros, digits, cancellationToken),
            static (buffer, state) =>
            {
                buffer[..state.zeros].Fill('1');
                EncodeFixed(
                    state.number, state.digits, buffer, state.zeros,
                    state.cancellationToken);
            });
    }

    /// <summary>Decodes a base58 string.</summary>
    /// <param name="text">Base58 text to decode.</param>
    /// <param name="bytes">Decoded bytes, or empty when decoding fails.</param>
    /// <param name="cancellationToken">Checked during the conversion of a long input.</param>
    /// <returns>
    /// <see langword="true"/> when <paramref name="text"/> is
    /// non-empty valid base58.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static bool TryDecode(
        string text, out byte[] bytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TryDecode(text.AsSpan(), out bytes, cancellationToken);
    }

    /// <summary>Decodes base58 text.</summary>
    /// <param name="text">
    /// Base58 text to decode. Span form of the <c>string</c>
    /// overload, so a token embedded in a larger string can be
    /// decoded from a slice without a substring copy.
    /// </param>
    /// <param name="bytes">Decoded bytes, or empty when decoding fails.</param>
    /// <param name="cancellationToken">Checked during the conversion of a long input.</param>
    /// <returns>
    /// <see langword="true"/> when <paramref name="text"/> is
    /// non-empty valid base58.
    /// </returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static bool TryDecode(
        ReadOnlySpan<char> text, out byte[] bytes,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        bytes = [];
        if (text.Length == 0)
            return false;

        var zeros = 0;
        while (zeros < text.Length && text[zeros] == '1')
            zeros++;
        for (var i = zeros; i < text.Length; i++)
        {
            var c = text[i];
            if (c >= 128 || AlphabetValues[c] < 0)
                return false;
        }
        if (zeros == text.Length)
        {
            bytes = new byte[zeros];
            return true;
        }

        var number = DecodeRange(text[zeros..], cancellationToken);
        var body = number.ToByteArray(isUnsigned: true, isBigEndian: true);
        bytes = new byte[zeros + body.Length];
        body.CopyTo(bytes, zeros);
        return true;
    }

    // The chunk size for splitting a conversion of the given digit
    // count: the largest 10 * 2^k below it.
    static int ChunkDigits(int digits)
    {
        var chunk = 10;
        // chunk * 2 < digits, written so the doubling cannot
        // overflow for digit counts near int.MaxValue.
        while (chunk <= (digits - 1) / 2)
            chunk *= 2;
        return chunk;
    }

    static BigInteger ChunkPower(int chunkDigits)
    {
        var index = 0;
        for (var size = 10; size < chunkDigits; size *= 2)
            index++;
        lock (ChunkPowersLock)
            return ChunkPowerLocked(index);
    }

    static BigInteger ChunkPowerLocked(int index)
    {
        if (ChunkPowers[index] is { } cached)
            return cached;
        var power = index == 0
            ? BigInteger.Pow(58, 10)
            : ChunkPowerLocked(index - 1) * ChunkPowerLocked(index - 1);
        ChunkPowers[index] = power;
        return power;
    }

    // 58^digits for the digit-count adjustment in Encode, composed
    // from chunk powers and a small remainder power.
    static BigInteger PowerOf58(int digits, CancellationToken cancellationToken)
    {
        var result = BigInteger.One;
        var remaining = digits;
        while (remaining >= 10)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var chunk = ChunkDigits(remaining + 1);
            result *= ChunkPower(chunk);
            remaining -= chunk;
        }
        return result * BigInteger.Pow(58, remaining);
    }

    // Writes exactly `digits` base58 characters for a number below
    // 58^digits, zero-padded with '1' on the left.
    static void EncodeFixed(
        BigInteger number, int digits, Span<char> buffer, int offset,
        CancellationToken cancellationToken)
    {
        if (digits <= 10)
        {
            var value = (ulong)number;
            for (var i = digits - 1; i >= 0; i--)
            {
                buffer[offset + i] = Alphabet[(int)(value % 58)];
                value /= 58;
            }
            return;
        }
        cancellationToken.ThrowIfCancellationRequested();
        var low = ChunkDigits(digits);
        var high = BigInteger.DivRem(number, ChunkPower(low), out var remainder);
        EncodeFixed(high, digits - low, buffer, offset, cancellationToken);
        EncodeFixed(
            remainder, low, buffer, offset + digits - low, cancellationToken);
    }

    static BigInteger DecodeRange(
        ReadOnlySpan<char> text, CancellationToken cancellationToken)
    {
        if (text.Length <= 10)
        {
            ulong value = 0;
            foreach (var c in text)
                value = value * 58 + (ulong)AlphabetValues[c];
            return value;
        }
        cancellationToken.ThrowIfCancellationRequested();
        var low = ChunkDigits(text.Length);
        var high = DecodeRange(text[..^low], cancellationToken);
        var remainder = DecodeRange(text[^low..], cancellationToken);
        return high * ChunkPower(low) + remainder;
    }
}
#endif
