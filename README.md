# FFmpeg (.NET Wrapper)

[![NuGet](https://img.shields.io/nuget/v/FFmpegDotNet.svg)](https://www.nuget.org/packages/FFmpegDotNet/)
[![License](https://img.shields.io/badge/license-LGPL--2.1-blue.svg)](LICENSE)

A **.NET wrapper library for FFmpeg**, built on top of [FFmpeg.AutoGen](https://github.com/Pascal-Krenckel/FFmpeg.AutoGen).
It provides a managed, object-oriented interface to FFmpeg's C API, making it easier and safer to use FFmpeg from .NET applications, without giving up direct access to the underlying API when you need it.

📚 **[API Documentation](https://pascal-krenckel.github.io/FFmpeg/api/FFmpeg.html)**
🧪 **[Sample Projects](https://github.com/Pascal-Krenckel/FFmpeg.Examples)**

---

## Table of Contents

- [Overview](#overview)
- [Getting Started](#getting-started)
  - [Prerequisites](#prerequisites)
  - [Supported FFmpeg Versions](#supported-ffmpeg-versions)
  - [Installation](#installation)
  - [Loading FFmpeg Libraries](#loading-ffmpeg-libraries)
- [Quick Start](#quick-start)
- [Important Classes](#important-classes)
  - [Core Low-Level Wrappers](#core-low-level-wrappers)
  - [High-Level Abstractions](#high-level-abstractions)
- [Examples](#examples)
- [Contributing](#contributing)
- [License](#license)

---

## Overview

[FFmpeg](https://ffmpeg.org/) is a powerful open-source multimedia framework for handling video, audio, and streams.
[FFmpeg.AutoGen](https://github.com/Pascal-Krenckel/FFmpeg.AutoGen) exposes FFmpeg's native C API to .NET, but using it directly means working with raw pointers and unsafe memory operations.

**FFmpeg (.NET Wrapper)** builds a **high-level, managed abstraction** on top of FFmpeg.AutoGen, so you can access FFmpeg's encoding, decoding, transcoding, and streaming capabilities safely from C#, with automatic resource cleanup and idiomatic .NET types.

---

## Getting Started

### Prerequisites

- A [.NET Standard 2.1](https://learn.microsoft.com/en-us/dotnet/standard/net-standard)–compatible runtime (.NET Core 3.1+, .NET 5+, .NET 6+, Mono, etc.)
- [FFmpeg binaries](https://ffmpeg.org/download.html) available on your system path (or bundled via NuGet — see [Installation](#installation))

### Supported FFmpeg Versions

FFmpeg 9.0+ ("Lei")

| Library | Version |
|---------|---------|
| avcodec | 63 |
| avdevice | 63 |
| avfilter | 12 |
| avformat | 63 |
| avutil | 61 |
| swresample | 7 |
| swscale | 10 |

## Installation

The native FFmpeg libraries come as separate NuGet packages, built automatically from the latest [BtbN FFmpeg builds](https://github.com/BtbN/FFmpeg-Builds/releases).

| Package | Contents |
|---|---|
| `FFmpegDotNet.bin.lgpl` | LGPL builds for all platforms (recommended) |
| `FFmpegDotNet.bin.gpl` | GPL builds for all platforms |
| `FFmpegDotNet.bin.{lgpl\|gpl}.win64` | Windows x64 only |
| `FFmpegDotNet.bin.{lgpl\|gpl}.linux64` | Linux x64 only |
| `FFmpegDotNet.bin.{lgpl\|gpl}.winarm64` | Windows ARM64 only |
| `FFmpegDotNet.bin.{lgpl\|gpl}.linuxarm64` | Linux ARM64 only |

    dotnet add package FFmpegDotNet.bin.lgpl

The libraries are copied to `ffmpeg/{os}-{arch}/` in your output folder, where the loader finds them automatically. Pick the package version that matches the FFmpeg version this library supports (for example 8.1.x).

> **Note:** `FFmpegDotNet.bin.winx64` is deprecated. Use `FFmpegDotNet.bin.lgpl` or `FFmpegDotNet.bin.lgpl.win64` instead.

**Licensing:** the LGPL packages are LGPL v3 and the GPL packages are GPL v3. Using a GPL package puts your application under the GPL.

### Loading FFmpeg Libraries

The `FFmpeg` namespace includes a static helper class, `FFmpegLoader`, responsible for locating and initializing the native FFmpeg libraries before use. If `Initialize()` is not called manually, the library automatically attempts to locate the FFmpeg binaries using the default search order below.

**Default search order:**

1. Current directory (`./`)
2. `./ffmpeg/`
3. Platform-specific subdirectories (e.g. `./ffmpeg/win-x64`, `./ffmpeg/linux-arm64`)
4. The system `PATH` environment variable

If no suitable library is found, initialization fails and FFmpeg functions become unavailable. You can also point `Initialize()` at a specific directory if your binaries live somewhere non-standard:

```csharp
FFmpegLoader.Initialize(@"C:\tools\ffmpeg\bin");
```

---

## Quick Start

A minimal example using the high-level API to remux a file (copy streams into a new container without re-encoding):

```csharp
using FFmpeg;
using FFmpeg.Formats;
using FFmpeg.Utils;

FFmpegLoader.Initialize();

using MediaSource src = MediaSource.Open("input.mp4");
using MediaSink dst = MediaSink.Create("output.mkv")!;

// Copy all streams as-is (no decoding/encoding involved).
foreach (var stream in src.Streams)
    dst.AddStream(stream);

using AVPacket packet = AVPacket.Allocate();
AVResult32 result;
while (!(result = src.ReadPacket(packet)).IsError)
{
    dst.WritePacket(packet).ThrowIfError();
}
if (result != AVResult32.EndOfFile)
    result.ThrowIfError();

dst.WriteTrailer().ThrowIfError();
```

### Transcoding

`Transcoder` drives the whole decode → filter → encode → mux loop, like the `ffmpeg` command line tool with `-vf`/`-af` filters:

```csharp
using FFmpeg;
using FFmpeg.Codecs;
using FFmpeg.Utils;

FFmpegLoader.Initialize();

using Transcoder transcoder = Transcoder.Create("input.mkv", "output.mp4");
transcoder.CopyStream(transcoder.FindBestInputStream(MediaType.Audio));        // -c:a copy
transcoder.TranscodeStream(transcoder.FindBestInputStream(MediaType.Video),    // -c:v mpeg4 -vf scale=1280:-2 -b:v 4M
    CodecID.MPEG4,
    filter: "scale=1280:-2",
    configure: encoder => encoder.BitRate = 4_000_000);
transcoder.Start = TimeSpan.FromSeconds(10);                                   // -ss 10 (before -i)
transcoder.Duration = TimeSpan.FromMinutes(1);                                 // -t 60
transcoder.ProgressChanged += (_, progress) => Console.WriteLine(progress);
await transcoder.RunAsync();
```

A filter can be a description string, a factory that is called with a `FilterGraphContext` (input stream and current frame format) whenever the graph is built — e.g. `ctx => $"scale={ctx.Width / 2}:-2"`, or one returning a `FilterGraph` object — or a `FilterGraph` object itself. Prefer strings or factories: a configured graph cannot be reset, so when the input format changes mid-stream the graph is built again, and a graph object can then only be recreated with `FilterGraph.Copy()`, which keeps just the filters' options. Encoder properties you don't set (size, pixel/sample format, sample rate, channel layout, time base) are taken from the filtered frames; the ones you set are enforced by the filter graph. Re-encoded streams are trimmed frame-exactly, copied streams start at the keyframe before `Start`, as with `ffmpeg`. For a frame-level pipeline of your own, see the [Filters example](https://github.com/Pascal-Krenckel/FFmpeg.Examples), which uses `CodecContext`, `FilterGraph` and `MediaSink` directly.

For finer control over decoding, filtering, or encoding, see the [high-level abstractions](#high-level-abstractions) below or browse the [example projects](https://github.com/Pascal-Krenckel/FFmpeg.Examples).

---

## Important Classes

The `FFmpeg` namespace provides managed wrapper classes around FFmpeg's core C structs and APIs. These classes simplify interacting with FFmpeg by handling resource management, initialization, and data conversion automatically.

### Core Low-Level Wrappers

These classes map directly to FFmpeg's internal structures and are typically used when building advanced or custom media pipelines.

| Class | Description |
|-------|-------------|
| `FFmpeg.Formats.FormatContext` | Wraps `AVFormatContext`. Handles input/output container formats, stream information, and demuxing/muxing. |
| `FFmpeg.Codecs.CodecContext` | Wraps `AVCodecContext`. Manages codecs for encoding and decoding audio/video streams. |
| `FFmpeg.Utils.AVPacket` | Wraps `AVPacket`. Represents encoded data (compressed frames or packets). |
| `FFmpeg.Utils.AVFrame` | Wraps `AVFrame`. Represents decoded, uncompressed media frames in memory. |
| `FFmpeg.Filters.FilterGraph` | Wraps `AVFilterGraph`. Provides access to FFmpeg's filter system (resizing, color correction, etc.). |
| `FFmpeg.Images.SwsContext` | Wraps `SwsContext`. Handles image scaling and pixel format conversion via libswscale. |
| `FFmpeg.Audio.SwrContext` | Wraps `SwrContext`. Handles audio resampling, format conversion, and channel layout adjustments via libswresample. |

> **Note:** These classes closely follow FFmpeg's internal lifecycle patterns and implement `IDisposable`. Always dispose them (or wrap them in a `using` statement) when no longer needed to avoid leaking native resources.

### High-Level Abstractions

If your goal is simply to read, decode, encode, or transcode media, use these instead of managing `FormatContext` and `CodecContext` directly.

| Class | Description |
|-------|-------------|
| `MediaSource` | Simplifies reading and decoding frames from a file or stream. Handles demuxing and decoding internally. |
| `MediaSink` | Simplifies encoding and writing frames to a file or stream. Handles muxing and encoding internally. |
| `Transcoder` | Reads from a `MediaSource` and writes to a `MediaSink`, copying, re-encoding or filtering each stream (simple filter graphs as with `ffmpeg -vf`/`-af`), with exact `Start`/`Duration` trimming, progress events and preview frames. See [Transcoding](#transcoding). |

These abstractions are ideal for typical scenarios such as:

- Extracting frames from a video
- Re-encoding media to a different format
- Streaming or piping decoded frames to other components

---

## Examples

Complete sample applications are available in the [**FFmpeg.Examples**](https://github.com/Pascal-Krenckel/FFmpeg.Examples) repository, ranging from low-level API usage to the higher-level abstractions provided by FFmpegDotNet. Each project is intentionally small and focused, demonstrating a single feature or workflow:

- Opening media files with `DemuxerContext`
- Decoding audio and video streams
- Reading and writing media containers
- Audio resampling with `SwrContext`
- Image scaling and pixel format conversion with `SwsContext`
- Using `MediaSource` for simplified decoding
- Encoding
- Filters
- A simple video player

---

## Contributing

Contributions, bug reports, and feature requests are welcome. Please open an issue or pull request on GitHub.

## License

This project is licensed under the [LGPL-2.1 License](LICENSE). FFmpeg itself is licensed separately under the LGPL/GPL — see the [FFmpeg legal page](https://ffmpeg.org/legal.html) for details on which license applies to your build.
