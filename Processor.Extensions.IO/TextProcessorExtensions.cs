using System.Buffers;
using static Esolang.Processor.IOEvent;

namespace Esolang.Processor.Extensions.IO;

/// <summary>
/// Provides extension methods for running <see cref="IEventProcessor"/> using <see cref="TextReader"/> and <see cref="TextWriter"/>.
/// </summary>
public static class TextProcessorExtensions
{
    /// <summary>
    /// Executes the processor until it reaches an <see cref="EndEvent"/>.
    /// </summary>
    /// <param name="processor">The event processor.</param>
    /// <param name="input">The input text reader.</param>
    /// <param name="output">The output text writer.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The exit code.</returns>
    /// <exception cref="ArgumentNullException">Thrown when input or output is null depending on the event.</exception>
    public static async ValueTask<int> RunToEndAsync(
        this IEventProcessor processor,
        TextReader? input = null,
        TextWriter? output = null,
        CancellationToken cancellationToken = default)
    {
        await foreach (var ioEvent in processor.RunAsyncEnumerable(cancellationToken: cancellationToken))
        {
            switch (ioEvent)
            {
                case InputCharEvent charInput:
                    {
                        var reader = EnsureNotNull(input, nameof(input));
                        var buffer = ArrayPool<char>.Shared.Rent(1);
                        try
                        {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
                            var read = await reader.ReadAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
#else
                            var read = await reader.ReadAsync(buffer, 0, 1).ConfigureAwait(false);
#endif
                            if (read > 0)
                                charInput.Write(buffer[0]);
                        }
                        finally
                        {
                            ArrayPool<char>.Shared.Return(buffer);
                        }
                    }
                    break;
                case InputIntEvent intInput:
                    {
                        var reader = EnsureNotNull(input, nameof(input));
#if NET7_0_OR_GREATER
                        var inputString = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
#else
                        var inputString = await reader.ReadLineAsync().ConfigureAwait(false);
#endif
                        if (int.TryParse(inputString, out var i))
                        {
                            intInput.Write(i);
                        }
                    }
                    break;
                case InputLineEvent lineInput:
                    {
                        var reader = EnsureNotNull(input, nameof(input));
#if NET7_0_OR_GREATER
                        var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
#else
                        var line = await reader.ReadLineAsync().ConfigureAwait(false);
#endif
                        lineInput.Write(line ?? string.Empty);
                    }
                    break;
                case InputStringEvent stringInput:
                    {
                        var reader = EnsureNotNull(input, nameof(input));
#if NET7_0_OR_GREATER
                        var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
#else
                        var line = await reader.ReadLineAsync().ConfigureAwait(false);
#endif
                        stringInput.Write(line ?? string.Empty);
                    }
                    break;
                case OutputCharEvent charOutput:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
                        var buffer = ArrayPool<char>.Shared.Rent(1);
                        buffer[0] = charOutput.Output;
                        try
                        {
                            await writer.WriteAsync(buffer.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
                        }
                        finally
                        {
                            ArrayPool<char>.Shared.Return(buffer);
                        }
#else
                        await writer.WriteAsync(charOutput.Output).ConfigureAwait(false);
#endif
                        await FlushOutputAsync(writer, cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case OutputIntEvent intOutput:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        await WriteTextAsync(writer, intOutput.Output.ToString(), cancellationToken).ConfigureAwait(false);
                        await FlushOutputAsync(writer, cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case OutputStringEvent stringOutput:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        await WriteTextAsync(writer, stringOutput.Output, cancellationToken).ConfigureAwait(false);
                        await FlushOutputAsync(writer, cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case OutputLineEvent lineOutput:
                    {
                        var writer = EnsureNotNull(output, nameof(output));
                        await WriteTextAsync(writer, lineOutput.Output + Environment.NewLine, cancellationToken).ConfigureAwait(false);
                        await FlushOutputAsync(writer, cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case EndEvent endEvent:
                    return endEvent.ExitCode;
            }
        }
        return 0;
    }

    static T EnsureNotNull<T>(T? value, string paramName) where T : class
        => value ?? throw new ArgumentNullException(paramName);

    static async ValueTask WriteTextAsync(TextWriter output, string text, CancellationToken cancellationToken)
    {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
        if (text.Length == 0)
            return;
        var span = text.AsSpan();
        var buffer = ArrayPool<char>.Shared.Rent(span.Length);
        var memory = buffer.AsMemory(0, span.Length);
        span.CopyTo(memory.Span);
        try
        {
            await output.WriteAsync(memory, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
#else
        await output.WriteAsync(text).ConfigureAwait(false);
#endif
    }

    static Task FlushOutputAsync(TextWriter output, CancellationToken cancellationToken)
#if NET8_0_OR_GREATER
        => output.FlushAsync(cancellationToken);
#else
        => output.FlushAsync();
#endif
}
