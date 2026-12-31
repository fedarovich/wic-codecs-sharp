# WIC Codecs Sharp

Windows Imaging Component (WIC) codecs, decoders and encoders, for image formats Windows does not read or write
itself: AVIF, HEIC, JPEG XL, JPEG 2000, WebP, QOI, OpenEXR, Radiance HDR, PSD, DNG, TGA, Netpbm, DPX, Cineon, KTX 2.0,
animated cursors and more. Once a format is registered, applications that use WIC to read and write images can open
and save it, and Explorer shows thumbnails of the files.

The codecs are written in C# on [Meziantou.Framework.Imaging](https://www.nuget.org/packages/Meziantou.Framework.Imaging),
a managed imaging library, and compiled with .NET native AOT into one self-contained `WicCodecsSharp.dll` per processor
architecture (x86, x64, ARM64). The DLL needs no .NET runtime on the machine. COM interop is source generated; there
is no reflection and no runtime code generation.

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
| JPEG XL | `JpegXl` | `.jxl` | animation | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray, 128bppRGBAFloat, 64bppRGBAHalf, 32bppGrayFloat | 32bppBGRA, 32bppRGBA, 24bppRGB, 8bppGray, 64bppRGBA, 48bppRGB, 16bppGray | yes |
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
  is what makes thumbnails of very large files cheap.
- **Thumbnails**: every frame gives a thumbnail (`IWICBitmapFrameDecode::GetThumbnail`) of at most 256 pixels, decoded
  at a reduced size where the format allows.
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
| `WicCodecsSharp-<version>-x64.msi` | 64-bit Windows on Intel/AMD | x64 and x86 codecs |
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
msiexec /i WicCodecsSharp-1.0.0-x64.msi /qn
```

installs the default formats for the current user. `ALLUSERS=1` installs for all users (from an elevated prompt), and
`ADDLOCAL` selects formats, by feature name: `Codecs` (the DLLs, always needed) and `Format<Key>` per format.

```powershell
msiexec /i WicCodecsSharp-1.0.0-x64.msi /qn ALLUSERS=1 ADDLOCAL=Codecs,FormatJpegXl,FormatAvif,FormatWebP
```

```powershell
msiexec /i WicCodecsSharp-1.0.0-x64.msi /qn ADDLOCAL=ALL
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
| Decoder | `IWICBitmapDecoder`, `IWICBitmapFrameDecode`, `IWICBitmapSourceTransform`, `IWICMetadataBlockReader` | frames, size, resolution, pixels in any offered pixel format, scaled decode (JPEG, JPEG 2000), ICC profiles (`GetColorContexts`), EXIF and XMP (`GetMetadataQueryReader`: `/ifd/...`, `/ifd/exif/...`, `/ifd/gps/...`, `/xmp/...`) |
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
| `Effort` | `VT_I4` | 5 | Compression effort: higher is slower and smaller. |
| `ChromaSubsampling` | `VT_UI1` | 0 | Chroma subsampling. (0 = Auto, 1 = Ratio444, 2 = Ratio422, 3 = Ratio420) |
| `BitDepth` | `VT_I4` | 0 | Sample precision: 8, 10 or 12. 0 = automatic. |
| `AllowBitDepthReduction` | `VT_BOOL` | true | Allows samples to be reduced to the bit depth the format stores. |
| `ClearTransparentColors` | `VT_BOOL` | false | Clears the color of fully transparent pixels. |
| `GridTileWidth` | `VT_I4` | 0 | Width of the tiles of a grid image; 0 = none. |
| `GridTileHeight` | `VT_I4` | 0 | Height of the tiles of a grid image; 0 = none. |
| `AutoTiling` | `VT_BOOL` | false | Splits large images into AV1 tiles. |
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
| `Effort` | `VT_I4` | 5 | Compression effort: higher is slower and smaller. |
| `ChromaSubsampling` | `VT_UI1` | 0 | Chroma subsampling. (0 = Auto, 1 = Ratio444, 2 = Ratio422, 3 = Ratio420) |
| `BitDepth` | `VT_I4` | 0 | Sample precision: 8, 10 or 12. 0 = automatic. |
| `AllowBitDepthReduction` | `VT_BOOL` | true | Allows samples to be reduced to the bit depth the format stores. |
| `ClearTransparentColors` | `VT_BOOL` | false | Clears the color of fully transparent pixels. |
| `GridTileWidth` | `VT_I4` | 0 | Width of the tiles of a grid image; 0 = none. |
| `GridTileHeight` | `VT_I4` | 0 | Height of the tiles of a grid image; 0 = none. |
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
| Vendor (`VendorGUID` of every codec) | `{57490000-7C1E-4B5A-9D3F-5743A9C0D5E1}` |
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
| `-SkipInstaller` | Publishes the DLLs only: `artifacts/<flavor>/bin/<arch>/WicCodecsSharp.dll`. |
| `-AcceptWixEula` | States that you accept the WiX 7 licence. |

