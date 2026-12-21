# Esolang.Processor.Abstractions

Unified processor abstractions for esolang execution across the Esolang.NET ecosystem.

> Step events and the state token base below are new in 4.0.0 and are not in 3.0.0.

## Installation

```bash
dotnet add package Esolang.Processor.Abstractions
```

## Overview

This package provides common interfaces and extension methods for implementing esolang processors (interpreters) based on an event-driven I/O model.

## Core Interfaces

### IProcessor\<TProgram\>

Base interface that holds a parsed program.

```csharp
public interface IProcessor<TProgram> : IProcessor
{
    /// <summary>The parsed program.</summary>
    TProgram Program { get; }
}
```

### IEventProcessor

Execution interface based on a stream of I/O events.

```csharp
public interface IEventProcessor : IProcessor
{
    /// <summary>
    /// Executes the processor and returns an asynchronous stream of I/O events.
    /// </summary>
    IAsyncEnumerable<IOEvent> RunAsyncEnumerable(bool emitStepEvents = false, CancellationToken cancellationToken = default);
}
```

## IO Events

The `IEventProcessor` communicates with the outside world through a stream of `IOEvent` objects.

| Event Type | Purpose | Factory Method |
| --- | --- | --- |
| `InputCharEvent` | Requests a single character from the input. | `IOEvent.InputChar(Action<char> write)` |
| `InputIntEvent` | Requests a single integer from the input. | `IOEvent.InputInt(Action<int> write)` |
| `InputLineEvent` | Requests a single line of input. | `IOEvent.InputLine(Action<string> write)` |
| `InputStringEvent` | Requests a string input. | `IOEvent.InputString(Action<string> write)` |
| `OutputCharEvent` | Sends a single character to the output. | `IOEvent.OutputChar(char output)` |
| `OutputIntEvent` | Sends a single integer to the output. | `IOEvent.OutputInt(int output)` |
| `OutputLineEvent` | Sends a line to the output. | `IOEvent.OutputLine(string output)` |
| `OutputStringEvent` | Sends a string to the output. | `IOEvent.OutputString(string output)` |
| `EndEvent` | Signals the end of execution and provides an exit code. | `IOEvent.End(int exitCode)` |
| `StepEvent` | Marks the completion of a step, carrying the number of steps executed so far (opt-in per run). | `IOEvent.Step(long steps)` |

`StepEvent` is emitted only when the caller passes `emitStepEvents: true` to `RunAsyncEnumerable`. It follows any I/O events produced by the step it marks, and its `Steps` property is the number of steps executed so far (1-based). What one step means is defined by each processor.

## Extension Methods

To facilitate running processors, common extension methods are provided in separate packages:

- **`Esolang.Processor.Extensions.IO`**: Contains `TextProcessorExtensions` (for `TextReader`/`TextWriter`), `StringProcessorExtensions` (for `string`/`StringBuilder`), and `PipeProcessorExtensions` (for `PipeReader`/`PipeWriter`).

```csharp
using System.IO;
using System.IO.Pipelines;
using System.Threading;
using System.Threading.Tasks;
using Esolang.Processor;
using Esolang.Processor.Extensions.IO;

public static class Examples
{
    public static async Task RunAsync(
        IEventProcessor processor,
        TextReader inputReader,
        TextWriter outputWriter,
        PipeReader inputPipe,
        PipeWriter outputPipe,
        CancellationToken cancellationToken)
    {
        // Example using TextReader/TextWriter
        await processor.RunToEndAsync(inputReader, outputWriter, cancellationToken);

        // Example using PipeReader/PipeWriter
        await processor.RunToEndAsync(inputPipe, outputPipe, cancellationToken);

        // Example using string input/output
        var result = await processor.RunToStringAsync(input: "your_input", cancellationToken: cancellationToken);
    }
}
```

## Usage Example

Implement `IEventProcessor` in your processor:

```csharp
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Esolang.Processor;

public class MyEsolangProcessor : IProcessor<string>, IEventProcessor
{
    public MyEsolangProcessor(string program) => Program = program;

    public string Program { get; }

    public async IAsyncEnumerable<IOEvent> RunAsyncEnumerable(bool emitStepEvents = false, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Implement the execution logic yielding IOEvents
        await Task.CompletedTask;
        yield return IOEvent.OutputChar('H');
        yield return IOEvent.OutputChar('i');
        if (emitStepEvents) yield return IOEvent.Step(1);
        yield return IOEvent.End(0);
    }
}
```

## State Tokens

The shared base for the state tokens the per-language MCP `*_step` tools and CLIs issue to resume execution incrementally. Each `Esolang.*.Processor` defines only its own payload layout; the envelope and primitives live here so a token format change lands in one place.

| Type | Purpose |
| --- | --- |
| `StateTokenLanguage` | Language tag stored in the envelope (Brainfuck = 1, Piet = 2, Funge = 3, Whitespace = 4); available on every target framework |
| `StateTokenFormat` | Envelope encode/decode: magic, version, language tag, compression/source flags, smallest-of none/Deflate/Brotli payload, CRC32, base58 (net10.0+) |
| `StateTokenBase58` | Bitcoin-alphabet base58 encoding (net10.0+) |
| `StateTokenPayloadWriter` / `StateTokenPayloadReader` | Payload primitives: LEB128 varint, zigzag, length-prefixed UTF-8 string / bytes (net10.0+) |
| `StateTokenError` | Why decoding failed: malformed, version mismatch, language mismatch, or limit exceeded (net10.0+) |

`StateTokenFormat.CurrentVersion` is 1; tokens are capped at `MaxTokenLength` (1,000,000 characters) and expanded payloads at `MaxPayloadLength` (16 MiB). The codec is net10.0 and later only: netstandard2.0/2.1 have no Brotli, and a build that could not decode Brotli-compressed tokens would diverge from the shared format. The CRC32 detects corruption, not tampering, so decoded payloads must still be validated by the language processor.

## Target Framework

- **netstandard2.0** — Compatible with .NET Framework 4.6.1+ and .NET Core 2.0+
- **netstandard2.1** — Compatible with .NET Core 3.0+ and .NET 5+
- **net10.0 / net11.0** — Additionally provides the state token codec above

## See Also

- [Esolang.Funge](https://github.com/Esolang-NET/Funge) — Funge-98 implementation
- [Esolang.Brainfuck](https://github.com/Esolang-NET/Brainfuck) — Brainfuck implementation
- [Esolang.Piet](https://github.com/Esolang-NET/Piet) — Piet implementation
- [Esolang.Whitespace](https://github.com/Esolang-NET/Whitespace) — Whitespace implementation
