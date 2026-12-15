using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using static Esolang.Processor.IOEvent;

namespace Esolang.Processor.Extensions.IO;

/// <summary>
/// Provides extension methods for running <see cref="IEventProcessor"/> using <see cref="PipeReader"/> and <see cref="PipeWriter"/>.
/// </summary>
public static class PipeProcessorExtensions
{
    /// <summary>
    /// Executes the processor until it reaches an <see cref="EndEvent"/>.
    /// </summary>
    /// <param name="processor">The event processor.</param>
    /// <param name="input">The input pipe reader.</param>
    /// <param name="output">The output pipe writer.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The exit code.</returns>
    /// <exception cref="ArgumentNullException">Thrown when input or output is null depending on the event.</exception>
    public static async ValueTask<int> RunToEndAsync(
        this IEventProcessor processor,
        PipeReader? input,
        PipeWriter? output,
        CancellationToken cancellationToken = default)
    {
        await foreach (var ev in processor.RunAsyncEnumerable(cancellationToken: cancellationToken))
        {
            switch (ev)
            {
                case InputCharEvent inputChar:
                    {
                        var reader = EnsureNotNull(input, nameof(input));
                        var result = await reader.ReadAtLeastAsync(1, cancellationToken).ConfigureAwait(false);
                        if (result.Buffer.Length >= 1)
                        {
                            var buffer = ArrayPool<byte>.Shared.Rent(1);
                            try
                            {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
                                result.Buffer.Slice(0, 1).CopyTo(buffer.AsSpan(0, 1));
#else
                                result.Buffer.Slice(0, 1).ToArray().CopyTo(buffer, 0);
#endif
                                reader.AdvanceTo(result.Buffer.GetPosition(1));
                                inputChar.Write((char)buffer[0]);
                            }
                            finally
                            {
                                ArrayPool<byte>.Shared.Return(buffer);
                            }
                        }
                        else
                        {
                            reader.AdvanceTo(result.Buffer.End);
                        }
                    }
                    break;
                case InputIntEvent inputInt:
                    {
                        var reader = EnsureNotNull(input, nameof(input));
                        var result = await reader.ReadAtLeastAsync(4, cancellationToken).ConfigureAwait(false);
                        if (result.Buffer.Length >= 4)
                        {
                            var buffer = ArrayPool<byte>.Shared.Rent(4);
                            try
                            {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
                                result.Buffer.Slice(0, 4).CopyTo(buffer.AsSpan(0, 4));
#else
                                result.Buffer.Slice(0, 4).ToArray().CopyTo(buffer, 0);
#endif
                                reader.AdvanceTo(result.Buffer.GetPosition(4));
                                inputInt.Write(BitConverter.ToInt32(buffer, 0));
                            }
                            finally
                            {
                                ArrayPool<byte>.Shared.Return(buffer);
                            }
                        }
                        else
                        {
                            reader.AdvanceTo(result.Buffer.End);
                        }
                    }
                    break;
                case InputLineEvent inputLine:
                    inputLine.Write(await ReadLineAsync(EnsureNotNull(input, nameof(input)), cancellationToken).ConfigureAwait(false));
                    break;
                case InputStringEvent inputString:
                    inputString.Write(await ReadLineAsync(EnsureNotNull(input, nameof(input)), cancellationToken).ConfigureAwait(false));
                    break;
                case OutputCharEvent outputChar:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        writer.Write(Encoding.UTF8.GetBytes([outputChar.Output]));
                        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case OutputIntEvent outputInt:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        writer.Write(Encoding.UTF8.GetBytes(outputInt.Output.ToString()));
                        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case OutputStringEvent outputString:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        writer.Write(Encoding.UTF8.GetBytes(outputString.Output));
                        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case OutputLineEvent outputLine:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        writer.Write(Encoding.UTF8.GetBytes(outputLine.Output + Environment.NewLine));
                        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case EndEvent end:
                    return end.ExitCode;
            }
        }
        return 0;
    }

    static T EnsureNotNull<T>(T? value, string paramName) where T : class
        => value ?? throw new ArgumentNullException(paramName);

    static async ValueTask<string> ReadLineAsync(PipeReader input, CancellationToken cancellationToken)
    {
        while (true)
        {
            var result = await input.ReadAsync(cancellationToken).ConfigureAwait(false);
            var buffer = result.Buffer;
            var newlinePos = buffer.PositionOf((byte)'\n');
            if (newlinePos is { } pos)
            {
                var lineSlice = buffer.Slice(0, pos);
                var bytes = lineSlice.ToArray();
#if NETSTANDARD2_0
                var length = bytes.Length > 0 && bytes[bytes.Length - 1] == (byte)'\r'
                    ? bytes.Length - 1
                    : bytes.Length;
#else
                var length = bytes.Length > 0 && bytes[^1] == (byte)'\r'
                    ? bytes.Length - 1
                    : bytes.Length;
#endif
                var line = Encoding.UTF8.GetString(bytes, 0, length);
                input.AdvanceTo(buffer.GetPosition(1, pos));
                return line;
            }

            if (result.IsCompleted)
            {
                var bytes = buffer.ToArray();
                var line = Encoding.UTF8.GetString(bytes, 0, bytes.Length);
                input.AdvanceTo(buffer.End);
                return line;
            }

            input.AdvanceTo(buffer.Start, buffer.End);
        }
    }
}
