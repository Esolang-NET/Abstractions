// The codec is net10.0+ only; the net48 test target (Windows)
// exercises the netstandard2.0 build, which has only
// StateTokenLanguage (see StateTokenLanguageTests).
#if NET10_0_OR_GREATER
using System.IO.Compression;
using System.Text;

namespace Esolang.Processor.Tests;

public class StateTokenTests
{
    static string CraftToken(byte version, byte language, byte flags, byte[] payload)
    {
        var envelope = new byte[5 + payload.Length + 4];
        envelope[0] = (byte)'E';
        envelope[1] = (byte)'S';
        envelope[2] = version;
        envelope[3] = language;
        envelope[4] = flags;
        payload.CopyTo(envelope, 5);
        var crc = StateTokenFormat.Crc32(envelope.AsSpan(0, 5 + payload.Length));
        envelope[^4] = (byte)crc;
        envelope[^3] = (byte)(crc >> 8);
        envelope[^2] = (byte)(crc >> 16);
        envelope[^1] = (byte)(crc >> 24);
        return StateTokenBase58.Encode(envelope);
    }

    static byte[] Compress(byte[] payload, int method)
    {
        using var output = new MemoryStream();
        using (Stream stream = method == 1
            ? new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true)
            : new BrotliStream(output, CompressionLevel.Optimal, leaveOpen: true))
            stream.Write(payload);
        return output.ToArray();
    }

    static byte[] RandomBytes(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    // A payload raw Deflate compresses smaller than Brotli does, so
    // the envelope must select Deflate (flags bits 0-1 == 1).
    static byte[] DeflateWinsPayload()
    {
        var rng = new Random(42);
        var length = rng.Next(20, 400);
        var period = rng.Next(3, 40);
        var pattern = new byte[period];
        rng.NextBytes(pattern);
        var payload = new byte[length];
        for (var i = 0; i < length; i++)
            payload[i] = (byte)(pattern[i % period] + (rng.Next(4) == 0 ? rng.Next(3) : 0));
        return payload;
    }

    [Test]
    public async Task LanguageTags_AreStable()
    {
        var brainfuck = (byte)StateTokenLanguage.Brainfuck;
        var piet = (byte)StateTokenLanguage.Piet;
        var funge = (byte)StateTokenLanguage.Funge;
        var whitespace = (byte)StateTokenLanguage.Whitespace;
        var version = StateTokenFormat.CurrentVersion;
        var maxToken = StateTokenFormat.MaxTokenLength;
        var maxPayload = StateTokenFormat.MaxPayloadLength;
        var overhead = StateTokenFormat.EnvelopeOverhead;
        await Assert.That(brainfuck).IsEqualTo((byte)1);
        await Assert.That(piet).IsEqualTo((byte)2);
        await Assert.That(funge).IsEqualTo((byte)3);
        await Assert.That(whitespace).IsEqualTo((byte)4);
        await Assert.That(version).IsEqualTo((byte)1);
        await Assert.That(maxToken).IsEqualTo(1_000_000);
        await Assert.That(maxPayload).IsEqualTo(16 * 1024 * 1024);
        await Assert.That(overhead).IsEqualTo(9);
    }

    [Test]
    public async Task Crc32_KnownValues()
    {
        await Assert.That(StateTokenFormat.Crc32("123456789"u8)).IsEqualTo(0xCBF43926u);
        await Assert.That(StateTokenFormat.Crc32([])).IsEqualTo(0u);
    }

    [Test]
    public async Task Encode_FixedVector()
    {
        // Pins the wire format: header 'E' 'S' version 1 language 1
        // flags 0b100 (uncompressed, source embedded), payload, and
        // the little-endian CRC32, base58-encoded.
        var token = StateTokenFormat.Encode(
            StateTokenLanguage.Brainfuck, sourceEmbedded: true, [1, 2, 3, 250, 251, 252]);
        await Assert.That(token).IsEqualTo("2wVQKEDBDk92mNPbnaXLk");

        var ok = StateTokenFormat.TryDecode(
            token, StateTokenLanguage.Brainfuck,
            out var payload, out var sourceEmbedded, out var actual, out var error);
        await Assert.That(ok).IsTrue();
        await Assert.That(error).IsEqualTo(StateTokenError.None);
        await Assert.That(sourceEmbedded).IsTrue();
        await Assert.That(actual).IsEqualTo(StateTokenLanguage.Brainfuck);
        await Assert.That(payload).IsEquivalentTo(new byte[] { 1, 2, 3, 250, 251, 252 });
    }

    [Test]
    [Arguments(0, true)]
    [Arguments(3, false)]
    [Arguments(1000, true)]
    [Arguments(100_000, false)]
    [Arguments(600_000, true)]
    public async Task EncodeDecode_RoundTrips(int length, bool sourceEmbedded)
    {
        var payload = new byte[length];
        var token = StateTokenFormat.Encode(
            StateTokenLanguage.Funge, sourceEmbedded, payload);
        var ok = StateTokenFormat.TryDecode(
            token, StateTokenLanguage.Funge,
            out var decoded, out var embedded, out var actual, out var error);
        await Assert.That(ok).IsTrue();
        await Assert.That(error).IsEqualTo(StateTokenError.None);
        await Assert.That(embedded).IsEqualTo(sourceEmbedded);
        await Assert.That(actual).IsEqualTo(StateTokenLanguage.Funge);
        await Assert.That(decoded.Length).IsEqualTo(length);
    }

    [Test]
    public async Task EncodeDecode_WhitespaceRoundTrips()
    {
        var token = StateTokenFormat.Encode(
            StateTokenLanguage.Whitespace, sourceEmbedded: true, [4, 5, 6]);
        var ok = StateTokenFormat.TryDecode(
            token, StateTokenLanguage.Whitespace,
            out var payload, out var sourceEmbedded, out var actual, out var error);
        await Assert.That(ok).IsTrue();
        await Assert.That(error).IsEqualTo(StateTokenError.None);
        await Assert.That(sourceEmbedded).IsTrue();
        await Assert.That(actual).IsEqualTo(StateTokenLanguage.Whitespace);
        await Assert.That(payload).IsEquivalentTo(new byte[] { 4, 5, 6 });
    }

    [Test]
    public async Task Encode_SelectsSmallestCompression()
    {
        // Incompressible: no compression.
        var random = StateTokenFormat.EncodeEnvelope(
            StateTokenLanguage.Piet, sourceEmbedded: false, RandomBytes(1000, 1));
        await Assert.That(random[4] & 0b11).IsEqualTo(0);

        // Highly compressible: Brotli.
        var zeros = StateTokenFormat.EncodeEnvelope(
            StateTokenLanguage.Piet, sourceEmbedded: false, new byte[1000]);
        await Assert.That(zeros[4] & 0b11).IsEqualTo(2);

        // Deflate smaller than Brotli here.
        var deflate = StateTokenFormat.EncodeEnvelope(
            StateTokenLanguage.Piet, sourceEmbedded: true, DeflateWinsPayload());
        await Assert.That(deflate[4]).IsEqualTo((byte)0b101);

        // Header and CRC layout.
        await Assert.That(deflate[0]).IsEqualTo((byte)'E');
        await Assert.That(deflate[1]).IsEqualTo((byte)'S');
        await Assert.That(deflate[2]).IsEqualTo(StateTokenFormat.CurrentVersion);
        await Assert.That(deflate[3]).IsEqualTo((byte)StateTokenLanguage.Piet);
        var crc = (uint)(deflate[^4] | (deflate[^3] << 8) | (deflate[^2] << 16) | (deflate[^1] << 24));
        await Assert.That(crc).IsEqualTo(
            StateTokenFormat.Crc32(deflate.AsSpan(0, deflate.Length - 4)));

        // And the Deflate token round-trips.
        var ok = StateTokenFormat.TryDecode(
            StateTokenBase58.Encode(deflate), StateTokenLanguage.Piet,
            out var payload, out var embedded, out _, out _);
        await Assert.That(ok).IsTrue();
        await Assert.That(embedded).IsTrue();
        await Assert.That(payload).IsEquivalentTo(DeflateWinsPayload());
    }

    [Test]
    public async Task Encode_RejectsOversizedAndNullPayload()
    {
        var oversized = new byte[StateTokenFormat.MaxPayloadLength + 1];
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StateTokenFormat.Encode(StateTokenLanguage.Piet, false, oversized));
        Assert.Throws<ArgumentNullException>(() =>
            StateTokenFormat.Encode(StateTokenLanguage.Piet, false, null!));
        Assert.Throws<ArgumentNullException>(() =>
            StateTokenFormat.TryDecode(
                null!, StateTokenLanguage.Piet, out _, out _, out _, out _));
        // Undefined language tags are not issued.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StateTokenFormat.Encode((StateTokenLanguage)9, false, [1]));
        // Encode never issues a token its own decoder would reject
        // for length; EncodeEnvelope remains the caller's-cap path.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StateTokenFormat.Encode(
                StateTokenLanguage.Piet, false, RandomBytes(733_500, 5)));
    }

    [Test]
    public async Task EncodeDecode_Cancelled()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenFormat.Encode(
                StateTokenLanguage.Piet, false, [1, 2, 3], source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenFormat.TryDecode(
                "abc", StateTokenLanguage.Piet, out _, out _, out _, out _, source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenBase58.Encode([1, 2, 3], source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenBase58.TryDecode("abc", out _, source.Token));
        await Task.CompletedTask;
    }

    [Test]
    public async Task TryDecode_RejectsMalformedTokens()
    {
        static async Task AssertError(string token, StateTokenError expected)
        {
            var ok = StateTokenFormat.TryDecode(
                token, StateTokenLanguage.Brainfuck,
                out var payload, out var embedded, out _, out var error);
            await Assert.That(ok).IsFalse();
            await Assert.That(error).IsEqualTo(expected);
            await Assert.That(payload.Length).IsEqualTo(0);
            await Assert.That(embedded).IsFalse();
        }

        await AssertError("", StateTokenError.Malformed);
        await AssertError("0OIl", StateTokenError.Malformed); // outside the alphabet
        await AssertError(new string('1', StateTokenFormat.MaxTokenLength + 1),
            StateTokenError.LimitExceeded);
        // Valid base58 but shorter than header + CRC.
        await AssertError(StateTokenBase58.Encode([1, 2, 3]), StateTokenError.Malformed);
        // Bad magic (with a valid CRC over the bad header).
        var badMagic = CraftToken(1, 1, 0, [9]);
        await Assert.That(StateTokenBase58.TryDecode(badMagic, out var raw)).IsTrue();
        raw[0] = (byte)'X';
        var crc = StateTokenFormat.Crc32(raw.AsSpan(0, raw.Length - 4));
        raw[^4] = (byte)crc;
        raw[^3] = (byte)(crc >> 8);
        raw[^2] = (byte)(crc >> 16);
        raw[^1] = (byte)(crc >> 24);
        await AssertError(StateTokenBase58.Encode(raw), StateTokenError.Malformed);
        // Corrupted payload byte: CRC mismatch reports malformed,
        // even though the header still parses.
        await Assert.That(StateTokenBase58.TryDecode(
            CraftToken(1, 1, 0, [9, 9, 9]), out var corrupted)).IsTrue();
        corrupted[5] ^= 0xFF;
        await AssertError(StateTokenBase58.Encode(corrupted), StateTokenError.Malformed);
        // Corrupted version byte also reports malformed (CRC first).
        await Assert.That(StateTokenBase58.TryDecode(
            CraftToken(1, 1, 0, [9]), out var corruptedVersion)).IsTrue();
        corruptedVersion[2] = 99;
        await AssertError(
            StateTokenBase58.Encode(corruptedVersion), StateTokenError.Malformed);
        // Unknown flag bit and unknown compression value.
        await AssertError(CraftToken(1, 1, 0b1000, [9]), StateTokenError.Malformed);
        await AssertError(CraftToken(1, 1, 0b011, [9]), StateTokenError.Malformed);
    }

    [Test]
    public async Task TryDecode_DistinguishesVersionAndLanguage()
    {
        var versionOk = StateTokenFormat.TryDecode(
            CraftToken(2, 1, 0, [9]), StateTokenLanguage.Brainfuck,
            out _, out _, out var versionActual, out var versionError);
        await Assert.That(versionOk).IsFalse();
        await Assert.That(versionError).IsEqualTo(StateTokenError.VersionMismatch);
        // The language byte is not interpreted for an unknown version.
        await Assert.That((byte)versionActual).IsEqualTo((byte)0);

        var languageOk = StateTokenFormat.TryDecode(
            CraftToken(1, 2, 0, [9]), StateTokenLanguage.Brainfuck,
            out _, out _, out var languageActual, out var languageError);
        await Assert.That(languageOk).IsFalse();
        await Assert.That(languageError).IsEqualTo(StateTokenError.LanguageMismatch);
        await Assert.That(languageActual).IsEqualTo(StateTokenLanguage.Piet);

        // An undefined language tag is still reported as found.
        var unknownOk = StateTokenFormat.TryDecode(
            CraftToken(1, 9, 0, [9]), StateTokenLanguage.Brainfuck,
            out _, out _, out var unknownActual, out var unknownError);
        await Assert.That(unknownOk).IsFalse();
        await Assert.That(unknownError).IsEqualTo(StateTokenError.LanguageMismatch);
        await Assert.That((byte)unknownActual).IsEqualTo((byte)9);
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task TryDecode_CorruptCompressionIsMalformed(int method)
    {
        var compressed = Compress(new byte[10_000], method);
        compressed[method == 1 ? compressed.Length / 2 : compressed.Length - 1] ^= 0xFF;
        var ok = StateTokenFormat.TryDecode(
            CraftToken(1, 2, (byte)(method | 0b100), compressed), StateTokenLanguage.Piet,
            out _, out var embedded, out _, out var error);
        await Assert.That(ok).IsFalse();
        await Assert.That(error).IsEqualTo(StateTokenError.Malformed);
        // A failed decode does not report the source flag.
        await Assert.That(embedded).IsFalse();
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task TryDecode_ExpandedPayloadLimit(int method)
    {
        var compressed = Compress(
            new byte[StateTokenFormat.MaxPayloadLength + 1], method);
        var ok = StateTokenFormat.TryDecode(
            CraftToken(1, 2, (byte)method, compressed), StateTokenLanguage.Piet,
            out _, out _, out _, out var error);
        await Assert.That(ok).IsFalse();
        await Assert.That(error).IsEqualTo(StateTokenError.LimitExceeded);
    }

    [Test]
    public async Task Base58_KnownValuesAndRoundTrips()
    {
        await Assert.That(StateTokenBase58.Encode([])).IsEqualTo("");
        await Assert.That(StateTokenBase58.Encode([0, 0, 0])).IsEqualTo("111");
        await Assert.That(StateTokenBase58.Encode([0])).IsEqualTo("1");
        await Assert.That(StateTokenBase58.Encode([1])).IsEqualTo("2");
        await Assert.That(StateTokenBase58.Encode([57])).IsEqualTo("z");
        await Assert.That(StateTokenBase58.Encode([58])).IsEqualTo("21");
        await Assert.That(StateTokenBase58.Encode(Encoding.UTF8.GetBytes("Hello World!")))
            .IsEqualTo("2NEpo7TZRRrLZSi2U");

        foreach (var length in new[] { 1, 2, 7, 8, 9, 20, 57, 100, 300, 5000 })
        {
            var bytes = RandomBytes(length, length);
            var encoded = StateTokenBase58.Encode(bytes);
            // Second encode of a large input reuses the cached chunk powers.
            await Assert.That(StateTokenBase58.Encode(bytes)).IsEqualTo(encoded);
            await Assert.That(StateTokenBase58.TryDecode(encoded, out var decoded)).IsTrue();
            await Assert.That(decoded).IsEquivalentTo(bytes);
        }

        // Leading zero bytes survive the round trip.
        var leading = new byte[] { 0, 0, 1, 2, 3 };
        var leadingEncoded = StateTokenBase58.Encode(leading);
        await Assert.That(leadingEncoded.StartsWith("11", StringComparison.Ordinal)).IsTrue();
        await Assert.That(StateTokenBase58.TryDecode(leadingEncoded, out var leadingDecoded))
            .IsTrue();
        await Assert.That(leadingDecoded).IsEquivalentTo(leading);

        await Assert.That(StateTokenBase58.TryDecode("111", out var zeros)).IsTrue();
        await Assert.That(zeros).IsEquivalentTo(new byte[] { 0, 0, 0 });
    }

    [Test]
    public async Task Base58_LargeInputRoundTrips()
    {
        // Regression: inputs past roughly 1.92 MB (about 2.62 million
        // digits) used to index past the chunk power table and throw
        // IndexOutOfRangeException. StateTokenFormat.Encode can hand
        // Encode an envelope that large (an incompressible payload
        // near MaxPayloadLength) before its token length check.
        var bytes = RandomBytes(2_000_000, 58);
        var encoded = StateTokenBase58.Encode(bytes);
        await Assert.That(encoded.Length).IsGreaterThan(2_621_440);
        await Assert.That(StateTokenBase58.TryDecode(encoded, out var decoded)).IsTrue();
        await Assert.That(decoded).IsEquivalentTo(bytes);
    }

    [Test]
    public async Task Base58_RejectsInvalid()
    {
        await Assert.That(StateTokenBase58.TryDecode("", out var empty)).IsFalse();
        await Assert.That(empty.Length).IsEqualTo(0);
        await Assert.That(StateTokenBase58.TryDecode("0", out _)).IsFalse();
        await Assert.That(StateTokenBase58.TryDecode("abあ", out _)).IsFalse();
        Assert.Throws<ArgumentNullException>(() => StateTokenBase58.Encode(null!));
        Assert.Throws<ArgumentNullException>(() => StateTokenBase58.TryDecode(null!, out _));
    }

    [Test]
    public async Task PayloadWriterReader_RoundTrips()
    {
        var writer = new StateTokenPayloadWriter();
        foreach (var value in new ulong[] { 0, 1, 127, 128, 300, ulong.MaxValue })
            writer.WriteUnsigned(value);
        foreach (var value in new long[] { 0, -1, 1, long.MinValue, long.MaxValue })
            writer.WriteSigned(value);
        writer.WriteString("");
        writer.WriteString("héllo 世界");
        writer.WriteBytes([]);
        writer.WriteBytes([1, 2, 3]);
        writer.WriteRawBytes([4, 5, 6, 7]);
        var payload = writer.ToArray();

        var reader = new StateTokenPayloadReader(payload);
        await Assert.That(reader.AtEnd).IsFalse();
        await Assert.That(reader.Remaining).IsEqualTo(payload.Length);
        foreach (var expected in new ulong[] { 0, 1, 127, 128, 300, ulong.MaxValue })
        {
            await Assert.That(reader.TryReadUnsigned(out var value)).IsTrue();
            await Assert.That(value).IsEqualTo(expected);
        }
        foreach (var expected in new long[] { 0, -1, 1, long.MinValue, long.MaxValue })
        {
            await Assert.That(reader.TryReadSigned(out var value)).IsTrue();
            await Assert.That(value).IsEqualTo(expected);
        }
        await Assert.That(reader.TryReadString(out var empty)).IsTrue();
        await Assert.That(empty).IsEqualTo("");
        await Assert.That(reader.TryReadString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("héllo 世界");
        await Assert.That(reader.TryReadBytes(out var emptyBytes)).IsTrue();
        await Assert.That(emptyBytes.Length).IsEqualTo(0);
        await Assert.That(reader.TryReadBytes(out var bytes)).IsTrue();
        await Assert.That(bytes).IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert.That(reader.TryReadRawBytes(4, out var raw)).IsTrue();
        await Assert.That(raw).IsEquivalentTo(new byte[] { 4, 5, 6, 7 });
        await Assert.That(reader.AtEnd).IsTrue();
        await Assert.That(reader.Remaining).IsEqualTo(0);
    }

    [Test]
    public async Task PayloadReader_RejectsMalformed()
    {
        // Truncated varint.
        await Assert.That(new StateTokenPayloadReader([0x80]).TryReadUnsigned(out _)).IsFalse();
        await Assert.That(new StateTokenPayloadReader([]).TryReadUnsigned(out _)).IsFalse();
        await Assert.That(new StateTokenPayloadReader([]).TryReadSigned(out _)).IsFalse();
        // Overlong (non-canonical) varint: 0 in two bytes.
        await Assert.That(new StateTokenPayloadReader([0x80, 0x00]).TryReadUnsigned(out _))
            .IsFalse();
        // Overflowing varint: tenth byte above 1.
        await Assert.That(new StateTokenPayloadReader(
            [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02])
            .TryReadUnsigned(out _)).IsFalse();
        // Length beyond the remaining payload.
        await Assert.That(new StateTokenPayloadReader([5, 1, 2]).TryReadBytes(out _)).IsFalse();
        await Assert.That(new StateTokenPayloadReader([0x80]).TryReadBytes(out _)).IsFalse();
        await Assert.That(new StateTokenPayloadReader([1, 2]).TryReadRawBytes(3, out _))
            .IsFalse();
        await Assert.That(new StateTokenPayloadReader([1, 2]).TryReadRawBytes(0, out var none))
            .IsTrue();
        await Assert.That(none.Length).IsEqualTo(0);
        // Invalid UTF-8.
        await Assert.That(new StateTokenPayloadReader([1, 0xFF]).TryReadString(out _)).IsFalse();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StateTokenPayloadReader([]).TryReadRawBytes(-1, out _));
        Assert.Throws<ArgumentNullException>(() => new StateTokenPayloadReader(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new StateTokenPayloadWriter().WriteString(null!));
    }

    [Test]
    public async Task PayloadReader_StringLimit()
    {
        var writer = new StateTokenPayloadWriter();
        writer.WriteString("hello");
        var payload = writer.ToArray();

        var limited = new StateTokenPayloadReader(payload);
        await Assert.That(limited.TryReadString(4, out _, out var limitError)).IsFalse();
        await Assert.That(limitError).IsEqualTo(StateTokenError.LimitExceeded);

        var exact = new StateTokenPayloadReader(payload);
        await Assert.That(exact.TryReadString(5, out var value, out var error)).IsTrue();
        await Assert.That(value).IsEqualTo("hello");
        await Assert.That(error).IsEqualTo(StateTokenError.None);

        // Truncated length and length beyond the payload are malformed.
        await Assert.That(new StateTokenPayloadReader([0x80])
            .TryReadString(10, out _, out var truncatedError)).IsFalse();
        await Assert.That(truncatedError).IsEqualTo(StateTokenError.Malformed);
        await Assert.That(new StateTokenPayloadReader([5, 1])
            .TryReadString(10, out _, out var shortError)).IsFalse();
        await Assert.That(shortError).IsEqualTo(StateTokenError.Malformed);
        await Assert.That(new StateTokenPayloadReader([1, 0xFF])
            .TryReadString(10, out _, out var utf8Error)).IsFalse();
        await Assert.That(utf8Error).IsEqualTo(StateTokenError.Malformed);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StateTokenPayloadReader(payload).TryReadString(-1, out _, out _));
    }

    [Test]
    public async Task PayloadReader_BytesLimit()
    {
        var writer = new StateTokenPayloadWriter();
        writer.WriteBytes([1, 2, 3, 4, 5]);
        var payload = writer.ToArray();

        var limited = new StateTokenPayloadReader(payload);
        await Assert.That(limited.TryReadBytes(4, out _, out var limitError)).IsFalse();
        await Assert.That(limitError).IsEqualTo(StateTokenError.LimitExceeded);

        var exact = new StateTokenPayloadReader(payload);
        await Assert.That(exact.TryReadBytes(5, out var value, out var error)).IsTrue();
        await Assert.That(value).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5 });
        await Assert.That(error).IsEqualTo(StateTokenError.None);

        await Assert.That(new StateTokenPayloadReader([0x80])
            .TryReadBytes(10, out _, out var truncatedError)).IsFalse();
        await Assert.That(truncatedError).IsEqualTo(StateTokenError.Malformed);
        await Assert.That(new StateTokenPayloadReader([5, 1])
            .TryReadBytes(10, out _, out var shortError)).IsFalse();
        await Assert.That(shortError).IsEqualTo(StateTokenError.Malformed);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StateTokenPayloadReader(payload).TryReadBytes(-1, out _, out _));
    }

    [Test]
    public async Task SpanOverloads_ProduceIdenticalTokens()
    {
        // A slice of a larger buffer, so the span overloads are
        // exercised with a non-zero offset. The token must match
        // the fixed vector in Encode_FixedVector: the span forms
        // change only how bytes are handed over, not the format.
        byte[] backing = [9, 9, 1, 2, 3, 250, 251, 252, 9];
        byte[] payloadBytes = [1, 2, 3, 250, 251, 252];
        var token = StateTokenFormat.Encode(
            StateTokenLanguage.Brainfuck, sourceEmbedded: true,
            backing.AsSpan(2, 6));
        await Assert.That(token).IsEqualTo("2wVQKEDBDk92mNPbnaXLk");
        await Assert.That(StateTokenFormat.EncodeEnvelope(
            StateTokenLanguage.Brainfuck, sourceEmbedded: true,
            backing.AsSpan(2, 6)))
            .IsEquivalentTo(StateTokenFormat.EncodeEnvelope(
                StateTokenLanguage.Brainfuck, sourceEmbedded: true,
                payloadBytes));

        await Assert.That(StateTokenBase58.Encode(backing.AsSpan(2, 6)))
            .IsEqualTo(StateTokenBase58.Encode(payloadBytes));
        await Assert.That(StateTokenBase58.Encode([])).IsEqualTo("");
        await Assert.That(StateTokenBase58.Encode(
            (ReadOnlySpan<byte>)[0, 0, 1])).IsEqualTo("112");

        // Decode from a slice of a larger string, without a
        // substring copy.
        var embedded = $"xx{token}yy";
        var ok = StateTokenFormat.TryDecode(
            embedded.AsSpan(2, token.Length), StateTokenLanguage.Brainfuck,
            out var payload, out var sourceEmbedded, out var actual, out var error);
        await Assert.That(ok).IsTrue();
        await Assert.That(error).IsEqualTo(StateTokenError.None);
        await Assert.That(sourceEmbedded).IsTrue();
        await Assert.That(actual).IsEqualTo(StateTokenLanguage.Brainfuck);
        await Assert.That(payload).IsEquivalentTo(new byte[] { 1, 2, 3, 250, 251, 252 });

        var malformed = StateTokenFormat.TryDecode(
            "0OIl".AsSpan(), StateTokenLanguage.Brainfuck,
            out _, out _, out _, out var malformedError);
        await Assert.That(malformed).IsFalse();
        await Assert.That(malformedError).IsEqualTo(StateTokenError.Malformed);
        var limited = StateTokenFormat.TryDecode(
            new string('1', StateTokenFormat.MaxTokenLength + 1).AsSpan(),
            StateTokenLanguage.Brainfuck,
            out _, out _, out _, out var limitError);
        await Assert.That(limited).IsFalse();
        await Assert.That(limitError).IsEqualTo(StateTokenError.LimitExceeded);

        await Assert.That(StateTokenBase58.TryDecode(
            "xx2NEpo7TZRRrLZSi2Uyy".AsSpan(2, 17), out var hello)).IsTrue();
        await Assert.That(hello)
            .IsEquivalentTo(Encoding.UTF8.GetBytes("Hello World!"));
        await Assert.That(StateTokenBase58.TryDecode(
            [], out var empty)).IsFalse();
        await Assert.That(empty.Length).IsEqualTo(0);
        await Assert.That(StateTokenBase58.TryDecode("0".AsSpan(), out _)).IsFalse();
        await Assert.That(StateTokenBase58.TryDecode("111".AsSpan(), out var zeros))
            .IsTrue();
        await Assert.That(zeros).IsEquivalentTo(new byte[] { 0, 0, 0 });
    }

    [Test]
    public async Task PayloadWriter_WrittenSpanAndWriteStringSpan()
    {
        var writer = new StateTokenPayloadWriter();
        await Assert.That(writer.WrittenSpan.Length).IsEqualTo(0);
        writer.WriteString("héllo 世界".AsSpan());
        writer.WriteString([]);
        writer.WriteUnsigned(300);
        await Assert.That(writer.WrittenSpan.ToArray())
            .IsEquivalentTo(writer.ToArray());

        // Issuing straight from WrittenSpan gives the same token
        // as issuing from the ToArray copy.
        await Assert.That(StateTokenFormat.Encode(
            StateTokenLanguage.Piet, sourceEmbedded: true, writer.WrittenSpan))
            .IsEqualTo(StateTokenFormat.Encode(
                StateTokenLanguage.Piet, sourceEmbedded: true, writer.ToArray()));

        // The span reflects later writes.
        var length = writer.WrittenSpan.Length;
        writer.WriteUnsigned(1);
        await Assert.That(writer.WrittenSpan.Length).IsEqualTo(length + 1);

        // Span and string forms write identical bytes, including
        // the replacement fallback for an unpaired surrogate.
        var fromString = new StateTokenPayloadWriter();
        fromString.WriteString("\uD800x");
        var fromSpan = new StateTokenPayloadWriter();
        fromSpan.WriteString("\uD800x".AsSpan());
        await Assert.That(fromSpan.ToArray()).IsEquivalentTo(fromString.ToArray());
    }

    [Test]
    public async Task PayloadReader_MemoryConstructorReadsSlice()
    {
        var writer = new StateTokenPayloadWriter();
        writer.WriteString("hello");
        writer.WriteUnsigned(300);
        var payload = writer.ToArray();
        byte[] backing = [9, 9, .. payload, 9];

        var reader = new StateTokenPayloadReader(
            backing.AsMemory(2, payload.Length));
        await Assert.That(reader.Remaining).IsEqualTo(payload.Length);
        await Assert.That(reader.TryReadString(out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("hello");
        await Assert.That(reader.TryReadUnsigned(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(300UL);
        await Assert.That(reader.AtEnd).IsTrue();

        var empty = new StateTokenPayloadReader(ReadOnlyMemory<byte>.Empty);
        await Assert.That(empty.AtEnd).IsTrue();
        await Assert.That(empty.Remaining).IsEqualTo(0);
    }

    [Test]
    public async Task SpanOverloads_CancelledRejectedAndNullLiterals()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenFormat.Encode(
                StateTokenLanguage.Piet, false,
                (ReadOnlySpan<byte>)[1, 2, 3], source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenFormat.EncodeEnvelope(
                StateTokenLanguage.Piet, false,
                (ReadOnlySpan<byte>)[1, 2, 3], source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenFormat.TryDecode(
                "abc".AsSpan(), StateTokenLanguage.Piet,
                out _, out _, out _, out _, source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenBase58.Encode((ReadOnlySpan<byte>)[1, 2, 3], source.Token));
        Assert.Throws<OperationCanceledException>(() =>
            StateTokenBase58.TryDecode("abc".AsSpan(), out _, source.Token));

        // The span forms reject the same inputs as the array forms.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StateTokenFormat.Encode(
                StateTokenLanguage.Piet, false,
                new byte[StateTokenFormat.MaxPayloadLength + 1].AsSpan()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StateTokenFormat.EncodeEnvelope(
                (StateTokenLanguage)9, false, (ReadOnlySpan<byte>)[1]));

        // A null literal still binds to the reference-type
        // overloads (the span/memory overloads are not applicable
        // to null), so existing null checks keep throwing
        // ArgumentNullException instead of becoming ambiguous.
        Assert.Throws<ArgumentNullException>(() =>
            StateTokenFormat.EncodeEnvelope(StateTokenLanguage.Piet, false, null!));
        await Task.CompletedTask;
    }
}
#endif
