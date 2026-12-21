// See StateToken.cs for why the state token codec is net10.0+ only.
#if NET10_0_OR_GREATER
using System.Buffers;
using System.Text;

namespace Esolang.Processor;

/// <summary>
/// Writes a state token payload: unsigned integers as LEB128
/// varints, signed integers as zigzag LEB128 varints, strings as a
/// varint byte length plus UTF-8 bytes, byte arrays either
/// length-prefixed (<see cref="WriteBytes"/>) or raw
/// (<see cref="WriteRawBytes"/>, for fixed-length fields such as a
/// source hash), and arrays as an element-count varint plus the
/// elements (written by the caller). The field layout is defined by
/// each language processor; this writer only fixes the primitive
/// encodings shared by all of them.
/// </summary>
public sealed class StateTokenPayloadWriter
{
    readonly ArrayBufferWriter<byte> buffer = new();

    /// <summary>
    /// The payload bytes written so far, without copying them into
    /// an array. Lets a caller issue a token straight from the
    /// writer (<c>StateTokenFormat.Encode(language, embedded,
    /// writer.WrittenSpan)</c>) instead of paying for
    /// <see cref="ToArray"/> only to hand the copy to the encoder.
    /// The span is invalidated by the next write to this writer.
    /// </summary>
    public ReadOnlySpan<byte> WrittenSpan => buffer.WrittenSpan;

    /// <summary>Writes an unsigned LEB128 varint.</summary>
    /// <param name="value">Value to write.</param>
    public void WriteUnsigned(ulong value)
    {
        Span<byte> bytes = stackalloc byte[10];
        var length = 0;
        while (value >= 0x80)
        {
            bytes[length++] = (byte)(value | 0x80);
            value >>= 7;
        }
        bytes[length++] = (byte)value;
        buffer.Write(bytes[..length]);
    }

    /// <summary>Writes a signed integer as a zigzag LEB128 varint.</summary>
    /// <param name="value">Value to write.</param>
    public void WriteSigned(long value)
        => WriteUnsigned((ulong)((value << 1) ^ (value >> 63)));

    /// <summary>Writes a length-prefixed byte array.</summary>
    /// <param name="value">Bytes to write.</param>
    public void WriteBytes(ReadOnlySpan<byte> value)
    {
        WriteUnsigned((ulong)value.Length);
        buffer.Write(value);
    }

    /// <summary>
    /// Writes raw bytes without a length prefix, for fixed-length
    /// fields whose length the reader already knows.
    /// </summary>
    /// <param name="value">Bytes to write.</param>
    public void WriteRawBytes(ReadOnlySpan<byte> value)
        => buffer.Write(value);

    /// <summary>Writes a length-prefixed UTF-8 string.</summary>
    /// <param name="value">String to write.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public void WriteString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        WriteString(value.AsSpan());
    }

    /// <summary>
    /// Writes a length-prefixed UTF-8 string. Span form of the
    /// <c>string</c> overload; the UTF-8 bytes are encoded straight
    /// into the payload buffer instead of a temporary array.
    /// </summary>
    /// <param name="value">String to write.</param>
    public void WriteString(ReadOnlySpan<char> value)
    {
        var byteCount = Encoding.UTF8.GetByteCount(value);
        WriteUnsigned((ulong)byteCount);
        var written = Encoding.UTF8.GetBytes(value, buffer.GetSpan(byteCount));
        buffer.Advance(written);
    }

    /// <summary>Returns a copy of the written payload bytes.</summary>
    /// <returns>The payload bytes.</returns>
    public byte[] ToArray() => buffer.WrittenSpan.ToArray();
}

/// <summary>
/// Reads a state token payload written by
/// <see cref="StateTokenPayloadWriter"/>, rejecting truncated,
/// overlong (non-canonical), or overflowing varints, invalid UTF-8,
/// and lengths beyond the remaining payload. A token is
/// caller-controlled, so every field is validated before it sizes an
/// allocation; the language processor must additionally validate the
/// decoded values semantically and check <see cref="AtEnd"/> so
/// trailing bytes are rejected.
/// </summary>
public sealed class StateTokenPayloadReader
{
    static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // Memory rather than Span because the reader keeps the payload
    // for its whole lifetime; the byte[] constructor is the same
    // storage without a copy either way.
    readonly ReadOnlyMemory<byte> payload;

    int position;

    /// <summary>Creates a reader over payload bytes.</summary>
    /// <param name="payload">Payload bytes to read.</param>
    /// <exception cref="ArgumentNullException"><paramref name="payload"/> is <see langword="null"/>.</exception>
    public StateTokenPayloadReader(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        this.payload = payload;
    }

    /// <summary>
    /// Creates a reader over a payload slice, so a payload held in
    /// a larger buffer can be read without copying the slice into
    /// an array first. The memory must stay valid and unchanged
    /// while the reader is in use.
    /// </summary>
    /// <param name="payload">Payload bytes to read.</param>
    public StateTokenPayloadReader(ReadOnlyMemory<byte> payload)
        => this.payload = payload;

    /// <summary>Whether the whole payload has been consumed.</summary>
    public bool AtEnd => position == payload.Length;

    /// <summary>
    /// Bytes not yet read. Lets a reader bound an element count read
    /// from the payload before allocating for it (each element
    /// occupies at least one byte).
    /// </summary>
    public int Remaining => payload.Length - position;

