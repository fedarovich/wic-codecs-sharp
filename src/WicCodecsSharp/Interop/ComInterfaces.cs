using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WicCodecsSharp.Interop;

// Source-generated COM interfaces. Interface pointers are passed as raw nint values on purpose: the codecs control the
// lifetime of every COM reference they hold (see ComRuntime), which the shared runtime-callable-wrapper cache of the
// default marshaller would not allow.
//
// Interfaces implemented by the codecs convert exceptions to WIC HRESULTs with WicExceptionMarshaller.

/// <summary>COM IClassFactory.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("00000001-0000-0000-C000-000000000046")]
internal unsafe partial interface IClassFactory
{
    void CreateInstance(nint outer, Guid* riid, nint* ppv);

    void LockServer(int fLock);
}

/// <summary>COM IEnumUnknown.</summary>
[GeneratedComInterface]
[Guid("00000100-0000-0000-C000-000000000046")]
internal unsafe partial interface IEnumUnknown
{
    [PreserveSig]
    int Next(uint celt, nint* rgelt, uint* fetched);

    [PreserveSig]
    int Skip(uint celt);

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int Clone(nint* enumerator);
}

/// <summary>COM IStream (ISequentialStream methods first).</summary>
[GeneratedComInterface]
[Guid("0000000C-0000-0000-C000-000000000046")]
internal unsafe partial interface IStream
{
    [PreserveSig]
    int Read(void* pv, uint cb, uint* pcbRead);

    [PreserveSig]
    int Write(void* pv, uint cb, uint* pcbWritten);

    [PreserveSig]
    int Seek(long dlibMove, uint dwOrigin, ulong* plibNewPosition);

    [PreserveSig]
    int SetSize(ulong libNewSize);

    [PreserveSig]
    int CopyTo(nint pstm, ulong cb, ulong* pcbRead, ulong* pcbWritten);

    [PreserveSig]
    int Commit(uint grfCommitFlags);

    [PreserveSig]
    int Revert();

    [PreserveSig]
    int LockRegion(ulong libOffset, ulong cb, uint dwLockType);

    [PreserveSig]
    int UnlockRegion(ulong libOffset, ulong cb, uint dwLockType);

    [PreserveSig]
    int Stat(STATSTG* pstatstg, uint grfStatFlag);

    [PreserveSig]
    int Clone(nint* ppstm);
}

/// <summary>COM IPropertyBag2: the options of a frame encoder.</summary>
[GeneratedComInterface]
[Guid("22F55882-280B-11d0-A8A9-00A0C90C2004")]
internal unsafe partial interface IPropertyBag2
{
    [PreserveSig]
    int Read(uint count, PROPBAG2* properties, nint errorLog, VARIANT* values, int* errors);

    [PreserveSig]
    int Write(uint count, PROPBAG2* properties, VARIANT* values);

    [PreserveSig]
    int CountProperties(uint* count);

    [PreserveSig]
    int GetPropertyInfo(uint index, uint count, PROPBAG2* properties, uint* returned);

    [PreserveSig]
    int LoadObject(char* name, uint hint, nint unknown, nint errorLog);
}

/// <summary>WIC IWICBitmapSource.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94")]
internal unsafe partial interface IWICBitmapSource
{
    void GetSize(uint* width, uint* height);

    void GetPixelFormat(Guid* pixelFormat);

    void GetResolution(double* dpiX, double* dpiY);

    void CopyPalette(nint palette);

    void CopyPixels(WICRect* rect, uint stride, uint bufferSize, byte* buffer);
}

/// <summary>WIC IWICBitmap: a bitmap source that keeps its pixels in memory and gives access to them.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("00000121-a8f2-4877-ba0a-fd2b6645fb94")]
internal unsafe partial interface IWICBitmap : IWICBitmapSource
{
    [PreserveSig]
    int Lock(WICRect* rect, uint flags, nint* bitmapLock);

    void SetPalette(nint palette);

    void SetResolution(double dpiX, double dpiY);
}

/// <summary>WIC IWICBitmapLock: the access to a rectangle of an <see cref="IWICBitmap"/>, held until it is released.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("00000123-a8f2-4877-ba0a-fd2b6645fb94")]
internal unsafe partial interface IWICBitmapLock
{
    [PreserveSig]
    int GetSize(uint* width, uint* height);

