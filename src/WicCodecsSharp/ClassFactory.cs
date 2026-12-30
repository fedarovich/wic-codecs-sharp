using System.Runtime.InteropServices.Marshalling;
using WicCodecsSharp.Decoding;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Encoding;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp;

/// <summary>The COM class factory of the decoder or of the encoder of one format.</summary>
[GeneratedComClass]
internal sealed unsafe partial class ClassFactory : IClassFactory, IComExposedObject
{
    private static readonly VtableSet s_vtables = VtableSet.Create(new ComInterfaceDefinition(WicGuids.IID_IClassFactory, typeof(IClassFactory), 5));

    private readonly FormatDescriptor _format;
    private readonly bool _isEncoder;

    /// <summary>Initializes a new instance of the <see cref="ClassFactory"/> class.</summary>
    /// <param name="format">The format of the codec.</param>
    /// <param name="isEncoder">Whether the factory creates encoders.</param>
    public ClassFactory(FormatDescriptor format, bool isEncoder)
    {
        _format = format;
        _isEncoder = isEncoder;
    }

    /// <inheritdoc />
    public VtableSet Vtables => s_vtables;

    /// <inheritdoc />
    public void CreateInstance(nint outer, Guid* riid, nint* ppv)
    {
        ArgumentNullException.ThrowIfNull(ppv);
        *ppv = 0;
        ArgumentNullException.ThrowIfNull(riid);
        if (outer != 0)
        {
            throw new WicException(HResults.CLASS_E_NOAGGREGATION);
        }

        IComExposedObject codec = _isEncoder ? new WicEncoder(_format) : new WicDecoder(_format);
        CodecEventSource.Log.CodecCreated(_format.Key, _isEncoder ? "Encoder" : "Decoder");
        *ppv = CodecComWrappers.GetInterface(codec, *riid);
    }

    /// <inheritdoc />
    public void LockServer(int fLock)
    {
        // The DLL never unloads (DllCanUnloadNow returns S_FALSE): there is nothing to lock
    }

    /// <inheritdoc />
    public void OnFinalRelease()
    {
    }
}