    /// <summary>
    /// Reads an unsigned LEB128 varint, rejecting non-canonical
    /// (overlong) and overflowing encodings.
    /// </summary>
    /// <param name="value">The value read, when successful.</param>
    /// <returns><see langword="true"/> when a valid varint was read.</returns>
    public bool TryReadUnsigned(out ulong value)
    {
        value = 0;
        for (var i = 0; ; i++)
        {
            if (position >= payload.Length)
                return false;
            var b = payload.Span[position++];
            if (i == 9 && b > 1)
            {
                value = 0;
                return false; // would overflow 64 bits (also covers a continuation bit)
            }
            value |= (ulong)(b & 0x7F) << (7 * i);
            if (b < 0x80)
            {
                // Reject non-canonical (overlong) encodings: the
                // value must not fit in fewer bytes than were used.
                var minimal = 1;
                for (var rest = value; rest >= 0x80; rest >>= 7)
                    minimal++;
                if (minimal != i + 1)
                {
                    value = 0;
                    return false;
                }
                return true;
            }
        }
    }

    /// <summary>Reads a signed zigzag LEB128 varint.</summary>
    /// <param name="value">The value read, when successful.</param>
    /// <returns><see langword="true"/> when a valid varint was read.</returns>
    public bool TryReadSigned(out long value)
    {
        value = 0;
        if (!TryReadUnsigned(out var encoded))
            return false;
        value = (long)(encoded >> 1) ^ -(long)(encoded & 1);
        return true;
    }

    /// <summary>Reads a length-prefixed byte array.</summary>
    /// <param name="value">The bytes read, when successful.</param>
    /// <returns><see langword="true"/> when a valid byte array was read.</returns>
    public bool TryReadBytes(out byte[] value)
        => TryReadBytes(int.MaxValue, out value, out _);

    /// <summary>
    /// Reads a length-prefixed byte array of at most
    /// <paramref name="maxBytes"/> bytes, distinguishing an array
    /// beyond that limit (<see cref="StateTokenError.LimitExceeded"/>)
    /// from a malformed one, mirroring
    /// <see cref="TryReadString(int, out string, out StateTokenError)"/>.
    /// </summary>
    /// <param name="maxBytes">Maximum accepted array length in bytes.</param>
    /// <param name="value">The bytes read, when successful.</param>
    /// <param name="error">
    /// Why reading failed, or <see cref="StateTokenError.None"/> on
    /// success.
    /// </param>
    /// <returns><see langword="true"/> when a valid byte array was read.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxBytes"/> is negative.</exception>
    public bool TryReadBytes(int maxBytes, out byte[] value, out StateTokenError error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        value = [];
        error = StateTokenError.None;
        if (!TryReadUnsigned(out var length))
        {
            error = StateTokenError.Malformed;
            return false;
        }
        if (length > (ulong)maxBytes)
        {
            error = StateTokenError.LimitExceeded;
            return false;
        }
        if (length > (ulong)Remaining)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        value = payload.Span.Slice(position, (int)length).ToArray();
        position += (int)length;
        return true;
    }

    /// <summary>
    /// Reads exactly <paramref name="count"/> raw bytes written by
    /// <see cref="StateTokenPayloadWriter.WriteRawBytes"/>.
    /// </summary>
    /// <param name="count">Number of bytes to read.</param>
    /// <param name="value">The bytes read, when successful.</param>
    /// <returns><see langword="true"/> when that many bytes remained.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public bool TryReadRawBytes(int count, out byte[] value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        value = [];
        if (count > Remaining)
            return false;
        value = payload.Span.Slice(position, count).ToArray();
        position += count;
        return true;
    }

    /// <summary>
    /// Reads a length-prefixed UTF-8 string, rejecting invalid
    /// UTF-8.
    /// </summary>
    /// <param name="value">The string read, when successful.</param>
    /// <returns><see langword="true"/> when a valid string was read.</returns>
    public bool TryReadString(out string value)
        => TryReadString(int.MaxValue, out value, out _);

    /// <summary>
    /// Reads a length-prefixed UTF-8 string of at most
    /// <paramref name="maxBytes"/> bytes, distinguishing a string
    /// beyond that limit (<see cref="StateTokenError.LimitExceeded"/>)
    /// from a malformed one, for languages that cap an embedded
    /// source length separately from the payload cap.
    /// </summary>
    /// <param name="maxBytes">Maximum accepted string length in UTF-8 bytes.</param>
    /// <param name="value">The string read, when successful.</param>
    /// <param name="error">
    /// Why reading failed, or <see cref="StateTokenError.None"/> on
    /// success.
    /// </param>
    /// <returns><see langword="true"/> when a valid string was read.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxBytes"/> is negative.</exception>
    public bool TryReadString(int maxBytes, out string value, out StateTokenError error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        value = string.Empty;
        error = StateTokenError.None;
        if (!TryReadUnsigned(out var length))
        {
            error = StateTokenError.Malformed;
            return false;
        }
        if (length > (ulong)maxBytes)
        {
            error = StateTokenError.LimitExceeded;
            return false;
        }
        if (length > (ulong)Remaining)
        {
            error = StateTokenError.Malformed;
            return false;
        }
        try
        {
            value = StrictUtf8.GetString(payload.Span.Slice(position, (int)length));
            position += (int)length;
            return true;
        }
        catch (DecoderFallbackException)
        {
            error = StateTokenError.Malformed;
            return false;
        }
    }
}
#endif
