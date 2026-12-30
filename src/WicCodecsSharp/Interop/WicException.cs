using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Diagnostics;

namespace WicCodecsSharp.Interop;

/// <summary>An error reported to the caller of a codec as a specific HRESULT.</summary>
internal sealed class WicException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="WicException"/> class.</summary>
    /// <param name="hresult">The HRESULT returned to the COM caller.</param>
    /// <param name="message">A message for the diagnostic log.</param>
    public WicException(int hresult, string? message = null)
        : base(message ?? $"WIC error 0x{hresult:X8}")
    {
        HResult = hresult;
    }

    /// <summary>Throws when <paramref name="hresult"/> is a failure code.</summary>
    /// <param name="hresult">The HRESULT of a COM call.</param>
    public static void ThrowIfFailed(int hresult)
    {
        if (hresult < 0)
        {
            throw new WicException(hresult);
        }
    }
}

/// <summary>Maps the exceptions of the imaging library and of .NET to WIC HRESULTs.</summary>
internal static class ErrorMapper
{
    /// <summary>Returns the HRESULT a COM caller receives for <paramref name="exception"/>, and logs the failure.</summary>
    /// <param name="exception">The exception that left a codec method.</param>
    /// <returns>A failure HRESULT.</returns>
    public static int ToHResult(Exception exception)
    {
        var hresult = Map(exception);
        CodecEventSource.Log.Failure(hresult, exception.GetType().Name, exception.Message);
        return hresult;
    }

    private static int Map(Exception exception) => exception switch
    {
        WicException e => e.HResult,
        UnknownImageFormatException => HResults.WINCODEC_ERR_UNKNOWNIMAGEFORMAT,
        InvalidImageContentException => HResults.WINCODEC_ERR_BADIMAGE,
        UnsupportedImageFeatureException => HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION,
        ImageResourceLimitException e => e.Kind switch
        {
            ImageResourceLimitKind.Width or ImageResourceLimitKind.Height or ImageResourceLimitKind.FramePixels
                or ImageResourceLimitKind.TotalPixels or ImageResourceLimitKind.Frames => HResults.WINCODEC_ERR_IMAGESIZEOUTOFRANGE,
            ImageResourceLimitKind.MetadataBytes => HResults.WINCODEC_ERR_TOOMUCHMETADATA,
            _ => HResults.E_OUTOFMEMORY,
        },
        ImageException => HResults.WINCODEC_ERR_BADIMAGE,
        OutOfMemoryException => HResults.E_OUTOFMEMORY,
        OperationCanceledException => HResults.E_ABORT,
        ObjectDisposedException => HResults.WINCODEC_ERR_WRONGSTATE,
        EndOfStreamException => HResults.WINCODEC_ERR_STREAMREAD,
        IOException e => e.HResult is < 0 and not unchecked((int)0x80131620) ? e.HResult : HResults.WINCODEC_ERR_STREAMREAD,
        ArgumentNullException => HResults.E_POINTER,
        ArgumentException => HResults.WINCODEC_ERR_INVALIDPARAMETER,
        NullReferenceException => HResults.E_POINTER,
        NotImplementedException => HResults.E_NOTIMPL,
        NotSupportedException => HResults.WINCODEC_ERR_UNSUPPORTEDOPERATION,
        OverflowException => HResults.WINCODEC_ERR_VALUEOVERFLOW,
        InvalidOperationException => HResults.WINCODEC_ERR_WRONGSTATE,
        UnauthorizedAccessException => HResults.E_ACCESSDENIED,
        COMException e when e.HResult < 0 => e.HResult,
        _ => HResults.WINCODEC_ERR_INTERNALERROR,
    };
}

/// <summary>
/// The exception marshaller of the COM interfaces the codecs implement: an exception that leaves a method becomes the
/// HRESULT of <see cref="ErrorMapper"/>.
/// </summary>
[CustomMarshaller(typeof(Exception), MarshalMode.UnmanagedToManagedOut, typeof(WicExceptionMarshaller))]
internal static class WicExceptionMarshaller
{
    /// <summary>Converts an exception to the HRESULT returned to the COM caller.</summary>
    /// <param name="e">The exception.</param>
    /// <returns>The HRESULT.</returns>
    public static int ConvertToUnmanaged(Exception e) => ErrorMapper.ToHResult(e);
}
