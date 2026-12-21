# Esolang.Interpreter.Abstractions

Common abstractions for esolang interpreters.

> Step events (`IOEvent.StepEvent`) are new in 4.0.0 and are not in 3.0.0.

## Installation

```bash
dotnet add package Esolang.Interpreter.Abstractions
```

## Overview

This package provides common interfaces and extensions for implementing esolang interpreters within the Esolang.NET ecosystem. It focuses on facilitating the execution of any `IEventProcessor` using standard console I/O.

## Usage

### Run to Console

The `RunToConsoleAsync` extension method allows you to execute an `IEventProcessor` directly using `Console.In` and `Console.Out`.

```csharp
using System.Threading.Tasks;
using Esolang.Interpreter;
using Esolang.Processor;

public static class Example
{
    public static async Task<int> RunAsync(IEventProcessor processor) =>
        await processor.RunToConsoleAsync();
}
```

`RunToConsoleAsync` does not request step events; a `StepEvent` a processor emits anyway is ignored. Input at end-of-stream is answered as follows: a character request gets `'\0'`, an integer request whose line is missing or unparsable gets no answer (the processor keeps whatever state it had), and a line/string request gets an empty string. Integer output is written as decimal digits with no separator or newline.

## Target Framework

- **net10.0 / net11.0**

## See Also

- [Esolang.Funge](https://github.com/Esolang-NET/Funge) — Funge-98 implementation
- [Esolang.Brainfuck](https://github.com/Esolang-NET/Brainfuck) — Brainfuck implementation
- [Esolang.Piet](https://github.com/Esolang-NET/Piet) — Piet implementation
- [Esolang.Whitespace](https://github.com/Esolang-NET/Whitespace) — Whitespace implementation
