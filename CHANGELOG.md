# Changelog

All notable changes to this repository are documented in this file.

The format is based on Keep a Changelog.

## [Unreleased]

## [4.3.0] - 2026-12-25

No functional changes since 4.2.0. This release exists only to align the Abstractions package versions with the 4.3.0 releases of the four language packages (Brainfuck, Piet, Funge, Whitespace), so the family keeps a single version number. `AssemblyVersion` and `FileVersion` remain 4.0.0.0.

## [4.2.0] - 2026-12-23

No functional changes since 4.1.2. This release exists only to align the Abstractions package versions with the 4.2.0 releases of the four language packages (Brainfuck, Piet, Funge, Whitespace), so the family keeps a single version number. `AssemblyVersion` and `FileVersion` remain 4.0.0.0, as in 4.1.x.

## [4.1.2] - 2026-12-22

### Fixed

- **Esolang.Generator.Abstractions**: `MethodSignatureBinder` now escapes keyword names in every expression it returns. A logger field declared as `ILogger @event;` (or a keyword-named input/output/cancellation-token/logger parameter, or primary constructor logger parameter) was previously bound by its bare symbol name (`event`), which does not compile when embedded in generated code; the binder now returns `@event`. `await` is escaped as well, because a bare reference does not compile inside an async method body; other contextual keywords (such as `record`) are valid bare identifiers and are returned unchanged. Note that `MethodSignatureBinding.CancellationTokenName` is now the escaped form, so for a keyword-named parameter it no longer equals the parameter symbol's `Name` — consumers comparing it against parameter names must account for that when they move to this version. Logger auto-detection accessibility is now decided by `Compilation.IsSymbolAccessibleWithin` (the compilation is kept inside `KnownTypes`; no public API change), so a `private` logger field of a base type is now detected when the containing type is nested inside that base type, and a private member of a middle class that is accessible from a nested derived class now correctly hides a same-named grand-base logger field instead of letting generated code reference the wrong member. Two related shadowing gaps found in review are fixed as well: a base-type logger field hidden by a type parameter of the containing type (a bare reference resolves to the type, CS0119) is no longer bound, and a record `ILogger` property that is write-only or whose getter is not accessible from the containing type now correctly hides a same-named base field or primary constructor parameter instead of letting the binder return a name that does not compile (CS0154/CS0271). A logger field of the containing type that shares its name with a non-logger or ref-kind primary constructor parameter is now detected (the own field hides the parameter), and a record `ILogger` property override that declares only a setter is recognized as readable through the inherited getter. All four language generators pick this up when they move to this version.

## [4.1.1] - 2026-12-21

### Fixed

