# WIC Codecs Sharp

Windows Imaging Component (WIC) codecs, decoders and encoders, for image formats Windows does not read or write
itself: AVIF, HEIC, JPEG XL, JPEG 2000, WebP, QOI, OpenEXR, Radiance HDR, PSD, DNG, TGA, Netpbm, DPX, Cineon, KTX 2.0,
animated cursors and more. Once a format is registered, applications that use WIC to read and write images can open
and save it, and Explorer shows thumbnails of the files.

The codecs are written in C# on [Meziantou.Framework.Imaging](https://www.nuget.org/packages/Meziantou.Framework.Imaging),
a managed imaging library, and compiled with .NET native AOT into one self-contained `WicCodecsSharp.dll` per processor
architecture (x86, x64, ARM64). The DLL needs no .NET runtime on the machine. COM interop is source generated; there
is no reflection and no runtime code generation. On x64 the codec comes in two builds, one of them for
[processors with AVX2](#processors-with-avx2), and each machine gets the build for its processor. Large images are
decoded and encoded on several processor cores; [how many is a setting](#threads).

- [Formats](#formats)
- [Install](#install)
- [Use](#use)
- [Encoder options](#encoder-options)
- [Identifiers](#identifiers)
- [Build](#build)
- [Test and benchmark](#test-and-benchmark)
- [Memory and limits](#memory-and-limits)
- [Logging](#logging)
- [When Windows has a codec too](#when-windows-has-a-codec-too)
- [Limitations](#limitations)

## Formats

Every format has a decoder and an encoder. "Key" is the name used to select a format in the installer
(`Format<Key>`) and in `WICCODECSSHARP_FORMATS`.

<!-- generated:formats -->

| Format | Key | Extensions | Frames | Decodes to | Encodes from | Installed by default |
|---|---|---|---|---|---|---|
| PNG | `Png` | `.png` `.apng` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | no (Windows has a codec) |
| GIF | `Gif` | `.gif` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray | no (Windows has a codec) |
| JPEG | `Jpeg` | `.jpg` `.jpeg` | one | 24bppRGB, 8bppGray, 48bppRGB, 16bppGray, 32bppCMYK, 64bppCMYK (scaled decode) | 24bppRGB, 8bppGray, 32bppCMYK | no (Windows has a codec) |
| WebP | `WebP` | `.webp` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray | yes |
| QOI | `Qoi` | `.qoi` | one | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB | yes |
| BMP | `Bmp` | `.bmp` `.dib` | one | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray | no (Windows has a codec) |
| TGA | `Tga` | `.tga` `.icb` `.vda` `.vst` | one | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray | yes |
| Netpbm | `Pnm` | `.pnm` `.pbm` `.pgm` `.ppm` `.pam` | pages (decode) | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | yes |
| TIFF | `Tiff` | `.tiff` `.tif` | pages | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat, 32bppCMYK, 64bppCMYK | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat, 32bppCMYK, 64bppCMYK | no (Windows has a codec) |
| ICO | `Ico` | `.ico` | sizes | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB | no (Windows has a codec) |
| CUR | `Cur` | `.cur` | sizes | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB | no (Windows has a codec) |
| ANI | `Ani` | `.ani` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB | 32bppBGRA, 32bppRGBA, 24bppRGB | yes |
| AVIF | `Avif` | `.avif` `.avifs` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | yes |
| JPEG XL | `JpegXl` | `.jxl` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat (scaled decode) | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | yes |
| HEIC | `Heic` | `.heic` `.heif` `.heics` `.heifs` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | yes |
| JPEG 2000 | `Jpeg2000` | `.jp2` `.j2k` `.j2c` `.jpc` `.jpx` `.jpf` `.jph` `.jhc` | one | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray (scaled decode) | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | yes |
| OpenEXR | `OpenExr` | `.exr` | one | 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | yes |
| Radiance HDR | `Radiance` | `.hdr` `.pic` | one | 128bppRGBAFloat, 64bppRGBAHalf | 128bppRGBAFloat, 64bppRGBAHalf | yes |
| PSD | `Psd` | `.psd` `.psb` | one | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat, 32bppCMYK, 64bppCMYK | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat, 32bppCMYK, 64bppCMYK | yes |
| DNG | `Dng` | `.dng` | one | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | 24bppRGB, 8bppGray, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | yes |
| DDS | `Dds` | `.dds` | surfaces | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | no (Windows has a codec) |
| DPX | `Dpx` | `.dpx` | one | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | yes |
| Cineon | `Cineon` | `.cin` | one | 24bppRGB, 8bppGray, 48bppRGB, 16bppGray | 24bppRGB, 8bppGray, 48bppRGB, 16bppGray | yes |
| KTX 2.0 | `Ktx2` | `.ktx2` | surfaces | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | yes |

<!-- /generated:formats -->

Notes:

- **Frames.** *animation*: the frames of an animation, composited, with `FrameDuration` per frame when encoding.
  *pages*, *sizes*, *surfaces*: independent images in one file (TIFF pages, the sizes of an icon, the surfaces and
  mip levels of a texture).
- **Decodes to** lists the WIC pixel formats a decoder can hand out without a format converter. The frame reports the
  format closest to what the file stores; 8-bit images with alpha are `32bppBGRA`.
- **Scaled decode**: these decoders implement `IWICBitmapSourceTransform` and decode straight to a smaller size, which
  is what makes thumbnails of very large files cheap: JPEG at a half, a quarter and an eighth of the size, JPEG 2000
  at every power of two its wavelet levels give, and JPEG XL at an eighth, for the lossy still images without
  transparency that photos are (any other JPEG XL file comes out whole).
- **Thumbnails**: every frame gives a thumbnail (`IWICBitmapFrameDecode::GetThumbnail`) of at most 256 pixels, decoded
  at a reduced size where the format allows. A file of another format is decoded whole, on
  [several threads](#threads) where its format divides the work, and reduced by WIC.
  [How long that takes](#thumbnails).
- Formats Windows has a codec for (PNG, JPEG, GIF, BMP, TIFF, ICO, CUR, DDS) are implemented too, but are not
  registered unless you ask for them: once registered, the codec of this project replaces the one of Windows for that
  format. See [When Windows has a codec too](#when-windows-has-a-codec-too).
- The flavor **without HEIC** has no HEIC codec at all: neither the HEVC decoder nor the HEVC encoder is in the binary.
  What remains is the code of the imaging library that recognizes a HEIC file and reads its headers.

## Install

### Installer

Download the MSI for your system from the [releases](https://github.com/fedarovich/wic-codecs-sharp/releases):

| Package | For | Contains |
|---|---|---|
| `WicCodecsSharp-<version>-x64.msi` | 64-bit Windows on Intel/AMD | x64 codec in two builds with their [loader](#processors-with-avx2), x86 codec |
| `WicCodecsSharp-<version>-arm64.msi` | Windows on ARM | ARM64, x64 and x86 codecs |
| `WicCodecsSharp-<version>-x86.msi` | 32-bit Windows | x86 codec |
| `WicCodecsSharp-NoHeic-<version>-<arch>.msi` | the same, without HEIC | |

The installer asks two things:

1. **Who the codecs are installed for**: only you (no administrator rights needed; files go to
   `%LocalAppData%\Apps\WIC Codecs Sharp`, registration to `HKEY_CURRENT_USER`) or everyone on the machine
   (`Program Files`, `HKEY_LOCAL_MACHINE`).
2. **Which formats to register**: one entry per format in the feature tree. The formats Windows has no codec for
   are selected; the others can be added.

Run the installer again (or *Change* in *Installed apps*) to add or remove formats later. The flavor with HEIC and the
flavor without replace each other, and a newer version replaces an older one.

Without user interface:

```powershell
msiexec /i WicCodecsSharp-27.1.100-x64.msi /qn
```

installs the default formats for the current user. `ALLUSERS=1` installs for all users (from an elevated prompt), and
`ADDLOCAL` selects formats, by feature name: `Codecs` (the DLLs, always needed) and `Format<Key>` per format.

```powershell
msiexec /i WicCodecsSharp-27.1.100-x64.msi /qn ALLUSERS=1 ADDLOCAL=Codecs,FormatJpegXl,FormatAvif,FormatWebP
```

```powershell
msiexec /i WicCodecsSharp-27.1.100-x64.msi /qn ADDLOCAL=ALL
```

Things to know:

- A process that runs elevated ("as administrator") does not see COM classes registered for one user. Install for all
  users if such applications must see the codecs.
- An installation for one user and an installation for all users are independent; neither upgrades or removes the
  other.
- Explorer thumbnails are registered per file extension, and only for an extension nothing else provides thumbnails
  for. The installer never changes a thumbnail handler that belongs to Windows or to another application, and removes
  only what it wrote.
- Applications load codecs when they start: restart them after installing. Explorer caches thumbnails; files it has
  already shown without a thumbnail may keep their icon until the thumbnail cache is cleared (*Disk Cleanup*).

### Without the installer

The DLL registers itself:

```powershell
regsvr32 WicCodecsSharp.dll
```

From an elevated prompt this registers for all users, otherwise for the current user. The formats Windows has no
codec for are registered; the environment variable `WICCODECSSHARP_FORMATS` chooses others, as a list of keys or `all`:

```powershell
$env:WICCODECSSHARP_FORMATS = 'Qoi;JpegXl;Avif'; regsvr32 WicCodecsSharp.dll
```

```powershell
regsvr32 /u WicCodecsSharp.dll
```

`regsvr32 /u` removes the registration of every format, for the user and (when elevated) for the machine. Use the
`regsvr32.exe` of the architecture of the DLL (`%WinDir%\SysWOW64\regsvr32.exe` for the x86 DLL on 64-bit Windows), and
register each architecture you need: 64-bit and 32-bit applications have separate registrations.

For x64, [`build.ps1`](#build) writes the three files of the next section to `artifacts/<flavor>/bin/x64-loader`.
Copy them together and register `WicCodecsSharp.dll`, the loader: the registration then names the loader, whichever
build it loaded. A single published DLL registers itself in the same way and needs no loader.

### Processors with AVX2

Native AOT chooses the instructions of a processor when a DLL is compiled, where the JIT compiler chooses them on the
machine it runs on. A DLL for every x64 processor leaves the AVX2 code of the imaging library unused; a DLL compiled
for AVX2 ends the process that loads it on a processor without. The x64 installer therefore installs three files:

| File | |
|---|---|
| `WicCodecsSharp.dll` | The loader, 5 KB of C: the DLL that is registered. At the first call it looks at the processor and loads one of the other two from its own folder. |
| `WicCodecsSharp_x64_avx2.dll` | The codec for processors of the level x86-64-v3: AVX2, with AVX, BMI1, BMI2, FMA, F16C, LZCNT and MOVBE. Intel has it since Haswell (2013), AMD since Excavator (2015); Intel Pentium, Celeron and Atom processors got it years later. |
| `WicCodecsSharp_x64.dll` | The codec for every x64 processor. |

The loader takes the build for AVX2 when the processor has every one of these instructions and Windows saves the
registers they use; otherwise, and when that file is missing, it takes the other. The environment variable
`WICCODECSSHARP_NO_AVX2=1` makes it take the build for every processor, to compare the two or to rule one out.

The codec for every processor is 11.8 MB and the one for processors with AVX2 12.6 MB, each 0.6 MB less without
HEIC; the x86 and the ARM64 codec are about 11 MB.

What the build for AVX2 gains, on one thread at 1024² on the machine of the
[benchmark results](#benchmark-results): JPEG encodes in 27 percent less time and decodes in 19 percent less; BMP
and TGA decode in 19 percent less; DNG, HEIC and JPEG 2000 gain 9 to 15 percent; decoding WebP, OpenEXR and PNG
and encoding JPEG XL and WebP gain around 6, and decoding AVIF 3. Encoding PNG, TIFF, QOI, AVIF and HEIC does not
change, and decoding PSD takes 9 percent longer.

The x86 codec and the x64 codec of the ARM64 installer, which runs emulated, are built for every processor only.

### Threads

An image of 65,536 pixels or more is decoded and encoded on several threads where its format divides the work. The
pixels and the files are the same whatever the number of threads, and the stream of the application is only ever
called on the thread that called the codec.

| | Decoding | Encoding |
|---|---|---|
| JPEG | the inverse DCT, the upsampling and the color conversion; the entropy decoding stays on one thread | the color conversion, the DCT and the quantization; the entropy coding stays on one thread |
| JPEG 2000 | the code-blocks and the wavelet transform | the same |
| JPEG XL | the groups of the image | the groups |
| HEIC | the tiles and rows of blocks a file marks as independent, and the filters | the tiles of a grid, which an image larger than 512 by 512 pixels is written as (`GridTileWidth`, `GridTileHeight`) |
| AVIF | the filters after the decoding, and the tiles of a file that has several | the tiles of a frame, which has two from 524,288 pixels and up to eight (`AutoTiling`) |
| OpenEXR | the chunks | the chunks |
| TIFF | strips and tiles compressed with LZW, Deflate or CCITT | strips and tiles compressed with LZW or Deflate |
| DDS, KTX 2.0 | one thread | the blocks of the compressed textures |

Every other format, PNG, WebP, GIF, DNG and the formats that store pixels as they are among them, works on the
thread of the caller. [What the threads gain](#what-the-threads-gain).

The HEVC and the AV1 encoder only divide their work where the file is divided, so the encoders divide the file
unless an option says otherwise. The tiles of an AVIF frame are part of one image, which every AV1 decoder reads.
An HEIC grid is what cameras write: tiles of 512 by 512 pixels, each a picture of its own, which a reader puts
together. A lossy HEIC image of odd width or height cannot be a grid, because its colors are stored at half the
resolution: it is written whole, on one thread. So are the frames of an HEIC image sequence. The tiles of a grid
are compressed apart, so at a low quality their edges can show in a lossy HEIC: `GridTileWidth` and
`GridTileHeight` 0 write the image whole.
[What the tiles and the effort gain](#the-tiles-and-the-effort-of-avif-and-heic).

By default an image takes **one thread per processor core, at most 8**: the two logical processors of a core add
little to this work, the formats gain little beyond 8, and the codecs run inside other programs, which often open
several images at a time. To choose another number, set one of these; the first that holds a number decides:

| Where | |
|---|---|
| Environment variable `WICCODECSSHARP_THREADS` | For one program, or for a session. |
| Registry value `Threads` under `HKEY_CURRENT_USER\Software\WicCodecsSharp` | For the programs of one user. `REG_DWORD`, or the number as `REG_SZ`. |
| Registry value `Threads` under `HKEY_LOCAL_MACHINE\Software\WicCodecsSharp` | For the machine. The 32-bit codec reads the same value, not one under `WOW6432Node`. |

`1` keeps all work on the thread of the caller, a larger number allows that many threads (never more than the
logical processors the program may use), and `0` asks for the default. For example, four threads for every program
of the current user:

```powershell
reg add HKCU\Software\WicCodecsSharp /v Threads /t REG_DWORD /d 4
```

The setting is read when a program first creates a codec: restart the program after changing it. The installer
neither writes nor removes it. The extra threads are thread-pool threads, which end some time after the last image;
each has working memory of its own while it works (see [Memory and limits](#memory-and-limits)). The
[log](#logging) tells the number a program works with.

## Use

Nothing changes for an application: it asks WIC for a decoder for a stream or a file, and WIC finds the codec by the
signature of the file.

PowerShell, through WPF (which reads images with WIC):

```powershell
Add-Type -AssemblyName PresentationCore
$stream = [IO.File]::OpenRead('C:\images\photo.jxl')
$decoder = [Windows.Media.Imaging.BitmapDecoder]::Create($stream, 'PreservePixelFormat', 'OnLoad')
$frame = $decoder.Frames[0]
'{0} x {1}, {2}, {3} frame(s)' -f $frame.PixelWidth, $frame.PixelHeight, $frame.Format, $decoder.Frames.Count
$stream.Dispose()
```

C++: decoding needs no knowledge of the codec, encoding names the container format (see [Identifiers](#identifiers))
and may set [encoder options](#encoder-options) on the property bag of the frame.

```cpp
#include <wincodec.h>
#include <wrl/client.h>
using Microsoft::WRL::ComPtr;

// {57490305-7C1E-4B5A-9D3F-5743A9C0D5E1}: the QOI container format
static const GUID ContainerFormatQoi = { 0x57490305, 0x7C1E, 0x4B5A, { 0x9D, 0x3F, 0x57, 0x43, 0xA9, 0xC0, 0xD5, 0xE1 } };

HRESULT Convert(IWICImagingFactory* factory, PCWSTR source, PCWSTR target)
{
    // Decode: WIC picks the decoder
    ComPtr<IWICBitmapDecoder> decoder;
    ComPtr<IWICBitmapFrameDecode> frame;
    HRESULT hr = factory->CreateDecoderFromFilename(source, nullptr, GENERIC_READ, WICDecodeMetadataCacheOnDemand, &decoder);
    if (SUCCEEDED(hr)) hr = decoder->GetFrame(0, &frame);

    // Encode
    ComPtr<IWICStream> stream;
    ComPtr<IWICBitmapEncoder> encoder;
    ComPtr<IWICBitmapFrameEncode> target_frame;
    ComPtr<IPropertyBag2> options;
    if (SUCCEEDED(hr)) hr = factory->CreateStream(&stream);
    if (SUCCEEDED(hr)) hr = stream->InitializeFromFilename(target, GENERIC_WRITE);
    if (SUCCEEDED(hr)) hr = factory->CreateEncoder(ContainerFormatQoi, nullptr, &encoder);
    if (SUCCEEDED(hr)) hr = encoder->Initialize(stream.Get(), WICBitmapEncoderNoCache);
    if (SUCCEEDED(hr)) hr = encoder->CreateNewFrame(&target_frame, &options);

    // Options are set here, before Initialize: see "Encoder options" for the names and types
    if (SUCCEEDED(hr)) hr = target_frame->Initialize(options.Get());
    if (SUCCEEDED(hr)) hr = target_frame->WriteSource(frame.Get(), nullptr);   // converts the pixel format if needed
    if (SUCCEEDED(hr)) hr = target_frame->Commit();
    if (SUCCEEDED(hr)) hr = encoder->Commit();
    return hr;
}
```

What the codecs implement:

| | Interfaces | Supported |
|---|---|---|
| Decoder | `IWICBitmapDecoder`, `IWICBitmapFrameDecode`, `IWICBitmapSourceTransform`, `IWICMetadataBlockReader` | frames, size, resolution, pixels in any offered pixel format, scaled decode (JPEG, JPEG 2000, JPEG XL), ICC profiles (`GetColorContexts`), EXIF and XMP (`GetMetadataQueryReader`: `/ifd/...`, `/ifd/exif/...`, `/ifd/gps/...`, `/xmp/...`) |
| Encoder | `IWICBitmapEncoder`, `IWICBitmapFrameEncode`, `IPropertyBag2` options | `WritePixels`, `WriteSource` (with pixel format conversion), resolution, ICC profiles (`SetColorContexts`), several frames where the format has them |

All objects are free threaded (`ThreadingModel=Both`).

A frame is described before its pixels are written: `SetSize`, `SetPixelFormat`, `SetResolution` and
`SetColorContexts` answer `WINCODEC_ERR_WRONGSTATE` after the first `WritePixels` or `WriteSource`, as they do with
the encoders of Windows. An encoder may write a frame to the stream as soon as it has its pixels.

## Encoder options

The property bag `IWICBitmapEncoder::CreateNewFrame` returns holds the options below with their defaults; set values
with `IPropertyBag2::Write` before `IWICBitmapFrameEncode::Initialize`. Options that describe the whole file are
read from the first frame. Qualities follow the WIC convention: a `VT_R4` from 0 to 1.

<!-- generated:options -->

#### PNG

| Option | Type | Default | Description |
|---|---|---|---|
| `InterlaceOption` | `VT_BOOL` | false | Adam7 interlacing. |
| `FilterOption` | `VT_UI1` | 0 | Row filter (0 = chosen by the encoder, 1 = None, 2 = Sub, 3 = Up, 4 = Average, 5 = Paeth, 6 = Adaptive). |
| `AnimationMode` | `VT_UI1` | 0 | Static PNG or animated PNG. (0 = Auto, 1 = Static, 2 = Animated) |
| `PixelLayout` | `VT_UI1` | 0 | Layout of the stored pixels. (0 = Auto, 1 = Indexed, 2 = Narrowest) |
| `AllowColorReduction` | `VT_BOOL` | false | Allows colors to be reduced to a palette. |
| `QuantizationMaxColors` | `VT_I4` | 256 | Largest palette of a color reduction. |
| `QuantizationDithering` | `VT_UI1` | 0 | Dithering of a color reduction. (0 = None, 1 = FloydSteinberg, 2 = Atkinson, 3 = Burkes, 4 = JarvisJudiceNinke, 5 = Sierra, 6 = SierraTwoRow, 7 = SierraLite, 8 = Stucki, 9 = Bayer2x2, 10 = Bayer4x4, 11 = Bayer8x8) |
| `QuantizationDitherStrength` | `VT_R4` | 1 | Strength of the dithering, 0 to 1. |
| `Effort` | `VT_I4` | 5 | Compression effort: higher is slower and smaller. |
| `WriteUnsafeToCopyChunks` | `VT_BOOL` | false | Writes the unknown chunks that are unsafe to copy. |
| `OptimizeFrames` | `VT_BOOL` | false | Stores the regions of an animation that change. |
| `DurationRounding` | `VT_UI1` | 0 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `TotalPlays` | `VT_UI4` | 0 | Number of times an animation plays, read from the first frame; 0 = forever. |

#### GIF

| Option | Type | Default | Description |
|---|---|---|---|
| `InterlaceOption` | `VT_BOOL` | false | Interlaced rows. |
| `AlphaMode` | `VT_UI1` | 0 | How partial transparency is stored. (0 = Threshold, 1 = Flatten) |
| `AlphaThreshold` | `VT_UI1` | 128 | Alpha below which a pixel is transparent. |
| `BackgroundColor` | `VT_UI4` | 0 | Color behind flattened transparency. 0xAARRGGBB; alpha 0 = none. |
| `QuantizationMaxColors` | `VT_I4` | 256 | Largest palette of a color reduction. |
| `QuantizationDithering` | `VT_UI1` | 0 | Dithering of a color reduction. (0 = None, 1 = FloydSteinberg, 2 = Atkinson, 3 = Burkes, 4 = JarvisJudiceNinke, 5 = Sierra, 6 = SierraTwoRow, 7 = SierraLite, 8 = Stucki, 9 = Bayer2x2, 10 = Bayer4x4, 11 = Bayer8x8) |
| `QuantizationDitherStrength` | `VT_R4` | 1 | Strength of the dithering, 0 to 1. |
| `LossyTolerance` | `VT_I4` | 0 | Color error accepted for a smaller file; 0 = lossless. |
| `OptimizeFrames` | `VT_BOOL` | false | Stores the regions of an animation that change. |
| `DurationRounding` | `VT_UI1` | 1 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `TotalPlays` | `VT_UI4` | 0 | Number of times an animation plays, read from the first frame; 0 = forever. |

#### JPEG

| Option | Type | Default | Description |
|---|---|---|---|
| `ImageQuality` | `VT_R4` | 0.9 | Quality of lossy compression. From 0 to 1. |
| `JpegYCrCbSubsampling` | `VT_UI1` | 0 | Chroma subsampling (0 = chosen by the encoder, 1 = 4:2:0, 2 = 4:2:2, 3 = 4:4:4). |
| `Process` | `VT_UI1` | 0 | Coding process. (0 = Baseline, 1 = Progressive, 2 = Lossless) |
| `OptimizeHuffmanTables` | `VT_BOOL` | true | Computes Huffman tables for the image. |
| `RestartInterval` | `VT_I4` | 0 | MCUs between restart markers; 0 = none. |
| `BackgroundColor` | `VT_UI4` | 0 | Color behind flattened transparency. 0xAARRGGBB; alpha 0 = none. |
| `EntropyCoding` | `VT_UI1` | 0 | Entropy coder. (0 = Huffman, 1 = Arithmetic) |
| `BitDepth` | `VT_I4` | 0 | Sample precision. 0 = automatic. |
| `LosslessPredictor` | `VT_I4` | 1 | Predictor of the lossless process. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### WebP

| Option | Type | Default | Description |
|---|---|---|---|
| `Lossless` | `VT_BOOL` | true | Lossless compression. |
| `ImageQuality` | `VT_R4` | 0.75 | Quality of lossy compression. From 0 to 1. |
| `AlphaQuality` | `VT_I4` | 100 | Quality of the alpha plane of a lossy image, 0 to 100. |
| `NearLossless` | `VT_I4` | 100 | Near-lossless preprocessing, 0 to 100; 100 = off. |
| `Effort` | `VT_I4` | 5 | Compression effort: higher is slower and smaller. |
| `ClearTransparentColors` | `VT_BOOL` | false | Clears the color of fully transparent pixels. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `DitherBitDepthReduction` | `VT_BOOL` | false | Dithers a bit depth reduction. |
| `SharpYuv` | `VT_BOOL` | false | Sharp Y'CbCr conversion. |
| `OptimizeFrames` | `VT_BOOL` | false | Stores the regions of an animation that change. |
| `DurationRounding` | `VT_UI1` | 1 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `TotalPlays` | `VT_UI4` | 0 | Number of times an animation plays, read from the first frame; 0 = forever. |

#### QOI

| Option | Type | Default | Description |
|---|---|---|---|
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### BMP

| Option | Type | Default | Description |
|---|---|---|---|
| `PixelLayout` | `VT_UI1` | 0 | Layout of the stored pixels. (0 = Auto, 1 = Bgr24, 2 = Bgra32, 3 = Indexed1, 4 = Indexed4, 5 = Indexed8, 6 = Bgr565, 7 = Bgr555) |
| `Compression` | `VT_UI1` | 0 | Compression of indexed pixels. (0 = None, 1 = RunLength) |
| `RowOrder` | `VT_UI1` | 0 | Order of the rows. (0 = BottomUp, 1 = TopDown) |
| `BackgroundColor` | `VT_UI4` | 0 | Color behind flattened transparency. 0xAARRGGBB; alpha 0 = none. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `AllowColorReduction` | `VT_BOOL` | false | Allows colors to be reduced to a palette. |
| `QuantizationMaxColors` | `VT_I4` | 256 | Largest palette of a color reduction. |
| `QuantizationDithering` | `VT_UI1` | 0 | Dithering of a color reduction. (0 = None, 1 = FloydSteinberg, 2 = Atkinson, 3 = Burkes, 4 = JarvisJudiceNinke, 5 = Sierra, 6 = SierraTwoRow, 7 = SierraLite, 8 = Stucki, 9 = Bayer2x2, 10 = Bayer4x4, 11 = Bayer8x8) |
| `QuantizationDitherStrength` | `VT_R4` | 1 | Strength of the dithering, 0 to 1. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### TGA

| Option | Type | Default | Description |
|---|---|---|---|
| `Compression` | `VT_UI1` | 0 | Compression. (0 = None, 1 = RunLength) |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### Netpbm

| Option | Type | Default | Description |
|---|---|---|---|
| `Encoding` | `VT_UI1` | 0 | Binary or plain text raster. (0 = Binary, 1 = Plain) |
| `PixelLayout` | `VT_UI1` | 0 | Layout of the stored pixels. (0 = Auto, 1 = Bitmap) |
| `ColorInterpretation` | `VT_UI1` | 0 | Meaning of the samples. (0 = Srgb, 1 = Bt709, 2 = Linear) |
| `BackgroundColor` | `VT_UI4` | 0 | Color behind flattened transparency. 0xAARRGGBB; alpha 0 = none. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### TIFF

| Option | Type | Default | Description |
|---|---|---|---|
| `TiffCompressionMethod` | `VT_UI1` | 0 | Compression (0 = chosen by the encoder, 1 = None, 2 = CCITT Group 3, 3 = CCITT Group 4, 4 = LZW, 5 = PackBits, 6 = Deflate, 7 = LZW with horizontal differencing, 8 = CCITT modified Huffman, 9 = JPEG). |
| `Predictor` | `VT_UI1` | 0 | Predictor of the Deflate and LZW compressions. (0 = None, 1 = HorizontalDifferencing) |
| `PixelLayout` | `VT_UI1` | 0 | Layout of the stored pixels. (0 = Auto, 1 = Bilevel, 2 = Indexed) |
| `ImageQuality` | `VT_R4` | 0.9 | Quality of the JPEG compression. From 0 to 1. |
| `JpegYCrCbSubsampling` | `VT_UI1` | 0 | Chroma subsampling (0 = chosen by the encoder, 1 = 4:2:0, 2 = 4:2:2, 3 = 4:4:4). |
| `BigTiff` | `VT_BOOL` | false | Writes a BigTIFF file (64-bit offsets). |
| `BigEndian` | `VT_BOOL` | false | Writes big-endian values. |
| `RowsPerStrip` | `VT_I4` | 0 | Rows per strip; 0 = chosen by the encoder. |
| `TileWidth` | `VT_I4` | 0 | Tile width; 0 = strips. |
| `TileHeight` | `VT_I4` | 0 | Tile height; 0 = strips. |
| `SeparatePlanes` | `VT_BOOL` | false | Stores each sample in its own plane. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### ICO

| Option | Type | Default | Description |
|---|---|---|---|
| `PayloadFormat` | `VT_UI1` | 0 | Format of the stored images. (0 = Auto, 1 = Png, 2 = Dib) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### CUR

| Option | Type | Default | Description |
|---|---|---|---|
| `PayloadFormat` | `VT_UI1` | 0 | Format of the stored images. (0 = Auto, 1 = Png, 2 = Dib) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `HotspotX` | `VT_I4` | 0 | Horizontal position of the hotspot of a cursor, in pixels from the left. |
| `HotspotY` | `VT_I4` | 0 | Vertical position of the hotspot of a cursor, in pixels from the top. |

#### ANI

| Option | Type | Default | Description |
|---|---|---|---|
| `PayloadFormat` | `VT_UI1` | 0 | Format of the stored frames. (0 = Auto, 1 = Png, 2 = Dib) |
| `DurationRounding` | `VT_UI1` | 1 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `HotspotX` | `VT_I4` | 0 | Horizontal position of the hotspot of a cursor, in pixels from the left. |
| `HotspotY` | `VT_I4` | 0 | Vertical position of the hotspot of a cursor, in pixels from the top. |

#### AVIF

| Option | Type | Default | Description |
|---|---|---|---|
| `Lossless` | `VT_BOOL` | true | Lossless compression. |
| `ImageQuality` | `VT_R4` | 0.75 | Quality of lossy compression. From 0 to 1. |
| `Effort` | `VT_I4` | -1 | Compression effort, 0 to 9: higher is slower and smaller; -1 = 5 for lossless and 4 for lossy output. |
| `ChromaSubsampling` | `VT_UI1` | 0 | Chroma subsampling. (0 = Auto, 1 = Ratio444, 2 = Ratio422, 3 = Ratio420) |
| `BitDepth` | `VT_I4` | 0 | Sample precision: 8, 10 or 12. 0 = automatic. |
| `AllowBitDepthReduction` | `VT_BOOL` | true | Allows samples to be reduced to the bit depth the format stores. |
| `ClearTransparentColors` | `VT_BOOL` | false | Clears the color of fully transparent pixels. |
| `GridTileWidth` | `VT_I4` | 0 | Width of the tiles of a grid image; 0 = none. |
| `GridTileHeight` | `VT_I4` | 0 | Height of the tiles of a grid image; 0 = none. |
| `AutoTiling` | `VT_BOOL` | true | Splits large images into AV1 tiles, which are encoded and decoded on several threads. |
| `PremultiplyAlpha` | `VT_BOOL` | false | Stores premultiplied alpha. |
| `CleanApertureX` | `VT_I4` | 0 | Left of the displayed area. |
| `CleanApertureY` | `VT_I4` | 0 | Top of the displayed area. |
| `CleanApertureWidth` | `VT_I4` | 0 | Width of the displayed area; 0 = the whole image. |
| `CleanApertureHeight` | `VT_I4` | 0 | Height of the displayed area; 0 = the whole image. |
| `KeyFrameInterval` | `VT_I4` | 0 | Frames between key frames of an image sequence. |
| `DurationRounding` | `VT_UI1` | 0 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `TotalPlays` | `VT_UI4` | 0 | Number of times an animation plays, read from the first frame; 0 = forever. |

#### JPEG XL

| Option | Type | Default | Description |
|---|---|---|---|
| `Lossless` | `VT_BOOL` | true | Lossless compression. |
| `ImageQuality` | `VT_R4` | 0.75 | Quality of lossy compression. From 0 to 1. |
| `Progressive` | `VT_BOOL` | false | Progressive output. |
| `Effort` | `VT_I4` | 5 | Compression effort: higher is slower and smaller. |
| `OptimizeFrames` | `VT_BOOL` | false | Stores the regions of an animation that change. |
| `DurationRounding` | `VT_UI1` | 1 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `TotalPlays` | `VT_UI4` | 0 | Number of times an animation plays, read from the first frame; 0 = forever. |

#### HEIC

| Option | Type | Default | Description |
|---|---|---|---|
| `Lossless` | `VT_BOOL` | true | Lossless compression. |
| `ImageQuality` | `VT_R4` | 0.75 | Quality of lossy compression. From 0 to 1. |
| `OptimizeQuantization` | `VT_BOOL` | false | Rate-distortion optimized quantization. |
| `Effort` | `VT_I4` | 3 | Compression effort: higher is slower and smaller. |
| `ChromaSubsampling` | `VT_UI1` | 0 | Chroma subsampling. (0 = Auto, 1 = Ratio444, 2 = Ratio422, 3 = Ratio420) |
| `BitDepth` | `VT_I4` | 0 | Sample precision: 8, 10 or 12. 0 = automatic. |
| `AllowBitDepthReduction` | `VT_BOOL` | true | Allows samples to be reduced to the bit depth the format stores. |
| `ClearTransparentColors` | `VT_BOOL` | false | Clears the color of fully transparent pixels. |
| `GridTileWidth` | `VT_I4` | 512 | Width of the tiles of a grid image, which are encoded and decoded on several threads; 0 = none. |
| `GridTileHeight` | `VT_I4` | 512 | Height of the tiles of a grid image, which are encoded and decoded on several threads; 0 = none. |
| `KeyFrameInterval` | `VT_I4` | 0 | Frames between key frames of an image sequence. |
| `DurationRounding` | `VT_UI1` | 0 | What happens to a frame duration the format cannot store. (0 = RequireExact, 1 = RoundToNearest) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |
| `FrameDuration` | `VT_UI4` | 100 | Time the frame is shown in an animation, in milliseconds. |
| `TotalPlays` | `VT_UI4` | 0 | Number of times an animation plays, read from the first frame; 0 = forever. |

#### JPEG 2000

| Option | Type | Default | Description |
|---|---|---|---|
| `QualityLayers` | `VT_BSTR` | (none) | Quality layers as bits per pixel, separated by commas (for example "0.25,0.5,1"); empty = one layer. |
| `PrecinctSizes` | `VT_BSTR` | (none) | Precinct sizes from the highest resolution, as WxH separated by commas (for example "256x256,128x128"); empty = the default of the encoder. |
| `Lossless` | `VT_BOOL` | true | Lossless compression. |
| `ImageQuality` | `VT_R4` | 0.9 | Quality of lossy compression. From 0 to 1. |
| `ProgressionOrder` | `VT_UI1` | 0 | Progression order. (0 = Lrcp, 1 = Rlcp, 2 = Rpcl, 3 = Pcrl, 4 = Cprl) |
| `TileWidth` | `VT_I4` | 0 | Tile width; 0 = one tile. |
| `TileHeight` | `VT_I4` | 0 | Tile height; 0 = one tile. |
| `DecompositionLevels` | `VT_I4` | 5 | Wavelet decomposition levels. |
| `TilePartDivision` | `VT_UI1` | 0 | How tiles are divided into tile-parts. (0 = None, 1 = Resolution, 2 = Layer, 3 = Component) |
| `WriteTilePartLengths` | `VT_BOOL` | false | Writes TLM markers. |
| `WritePacketLengths` | `VT_BOOL` | false | Writes PLT markers. |
| `BlockCoder` | `VT_UI1` | 0 | Block coder. (0 = Standard, 1 = HighThroughput) |
| `Container` | `VT_UI1` | 0 | JP2 file or bare codestream. (0 = Jp2, 1 = Codestream) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### OpenEXR

| Option | Type | Default | Description |
|---|---|---|---|
| `PixelType` | `VT_UI1` | 0 | Sample type (0 = the one of the pixels, 1 = Half, 2 = Float). |
| `TileWidth` | `VT_I4` | 0 | Tile width; 0 = scan lines. |
| `TileHeight` | `VT_I4` | 0 | Tile height; 0 = scan lines. |
| `LevelMode` | `VT_UI1` | 0 | Levels of a tiled file. (0 = OneLevel, 1 = MipmapLevels, 2 = RipmapLevels) |
| `LevelRounding` | `VT_UI1` | 0 | Rounding of the level sizes. (0 = Down, 1 = Up) |
| `Compression` | `VT_UI1` | 3 | Compression. (0 = None, 1 = Rle, 2 = Zips, 3 = Zip, 4 = Piz, 5 = Pxr24, 6 = B44, 7 = B44A, 8 = Dwaa, 9 = Dwab) |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `LineOrder` | `VT_UI1` | 0 | Order of the scan lines. (0 = IncreasingY, 1 = DecreasingY, 2 = RandomY) |
| `DwaCompressionLevel` | `VT_R4` | 45 | Level of the DWAA and DWAB compressions. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### Radiance HDR

| Option | Type | Default | Description |
|---|---|---|---|
| `Compression` | `VT_UI1` | 1 | Compression. (0 = None, 1 = RunLength) |
| `BackgroundColor` | `VT_UI4` | 0 | Color behind flattened transparency. 0xAARRGGBB; alpha 0 = none. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### PSD

| Option | Type | Default | Description |
|---|---|---|---|
| `Compression` | `VT_UI1` | 1 | Compression. (0 = None, 1 = RunLength) |
| `LargeDocument` | `VT_BOOL` | false | Writes a PSB file. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### DNG

| Option | Type | Default | Description |
|---|---|---|---|
| `Compression` | `VT_UI1` | 0 | Compression (0 = chosen by the encoder, 1 = None, 2 = LosslessJpeg, 3 = Deflate). |
| `TileSize` | `VT_I4` | 0 | Tile size; strips when not set. 0 = automatic. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### DDS

| Option | Type | Default | Description |
|---|---|---|---|
| `TextureFormat` | `VT_I4` | -1 | DdsTextureFormat value; -1 = the format that keeps the pixels. |
| `TextureQuality` | `VT_UI1` | 1 | Effort of the block compressors. (0 = Fast, 1 = Thorough) |
| `HeaderVersion` | `VT_UI1` | 0 | Header version. (0 = Automatic, 1 = Legacy, 2 = Dx10) |
| `GenerateMipmaps` | `VT_BOOL` | false | Generates the mipmap chain. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `AllowChannelReduction` | `VT_BOOL` | false | Allows channels to be dropped. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### DPX

| Option | Type | Default | Description |
|---|---|---|---|
| `BitDepth` | `VT_I4` | 0 | Component size: 8, 10, 12, 16 or 32. 0 = automatic. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `ByteOrder` | `VT_UI1` | 0 | Byte order. (0 = BigEndian, 1 = LittleEndian) |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### Cineon

| Option | Type | Default | Description |
|---|---|---|---|
| `BitDepth` | `VT_I4` | 0 | Sample size: 8, 10 or 16. 0 = automatic. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

#### KTX 2.0

| Option | Type | Default | Description |
|---|---|---|---|
| `TextureFormat` | `VT_I4` | -1 | Ktx2TextureFormat value; -1 = the format that keeps the pixels. |
| `TextureQuality` | `VT_UI1` | 1 | Effort of the block compressors. (0 = Fast, 1 = Thorough) |
| `Supercompression` | `VT_UI1` | 0 | Supercompression. (0 = None, 3 = Zlib) |
| `GenerateMipmaps` | `VT_BOOL` | false | Generates the mip levels. |
| `AllowBitDepthReduction` | `VT_BOOL` | false | Allows samples to be reduced to the bit depth the format stores. |
| `AllowChannelReduction` | `VT_BOOL` | false | Allows channels to be dropped. |
| `MetadataHandling` | `VT_UI1` | 1 | What happens to metadata the format cannot store. (0 = Strict, 1 = DiscardUnsupported, 2 = Strip) |

<!-- /generated:options -->

## Identifiers

The GUIDs follow one scheme, `5749KKFF-7C1E-4B5A-9D3F-5743A9C0D5E1`: `KK` is the kind (`01` decoder class, `02`
encoder class, `03` container format) and `FF` the number of the format. Formats WIC already defines a container
format for use that one, marked "(WIC)", so that applications asking for "the PNG codec" find them.

<!-- generated:identifiers -->

| | GUID |
|---|---|
| Vendor (`Vendor` of every codec) | `{57490000-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| ETW provider of the log | `{5749FF00-7C1E-4B5A-9D3F-5743A9C0D5E1}` |

| Format | Decoder CLSID | Encoder CLSID | Container format |
|---|---|---|---|
| PNG | `{57490101-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490201-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{1B7CFAF4-713F-473C-BBCD-6137425FAEAF}` (WIC) |
| GIF | `{57490102-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490202-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{1F8A5601-7D4D-4CBD-9C82-1BC8D4EEB9A5}` (WIC) |
| JPEG | `{57490103-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490203-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{19E4A5AA-5662-4FC5-A0C0-1758028E1057}` (WIC) |
| WebP | `{57490104-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490204-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{E094B0E2-67F2-45B3-B0EA-115337CA7CF3}` (WIC) |
| QOI | `{57490105-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490205-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490305-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| BMP | `{57490106-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490206-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{0AF1D87E-FCFE-4188-BDEB-A7906471CBE3}` (WIC) |
| TGA | `{57490107-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490207-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490307-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| Netpbm | `{57490108-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490208-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490308-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| TIFF | `{57490109-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490209-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{163BCC30-E2E9-4F0B-961D-A3E9FDB788A3}` (WIC) |
| ICO | `{5749010A-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749020A-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{A3A860C4-338F-4C17-919A-FBA4B5628F21}` (WIC) |
| CUR | `{5749010B-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749020B-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749030B-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| ANI | `{5749010C-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749020C-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749030C-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| AVIF | `{5749010D-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749020D-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749030D-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| JPEG XL | `{5749010E-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749020E-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{FEC14E3F-427A-4736-AAE6-27ED84F69322}` (WIC) |
| HEIC | `{5749010F-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{5749020F-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{E1E62521-6787-405B-A339-500715B5763F}` (WIC) |
| JPEG 2000 | `{57490110-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490210-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490310-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| OpenEXR | `{57490111-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490211-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490311-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| Radiance HDR | `{57490112-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490212-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490312-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| PSD | `{57490113-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490213-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490313-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| DNG | `{57490114-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490214-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{F3FF6D0D-38C0-41C4-B1FE-1F3824F17B84}` (WIC) |
| DDS | `{57490115-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490215-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{9967CB95-2E85-4AC8-8CA2-83D7CCD425C9}` (WIC) |
| DPX | `{57490116-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490216-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490316-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| Cineon | `{57490117-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490217-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490317-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
| KTX 2.0 | `{57490118-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490218-7C1E-4B5A-9D3F-5743A9C0D5E1}` | `{57490318-7C1E-4B5A-9D3F-5743A9C0D5E1}` |

<!-- /generated:identifiers -->

The classes are registered under `Software\Classes\CLSID\{clsid}` with the standard WIC values (container format,
vendor, file extensions, MIME types, pixel formats, and the signature patterns of the decoders) and listed in the WIC
component categories `{7ED96837-96F0-4812-B211-F13C24117ED3}` (decoders) and `{AC757296-3522-4E11-9862-C17BE5A1767E}`
(encoders).

## Build

Requirements:

- Windows 10 or 11, the [.NET 11 SDK](https://dotnet.microsoft.com/download)
- Visual Studio 2022 or later (or the Build Tools) with *Desktop development with C++*: native AOT links with the MSVC
  linker. For ARM64 also the components *MSVC ARM64/ARM64EC build tools*.
- For the installer: nothing to install, [WiX Toolset 7](https://wixtoolset.org/) is restored as a NuGet package. WiX 7
  only builds once you have accepted its licence, the [Open Source Maintenance Fee EULA](https://docs.firegiant.com/wix/osmf/).
  Read it, then either accept it once for your user account (`wix eula accept wix7`) or pass `-AcceptWixEula` to
  `build.ps1`.

`build.ps1` publishes the DLLs and builds the installers into `artifacts/<flavor>/`:

```powershell
./build.ps1 -Architecture x64 -AcceptWixEula
```

```powershell
./build.ps1 -Architecture x86,x64,arm64 -NoHeic -Version 1.2.0 -AcceptWixEula
```

```powershell
./build.ps1 -Architecture x64 -SkipInstaller
```

| Parameter | Meaning |
|---|---|
| `-Architecture` | Installers to build: `x86`, `x64`, `arm64` (several allowed). The x64 installer also needs the x86 DLL, the ARM64 installer all three, and they are published too. |
| `-NoHeic` | Builds the flavor without HEIC. |
| `-Version` | Version of the DLLs and of the installer. |
| `-SkipInstaller` | Publishes the DLLs only: `artifacts/<flavor>/bin/<arch>/WicCodecsSharp.dll`, and for x64 also `bin/x64-loader` with the loader and the two builds it chooses from. |
| `-AcceptWixEula` | States that you accept the WiX 7 licence. |

A single DLL without the script:

```powershell
dotnet publish src/WicCodecsSharp/WicCodecsSharp.csproj -c Release -r win-x64 -o artifacts/dll
```

**Without HEIC.** Define the preprocessor symbol `NO_HEIC_SUPPORT` in the project settings (`DefineConstants`), or pass
`-p:NoHeicSupport=true`, which defines it. The HEIC codec is then not compiled, and the HEVC decoder and encoder of the
imaging library are left out of the DLL: the decoder through the feature switch of the library, the encoder through
`src/WicCodecsSharp/NoHeic.Substitutions.xml`. The publish fails if the native binary still contains either, which
it reads from the map file the compiler writes for this build (`obj/.../native/WicCodecsSharp.map.xml`).

**For processors with AVX2.** `build.ps1` publishes the x64 codec a second time with
`-p:IlcInstructionSet=x86-64-v3` and builds the [loader](#processors-with-avx2) with the C compiler of Visual Studio.
By hand:

```powershell
dotnet publish src/WicCodecsSharp/WicCodecsSharp.csproj -c Release -r win-x64 -p:IlcInstructionSet=x86-64-v3 -o artifacts/dll-avx2
```

```powershell
./src/WicCodecsSharp.Loader/build-loader.ps1 -OutputDirectory artifacts/loader -Codec artifacts/dll/WicCodecsSharp.dll -Avx2Codec artifacts/dll-avx2/WicCodecsSharp.dll
```

**Profile.** The x64 build for processors with AVX2 is optimized with a profile,
`src/WicCodecsSharp/Profile/WicCodecsSharp.mibc`: which code of the codecs runs often, and with which types, recorded
while the benchmarks ran on the JIT-compiled codec. The compiler lays out and inlines the hot code by it, which makes
the codecs [about 4 percent faster](#what-the-profile-gains) on average and the DLL 0.5 MB larger. The JPEG encoder,
the lossless WebP encoder and JPEG XL have no part in the profile: with it they were 4 to 10 percent slower than
without.

The other builds are compiled without the profile. It was recorded on a processor with AVX2; the x64 build for every
processor gained as much on average with it, but decoded WebP 6 percent slower, and the x86 and the ARM64 build were
not measured. `-p:UseCodecProfile=true` publishes any build with the profile, `-p:UseCodecProfile=false` without.

The profile describes the code it was recorded with. After an update of the imaging library or a larger change of the
codecs, record it anew, and measure it against a build without it before committing it:

```powershell
./src/WicCodecsSharp/Profile/record-profile.ps1 -InstallTool
```

The script runs the decode, encode and thumbnail benchmarks with instrumented code and turns the recording into the
profile with `dotnet-pgo`, a tool of the .NET runtime repository that is not published on nuget.org. `-InstallTool`
installs it into `artifacts/tools` from the feed the builds of the runtime are published on (`dotnet11-transport` of
`dnceng`). Building the codecs needs neither the tool nor the feed.

**Size.** The DLL is compiled for speed (`OptimizationPreference=Speed`), and three quarters of its code are the
decoders and encoders of the imaging library. What does not cost speed is left out: culture data
(`InvariantGlobalization`), the texts of framework exceptions, `EventSource`, the method names for stack traces
(`StackTraceSupport=false`: a failure is [logged](#logging) with its type and message, never with a stack trace)
and the vectorized sort of the garbage collector, which only pays on heaps with very many objects. The last two
make the DLL 5 percent smaller. Storing the data that holds addresses in compressed form (`IlcDehydrate`) would save
another 0.8 MB, but every process that loads the codec would unpack it: 1.3 ms more until the first decoder exists
(3.6 ms instead of 2.3) and 1 MB more memory of its own, so it is not used.

To see what the DLL consists of, let the compiler write its statistics next to the object file
(`obj/Release/net11.0-windows/win-x64/native/`): `WicCodecsSharp.mstat`, which
[Sizoscope](https://github.com/MichalStrehovsky/sizoscope) opens, and `WicCodecsSharp.map.xml`.

```powershell
dotnet publish src/WicCodecsSharp/WicCodecsSharp.csproj -c Release -r win-x64 -p:IlcGenerateMstatFile=true -p:IlcGenerateMapFile=true -o artifacts/dll
```

The repository:

| | |
|---|---|
| `src/WicCodecsSharp` | The codecs. `Formats/FormatRegistry.cs` is the table every format is described in; registration, the installer and the tables of this README derive from it. `Profile/` holds the [profile](#build) the compiler optimizes with and the script that records it. |
| `src/WicCodecsSharp.Tests` | Tests (TUnit). |
| `src/WicCodecsSharp.Benchmarks` | Benchmarks (BenchmarkDotNet). |
| `src/WicCodecsSharp.RegGen` | Generates the registration of the installer (`wxs`) and the tables of this README (`readme`, `check`). |
| `src/WicCodecsSharp.Installer` | The WiX installer. |
| `src/WicCodecsSharp.Loader` | The loader of the x64 codec (C, no runtime library): looks at the processor and loads the build of the codec for it. `test-loader.ps1` checks it. |
| `src/WicCodecsSharp.Forwarder` | The ARM64X forwarder of the ARM64 installer: ARM64 and emulated x64 applications share one registration, and the forwarder gives each the DLL of its architecture. |
| `.github/workflows` | `ci.yml` builds and tests every architecture and flavor; `release.yml` builds the six installers for a tag `v<version>` and attaches them to a GitHub release. Both build installers only when the repository variable `WIX_ACCEPT_EULA` is `wix7`. |

After changing the format table or an encoder option, update this README:

```powershell
dotnet run --project src/WicCodecsSharp.RegGen -- readme README.md
```

## Test and benchmark

The tests need no registration: they load the codec, ask its class factory for decoders and encoders and drive them
with the WIC factory of Windows.

```powershell
dotnet run --project src/WicCodecsSharp.Tests
```

The same tests against a published native AOT DLL (use `-a x86` with an x86 DLL):

```powershell
$env:WICCODECSSHARP_NATIVE_DLL = "$PWD\artifacts\heic\bin\x64\WicCodecsSharp.dll"; dotnet run --project src/WicCodecsSharp.Tests
```

Through the loader of the x64 codec, which runs them against the build for the processor of the machine, and the
checks of the loader itself: the build it chooses, and that `regsvr32` registers the loader.

```powershell
$env:WICCODECSSHARP_NATIVE_DLL = "$PWD\artifacts\heic\bin\x64-loader\WicCodecsSharp.dll"; dotnet run --project src/WicCodecsSharp.Tests
```

```powershell
./src/WicCodecsSharp.Loader/test-loader.ps1 -Loader artifacts/heic/bin/x64-loader/WicCodecsSharp.dll
```

The tests give the codecs four threads (`WICCODECSSHARP_THREADS`, unless it is set), so that they decode and encode
on several whatever the machine.

The benchmarks measure decoding and encoding of every format at 256², 1024² and 4096² pixels, with allocations:
the codec through COM against the imaging library called directly, and against the codec of Windows for the formats
Windows has one for. Against the library, a format that can be written lossy and lossless is measured both ways. One
more writes a BMP to the streams applications use: memory, global memory and a file. Two more ask for the thumbnail
of a frame, of every format and against the decoders of Windows. The column `File` shows the size of the file an
encode benchmark wrote, or a decode benchmark of every format read.

```powershell
dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter *
```

```powershell
dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter *InboxDecode*
```

| Environment variable | Meaning |
|---|---|
| `WICCODECSSHARP_BENCH_FORMATS` | Formats to measure, by key: `Png;Jpeg;Qoi`. Default: all. |
| `WICCODECSSHARP_BENCH_SIZES` | Sizes to measure: `256;1024`. Default: 256, 1024, 4096. |
| `WICCODECSSHARP_BENCH_WAYS` | The ways to write the formats that have a lossy and a lossless one: `Lossless`, `Lossy`, or `Default` for one case per format that sets no option. Default: both ways. |
| `WICCODECSSHARP_BENCH_AFFINITY` | The logical processors to run on, as a hexadecimal mask: `5555` is the first of each core of eight cores with two threads each. Default: all. See [Benchmark results](#benchmark-results) for why. |
| `WICCODECSSHARP_NATIVE_DLL` | Measures a published native AOT DLL instead of the JIT-compiled codec. |
| `WICCODECSSHARP_THREADS` | The [threads](#threads) of the codec, and of the imaging library where the benchmark calls it. Default: one per core, at most 8. |

A shorter run, with three warmup and three measured iterations per benchmark instead of two and six:

```powershell
dotnet run -c Release --project src/WicCodecsSharp.Benchmarks -- --filter * --job short
```

### Benchmark results

Measured on 2026-12-31 with `--job short`, on an AMD Ryzen 7 3700X (8 cores, 16 threads) with Windows 11
(10.0.26300), .NET 11.0.1, x64 and BenchmarkDotNet 0.15.8. The image is a synthetic, photo-like square: gradients,
edges and a little noise, fully opaque. Every encoder runs with its default options unless a table names the way of
writing, and the codecs with the eight [threads](#threads) they take on this machine by default. The rows of AVIF
and HEIC were measured again on 2027-01-01, the same way, when their encoders got
[tiles and a lower effort](#the-tiles-and-the-effort-of-avif-and-heic).

Three iterations make these numbers approximate: read a difference of a few percent as no difference. A time is the
mean of one whole operation: for decoding, create the decoder, open the file and copy the pixels of the frame; for
encoding, create the encoder, write the pixels and commit. The number in parentheses is the time of the codec divided
by the time left of it: below 1 the codec is faster.

Where Windows runs the threads of a codec matters too. In some runs on this machine it moved the worker threads, a
few seconds into the run, to the second logical processor of the core that ran the calling thread, and a codec that
works on several threads then took up to 40 percent longer: the JPEG XL encoder 187 ms for 1024² instead of 133 ms.
Kept to one logical processor per core (`WICCODECSSHARP_BENCH_AFFINITY=5555`) the times are steady. The formats with
a lossy and a lossless way in the tables [against the library](#against-the-imaging-library-called-directly), among
them every format that works on several threads, were measured that way. The other tables were not; measured that way
again, the codecs of JPEG and TIFF came within 9 percent of their times [against Windows](#against-the-codecs-of-windows),
and mostly within 3.

#### Against the codecs of Windows

The codec is the native AOT DLL as the x64 installer installs it: on this machine the loader takes the build for
[processors with AVX2](#processors-with-avx2). Both decoders are driven through the same COM calls.

Decoding:

| Format | 256² Windows | 256² codec | 1024² Windows | 1024² codec | 4096² Windows | 4096² codec |
|---|---:|---:|---:|---:|---:|---:|
| Bmp | 59.2 µs | 86.5 µs (1.46×) | 283 µs | 562 µs (1.99×) | 7.21 ms | 12.3 ms (1.71×) |
| Gif | 216 µs | 359 µs (1.66×) | 2.09 ms | 3.47 ms (1.66×) | 35.7 ms | 68.3 ms (1.91×) |
| Jpeg | 194 µs | 227 µs (1.17×) | 2.48 ms | 2.28 ms (0.92×) | 37.3 ms | 32.1 ms (0.86×) |
| Png | 559 µs | 338 µs (0.60×) | 8.53 ms | 4.82 ms (0.56×) | 114 ms | 69.0 ms (0.60×) |
| Tiff | 809 µs | 291 µs (0.36×) | 9.97 ms | 2.80 ms (0.28×) | 150 ms | 49.6 ms (0.33×) |

Encoding:

| Format | 256² Windows | 256² codec | 1024² Windows | 1024² codec | 4096² Windows | 4096² codec |
|---|---:|---:|---:|---:|---:|---:|
| Bmp | 39.1 µs | 124 µs (3.17×) | 633 µs | 1.09 ms (1.72×) | 11.7 ms | 14.2 ms (1.21×) |
| Jpeg | 186 µs | 335 µs (1.80×) | 2.51 ms | 2.40 ms (0.95×) | 40.6 ms | 37.2 ms (0.92×) |
| Png | 4.21 ms | 4.70 ms (1.12×) | 55.7 ms | 107 ms (1.92×) | 684 ms | 1.80 s (2.64×) |
| Tiff | 1.87 ms | 1.76 ms (0.94×) | 28.6 ms | 12.0 ms (0.42×) | 421 ms | 153 ms (0.36×) |

Each encoder writes with its own defaults, so the times do not compare like for like: the JPEG of the codec is about
0.7 times the size of the one of Windows, and its TIFF about twice (see [File sizes](#file-sizes)). GIF is not in the
encoding table: the GIF encoder of Windows only takes indexed pixels with a palette the application builds, so it
does not do the color reduction that is most of the work of the encoder of this project.

JPEG, from about a megapixel, and TIFF are ahead of Windows because they work on
[several threads](#what-the-threads-gain). On one thread JPEG takes 1.3 times the time of Windows to decode and 2.3
times to encode, and TIFF about as long to decode and 2.1 times to encode. The PNG encoder and the GIF decoder
work on one thread, and their time is the time of the imaging library. Writing
a BMP is little more than moving pixels, so there the stream that receives the file matters. The same two BMP
encoders on the streams applications use:

| Stream | 1024² Windows | 1024² codec | 4096² Windows | 4096² codec |
|---|---:|---:|---:|---:|
| Memory (`SHCreateMemStream`) | 626 µs | 1.08 ms (1.73×) | 11.8 ms | 14.6 ms (1.25×) |
| Global memory (`CreateStreamOnHGlobal`) | 586 µs | 1.32 ms (2.26×) | 10.0 ms | 12.3 ms (1.22×) |
| File (`SHCreateStreamOnFileEx`) | 5.77 ms | 2.18 ms (0.38×) | 53.6 ms | 23.4 ms (0.44×) |

The codec gives the stream the size of the file before it writes the pixels (see [Memory and limits](#memory-and-limits)).

#### Thumbnails

The time to get the thumbnail of a frame, at most 256 pixels wide and high, as a file manager does: create the
decoder, open the file, ask the frame for its thumbnail (`GetThumbnail`) and copy the pixels. The files are stored
as photos are: without transparency, and lossy where the format is one for photos (JPEG XL). The codec is the native
AOT DLL, as above.

Against the decoders of Windows, which have no thumbnail for these files: an application puts the scaler of WIC on
their frame, and the JPEG decoder of Windows decodes at a reduced size for it, as the one of this project does.

| Format | 1024² Windows | 1024² codec | 4096² Windows | 4096² codec |
|---|---:|---:|---:|---:|
| Bmp | 1.24 ms | 2.49 ms (2.01×) | 9.77 ms | 30.8 ms (3.16×) |
| Gif | 3.49 ms | 5.70 ms (1.63×) | 48.8 ms | 90.4 ms (1.85×) |
| Jpeg | 1.46 ms | 2.12 ms (1.45×) | 18.6 ms | 28.4 ms (1.52×) |
| Png | 7.94 ms | 5.85 ms (0.74×) | 107 ms | 74.8 ms (0.70×) |
| Tiff | 10.2 ms | 3.10 ms (0.30×) | 150 ms | 43.2 ms (0.29×) |

Every format, on one thread (`WICCODECSSHARP_THREADS=1`) and with the eight threads the codecs take on this
machine by default. In parentheses: the time with eight threads divided by the time with one.

| Format | 1024² one thread | 1024² eight threads | 4096² one thread | 4096² eight threads |
|---|---:|---:|---:|---:|
| Avif | 148 ms | 40.6 ms (0.27×) | 2.22 s | 315 ms (0.14×) |
| Bmp | 2.46 ms | 2.40 ms (0.98×) | 34.0 ms | 31.2 ms (0.92×) |
| Cineon | 14.8 ms | 14.8 ms (1.00×) | 222 ms | 222 ms (1.00×) |
| Dds | 2.20 ms | 2.28 ms (1.04×) | 34.2 ms | 31.4 ms (0.92×) |
| Dng | 94.4 ms | 94.2 ms (1.00×) | 1.48 s | 1.49 s (1.01×) |
| Dpx | 5.00 ms | 5.26 ms (1.05×) | 66.4 ms | 67.0 ms (1.01×) |
| Gif | 5.71 ms | 5.60 ms (0.98×) | 90.9 ms | 91.9 ms (1.01×) |
| Heic | 80.8 ms | 23.7 ms (0.29×) | 1.21 s | 194 ms (0.16×) |
| Jpeg | 2.32 ms | 2.11 ms (0.91×) | 29.6 ms | 28.1 ms (0.95×) |
| Jpeg2000 | 7.61 ms | 1.78 ms (0.23×) | 15.0 ms | 6.69 ms (0.45×) |
| JpegXl | 22.8 ms | 8.72 ms (0.38×) | 57.6 ms | 57.0 ms (0.99×) |
| Ktx2 | 2.14 ms | 2.14 ms (1.00×) | 32.1 ms | 30.8 ms (0.96×) |
| OpenExr | 17.0 ms | 6.85 ms (0.40×) | 237 ms | 85.3 ms (0.36×) |
| Png | 5.85 ms | 5.82 ms (0.99×) | 74.9 ms | 74.6 ms (1.00×) |
| Pnm | 1.55 ms | 1.47 ms (0.95×) | 20.5 ms | 19.5 ms (0.95×) |
| Psd | 4.78 ms | 4.65 ms (0.97×) | 71.8 ms | 70.6 ms (0.98×) |
| Qoi | 8.50 ms | 8.39 ms (0.99×) | 127 ms | 126 ms (0.99×) |
| Radiance | 9.95 ms | 9.98 ms (1.00×) | 142 ms | 143 ms (1.01×) |
| Tga | 2.49 ms | 2.50 ms (1.00×) | 33.0 ms | 33.1 ms (1.00×) |
| Tiff | 8.98 ms | 3.11 ms (0.35×) | 137 ms | 42.4 ms (0.31×) |
| WebP | 10.9 ms | 10.9 ms (1.00×) | 162 ms | 162 ms (1.00×) |

- JPEG, JPEG 2000 and, at 4096², JPEG XL never decode the whole image. The JPEG XL image of 1024² is too small for
  an eighth of it to make a thumbnail of 256 pixels, and is decoded whole. Decoded whole, the 4096² image took about
  115 ms on eight threads and 350 ms on one in a separate measurement.
- The time of a JPEG thumbnail is the entropy decoding of the whole file, which stays on one thread.
- A raw photo (DNG) is developed whole and on one thread, a second and a half for 16 megapixels, and AVIF and HEIC
  are decoded whole, in 0.3 and 0.2 seconds. The previews and thumbnails stored in such files are not read (see
  [Limitations](#limitations)).
- A BMP takes two to three times as long as with the decoder of Windows, and the other formats that store pixels as
  they are take as long as a BMP: the frame is decoded whole into memory of its own before WIC reduces it.

#### What the threads gain

The codec through COM, native AOT as above, on one thread (`WICCODECSSHARP_THREADS=1`) and with the eight
[threads](#threads) it takes on this machine by default. In parentheses: the time with eight threads divided by the
time with one.

Decoding:

| Format | 1024² one thread | 1024² eight threads | 4096² one thread | 4096² eight threads |
|---|---:|---:|---:|---:|
| Avif | 147 ms | 39.0 ms (0.27×) | 2.21 s | 314 ms (0.14×) |
| Dds | 926 µs | 939 µs (1.01×) | 22.6 ms | 21.6 ms (0.95×) |
| Heic | 79.7 ms | 21.8 ms (0.27×) | 1.19 s | 182 ms (0.15×) |
| Jpeg | 3.31 ms | 2.30 ms (0.69×) | 48.2 ms | 32.4 ms (0.67×) |
| Jpeg2000 | 85.8 ms | 16.8 ms (0.20×) | 1.35 s | 283 ms (0.21×) |
| JpegXl | 169 ms | 32.2 ms (0.19×) | 2.59 s | 429 ms (0.17×) |
| Ktx2 | 763 µs | 722 µs (0.95×) | 21.2 ms | 20.0 ms (0.94×) |
| OpenExr | 12.6 ms | 2.35 ms (0.19×) | 191 ms | 40.5 ms (0.21×) |
| Png | 4.70 ms | 4.70 ms (1.00×) | 69.9 ms | 68.8 ms (0.98×) |
| Tiff | 9.35 ms | 2.69 ms (0.29×) | 172 ms | 50.1 ms (0.29×) |
| WebP | 9.39 ms | 9.40 ms (1.00×) | 148 ms | 148 ms (1.00×) |

Encoding:

| Format | 1024² one thread | 1024² eight threads | 4096² one thread | 4096² eight threads |
|---|---:|---:|---:|---:|
| Avif | 3.43 s | 921 ms (0.27×) | 54.8 s | 7.58 s (0.14×) |
| Dds | 2.57 ms | 2.59 ms (1.01×) | 39.9 ms | 39.8 ms (1.00×) |
| Heic | 1.00 s | 278 ms (0.28×) | 15.9 s | 2.18 s (0.14×) |
| Jpeg | 5.71 ms | 2.33 ms (0.41×) | 92.5 ms | 34.7 ms (0.38×) |
| Jpeg2000 | 148 ms | 25.1 ms (0.17×) | 2.29 s | 393 ms (0.17×) |
| JpegXl | 521 ms | 139 ms (0.27×) | 6.04 s | 1.03 s (0.17×) |
| Ktx2 | 2.51 ms | 2.51 ms (1.00×) | 40.4 ms | 39.9 ms (0.99×) |
| OpenExr | 288 ms | 48.1 ms (0.17×) | 4.20 s | 655 ms (0.16×) |
| Tiff | 60.6 ms | 10.6 ms (0.17×) | 893 ms | 157 ms (0.18×) |

PNG and WebP stand for the formats that work on one thread. DDS and KTX 2.0 store the pixels as they are unless a
block compression is chosen, and only the block compressions are divided. The AVIF and HEIC files are lossless and
in tiles, as their encoders write them by default: four tiles at 1024² for both, and eight for AVIF and 64 for
HEIC at 4096². An encoder of the two divides nothing but the tiles, so four tiles keep four threads busy. With 16
threads, the logical processors of this machine, a separate measurement gained another 5 to 30 percent on the
formats above, and nothing on JPEG; AVIF and HEIC were not divided for encoding then, and were not part of it.

#### What the profile gains

The build for [processors with AVX2](#processors-with-avx2) through COM, compiled without and with the
[profile](#build), everything else alike. In parentheses: the time with the profile divided by the time without. The
means of two short runs of each build, taken in turns.
Decoding:

| Format | 1024² without | 1024² with the profile | 4096² without | 4096² with the profile |
|---|---:|---:|---:|---:|
| Avif | 42.9 ms | 38.8 ms (0.91×) | 337 ms | 310 ms (0.92×) |
| Bmp | 518 µs | 541 µs (1.04×) | | |
| Gif | 3.44 ms | 3.34 ms (0.97×) | | |
| Heic | 23.0 ms | 21.8 ms (0.95×) | 179 ms | 176 ms (0.98×) |
| Jpeg | 2.28 ms | 2.28 ms (1.00×) | 32.6 ms | 31.9 ms (0.98×) |
| Jpeg2000 | 17.1 ms | 16.0 ms (0.94×) | 280 ms | 272 ms (0.97×) |
| JpegXl | 29.4 ms | 28.6 ms (0.97×) | 390 ms | 392 ms (1.01×) |
| OpenExr | 2.22 ms | 2.15 ms (0.97×) | | |
| Png | 4.66 ms | 4.69 ms (1.01×) | 68.8 ms | 70.5 ms (1.02×) |
| Tiff | 2.64 ms | 2.59 ms (0.98×) | 50.0 ms | 48.1 ms (0.96×) |
| WebP | 9.48 ms | 8.78 ms (0.93×) | 148 ms | 140 ms (0.95×) |

Encoding:

| Format | 1024² without | 1024² with the profile | 4096² without | 4096² with the profile |
|---|---:|---:|---:|---:|
| Bmp | 1.34 ms | 1.30 ms (0.97×) | | |
| Gif | 25.8 ms | 21.0 ms (0.82×) | 332 ms | 264 ms (0.79×) |
| Jpeg | 2.34 ms | 2.32 ms (0.99×) | 35.4 ms | 35.7 ms (1.01×) |
| Jpeg2000 | 26.3 ms | 22.2 ms (0.84×) | 381 ms | 335 ms (0.88×) |
| JpegXl | 139 ms | 140 ms (1.01×) | 950 ms | 969 ms (1.02×) |
| OpenExr | 46.5 ms | 46.2 ms (0.99×) | | |
| Png | 147 ms | 146 ms (0.99×) | 2.08 s | 2.07 s (0.99×) |
| Tiff | 10.2 ms | 10.3 ms (1.01×) | 154 ms | 153 ms (0.99×) |
| WebP | 423 ms | 421 ms (1.00×) | | |

Over the 20 cases at 1024² the profile takes 3.8 percent off the time (the geometric mean of the ratios is 0.962), and
over the 14 at 4096² 3.9 percent. The gain is in the codecs with much code that runs on every pixel: GIF with its
color reduction, JPEG 2000, AVIF, HEIC and WebP. Two runs of the same build differ by up to 3 percent, and by 5 for
JPEG and TIFF encoding at 4096²; BMP at 1024² takes half a millisecond, where 4 percent are 23 µs.

The profile was recorded on these benchmarks, so the formats, sizes and options measured here are the ones it knows
best; other images may gain less. It was recorded before the encoders of AVIF and HEIC wrote tiles with a lower
effort: the files of the two rows above are the new ones, the profile is the old one. The other tables of the
native build were measured before the profile, but for their rows of AVIF and HEIC, and the codec the JIT compiles,
in the tables against the library, does not use it.

#### Against the imaging library called directly

Here the codec is compiled by the JIT, like the library next to it, and the library works with the threads of the
codec, so the difference is what the COM layer costs.
For the compressed formats that is a few percent at most. A frame asked for in one piece is decoded into the buffer
of the caller, and a frame handed over in one piece is encoded from it, so at 4096² the codec is often ahead of the
library, which decodes into a managed image it allocates and encodes into a `MemoryStream` that grows. A format that
can be written [lossy and lossless](#lossy-and-lossless) has a row for each way; the column *Way* is empty for a
format with one.

What remains:

- The formats that store pixels as they are (BMP, TGA, PNM, DDS, KTX 2.0) take microseconds at 256². The COM objects
  and calls of one operation cost 10 to 40 µs, which there is up to twice the time of the library.
- DDS, KTX 2.0 and PNM files can hold several images. The library decodes them into memory of its own and the
  pixels are copied from there: up to two and a half times the time of the library. So are the pages of a TIFF:
  some 7 ms at 4096², which is 15 percent now that the strips are decoded on several threads.
- Radiance HDR takes float pixels with an alpha channel it does not store. They are made opaque in a copy before
  they are encoded: about 15 percent.
- A TIFF can get more pages, so its encoder keeps a frame in native memory until the file is written (see
  [Memory and limits](#memory-and-limits)): 10 to 20 ms at 4096², which is 16 percent of a lossless encode and 28
  to 45 percent of the much shorter one with JPEG strips.

Decoding:

| Format | Way | 256² library | 256² codec | 1024² library | 1024² codec | 4096² library | 4096² codec |
|---|---|---:|---:|---:|---:|---:|---:|
| Ani | | 312 µs | 336 µs (1.08×) | | | | |
| Avif | lossless | 9.88 ms | 9.91 ms (1.00×) | 39.3 ms | 39.9 ms (1.02×) | 319 ms | 309 ms (0.97×) |
| Avif | lossy | 750 µs | 767 µs (1.02×) | 4.61 ms | 4.18 ms (0.91×) | 48.2 ms | 45.1 ms (0.93×) |
| Bmp | | 41.2 µs | 67.1 µs (1.63×) | 418 µs | 503 µs (1.20×) | 13.5 ms | 12.1 ms (0.90×) |
| Cineon | | 529 µs | 550 µs (1.04×) | 8.20 ms | 8.35 ms (1.02×) | 136 ms | 133 ms (0.98×) |
| Cur | | 293 µs | 323 µs (1.10×) | | | | |
| Dds | | 40.5 µs | 68.4 µs (1.69×) | 364 µs | 878 µs (2.41×) | 12.3 ms | 23.9 ms (1.94×) |
| Dng | | 5.36 ms | 5.45 ms (1.02×) | 86.4 ms | 87.7 ms (1.01×) | 1.38 s | 1.40 s (1.02×) |
| Dpx | | 189 µs | 209 µs (1.11×) | 3.05 ms | 3.07 ms (1.01×) | 50.9 ms | 50.5 ms (0.99×) |
| Gif | | 310 µs | 326 µs (1.05×) | 3.32 ms | 3.38 ms (1.02×) | 68.5 ms | 66.6 ms (0.97×) |
| Heic | lossless | 2.40 ms | 2.39 ms (0.99×) | 22.3 ms | 21.9 ms (0.98×) | 180 ms | 169 ms (0.93×) |
| Heic | lossy | 660 µs | 689 µs (1.04×) | 7.25 ms | 7.21 ms (0.99×) | 65.4 ms | 61.8 ms (0.94×) |
| Ico | | 293 µs | 320 µs (1.09×) | | | | |
| Jpeg | lossless | 1.48 ms | 1.50 ms (1.02×) | 23.3 ms | 23.4 ms (1.00×) | 375 ms | 373 ms (1.00×) |
| Jpeg | lossy | 188 µs | 208 µs (1.11×) | 2.56 ms | 2.25 ms (0.88×) | 33.9 ms | 31.4 ms (0.93×) |
| Jpeg2000 | lossless | 1.18 ms | 1.23 ms (1.04×) | 16.1 ms | 16.6 ms (1.03×) | 277 ms | 262 ms (0.95×) |
| Jpeg2000 | lossy | 660 µs | 692 µs (1.05×) | 8.28 ms | 8.00 ms (0.97×) | 156 ms | 155 ms (0.99×) |
| JpegXl | lossless | 8.99 ms | 9.04 ms (1.01×) | 24.8 ms | 24.8 ms (1.00×) | 350 ms | 342 ms (0.98×) |
| JpegXl | lossy | 1.23 ms | 1.28 ms (1.04×) | 12.4 ms | 10.0 ms (0.80×) | 99.9 ms | 94.3 ms (0.94×) |
| Ktx2 | | 41.5 µs | 75.4 µs (1.81×) | 336 µs | 697 µs (2.07×) | 12.2 ms | 19.7 ms (1.62×) |
| OpenExr | lossless | 250 µs | 261 µs (1.05×) | 3.30 ms | 2.21 ms (0.67×) | 54.8 ms | 39.2 ms (0.72×) |
| OpenExr | lossy | 596 µs | 606 µs (1.02×) | 5.62 ms | 4.04 ms (0.72×) | 86.7 ms | 72.1 ms (0.83×) |
| Png | | 293 µs | 314 µs (1.07×) | 4.59 ms | 4.71 ms (1.03×) | 71.1 ms | 68.3 ms (0.96×) |
| Pnm | | 30.6 µs | 59.0 µs (1.93×) | 309 µs | 782 µs (2.53×) | 12.1 ms | 20.8 ms (1.72×) |
| Psd | | 197 µs | 228 µs (1.16×) | 2.78 ms | 2.89 ms (1.04×) | 53.5 ms | 52.2 ms (0.98×) |
| Qoi | | 353 µs | 372 µs (1.06×) | 6.50 ms | 6.66 ms (1.02×) | 115 ms | 112 ms (0.98×) |
| Radiance | | 355 µs | 367 µs (1.03×) | 6.04 ms | 5.55 ms (0.92×) | 99.4 ms | 86.5 ms (0.87×) |
| Tga | | 34.8 µs | 55.4 µs (1.59×) | 394 µs | 487 µs (1.23×) | 13.5 ms | 11.6 ms (0.86×) |
| Tiff | lossless | 219 µs | 266 µs (1.21×) | 2.30 ms | 2.55 ms (1.11×) | 43.0 ms | 49.0 ms (1.14×) |
| Tiff | lossy | 262 µs | 293 µs (1.12×) | 3.38 ms | 3.70 ms (1.10×) | 52.4 ms | 60.1 ms (1.15×) |
| WebP | lossless | 673 µs | 689 µs (1.02×) | 9.02 ms | 9.05 ms (1.00×) | 144 ms | 140 ms (0.97×) |
| WebP | lossy | 200 µs | 214 µs (1.07×) | 2.06 ms | 2.06 ms (1.00×) | 28.8 ms | 28.9 ms (1.00×) |

Encoding:

| Format | Way | 256² library | 256² codec | 1024² library | 1024² codec | 4096² library | 4096² codec |
|---|---|---:|---:|---:|---:|---:|---:|
| Ani | | 9.45 ms | 9.62 ms (1.02×) | | | | |
| Avif | lossless | 262 ms | 262 ms (1.00×) | 980 ms | 974 ms (0.99×) | 8.07 s | 8.10 s (1.00×) |
| Avif | lossy | 121 ms | 121 ms (1.00×) | 534 ms | 535 ms (1.00×) | 4.74 s | 4.84 s (1.02×) |
| Bmp | | 66.0 µs | 97.1 µs (1.47×) | 1.17 ms | 1.31 ms (1.12×) | 20.6 ms | 17.6 ms (0.85×) |
| Cineon | | 1.12 ms | 1.07 ms (0.95×) | 16.9 ms | 17.6 ms (1.04×) | 272 ms | 280 ms (1.03×) |
| Cur | | 9.38 ms | 9.41 ms (1.00×) | | | | |
| Dds | | 125 µs | 114 µs (0.91×) | 2.29 ms | 2.40 ms (1.05×) | 44.0 ms | 39.9 ms (0.91×) |
| Dng | | 2.71 ms | 2.75 ms (1.02×) | 42.5 ms | 43.1 ms (1.01×) | 669 ms | 675 ms (1.01×) |
| Dpx | | 414 µs | 392 µs (0.95×) | 5.99 ms | 6.53 ms (1.09×) | 101 ms | 105 ms (1.05×) |
| Gif | | 3.21 ms | 3.29 ms (1.02×) | 19.8 ms | 20.8 ms (1.05×) | 254 ms | 267 ms (1.05×) |
| Heic | lossless | 61.9 ms | 61.9 ms (1.00×) | 255 ms | 255 ms (1.00×) | 2.05 s | 2.06 s (1.00×) |
| Heic | lossy | 46.5 ms | 46.6 ms (1.00×) | 193 ms | 194 ms (1.01×) | 1.55 s | 1.56 s (1.01×) |
| Ico | | 9.35 ms | 9.41 ms (1.01×) | | | | |
| Jpeg | lossless | 2.35 ms | 2.40 ms (1.02×) | 35.4 ms | 35.9 ms (1.02×) | 555 ms | 561 ms (1.01×) |
| Jpeg | lossy | 197 µs | 275 µs (1.40×) | 2.10 ms | 2.16 ms (1.03×) | 32.2 ms | 33.2 ms (1.03×) |
| Jpeg2000 | lossless | 1.89 ms | 2.08 ms (1.10×) | 21.5 ms | 21.8 ms (1.01×) | 340 ms | 335 ms (0.98×) |
| Jpeg2000 | lossy | 919 µs | 1.02 ms (1.11×) | 8.18 ms | 8.50 ms (1.04×) | 157 ms | 147 ms (0.94×) |
| JpegXl | lossless | 114 ms | 114 ms (0.99×) | 135 ms | 132 ms (0.98×) | 891 ms | 903 ms (1.01×) |
| JpegXl | lossy | 5.24 ms | 5.34 ms (1.02×) | 22.9 ms | 23.6 ms (1.03×) | 275 ms | 284 ms (1.03×) |
| Ktx2 | | 135 µs | 116 µs (0.86×) | 2.31 ms | 2.54 ms (1.10×) | 40.7 ms | 39.7 ms (0.98×) |
| OpenExr | lossless | 2.42 ms | 2.68 ms (1.11×) | 41.3 ms | 46.0 ms (1.12×) | 598 ms | 611 ms (1.02×) |
| OpenExr | lossy | 3.14 ms | 3.31 ms (1.06×) | 28.4 ms | 28.6 ms (1.00×) | 405 ms | 424 ms (1.05×) |
| Png | | 9.38 ms | 9.47 ms (1.01×) | 145 ms | 146 ms (1.01×) | 2.06 s | 2.07 s (1.00×) |
| Pnm | | 64.6 µs | 83.5 µs (1.29×) | 1.55 ms | 1.33 ms (0.86×) | 24.0 ms | 17.0 ms (0.71×) |
| Psd | | 1.21 ms | 1.23 ms (1.02×) | 17.7 ms | 18.6 ms (1.05×) | 281 ms | 292 ms (1.04×) |
| Qoi | | 427 µs | 451 µs (1.06×) | 7.43 ms | 7.78 ms (1.05×) | 126 ms | 134 ms (1.06×) |
| Radiance | | 1.53 ms | 1.74 ms (1.14×) | 24.5 ms | 28.4 ms (1.16×) | 387 ms | 449 ms (1.16×) |
| Tga | | 59.7 µs | 73.1 µs (1.22×) | 1.17 ms | 1.31 ms (1.13×) | 22.1 ms | 18.2 ms (0.83×) |
| Tiff | lossless | 1.43 ms | 1.50 ms (1.05×) | 9.53 ms | 9.97 ms (1.05×) | 136 ms | 158 ms (1.16×) |
| Tiff | lossy | 217 µs | 313 µs (1.45×) | 2.19 ms | 3.18 ms (1.45×) | 38.1 ms | 48.6 ms (1.28×) |
| WebP | lossless | 52.5 ms | 52.6 ms (1.00×) | 406 ms | 392 ms (0.97×) | 5.06 s | 5.05 s (1.00×) |
| WebP | lossy | 3.21 ms | 3.32 ms (1.03×) | 49.0 ms | 49.9 ms (1.02×) | 749 ms | 759 ms (1.01×) |

#### Lossy and lossless

Eight formats can be written both ways, and have two rows in the tables above and in those of
[File sizes](#file-sizes) and [Managed memory](#managed-memory). An application chooses the way with an
[encoder option](#encoder-options); every other option is at its default:

| Format | Lossless | Lossy |
|---|---|---|
| AVIF, HEIC, JPEG XL, WebP | `Lossless` = true, the default | `Lossless` = false, with `ImageQuality` 0.75 |
| JPEG 2000 | `Lossless` = true, the default | `Lossless` = false, with `ImageQuality` 0.9 |
| JPEG | `Process` = 2, the lossless process | `Process` = 0, baseline, the default, with `ImageQuality` 0.9 |
| TIFF | `TiffCompressionMethod` = 0, chosen by the encoder, the default | `TiffCompressionMethod` = 9, JPEG, with `ImageQuality` 0.9 |
| OpenEXR | `Compression` = 3, Zip, the default | `Compression` = 8, DWAA, with `DwaCompressionLevel` 45 |

What the lossy way changes for the codec:

- **Size.** The lossy file is between a hundredth and a fifth of the lossless one: 1 to 2 percent for AVIF and WebP,
  3 to 5 for JPEG XL, 4 to 7 for JPEG and TIFF, 14 to 18 for JPEG 2000 and HEIC, 21 for OpenEXR. The image of the
  benchmarks is synthetic, with smooth gradients and little noise, which a lossy encoder stores in far fewer bytes
  than a photo: read the ratios as those of this image.
- **Encoding.** Lossy is faster everywhere but in OpenEXR at 256²: 2 to 21 times for WebP, JPEG XL, JPEG, TIFF and
  JPEG 2000, 1.7 to 2.2 times for AVIF, whose lossy way takes a lower effort, 1.4 to 1.6 times for OpenEXR from
  1024², and 1.3 times for HEIC.
- **Decoding.** A lossy file decodes faster: 7 to 14 times for AVIF and JPEG, 1.7 to 7 times for HEIC, JPEG 2000,
  JPEG XL and WebP. Not in OpenEXR, where DWAA takes about twice as long as Zip, and not in TIFF, where JPEG strips
  take 10 to 45 percent longer than the lossless ones.

The tables of the other sections use the defaults, which are the lossless way for all of these formats but JPEG.
The texture formats DDS and KTX 2.0 have one row: their lossy way is a block compression for graphics hardware,
chosen with the texture format.

#### The tiles and the effort of AVIF and HEIC

The HEVC and the AV1 encoder of the imaging library search long for the smallest file, and with the defaults of the
library on one thread. The codecs do not take those defaults. An image is divided into tiles, which are encoded on
several [threads](#threads) (`AutoTiling` for AVIF, `GridTileWidth` and `GridTileHeight` for HEIC), and the
`Effort` is lower: 3 for HEIC and 4 for lossy AVIF, where the library takes 5. Lossless AVIF stays at 5, below which
its files are half as large again.

The codec at 4096², compiled by the JIT, with the defaults of the library (measured on 2026-12-31, when they were
those of the codec) and with its own:

| Format | Way | Library defaults | Codec defaults | File, library defaults | File, codec defaults |
|---|---|---:|---:|---:|---:|
| Avif | lossless | 29.2 s | 8.10 s | 13.4 MB | 13.4 MB |
| Avif | lossy | 24.1 s | 4.84 s | 210 KB | 214 KB |
| Heic | lossless | 32.7 s | 2.06 s | 21.6 MB | 22.3 MB |
| Heic | lossy | 27.2 s | 1.56 s | 3.79 MB | 3.70 MB |

- The files stay within 4 percent. The lossy HEIC is 0.2 dB further from the image (a PSNR of 43.2 dB against
  43.4 dB), the lossy AVIF as close as before (39.7 dB).
- An image of less than 524,288 pixels is one AVIF tile, and an HEIC image of up to 512 by 512 pixels is not a grid:
  there only the effort counts. At 256² HEIC takes 62 ms instead of 135 ms lossless and 47 ms instead of 111 ms
  lossy, lossy AVIF 121 ms instead of 230 ms, and lossless AVIF as long as before.
- The tiles are decoded on several threads too. AVIF decodes 2.6 to 3.7 times faster from 1024², and HEIC 1.2 to
  1.4 times faster at 4096². At 1024² HEIC decodes 7 percent slower lossy and 38 percent slower lossless: the four
  tiles of the grid keep four threads busy, where the rows of blocks of a whole image kept eight.

#### File sizes

The files the encoders write from the image of the benchmarks, 1 KB being 1024 bytes. In parentheses: the size of
the file of the codec divided by the size of the file of Windows.

| Format | Way | Pixels | 256² Windows | 256² codec | 1024² Windows | 1024² codec | 4096² Windows | 4096² codec |
|---|---|---|---:|---:|---:|---:|---:|---:|
| Ani | | 32-bit | | 72.5 KB | | | | |
| Avif | lossless | 32-bit | | 68.2 KB | | 932 KB | | 13.4 MB |
| Avif | lossy | 32-bit | | 1.04 KB | | 14.4 KB | | 214 KB |
| Bmp | | 32-bit | | 256 KB | | 4.00 MB | | 64.0 MB |
| Bmp | | 24-bit | 192 KB | 192 KB (1.00×) | 3.00 MB | 3.00 MB (1.00×) | 48.0 MB | 48.0 MB (1.00×) |
| Cineon | | 24-bit | | 258 KB | | 4.00 MB | | 64.0 MB |
| Cur | | 32-bit | | 72.4 KB | | | | |
| Dds | | 32-bit | | 256 KB | | 4.00 MB | | 64.0 MB |
| Dng | | 24-bit | | 98.5 KB | | 1.51 MB | | 24.1 MB |
| Dpx | | 32-bit | | 200 KB | | 3.01 MB | | 48.0 MB |
| Gif | | 32-bit | | 27.5 KB | | 232 KB | | 4.37 MB |
| Heic | lossless | 32-bit | | 93.1 KB | | 1.41 MB | | 22.3 MB |
| Heic | lossy | 32-bit | | 15.8 KB | | 242 KB | | 3.70 MB |
| Ico | | 32-bit | | 72.4 KB | | | | |
| Jpeg | lossless | 24-bit | | 97.3 KB | | 1.51 MB | | 24.2 MB |
| Jpeg | lossy | 24-bit | 9.66 KB | 6.95 KB (0.72×) | 128 KB | 88.0 KB (0.69×) | 1.91 MB | 1.27 MB (0.66×) |
| Jpeg2000 | lossless | 32-bit | | 41.5 KB | | 598 KB | | 8.37 MB |
| Jpeg2000 | lossy | 32-bit | | 5.65 KB | | 84.6 KB | | 1.32 MB |
| JpegXl | lossless | 32-bit | | 27.6 KB | | 428 KB | | 6.57 MB |
| JpegXl | lossy | 32-bit | | 1.34 KB | | 10.6 KB | | 194 KB |
| Ktx2 | | 32-bit | | 256 KB | | 4.00 MB | | 64.0 MB |
| OpenExr | lossless | 128-bit float | | 339 KB | | 4.53 MB | | 66.4 MB |
| OpenExr | lossy | 128-bit float | | 69.5 KB | | 983 KB | | 14.1 MB |
| Png | | 32-bit | | 72.4 KB | | 0.98 MB | | 12.9 MB |
| Png | | 24-bit | 68.9 KB | 70.0 KB (1.02×) | 972 KB | 925 KB (0.95×) | 12.5 MB | 11.7 MB (0.94×) |
| Pnm | | 32-bit | | 256 KB | | 4.00 MB | | 64.0 MB |
| Psd | | 32-bit | | 194 KB | | 3.01 MB | | 48.1 MB |
| Qoi | | 32-bit | | 108 KB | | 1.56 MB | | 21.3 MB |
| Radiance | | 128-bit float | | 199 KB | | 3.08 MB | | 49.3 MB |
| Tga | | 32-bit | | 256 KB | | 4.00 MB | | 64.0 MB |
| Tiff | lossless | 32-bit | | 166 KB | | 1.95 MB | | 25.6 MB |
| Tiff | lossy | 32-bit | | 7.18 KB | | 88.3 KB | | 1.27 MB |
| Tiff | lossless | 24-bit | 79.3 KB | 160 KB (2.02×) | 1.12 MB | 2.08 MB (1.86×) | 15.9 MB | 30.3 MB (1.91×) |
| WebP | lossless | 32-bit | | 43.5 KB | | 604 KB | | 7.71 MB |
| WebP | lossy | 32-bit | | 868 B | | 7.54 KB | | 87.1 KB |

- *Pixels* is what the encoder is given. Against the library that is the first pixel format of its list: 32-bit BGRA
  for most, 24-bit RGB for JPEG, DNG and Cineon, 128-bit float RGBA for OpenEXR and Radiance HDR. Against Windows
  both encoders get 24-bit pixels, which gives BMP, PNG and TIFF a second row. The image is opaque, so the alpha
  channel of the 32-bit rows holds nothing: a BMP is a third larger for it and a PNG 3 to 10 percent, and a TIFF
  comes out between 4 percent larger and 16 percent smaller.
- The encoders of Windows are those of the four formats the benchmarks
  [compare with Windows](#against-the-codecs-of-windows), each with one way of writing. Every encoder writes with
  its defaults: the JPEG of the codec is about 0.7 times the size of the one of Windows, its TIFF about twice, its
  PNG within 6 percent, and a BMP is the same size.
- The library and the codec write files of the same size, in every case.
- The decode benchmarks read files the library writes from the same image in 32-bit RGBA, whatever pixels the
  encoder prefers. They have the sizes of this table, with one exception: the lossless OpenEXR written from 8-bit
  pixels is half as large as the one written from floats (163 KB, 2.27 MB and 33.2 MB).

#### Managed memory

The bytes allocated on the garbage-collected heap by one operation, in the same runs. The pixels of a frame that the
codec keeps in native memory are not counted, and neither is anything Windows allocates. The library decodes into a
managed image, and when encoding its number includes the `MemoryStream` that receives the file; the codec writes
to the stream of the caller.

Decoding:

| Format | Way | 256² library | 256² codec | 1024² library | 1024² codec | 4096² library | 4096² codec |
|---|---|---:|---:|---:|---:|---:|---:|
| Ani | | 7.98 KB | 16.1 KB | | | | |
| Avif | lossless | 15.2 KB | 26.9 KB | 3.02 MB | 1.04 MB | 170 MB | 119 MB |
| Avif | lossy | 20.0 KB | 32.0 KB | 3.03 MB | 40.2 KB | 97.3 MB | 49.3 MB |
| Bmp | | 4.88 KB | 14.8 KB | 4.89 KB | 14.8 KB | 52.0 MB | 14.6 KB |
| Cineon | | 4.29 KB | 13.9 KB | 4.42 KB | 13.6 KB | 84.0 MB | 15.5 KB |
| Cur | | 5.49 KB | 13.6 KB | | | | |
| Dds | | 3.68 KB | 12.0 KB | 3.68 KB | 11.9 KB | 52.0 MB | 116 MB |
| Dng | | 30.5 KB | 52.4 KB | 4.15 MB | 4.17 MB | 258 MB | 258 MB |
| Dpx | | 3.92 KB | 13.2 KB | 3.94 KB | 13.3 KB | 36.0 MB | 13.5 KB |
| Gif | | 5.43 KB | 14.7 KB | 5.45 KB | 15.1 KB | 116 MB | 52.0 MB |
| Heic | lossless | 31.0 KB | 43.2 KB | 3.06 MB | 78.2 KB | 88.0 MB | 40.0 MB |
| Heic | lossy | 31.8 KB | 44.0 KB | 63.4 KB | 79.2 KB | 51.1 MB | 3.11 MB |
| Ico | | 5.49 KB | 13.6 KB | | | | |
| Jpeg | lossless | 10.5 KB | 19.2 KB | 10.7 KB | 19.0 KB | 36.0 MB | 26.2 KB |
| Jpeg | lossy | 36.8 KB | 45.5 KB | 44.1 KB | 52.7 KB | 44.1 MB | 93.5 KB |
| Jpeg2000 | lossless | 55.7 KB | 65.7 KB | 10.7 MB | 6.64 MB | 351 MB | 287 MB |
| Jpeg2000 | lossy | 56.1 KB | 66.9 KB | 8.12 MB | 4.12 MB | 323 MB | 259 MB |
| JpegXl | lossless | 10.5 KB | 19.4 KB | 16.2 MB | 12.3 MB | 331 MB | 271 MB |
| JpegXl | lossy | 24.9 KB | 33.9 KB | 25.0 MB | 21.0 MB | 403 MB | 336 MB |
| Ktx2 | | 4.84 KB | 16.0 KB | 4.84 KB | 16.0 KB | 52.0 MB | 52.0 MB |
| OpenExr | lossless | 13.6 KB | 24.9 KB | 12.0 MB | 25.0 KB | 256 MB | 90.4 KB |
| OpenExr | lossy | 50.1 KB | 61.5 KB | 16.1 MB | 90.4 KB | 274 MB | 17.5 MB |
| Png | | 4.13 KB | 12.8 KB | 4.18 KB | 12.5 KB | 52.0 MB | 13.4 KB |
| Pnm | | 4.67 KB | 15.6 KB | 4.68 KB | 15.6 KB | 52.0 MB | 116 MB |
| Psd | | 4.84 KB | 13.5 KB | 4.86 KB | 13.2 KB | 84.0 MB | 36.0 MB |
| Qoi | | 3.73 KB | 12.5 KB | 3.78 KB | 12.3 KB | 52.0 MB | 13.8 KB |
| Radiance | | 7.25 KB | 19.5 KB | 4.01 MB | 19.9 KB | 244 MB | 20.5 KB |
| Tga | | 3.68 KB | 12.3 KB | 3.68 KB | 12.4 KB | 52.0 MB | 12.2 KB |
| Tiff | lossless | 43.7 KB | 54.3 KB | 118 KB | 129 KB | 52.6 MB | 52.6 MB |
| Tiff | lossy | 24.7 KB | 41.6 KB | 24.2 KB | 41.0 KB | 36.0 MB | 36.0 MB |
| WebP | lossless | 7.28 KB | 15.9 KB | 7.73 KB | 16.1 KB | 116 MB | 72.0 MB |
| WebP | lossy | 8.47 KB | 17.1 KB | 9.11 KB | 17.7 KB | 36.0 MB | 16.1 MB |

Encoding:

| Format | Way | 256² library | 256² codec | 1024² library | 1024² codec | 4096² library | 4096² codec |
|---|---|---:|---:|---:|---:|---:|---:|
| Ani | | 273 KB | 215 KB | | | | |
| Avif | lossless | 242 KB | 88.7 KB | 13.8 MB | 11.9 MB | 357 MB | 325 MB |
| Avif | lossy | 50.2 KB | 67.1 KB | 2.62 MB | 2.63 MB | 182 MB | 182 MB |
| Bmp | | 457 KB | 26.0 KB | 7.76 MB | 25.9 KB | 127 MB | 25.9 KB |
| Cineon | | 966 KB | 17.1 KB | 8.19 MB | 17.0 KB | 132 MB | 20.5 KB |
| Cur | | 270 KB | 210 KB | | | | |
| Dds | | 966 KB | 19.0 KB | 15.9 MB | 18.7 KB | 384 MB | 128 MB |
| Dng | | 333 KB | 53.1 KB | 6.40 MB | 474 KB | 55.2 MB | 7.04 MB |
| Dpx | | 462 KB | 24.6 KB | 8.14 MB | 24.3 KB | 140 MB | 25.8 KB |
| Gif | | 103 KB | 36.8 KB | 469 KB | 37.2 KB | 16.0 MB | 41.8 KB |
| Heic | lossless | 212 KB | 41.1 KB | 17.4 MB | 13.5 MB | 149 MB | 85.5 MB |
| Heic | lossy | 37.0 KB | 37.6 KB | 7.01 MB | 6.58 MB | 44.9 MB | 37.0 MB |
| Ico | | 270 KB | 210 KB | | | | |
| Jpeg | lossless | 225 KB | 48.2 KB | 4.04 MB | 48.4 KB | 66.6 MB | 57.7 KB |
| Jpeg | lossy | 86.6 KB | 81.6 KB | 262 KB | 85.4 KB | 44.0 MB | 40.1 MB |
| Jpeg2000 | lossless | 143 KB | 118 KB | 2.09 MB | 170 KB | 116 MB | 84.3 MB |
| Jpeg2000 | lossy | 106 KB | 118 KB | 343 KB | 168 KB | 70.7 MB | 66.8 MB |
| JpegXl | lossless | 10.9 MB | 10.8 MB | 102 MB | 106 MB | 269 MB | 212 MB |
| JpegXl | lossy | 434 KB | 448 KB | 18.2 MB | 18.4 MB | 140 MB | 140 MB |
| Ktx2 | | 966 KB | 19.5 KB | 15.9 MB | 19.5 KB | 384 MB | 128 MB |
| OpenExr | lossless | 1.13 MB | 43.4 KB | 9.73 MB | 63.2 KB | 170 MB | 22.2 MB |
| OpenExr | lossy | 18.7 MB | 18.6 MB | 44.8 MB | 42.2 MB | 167 MB | 132 MB |
| Png | | 200 KB | 25.7 KB | 1.95 MB | 28.2 KB | 32.0 MB | 35.6 KB |
| Pnm | | 453 KB | 19.0 KB | 7.76 MB | 19.0 KB | 127 MB | 18.9 KB |
| Psd | | 456 KB | 18.7 KB | 7.98 MB | 18.7 KB | 128 MB | 22.6 KB |
| Qoi | | 247 KB | 15.1 KB | 4.62 MB | 14.8 KB | 42.6 MB | 16.6 KB |
| Radiance | | 458 KB | 17.6 KB | 8.25 MB | 17.6 KB | 150 MB | 25.3 KB |
| Tga | | 451 KB | 15.7 KB | 7.76 MB | 15.4 KB | 127 MB | 15.5 KB |
| Tiff | lossless | 258 KB | 24.7 KB | 5.82 MB | 53.1 KB | 76.9 MB | 387 KB |
| Tiff | lossy | 75.1 KB | 83.8 KB | 264 KB | 87.9 KB | 44.0 MB | 40.1 MB |
| WebP | lossless | 62.3 KB | 33.9 KB | 14.4 MB | 12.4 MB | 328 MB | 312 MB |
| WebP | lossy | 21.8 KB | 36.1 KB | 90.8 KB | 98.3 KB | 155 MB | 155 MB |

## Memory and limits

- A frame is decoded when its pixels are first asked for, not when the file is opened: opening a file only reads its
  header.
- A caller that asks for a whole frame in one `CopyPixels` call gets it decoded straight into its own buffer, and the
  frame keeps no pixels. A caller that comes back for the frame, or that copies it in bands, has it decoded once into
  native memory, outside the garbage-collected heap; that memory serves every later call and is freed when the frame
  is released.
- TIFF, ICO, CUR, DDS, KTX 2.0, Netpbm, ANI and DNG files can hold several images, or are only read whole: the
  imaging library decodes them into memory of its own, on the garbage-collected heap, and the pixels are copied from
  there.
- An encoder of a format that holds one image per file (BMP, JPEG, QOI, TGA and others) encodes a frame it gets in
  one piece during that call, from the memory of the caller, and keeps no copy: a whole frame in one `WritePixels`
  call, or a WIC bitmap (`IWICBitmap`) in the pixel format of the frame given to `WriteSource`. Pixels that arrive
  in bands or from any other source, pixels with an alpha channel for a format without transparency, and the frames
  of the formats that can hold several (they are written when it is known how many there are), live in native memory
  until they are written.
- Streams of the host are read and written through a 64 KB native buffer.
- While it writes a file of more than a megabyte, an encoder sizes the stream of the host ahead of the data
  (`IStream::SetSize`): to the size of the file where the pixels are stored as they are (BMP, TGA, Netpbm, DDS,
  KTX 2.0), otherwise to twice what is written so far. When the encoder is committed the stream gets the size of the
  file. A memory stream then does not move what it holds every time it grows, which a stream of
  `CreateStreamOnHGlobal` does at every write. A stream that cannot be sized is written as it comes.
- The imaging library works with pooled buffers. The pool keeps at most 16 MB and is emptied ten seconds after the
  last codec object is released.
- Each [thread](#threads) that works on an image has working memory of its own, so a large image takes more memory
  while several threads decode or encode it.
- A JPEG XL file tells whether it decodes at an eighth of its size only when it is decoded. A caller that asks for
  the closest size (`IWICBitmapSourceTransform::GetClosestSize`) of a file that turns out to have no reduced size
  has decoded the whole image by then; it is kept for the frame, which gives it out without decoding again.
- A decode may use up to half of the physical memory of the machine; a file that would need more is refused with
  `E_OUTOFMEMORY` instead of exhausting the process. A 32-bit process is further limited by its address space.
- A native AOT DLL cannot be unloaded: `DllCanUnloadNow` always answers `S_FALSE`.

Errors are reported as WIC results: `WINCODEC_ERR_UNKNOWNIMAGEFORMAT`, `WINCODEC_ERR_BADIMAGE` (damaged file),
`WINCODEC_ERR_UNSUPPORTEDOPERATION` (a feature of the format that is not implemented), `WINCODEC_ERR_STREAMREAD` /
`STREAMWRITE`, `WINCODEC_ERR_WRONGSTATE`, `E_OUTOFMEMORY`. No exception leaves the DLL.

## Logging

The codecs log to ETW, provider `{5749FF00-7C1E-4B5A-9D3F-5743A9C0D5E1}`: the number of [threads](#threads) a
program works with, codecs created, capability queries of WIC, files opened, frames decoded and files encoded with
their duration, registration, and every failure with its `HRESULT` and message. Nothing is formatted while no
session listens.

```powershell
logman start WicCodecsSharp -p "{5749FF00-7C1E-4B5A-9D3F-5743A9C0D5E1}" -o wic-codecs.etl -ets
```

```powershell
logman stop WicCodecsSharp -ets
```

```powershell
tracerpt wic-codecs.etl -o wic-codecs.xml -of XML
```

The events are plain text; PerfView and Windows Performance Analyzer show them too.

## When Windows has a codec too

When two decoders recognize a file, WIC asks each what it can do with that file (`QueryCapability`) and keeps the one
that answers the most; only between equal answers does the vendor an application prefers, or the order of
registration, decide. The decoders of this project declare everything they do: they decode every frame, enumerate
metadata blocks and give a thumbnail of each frame. That is more than the decoders of Windows declare for PNG, JPEG,
GIF, BMP, TIFF, ICO, DDS and WebP, so **a format you register is decoded by this project** in every application,
including those that ask WIC to prefer Microsoft's decoders, as WPF applications do. Observed on Windows 11 24H2 with
every format registered:

| File | Application without a preference | Application that prefers Microsoft (WPF) |
| --- | --- | --- |
| PNG, JPEG, GIF, BMP, TIFF, ICO, DDS, WebP, JPEG XL | this project | this project |
| AVIF, HEIC | this project | HEIF Image Extension of Windows, where installed |

- **Why answering more matters for PNG.** After asking several decoders, WIC initializes the one it keeps. The PNG
  decoder of Windows is already initialized by the question and refuses (`WINCODEC_ERR_WRONGSTATE`), so WIC fails to
  open any PNG file once a second PNG decoder is registered and the one of Windows is kept. The other decoders of
  Windows do not have this problem. Because the PNG decoder of this project answers more, it is the one WIC keeps.
- **HEIC in applications that prefer Microsoft.** The HEIF Image Extension answers as much as this project, so such
  applications keep getting it. Without the HEVC Video Extension it cannot decode `.heic` files, and WIC does not
  try another decoder. Explorer and applications without a preference get the decoder of this project.
- WebP, AVIF, HEIC, JPEG XL and DNG are decoded by Windows 11 itself or by extensions from the Microsoft Store on many
  machines. The installer selects these formats anyway; deselect a format to keep the decoder of Windows for it.

How WIC chooses is not documented beyond "the best match"; the above is what the trace of its calls shows, and it
may differ in other versions of Windows.

## Limitations

- Metadata cannot be written through WIC: the encoders take pixels, resolution and ICC profiles, but have no
  metadata query writer (`GetMetadataQueryWriter` answers `WINCODEC_ERR_UNSUPPORTEDOPERATION`), so EXIF and XMP of a
  source image are not carried over.
- The duration of animation frames is not exposed to readers through a metadata query; decoders hand out the
  composited frames.
- The thumbnail of a frame is the frame itself, reduced by WIC to at most 256 pixels on its longest side; thumbnails
  and previews stored in a file (HEIC, AVIF, DNG, OpenEXR, the EXIF of a JPEG) are not read. Decoders have no
  container thumbnail, preview or palette
  (`WINCODEC_ERR_CODECNOTHUMBNAIL`, `WINCODEC_ERR_UNSUPPORTEDOPERATION`, `WINCODEC_ERR_PALETTEUNAVAILABLE`); indexed
  images decode to true color.
- Images are not rotated by the decoder. The EXIF orientation is available to the application through the metadata
  query reader, as with the codecs of Windows.
- The DLL also exports the Brotli functions of the .NET runtime it contains; they are not part of its interface.
- The installers are not signed.

## Licence

[MIT](LICENSE)
