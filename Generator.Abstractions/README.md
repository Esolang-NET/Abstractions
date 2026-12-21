# Esolang.Generator.Abstractions

Common abstractions for esolang code generators.

## Installation

```bash
dotnet add package Esolang.Generator.Abstractions
```

## Overview

This package provides common interfaces, types, and binder utilities for implementing esolang code generators and Roslyn-based source generators within the Esolang.NET ecosystem.

## Key Components

### MethodSignatureBinder

The `MethodSignatureBinder` is a core utility that facilitates mapping esolang source code to C# partial method signatures. It handles the identification of input, output, and return patterns to generate appropriate boilerplate.

### KnownTypes

The `KnownTypes` struct provides a standardized way to resolve and compare common esolang types (like `PipeReader`, `TextWriter`, etc.) within a Roslyn `Compilation`.

### Binding Kinds

To support diverse esolang execution models, several "Kind" enums are provided to classify method signatures:

- **MethodInputKind**: Classifies how the esolang receives input: `None`, `String` (`string` parameter), `TextReader`, or `PipeReader`.
- **MethodOutputKind**: Classifies how the esolang sends output: `None`, `TextWriter`, `PipeWriter`, `ReturnString` (returned as `string`), `ReturnIEnumerable` (yielded as `IEnumerable<byte>`), or `ReturnIAsyncEnumerable` (yielded as `IAsyncEnumerable<byte>`).
- **MethodReturnKind**: Determines the method's return pattern: `Invalid`, `Void`, `Int32`, `String` / `NullableString`, `Task` / `TaskInt32` / `TaskString` / `TaskNullableString`, `ValueTask` / `ValueTaskInt32` / `ValueTaskString` / `ValueTaskNullableString`, `IEnumerableByte`, or `IAsyncEnumerableByte`.

### MethodSignatureBinding

`MethodSignatureBinder.Bind(method, types)` returns a `MethodSignatureBinding` record struct carrying the return/input/output kinds, the expressions used to access input, output, the cancellation token, and the logger, any parameters the common binding logic did not handle, and a `BindingError` when binding failed (`IsValid` is `false` exactly when `Error` is non-null). `MethodSignatureBinder.BindReturnKind(returnType, types)` classifies a return type on its own.

### Diagnostic Handling

- **BindingError**: A type-safe record hierarchy representing diagnostic errors encountered during the binding process: `UnsupportedReturnType`, `InvalidParameterModifier`, `DuplicateInput`, `DuplicateOutput`, `DuplicateCancellationToken`, `DuplicateLogger`, and `ReturnOutputConflict`. Each carries a `BindingErrorKind` and the associated `Location`.
- **TypeResolutionExtensions**: `GetBestTypeByMetadataName` resolves a type symbol by metadata name, falling back to the referenced assemblies when the compilation itself cannot pick one (for example when two referenced assemblies define the same metadata name).

## Target Framework

- **netstandard2.0 / netstandard2.1** — usable from Roslyn source generators and analyzers.

## See Also

- [Esolang.Funge](https://github.com/Esolang-NET/Funge) — Funge-98 implementation
- [Esolang.Brainfuck](https://github.com/Esolang-NET/Brainfuck) — Brainfuck implementation
- [Esolang.Piet](https://github.com/Esolang-NET/Piet) — Piet implementation
- [Esolang.Whitespace](https://github.com/Esolang-NET/Whitespace) — Whitespace implementation