    [PreserveSig]
    int GetStride(uint* stride);

    [PreserveSig]
    int GetDataPointer(uint* bufferSize, byte** data);

    [PreserveSig]
    int GetPixelFormat(Guid* pixelFormat);
}

/// <summary>WIC IWICBitmapFrameDecode.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("3B16811B-6A43-4ec9-A813-3D930C13B940")]
internal unsafe partial interface IWICBitmapFrameDecode : IWICBitmapSource
{
    void GetMetadataQueryReader(nint* reader);

    void GetColorContexts(uint count, nint* contexts, uint* actualCount);

    void GetThumbnail(nint* thumbnail);
}

/// <summary>WIC IWICBitmapDecoder.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("9EDDE9E7-8DEE-47ea-99DF-E6FAF2ED44BF")]
internal unsafe partial interface IWICBitmapDecoder
{
    void QueryCapability(nint stream, uint* capability);

    void Initialize(nint stream, int cacheOptions);

    void GetContainerFormat(Guid* containerFormat);

    void GetDecoderInfo(nint* decoderInfo);

    void CopyPalette(nint palette);

    void GetMetadataQueryReader(nint* reader);

    void GetPreview(nint* preview);

    void GetColorContexts(uint count, nint* contexts, uint* actualCount);

    void GetThumbnail(nint* thumbnail);

    void GetFrameCount(uint* count);

    void GetFrame(uint index, nint* frame);
}

/// <summary>WIC IWICBitmapSourceTransform: decoding at a reduced size.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("3B16811B-6A43-4ec9-B713-3D5A0C13B940")]
internal unsafe partial interface IWICBitmapSourceTransform
{
    void CopyPixels(WICRect* rect, uint width, uint height, Guid* destinationFormat, int transform, uint stride, uint bufferSize, byte* buffer);

    void GetClosestSize(uint* width, uint* height);

    void GetClosestPixelFormat(Guid* destinationFormat);

    void DoesSupportTransform(int transform, int* isSupported);
}

/// <summary>WIC IWICMetadataBlockReader.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("FEAA2A8D-B3F3-43E4-B25C-D1DE990A1AE1")]
internal unsafe partial interface IWICMetadataBlockReader
{
    void GetContainerFormat(Guid* containerFormat);

    void GetCount(uint* count);

    void GetReaderByIndex(uint index, nint* reader);

    void GetEnumerator(nint* enumerator);
}

/// <summary>WIC IWICBitmapEncoder.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("00000103-a8f2-4877-ba0a-fd2b6645fb94")]
internal unsafe partial interface IWICBitmapEncoder
{
    void Initialize(nint stream, int cacheOption);

    void GetContainerFormat(Guid* containerFormat);

    void GetEncoderInfo(nint* encoderInfo);

    void SetColorContexts(uint count, nint* contexts);

    void SetPalette(nint palette);

    void SetThumbnail(nint thumbnail);

    void SetPreview(nint preview);

    void CreateNewFrame(nint* frame, nint* encoderOptions);

    void Commit();

    void GetMetadataQueryWriter(nint* writer);
}

/// <summary>WIC IWICBitmapFrameEncode.</summary>
[GeneratedComInterface(ExceptionToUnmanagedMarshaller = typeof(WicExceptionMarshaller))]
[Guid("00000105-a8f2-4877-ba0a-fd2b6645fb94")]
internal unsafe partial interface IWICBitmapFrameEncode
{
    void Initialize(nint encoderOptions);

    void SetSize(uint width, uint height);

    void SetResolution(double dpiX, double dpiY);

    void SetPixelFormat(Guid* pixelFormat);

    void SetColorContexts(uint count, nint* contexts);

    void SetPalette(nint palette);

    void SetThumbnail(nint thumbnail);

    void WritePixels(uint lineCount, uint stride, uint bufferSize, byte* pixels);

    void WriteSource(nint source, WICRect* rect);

    void Commit();

    void GetMetadataQueryWriter(nint* writer);
}

