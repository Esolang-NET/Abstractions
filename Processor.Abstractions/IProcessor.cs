namespace Esolang.Processor;

/// <summary>
/// Common base interface for all processors.
/// </summary>
public interface IProcessor { }

/// <summary>
/// Common base interface for processors that hold a program to be executed.
/// </summary>
/// <typeparam name="TProgram">The type of the parsed program.</typeparam>
public interface IProcessor<TProgram> : IProcessor
{
    /// <summary>The parsed program.</summary>
    TProgram Program { get; }
}

/// <summary>
/// Execution model based on a stream of I/O events.
/// </summary>
public interface IEventProcessor : IProcessor
{
    /// <summary>
    /// Executes the processor and returns a stream of I/O events.
    /// </summary>
    /// <param name="emitStepEvents">
    /// Whether to emit an <see cref="IOEvent.StepEvent"/> at each
    /// step boundary. When <see langword="true"/>, a step event is
    /// emitted after each step completes, following any I/O events
    /// produced by that step; <see cref="IOEvent.EndEvent"/> remains
    /// the last event of a completed run, and a step that does not
    /// complete (for example because of cancellation or an exception)
    /// produces no step event. What one step means is defined by
    /// each processor. When <see langword="false"/> (the default),
    /// no step events are emitted.
    /// </param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>An asynchronous stream of I/O events.</returns>
    IAsyncEnumerable<IOEvent> RunAsyncEnumerable(
        bool emitStepEvents = false,
        CancellationToken cancellationToken = default);
}
