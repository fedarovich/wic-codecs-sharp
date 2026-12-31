using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Tests.Infrastructure;

/// <summary>WIC IWICMetadataQueryReader, which the tests ask WIC to build over the metadata blocks of a frame.</summary>
[GeneratedComInterface]
[Guid("30989668-E1C9-4597-B395-458EEDB808DF")]
internal unsafe partial interface IWICMetadataQueryReader
{
    void GetContainerFormat(Guid* containerFormat);

    void GetLocation(uint length, char* location, uint* actualLength);

    void GetMetadataByName(char* name, VARIANT* value);

    void GetEnumerator(nint* enumerator);
}

/// <summary>Small COM helpers of the tests.</summary>
internal static unsafe partial class Com
{
    public static readonly Guid IID_IWICMetadataQueryReader = new("30989668-E1C9-4597-B395-458EEDB808DF");

    /// <summary>Runs an action and returns the HRESULT of the exception it throws, or 0.</summary>
    public static int HResultOf(Action action)
    {
        try
        {
            action();
            return 0;
        }
        catch (Exception e)
        {
            return e.HResult;
        }
    }

    /// <summary>Returns the current COM reference count of an object.</summary>
    public static int ReferenceCount(nint pointer)
    {
        Marshal.AddRef(pointer);
        return Marshal.Release(pointer);
    }

    /// <summary>Calls QueryInterface and returns its HRESULT; a returned pointer is released.</summary>
    public static int QueryInterface(nint pointer, Guid iid)
    {
        var hresult = Marshal.QueryInterface(pointer, in iid, out var result);
        if (hresult >= 0)
        {
            Marshal.Release(result);
        }

        return hresult;
    }

    /// <summary>
    /// Creates an empty stream on global memory (CreateStreamOnHGlobal): the classic way to encode to memory, and a
    /// stream that moves all it holds whenever a write makes it grow.
    /// </summary>
    public static nint CreateGlobalMemoryStream()
    {
        nint stream;
        Marshal.ThrowExceptionForHR(CreateStreamOnHGlobal(0, 1, &stream));
        return stream;
    }

    [LibraryImport("ole32.dll")]
    private static partial int CreateStreamOnHGlobal(nint global, int deleteOnRelease, nint* stream);

    /// <summary>Creates a WIC bitmap over a copy of pixels, as a foreign IWICBitmapSource.</summary>
    public static nint CreateWicBitmap(int width, int height, Guid pixelFormat, byte[] pixels, int stride)
    {
        var factory = ComRuntime.CreateFactory();
        try
        {
            nint bitmap;
            fixed (byte* buffer = pixels)
            {
                factory.CreateBitmapFromMemory((uint)width, (uint)height, &pixelFormat, (uint)stride, (uint)pixels.Length, buffer, &bitmap);
            }

            return bitmap;
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    /// <summary>Copies the pixels of any IWICBitmapSource.</summary>
    public static byte[] CopyPixels(nint source, int stride, int height)
    {
        var bitmap = ComRuntime.Wrap<IWICBitmapSource>(source);
        try
        {
            var pixels = new byte[stride * height];
            fixed (byte* buffer = pixels)
            {
                bitmap.CopyPixels(null, (uint)stride, (uint)pixels.Length, buffer);
            }

            return pixels;
        }
        finally
        {
            ComRuntime.Release(bitmap);
        }
    }
}