/// <summary>WIC IWICColorContext.</summary>
[GeneratedComInterface]
[Guid("3C613A02-34B2-44ea-9A7C-45AEA9C6FD6D")]
internal unsafe partial interface IWICColorContext
{
    void InitializeFromFilename(char* filename);

    void InitializeFromMemory(byte* buffer, uint size);

    void InitializeFromExifColorSpace(uint value);

    void GetType(int* type);

    void GetProfileBytes(uint size, byte* buffer, uint* actualSize);

    void GetExifColorSpace(uint* value);
}

/// <summary>WIC IWICBitmapScaler (the methods of IWICBitmapSource first).</summary>
[GeneratedComInterface]
[Guid("00000302-a8f2-4877-ba0a-fd2b6645fb94")]
internal unsafe partial interface IWICBitmapScaler
{
    void GetSize(uint* width, uint* height);

    void GetPixelFormat(Guid* pixelFormat);

    void GetResolution(double* dpiX, double* dpiY);

    void CopyPalette(nint palette);

    void CopyPixels(WICRect* rect, uint stride, uint bufferSize, byte* buffer);

    void Initialize(nint source, uint width, uint height, int mode);
}

/// <summary>WIC IWICComponentFactory (the methods of IWICImagingFactory first).</summary>
[GeneratedComInterface]
[Guid("412D0C3A-9650-44FA-AF5B-DD2A06C8E8FB")]
internal unsafe partial interface IWICComponentFactory
{
    void CreateDecoderFromFilename(char* filename, Guid* vendor, uint desiredAccess, int options, nint* decoder);

    void CreateDecoderFromStream(nint stream, Guid* vendor, int options, nint* decoder);

    void CreateDecoderFromFileHandle(nint handle, Guid* vendor, int options, nint* decoder);

    void CreateComponentInfo(Guid* clsid, nint* info);

    void CreateDecoder(Guid* containerFormat, Guid* vendor, nint* decoder);

    void CreateEncoder(Guid* containerFormat, Guid* vendor, nint* encoder);

    void CreatePalette(nint* palette);

    void CreateFormatConverter(nint* converter);

    void CreateBitmapScaler(nint* scaler);

    void CreateBitmapClipper(nint* clipper);

    void CreateBitmapFlipRotator(nint* rotator);

    void CreateStream(nint* stream);

    void CreateColorContext(nint* context);

    void CreateColorTransformer(nint* transformer);

    void CreateBitmap(uint width, uint height, Guid* pixelFormat, int option, nint* bitmap);

    void CreateBitmapFromSource(nint source, int option, nint* bitmap);

    void CreateBitmapFromSourceRect(nint source, uint x, uint y, uint width, uint height, nint* bitmap);

    void CreateBitmapFromMemory(uint width, uint height, Guid* pixelFormat, uint stride, uint bufferSize, byte* buffer, nint* bitmap);

    void CreateBitmapFromHBITMAP(nint bitmapHandle, nint paletteHandle, int options, nint* bitmap);

    void CreateBitmapFromHICON(nint icon, nint* bitmap);

    void CreateComponentEnumerator(uint componentTypes, uint options, nint* enumerator);

    void CreateFastMetadataEncoderFromDecoder(nint decoder, nint* fastEncoder);

    void CreateFastMetadataEncoderFromFrameDecode(nint frame, nint* fastEncoder);

    void CreateQueryWriter(Guid* metadataFormat, Guid* vendor, nint* queryWriter);

    void CreateQueryWriterFromReader(nint queryReader, Guid* vendor, nint* queryWriter);

    void CreateMetadataReader(Guid* metadataFormat, Guid* vendor, uint options, nint stream, nint* reader);

    void CreateMetadataReaderFromContainer(Guid* containerFormat, Guid* vendor, uint options, nint stream, nint* reader);

    void CreateMetadataWriter(Guid* metadataFormat, Guid* vendor, uint options, nint* writer);

    void CreateMetadataWriterFromReader(nint reader, Guid* vendor, nint* writer);

    void CreateQueryReaderFromBlockReader(nint blockReader, nint* queryReader);

    void CreateQueryWriterFromBlockWriter(nint blockWriter, nint* queryWriter);

    void CreateEncoderPropertyBag(PROPBAG2* options, uint count, nint* propertyBag);
}
