using Esolang.Processor;
using Esolang.Processor.Extensions.IO;
using System.Text;

namespace Esolang.Processor.Tests;

public class StringProcessorExtensionsTests
{
    class MockEventProcessor(List<IOEvent> events) : IEventProcessor
    {
        public async IAsyncEnumerable<IOEvent> RunAsyncEnumerable(bool emitStepEvents = false, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var ev in events)
            {
                yield return ev;
            }
            await Task.CompletedTask;
        }
    }

    [Test]
    [Timeout(2000)]
    public async Task RunToStringAsync_ReturnsCorrectOutput(CancellationToken CancellationToken)
    {
        var processor = new MockEventProcessor([
            IOEvent.OutputChar('H'),
            IOEvent.OutputChar('i'),
            IOEvent.OutputString(", "),
            IOEvent.OutputLine("World!"),
            IOEvent.End(0)
        ]);

        var result = await StringProcessorExtensions.RunToStringAsync(processor, null, CancellationToken);

        await Assert.That(result).IsEqualTo($"Hi, World!{Environment.NewLine}");
    }

    [Test]
    [Timeout(2000)]
    public async Task RunToEndAsync_HandlesOutputCharEvent(CancellationToken CancellationToken)
    {
        var processor = new MockEventProcessor([IOEvent.OutputChar('A'), IOEvent.End(0)]);
        var output = new StringBuilder();

        var exitCode = await StringProcessorExtensions.RunToEndAsync(processor, null, output, CancellationToken);

        await Assert.That(output.ToString()).IsEqualTo("A");
        await Assert.That(exitCode).IsEqualTo(0);
    }

    [Test]
    [Timeout(2000)]
    public async Task RunToStringAsync_WithInput_PassesInputLine(CancellationToken CancellationToken)
    {
        string? capturedLine = null;
        var processor = new MockEventProcessor([
            IOEvent.InputLine(s => capturedLine = s),
            IOEvent.OutputString("done"),
            IOEvent.End(0)
        ]);

        var result = await StringProcessorExtensions.RunToStringAsync(processor, "hello", CancellationToken);

        await Assert.That(capturedLine).IsEqualTo("hello");
        await Assert.That(result).IsEqualTo("done");
    }

    [Test]
    [Timeout(2000)]
    public async Task RunToEndAsync_WithInputAndNoOutput_PassesInputLine(CancellationToken CancellationToken)
    {
        string? capturedLine = null;
        var processor = new MockEventProcessor([
            IOEvent.InputLine(s => capturedLine = s),
            IOEvent.End(5)
        ]);

        var exitCode = await StringProcessorExtensions.RunToEndAsync(processor, "hello", null, CancellationToken);

        await Assert.That(capturedLine).IsEqualTo("hello");
        await Assert.That(exitCode).IsEqualTo(5);
    }
}