- **Esolang.Generator.Abstractions**: `MethodSignatureBinder` logger auto-detection no longer binds names that are out of scope or shadowed in the generated method body, which previously produced generated code that did not compile and no generator diagnostic. Constructor-parameter detection now applies only to primary constructor parameters of instance methods: a regular constructor `ILogger` parameter is never in scope in a method body (CS0103), a primary constructor `ILogger` parameter cannot be used from a static member (CS9105) or at all when declared with a ref kind (CS9108). Field detection (which runs first, including base-type fields) no longer binds compiler-generated backing fields, such as those of an `ILogger` auto-property or a record positional parameter, by their unreferenceable names (a record positional `ILogger` parameter is now bound through the primary constructor parameter instead), no longer binds a base-type logger field hidden by a same-named member, method parameter, or primary constructor parameter, and no longer binds an `internal` or `private protected` base-type logger field declared in an assembly that does not grant access to the containing type's assembly (same-assembly and friend-assembly `private protected` base fields, previously missed, are now detected). All four language generators pick this up when they move to this version.
- Documentation: added [Esolang.Whitespace](https://github.com/Esolang-NET/Whitespace) to the "See also" lists in the root README and the four package READMEs, which still listed only Funge, Brainfuck, and Piet after Whitespace joined the family in 4.1.0.
- Package icon updated.

## [4.1.0] - 2026-12-21

This release consolidates the 4.1.0-alpha.1 and 4.1.0-alpha.2 prereleases; see those sections below for the `StateTokenLanguage.Whitespace` tag and the Span forms of the state token codec introduced since 4.0.0.

## [4.1.0-alpha.2] - 2026-12-21

### Added

- **Esolang.Processor.Abstractions**: Span forms of the state token codec (net10.0+), so token issuance and decoding no longer copy payloads or tokens into intermediate arrays/strings: `StateTokenFormat.Encode`/`EncodeEnvelope` take `ReadOnlySpan<byte>` payloads, `StateTokenFormat.TryDecode` and `StateTokenBase58.TryDecode` take `ReadOnlySpan<char>` tokens, `StateTokenBase58.Encode` takes `ReadOnlySpan<byte>`, `StateTokenPayloadWriter.WriteString` takes `ReadOnlySpan<char>` (encoded straight into the payload buffer) and exposes `WrittenSpan` so a token can be issued directly from the writer without the `ToArray()` copy, and `StateTokenPayloadReader` accepts a `ReadOnlyMemory<byte>` payload slice. The existing `byte[]`/`string` overloads are unchanged and remain the binding for array/string arguments and `null` literals. The token format itself is unchanged: tokens issued through the span forms are byte-identical to the existing forms, and existing tokens decode as before. Internally, base58 encoding now writes into the result string instead of a temporary `char[]`, and decompression rents its buffer from `ArrayPool<byte>` instead of allocating 80 KiB per compressed token.

## [4.1.0-alpha.1] - 2026-12-21

### Added

- **Esolang.Processor.Abstractions**: Added `StateTokenLanguage.Whitespace = 4` and allowed it in `StateTokenFormat.EncodeEnvelope`, so the upcoming Whitespace implementation can issue state tokens with its own language tag. Existing tags (Brainfuck = 1, Piet = 2, Funge = 3) and tokens are unaffected, and the existing language packages do not need to follow this prerelease; the family aligns again at 4.1.0.

## [4.0.0] - 2026-12-18

This release consolidates the 4.0.0-alpha through 4.0.0-alpha.4 prereleases; see those sections below for the step event, `emitStepEvents` breaking change, and shared state token base introduced since 3.0.0.

### Fixed

- Documentation audit: corrected the Generator README binding-kind lists (`byte[]`/`StringBuilder` are not input/output kinds; `string` input and the return-string/enumerable output kinds were missing), added the four line/string `IOEvent` types missing from the Processor README event table, made the README code samples compile as written, documented runner end-of-input behavior and the pipe runner's byte-oriented integer/character handling, filled in missing XML documentation tags (including an empty summary in `BindingError`), and updated `GEMINI.md`'s coverage procedure to the `--results-directory` form the CI coverage job uses.

## [4.0.0-alpha.4] - 2026-12-17

### Fixed

- **Esolang.Processor.Abstractions**: `StateTokenBase58.Encode` no longer throws `IndexOutOfRangeException` for inputs past roughly 1.92 MB (about 2.62 million digits). The chunk power table now covers every int digit count, so encoding an envelope larger than the token length cap (for example an incompressible payload near `MaxPayloadLength`, which `StateTokenFormat.Encode` rejects only after encoding) completes and is rejected as documented instead of crashing. Existing tokens are unaffected.

## [4.0.0-alpha.3] - 2026-12-17

### Added

- **Esolang.Processor.Abstractions**: Added the shared state token base used by the per-language MCP `*_step` tools and CLIs to resume execution incrementally: `StateTokenLanguage` (Brainfuck = 1, Piet = 2, Funge = 3, available on every target framework), and on net10.0 and later `StateTokenFormat` (the common envelope: magic, version, language tag, compression/source flags, smallest-of none/Deflate/Brotli payload, CRC32, with corruption reported as malformed before version/language are interpreted), `StateTokenBase58` (Bitcoin-alphabet base58), `StateTokenPayloadWriter`/`StateTokenPayloadReader` (LEB128 varint / zigzag / length-prefixed string and bytes primitives), and `StateTokenError`. The wire format is unchanged from the copies previously replicated in each language repository; only the language payload remains in each `Esolang.*.Processor`. The codec is net10.0+ only because netstandard2.0/2.1 have no Brotli, and a build that could not decode Brotli-compressed tokens would diverge from the shared format; no dependencies were added.

## [4.0.0-alpha.2] - 2026-12-15

### Changed

- **Breaking Changes**: Added an `emitStepEvents` parameter (default `false`) to `IEventProcessor.RunAsyncEnumerable`, placed before the `CancellationToken` parameter (`RunAsyncEnumerable(bool emitStepEvents = false, CancellationToken cancellationToken = default)`), so existing positional `RunAsyncEnumerable(cancellationToken)` calls must be updated to named or reordered arguments. Step events are now requested per enumeration by the caller instead of being configured on each processor; implementations must add the parameter, and existing compiled callers must be recompiled. When `true`, a `StepEvent` is emitted after each step completes, following that step's I/O events, with `EndEvent` remaining last and no step event for a step that does not complete.

## [4.0.0-alpha] - 2026-12-15

### Added

- Added `IOEvent.StepEvent` (factory `IOEvent.Step(long steps)`): an opt-in event marking the completion of one execution step, carrying the number of steps executed so far. Processors emit it only when configured to do so; existing consumers can ignore it.

## [3.0.0] - 2026-12-04

### Added

- Added `net11.0` target framework support to `Esolang.Interpreter.Abstractions`, `Esolang.Processor.Abstractions`, and `Esolang.Processor.Extensions.IO`.
- Added handling for `InputLineEvent`, `InputStringEvent`, `OutputLineEvent`, and `OutputStringEvent` in `TextProcessorExtensions` and `PipeProcessorExtensions`.

### Changed

- Updated `LangVersion` to C# 15 (`15`) and bumped package version and assembly version to `3.0.0`.
- Updated test target frameworks to `net10.0` and `net11.0` (plus `net48` on Windows where applicable), dropping EOL `net9.0`.
- **Breaking Changes**: Removed obsolete synchronous `RunToEnd` and `RunToString` extension methods from `TextProcessorExtensions`, `PipeProcessorExtensions`, and `StringProcessorExtensions`.
- CI: switched `dotnet.yml` to job-level path filtering with a `build-and-test` gate job targeting `main`, restricted `push` trigger to `main`, installed both .NET 10 and .NET 11 runtimes, and added PR concurrency cancellation.

### Fixed

- `PipeProcessorExtensions`: fixed `InputIntEvent` reading/renting 1 byte instead of 4 bytes before slicing 4 bytes.
- `TextProcessorExtensions`: avoided writing uninitialized buffer characters on EOF in `InputCharEvent` and eliminated duplicate `ToString()` allocation in `OutputIntEvent`.

## [2.0.5] - 2026-12-03

### Added

- Added SLSA build provenance attestations (`actions/attest-build-provenance`) for `.nupkg` and `.snupkg` artifacts in the release workflow.

### Changed

- Enabled `ContinuousIntegrationBuild=true` during release builds and packing for reproducible builds.

## [2.0.4] - 2026-12-01

### Changed

- Upgraded the .NET SDK version to `11.0.0` in `global.json` and CI workflows.
- Migrated NuGet.org release workflow to Trusted Publishing (OIDC) and Staged Publishing (`dotnet package stage push`).

## [2.0.3] - 2026-06-19

- **Esolang.Processor.Abstractions**: add InputLineEvent and InputStringEvent, OutputLineEvent, OutputStringEvent to IOEvent.

## [2.0.2] - 2026-06-02

### Fix

- **Esolang.Processor.Abstractions**: remove unnecessary PackageReference for System.Buffers

## [2.0.1] - 2026-06-02

### Fix

- **Esolang.Interpreter.Abstractions** / **Esolang.Processor.Abstractions** / **Esolang.Processor.Extensions.IO** :
  - add AOT compatibility settings for net10.0 target framework

## [2.0.0] - 2026-06-02

### Added

- **Esolang.Processor.Abstractions**:
  - Introduced `IEventProcessor` for a unified, event-driven execution model.
  - Added `IOEvent` and its subtypes (`InputChar`, `InputInt`, `OutputChar`, `OutputInt`, `End`) to represent I/O operations.
  - Added `IProcessor` as a non-generic base interface.
- **Esolang.Generator.Abstractions**:
  - Added comprehensive abstractions for method signature binding and type resolution.
  - Introduced `MethodSignatureBinder` for mapping esolang source to C# partial methods.
  - Added `KnownTypes` for standardized Roslyn type resolution.
  - Added `BindingError` record hierarchy for type-safe diagnostic reporting.
  - Added `MethodInputKind`, `MethodOutputKind`, and `MethodReturnKind` for signature classification.
- **Esolang.Interpreter.Abstractions**:
  - Added new project for common interpreter utilities.
  - Introduced `RunToConsoleAsync` extension method for running processors with standard console I/O.
- **Esolang.Processor.Extensions.IO**:
  - Extracted and standardized I/O extension methods into a dedicated project.
  - Added `RunToEndAsync` overloads for `TextReader`/`TextWriter`, `string`/`StringBuilder`, and `PipeReader`/`PipeWriter`.
  - Added `RunToStringAsync` for capturing output as a string.
- Enhanced testing infrastructure across all abstraction projects, significantly improving code coverage.

### Changed

- **Esolang.Processor.Abstractions** (Breaking Changes):
  - Removed `ITextProcessor<TProgram>` and `IPipeProcessor<TProgram>` interfaces in favor of the event-driven `IEventProcessor`.
  - Modernized interfaces to use `IAsyncEnumerable<IOEvent>` for execution.
  - Standardized naming and namespaces.
- Updated `.editorconfig` with stricter C# style and MSTest diagnostic rules.

## [1.0.0] - 2026-05-07

### Added

- Initial release of Esolang.Processor.Abstractions.
- `IProcessor<TProgram>` — Base interface holding a parsed program.
- `ITextProcessor<TProgram>` — Execution interface using `TextReader` and `TextWriter` for text-based I/O.
- `IPipeProcessor<TProgram>` — Execution interface using `PipeReader` and `PipeWriter` for high-performance pipe-based I/O.
- Both text and pipe processors return exit codes (`int`) from execution.
- Support for optional `CancellationToken` on all execution methods.

[Unreleased]: https://github.com/Esolang-NET/Abstractions/compare/v4.2.0...HEAD
[4.2.0]: https://github.com/Esolang-NET/Abstractions/compare/v4.1.2...v4.2.0
[4.1.2]: https://github.com/Esolang-NET/Abstractions/compare/v4.1.1...v4.1.2
[4.1.1]: https://github.com/Esolang-NET/Abstractions/compare/v4.1.0...v4.1.1
[4.1.0]: https://github.com/Esolang-NET/Abstractions/compare/v4.1.0-alpha.2...v4.1.0
[4.1.0-alpha.2]: https://github.com/Esolang-NET/Abstractions/compare/v4.1.0-alpha.1...v4.1.0-alpha.2
[4.1.0-alpha.1]: https://github.com/Esolang-NET/Abstractions/compare/v4.0.0...v4.1.0-alpha.1
[4.0.0]: https://github.com/Esolang-NET/Abstractions/compare/v4.0.0-alpha.4...v4.0.0
[4.0.0-alpha.4]: https://github.com/Esolang-NET/Abstractions/compare/v4.0.0-alpha.3...v4.0.0-alpha.4
[4.0.0-alpha.3]: https://github.com/Esolang-NET/Abstractions/compare/v4.0.0-alpha.2...v4.0.0-alpha.3
[4.0.0-alpha.2]: https://github.com/Esolang-NET/Abstractions/compare/v4.0.0-alpha...v4.0.0-alpha.2
[4.0.0-alpha]: https://github.com/Esolang-NET/Abstractions/compare/v3.0.0...v4.0.0-alpha
[3.0.0]: https://github.com/Esolang-NET/Abstractions/compare/v2.0.5...v3.0.0
[2.0.5]: https://github.com/Esolang-NET/Abstractions/tree/v2.0.5
[2.0.4]: https://github.com/Esolang-NET/Abstractions/tree/v2.0.4
[2.0.3]: https://github.com/Esolang-NET/Abstractions/tree/v2.0.3
[2.0.2]: https://github.com/Esolang-NET/Abstractions/tree/v2.0.2
[2.0.1]: https://github.com/Esolang-NET/Abstractions/tree/v2.0.1
[2.0.0]: https://github.com/Esolang-NET/Abstractions/tree/v2.0.0
[1.0.0]: https://github.com/Esolang-NET/Abstractions/tree/v1.0.0
