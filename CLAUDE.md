# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Windows Imaging Component (WIC) codecs, decoders and encoders, written in C# on the managed imaging library
`Meziantou.Framework.Imaging` and compiled with .NET native AOT into one in-process COM server, `WicCodecsSharp.dll`,
per architecture (x86, x64, ARM64). Windows only. `README.md` is the full reference (formats, encoder options,
identifiers, build, benchmarks); read the section you are changing before you change the code behind it.

## Commands

PowerShell 7, .NET 11 SDK (`global.json`). Native AOT publishing needs the MSVC build tools (and the ARM64 components
for `win-arm64`).

```powershell
# Build everything (codec, tests, benchmarks, generator). Warnings are errors; this is the lint step.
dotnet build src/WicCodecsSharp.slnx -c Release

# All tests (TUnit on Microsoft.Testing.Platform: the test project is an executable)
dotnet run --project src/WicCodecsSharp.Tests

# One test class, or one test
dotnet run --project src/WicCodecsSharp.Tests -- --treenode-filter "/*/*/EncoderTests/*"
dotnet run --project src/WicCodecsSharp.Tests -- --treenode-filter "/*/*/FormatRegistryTests/Identifiers_are_unique"

# Publish one native DLL, then run the same tests against it
dotnet publish src/WicCodecsSharp/WicCodecsSharp.csproj -c Release -r win-x64 -o artifacts/dll
$env:WICCODECSSHARP_NATIVE_DLL = "$PWD\artifacts\dll\WicCodecsSharp.dll"; dotnet run --project src/WicCodecsSharp.Tests

# The flavor without HEIC (any build, publish or test command takes the property)
dotnet build src/WicCodecsSharp.slnx -c Release -p:NoHeicSupport=true

# DLLs of every build the x64 installer carries (x64, x64 for AVX2, x86) plus the loader, no installer
./build.ps1 -Architecture x64 -SkipInstaller
./src/WicCodecsSharp.Loader/test-loader.ps1 -Loader artifacts/heic/bin/x64-loader/WicCodecsSharp.dll

# README: rewrite the generated sections, or fail when they are out of date (CI runs the check)
dotnet run --project src/WicCodecsSharp.RegGen -- readme README.md
dotnet run --project src/WicCodecsSharp.RegGen -c Release -- check README.md

# Benchmarks (BenchmarkDotNet); narrow them with the variables below
dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter *DecodeBenchmarks* --job short
```

- Building an installer (`build.ps1` without `-SkipInstaller`) requires accepting the licence of WiX Toolset 7
  (`-AcceptWixEula`). That is the decision of the person who builds: never pass the switch unless they said so.
- The tests need no registration and no elevation: `Infrastructure/CodecHost.cs` asks the class factory of the codec
  for objects directly, from the managed build by default or from the DLL named by `WICCODECSSHARP_NATIVE_DLL`.
  `LoaderTests` only do something when that variable names a loader (`bin/x64-loader`).
- Benchmark variables: `WICCODECSSHARP_BENCH_FORMATS` (`Png;Jpeg`), `WICCODECSSHARP_BENCH_SIZES` (`256;1024`),
  `WICCODECSSHARP_BENCH_WAYS` (`Default`, `Lossless`, `Lossy`), `WICCODECSSHARP_BENCH_AFFINITY` (hex mask),
  `WICCODECSSHARP_NATIVE_DLL`, `WICCODECSSHARP_THREADS`. Results land in `BenchmarkDotNet.Artifacts/` (ignored).
- `artifacts/` and `temp/` are ignored by git.

## Architecture

### The format table drives everything

`src/WicCodecsSharp/Formats/FormatRegistry.cs` holds one `FormatDescriptor` per format: key, GUIDs, signature patterns,
pixel capabilities, how it is decoded (`DecodeModel`) and encoded (`EncodeModel`), its encoder factory. Everything else
derives from it:

- the COM classes: `Exports.DllGetClassObject` → `FormatRegistry.TryFindClass` → `ClassFactory` → `WicDecoder` or
  `WicEncoder` for that format;
- the registry content: `Registration/RegistrationModel.cs`, used by `Registrar` (`regsvr32`) and by
  `WicCodecsSharp.RegGen`, which writes the WiX source of the installer from it (`wxs`);
- the README sections between `<!-- generated:formats|options|identifiers -->` marks (`RegGen readme`). Never edit
  those by hand; after a change of the table or of an encoder option, regenerate them.

GUIDs follow `5749KKFF-7C1E-4B5A-9D3F-5743A9C0D5E1` (`KK` kind, `FF` the `ImageFormat` value); they are public
identifiers and must not change.

### COM layer (`Interop/`)

