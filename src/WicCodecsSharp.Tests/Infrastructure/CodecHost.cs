using System.Runtime.InteropServices;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Tests.Infrastructure;

/// <summary>
/// Creates the COM objects of the codecs without registering them. By default the tests call the managed build of the
/// codec DLL; when the environment variable <c>WICCODECSSHARP_NATIVE_DLL</c> holds the path of a published native AOT
/// DLL, the same tests load that DLL and call its <c>DllGetClassObject</c> export, as COM would.
/// </summary>
internal static unsafe class CodecHost
{
    /// <summary>The environment variable that selects the native AOT DLL to test.</summary>
    public const string NativeDllVariable = "WICCODECSSHARP_NATIVE_DLL";

    private static readonly delegate* unmanaged[Stdcall]<Guid*, Guid*, nint*, int> s_getClassObject = LoadNative();

    /// <summary>Gets the full path of the native DLL the tests run against, or <see langword="null"/> for the managed build.</summary>
    public static string? NativePath { get; private set; }

    /// <summary>Gets a value indicating whether the tests run against the native AOT DLL.</summary>
    public static bool IsNative => s_getClassObject is not null;

    /// <summary>Creates a codec through its class factory.</summary>
    /// <param name="clsid">The CLSID of a decoder or of an encoder.</param>
    /// <param name="iid">The interface to return.</param>
    /// <returns>An owned interface pointer.</returns>
    public static nint CreateInstance(Guid clsid, Guid iid)
    {
        var factory = ComRuntime.Attach<IClassFactory>(GetClassFactory(clsid));
        try
        {
            nint result;
            factory.CreateInstance(0, &iid, &result);
            return result;
        }
        finally
        {
            ComRuntime.Release(factory);
        }
    }

    /// <summary>Calls <c>DllGetClassObject</c> and returns its HRESULT.</summary>
    /// <param name="clsid">The CLSID asked for.</param>
    /// <param name="factory">Receives the class factory.</param>
    /// <returns>The HRESULT.</returns>
    public static int TryGetClassFactory(Guid clsid, out nint factory)
    {
        var iid = WicGuids.IID_IClassFactory;
        nint result;
        var hresult = s_getClassObject is not null ? s_getClassObject(&clsid, &iid, &result) : Exports.GetClassObject(&clsid, &iid, &result);
        factory = result;
        return hresult;
    }

    private static nint GetClassFactory(Guid clsid)
    {
        Marshal.ThrowExceptionForHR(TryGetClassFactory(clsid, out var factory));
        return factory;
    }

    private static delegate* unmanaged[Stdcall]<Guid*, Guid*, nint*, int> LoadNative()
    {
        // The codecs turn exceptions into HRESULTs; with WICCODECSSHARP_TEST_TRACE=1 the managed build prints them first
        if (Environment.GetEnvironmentVariable("WICCODECSSHARP_TEST_TRACE") == "1")
        {
            AppDomain.CurrentDomain.FirstChanceException += (_, e) => Console.Error.WriteLine($"[first chance] {e.Exception.GetType().Name}: {e.Exception.Message}");
        }

        var path = Environment.GetEnvironmentVariable(NativeDllVariable);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        NativePath = Path.GetFullPath(path);
        var library = NativeLibrary.Load(NativePath);
        return (delegate* unmanaged[Stdcall]<Guid*, Guid*, nint*, int>)NativeLibrary.GetExport(library, "DllGetClassObject");
    }
}
