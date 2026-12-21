# Esolang.Processor.Extensions.IO

Provides extension methods for running `IEventProcessor` using various I/O abstractions.

> Step events (`IOEvent.StepEvent`) are new in 4.0.0 and are not in 3.0.0.

## Installation

```bash
dotnet add package Esolang.Processor.Extensions.IO
```

## Overview

This package provides extension methods to facilitate running processors based on an event-driven I/O model. It bridges the gap between the core `IOEvent` stream and common .NET I/O types.

## Features

- **Text I/O**: Run processors using `TextReader` for input and `TextWriter` for output.
- **String I/O**: Convenient methods for executing with `string` input and capturing output as a `string` or `StringBuilder`.
- **Pipe I/O**: High-performance I/O using `PipeReader` and `PipeWriter` from `System.IO.Pipelines`.

## Usage Examples

### String I/O

```csharp
using System.Text;
using System.Threading.Tasks;
using Esolang.Processor;
using Esolang.Processor.Extensions.IO;

public static class StringExample
{
    public static async Task RunAsync(IEventProcessor processor)
    {
        // Run and get the output as a string
        string? result = await processor.RunToStringAsync(input: "your_input");

        // Run and write output to a StringBuilder
        var sb = new StringBuilder();
        int exitCode = await processor.RunToEndAsync(input: "your_input", output: sb);
    }
}
```

### Text I/O

```csharp
using System;
using System.Threading.Tasks;
using Esolang.Processor;
using Esolang.Processor.Extensions.IO;

public static class TextExample
{
    public static async Task<int> RunAsync(IEventProcessor processor) =>
        await processor.RunToEndAsync(Console.In, Console.Out);
}
```

### Pipe I/O

```csharp
using System.IO.Pipelines;
using System.Threading.Tasks;
using Esolang.Processor;
using Esolang.Processor.Extensions.IO;

public static class PipeExample
{
    public static async Task<int> RunAsync(
        IEventProcessor processor, PipeReader pipeReader, PipeWriter pipeWriter) =>
        await processor.RunToEndAsync(pipeReader, pipeWriter);
}
```

None of these runners request step events; a `StepEvent` a processor emits anyway is ignored. They return the `EndEvent` exit code, or 0 when the event stream ends without one. Passing a null input or output is allowed until the processor actually requests that direction, which then throws `ArgumentNullException`.

End-of-input is answered per runner: the text/string runners answer a character request with nothing (no `Write` call), an integer request whose line is missing or unparsable with nothing, and a line/string request with an empty string. The pipe runner is byte-oriented: a character request consumes one byte, an integer request consumes four bytes decoded with `BitConverter.ToInt32` (host byte order), line/string requests read a UTF-8 line, and output is written as UTF-8 (integer output as decimal digits, with no separator or newline). At end-of-input the pipe runner answers a character request with nothing when no byte remains, an integer request with nothing when fewer than four bytes remain (the remaining bytes are consumed), and a line/string request with whatever partial line remains (an empty string when nothing remains).

## Target Framework

- **netstandard2.0 / netstandard2.1 / net10.0 / net11.0**

## See Also

- [Esolang.Funge](https://github.com/Esolang-NET/Funge) — Funge-98 implementation
- [Esolang.Brainfuck](https://github.com/Esolang-NET/Brainfuck) — Brainfuck implementation
- [Esolang.Piet](https://github.com/Esolang-NET/Piet) — Piet implementation
- [Esolang.Whitespace](https://github.com/Esolang-NET/Whitespace) — Whitespace implementation