A single DLL without the script:

```powershell
dotnet publish src/WicCodecsSharp/WicCodecsSharp.csproj -c Release -r win-x64 -o artifacts/dll
```

**Without HEIC.** Define the preprocessor symbol `NO_HEIC_SUPPORT` in the project settings (`DefineConstants`), or pass
`-p:NoHeicSupport=true`, which defines it. The HEIC codec is then not compiled, and the HEVC decoder and encoder of the
imaging library are left out of the DLL: the decoder through the feature switch of the library, the encoder through
`src/WicCodecsSharp/NoHeic.Substitutions.xml`. The publish fails if the native binary still contains either.

The repository:

| | |
|---|---|
| `src/WicCodecsSharp` | The codecs. `Formats/FormatRegistry.cs` is the table every format is described in; registration, the installer and the tables of this README derive from it. |
| `src/WicCodecsSharp.Tests` | Tests (TUnit). |
| `src/WicCodecsSharp.Benchmarks` | Benchmarks (BenchmarkDotNet). |
| `src/WicCodecsSharp.RegGen` | Generates the registration of the installer (`wxs`) and the tables of this README (`readme`, `check`). |
| `src/WicCodecsSharp.Installer` | The WiX installer. |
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

The benchmarks measure decoding and encoding of every format at 256², 1024² and 4096² pixels, with allocations:
the codec through COM against the imaging library called directly, and against the codec of Windows for the formats
Windows has one for.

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
| `WICCODECSSHARP_NATIVE_DLL` | Measures a published native AOT DLL instead of the JIT-compiled codec. |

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
- A decode may use up to half of the physical memory of the machine; a file that would need more is refused with
  `E_OUTOFMEMORY` instead of exhausting the process. A 32-bit process is further limited by its address space.
- A native AOT DLL cannot be unloaded: `DllCanUnloadNow` always answers `S_FALSE`.

Errors are reported as WIC results: `WINCODEC_ERR_UNKNOWNIMAGEFORMAT`, `WINCODEC_ERR_BADIMAGE` (damaged file),
`WINCODEC_ERR_UNSUPPORTEDOPERATION` (a feature of the format that is not implemented), `WINCODEC_ERR_STREAMREAD` /
`STREAMWRITE`, `WINCODEC_ERR_WRONGSTATE`, `E_OUTOFMEMORY`. No exception leaves the DLL.

## Logging

The codecs log to ETW, provider `{5749FF00-7C1E-4B5A-9D3F-5743A9C0D5E1}`: codecs created, capability queries of WIC, files opened, frames decoded
and files encoded with their duration, registration, and every failure with its `HRESULT` and message. Nothing is
formatted while no session listens.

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
  stored in a file are not read. Decoders have no container thumbnail, preview or palette
  (`WINCODEC_ERR_CODECNOTHUMBNAIL`, `WINCODEC_ERR_UNSUPPORTEDOPERATION`, `WINCODEC_ERR_PALETTEUNAVAILABLE`); indexed
  images decode to true color.
- Images are not rotated by the decoder. The EXIF orientation is available to the application through the metadata
  query reader, as with the codecs of Windows.
- The DLL also exports the Brotli functions of the .NET runtime it contains; they are not part of its interface.
- The installers are not signed.

## Licence

[MIT](LICENSE)