The COM interfaces are source generated (`[GeneratedComInterface]` in `ComInterfaces.cs`); there is no reflection and
no runtime code generation anywhere. A class exposed to COM implements `IComExposedObject` and lists its interfaces;
`ComRuntime` builds its virtual method tables and replaces `IUnknown::Release` with a hook, so an object learns of its
final release and frees native memory and the stream of the host at once instead of waiting for the garbage collector.
An exception that leaves a COM method becomes an HRESULT in `WicExceptionMarshaller`/`ErrorMapper`, which also logs it
through `Diagnostics/CodecEventSource.cs` (ETW called directly: `EventSource` does not exist in a native AOT library).

The stream of the host is wrapped in `BufferedComStream` (native buffer, own position, seeks before every access).

### Decoding and encoding

- **Decoding.** `WicDecoder.Initialize` reads the header only. `DecoderCore` is the state shared by a decoder and its
  frames, reference counted because COM callers release them in any order. `FrameSource` hides how the library reads a
  format (`SequentialFrameSource`, `CollectionFrameSource`, `WholeImageFrameSource`, by `DecodeModel`).
  `WicFrameDecode` decodes on the first `CopyPixels`: straight into the buffer of the caller when the whole frame is
  asked for, otherwise into native memory it keeps until released.
- **Encoding.** `WicEncoder` → `WicFrameEncode` → `EncodeSession`, which writes frames as early as the `EncodeModel`
  allows. A frame handed over in one `WritePixels` call is encoded from the memory of the caller without a copy.
  Encoder options are declared in `Formats/EncoderOptions.cs` (the `IPropertyBag2` of a frame) and turned into library
  encoders in `Formats/EncoderFactories.cs`.
- **Pixels.** `Formats/PixelFormatMap.cs` maps the pixel formats of the library to WIC pixel format GUIDs with the same
  memory layout, so pixels cross the COM boundary without conversion. Frames live in native memory
  (`Imaging/FramePixels.cs`), outside the garbage-collected heap.
- **Threads.** `Imaging/CodecSettings.cs` reads the thread count once per process (environment variable
  `WICCODECSSHARP_THREADS`, then registry); `Imaging/CodecConfiguration.cs` is the library configuration all codec
  objects share.

### Native AOT constraints

- Code that works under the JIT can fail after trimming: run the tests against a published native DLL, not only the
  managed build, for any change in the codec project.
- Stack traces carry no method names (`StackTraceSupport=false`) and there is no `EventSource`, no culture data.
- The codec project documents every member (`GenerateDocumentationFile` with warnings as errors): a missing XML
  comment breaks the build there. Tests and benchmarks are exempt.

### Build flavors and the native pieces around the DLL

- **Without HEIC** (`-p:NoHeicSupport=true` or the symbol `NO_HEIC_SUPPORT`). Three places must agree: the `#if` in
  `FormatRegistry.cs`, the decoder list in `src/Directory.Build.props`, and `NoHeic.Substitutions.xml` (removes the
  HEVC encoder). A publish of this flavor fails if the map file of the compiler still names HEVC code.
- **x64 loader** (`src/WicCodecsSharp.Loader`, C without a runtime library). Native AOT fixes the instruction set at
  compile time, so x64 ships two codec builds; the registered DLL is the loader, which checks the processor and
  loads `WicCodecsSharp_x64_avx2.dll` or `WicCodecsSharp_x64.dll`. Only the AVX2 build is optimized with the profile
  `src/WicCodecsSharp/Profile/WicCodecsSharp.mibc`; `Profile/record-profile.ps1` records it from the benchmarks.
- **ARM64X forwarder** (`src/WicCodecsSharp.Forwarder`): one registration on ARM64 serves ARM64 and emulated x64
  applications.
- **Installer** (`src/WicCodecsSharp.Installer`, WiX 7): one feature per format from the generated `Formats.g.wxs`.
- **Version**: `VersionPrefix` in `src/Directory.Build.props` is the default; `build.ps1 -Version` overrides it, and
  the codecs register the version they were built with. `release.yml` builds the six installers for a tag
  `v<version>`; `ci.yml` builds and tests x64, x86 and ARM64 in both flavors, JIT and native.

## Conventions

- Performance is a goal of the project. A change on a decode or encode path is measured with the benchmarks before
  and after, natively where it matters; the README explains how the published numbers were taken (one logical
  processor per core for codecs that work on several threads).
- The benchmark tables and the prose around them in the README are maintained by hand from measured runs. Do not
  change a number without a run behind it, and keep statements that quote numbers in step with the tables.
- Commit messages: an imperative subject, then a body that explains what was wrong or missing and what the change
  does. One commit per feature. No attribution or co-author trailers.
