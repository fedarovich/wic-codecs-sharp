using System.Runtime.InteropServices;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Registration;

namespace WicCodecsSharp;

/// <summary>The exports of the in-process COM server.</summary>
internal static unsafe class Exports
{
    /// <summary>Returns the class factory of a codec.</summary>
    /// <param name="clsid">The CLSID of a decoder or of an encoder.</param>
    /// <param name="iid">The interface of the class factory to return, usually IClassFactory.</param>
    /// <param name="ppv">Receives the class factory.</param>
    /// <returns>An HRESULT.</returns>
    [UnmanagedCallersOnly(EntryPoint = "DllGetClassObject")]
    public static int DllGetClassObject(Guid* clsid, Guid* iid, nint* ppv) => GetClassObject(clsid, iid, ppv);

    /// <summary>Tells COM whether the DLL can be unloaded: never, a native AOT runtime cannot be torn down.</summary>
    /// <returns>S_FALSE.</returns>
    [UnmanagedCallersOnly(EntryPoint = "DllCanUnloadNow")]
    public static int DllCanUnloadNow() => HResults.S_FALSE;

    /// <summary>Registers the codecs (<c>regsvr32 WicCodecsSharp.dll</c>); see <see cref="Registrar"/>.</summary>
    /// <returns>An HRESULT.</returns>
    [UnmanagedCallersOnly(EntryPoint = "DllRegisterServer")]
    public static int DllRegisterServer()
    {
        try
        {
            Registrar.RegisterModule();
            return HResults.S_OK;
        }
        catch (Exception e)
        {
            return ErrorMapper.ToHResult(e);
        }
    }

    /// <summary>
    /// Registers the codecs with the path of another DLL in place of the path of this one: the DLL that applications
    /// load and that hands them this build of the codec, such as the loader of the x64 codec.
    /// </summary>
    /// <param name="modulePath">The full path of the DLL to register, terminated by a null character.</param>
    /// <returns>An HRESULT.</returns>
    [UnmanagedCallersOnly(EntryPoint = "DllRegisterServerAs")]
    public static int DllRegisterServerAs(char* modulePath)
    {
        try
        {
            if (modulePath is null)
            {
                return HResults.E_POINTER;
            }

            Registrar.RegisterModule(new string(modulePath));
            return HResults.S_OK;
        }
        catch (Exception e)
        {
            return ErrorMapper.ToHResult(e);
        }
    }

    /// <summary>Removes the registration of the codecs (<c>regsvr32 /u WicCodecsSharp.dll</c>).</summary>
    /// <returns>An HRESULT.</returns>
    [UnmanagedCallersOnly(EntryPoint = "DllUnregisterServer")]
    public static int DllUnregisterServer()
    {
        try
        {
            Registrar.UnregisterModule();
            return HResults.S_OK;
        }
        catch (Exception e)
        {
            return ErrorMapper.ToHResult(e);
        }
    }

    /// <summary>The implementation of <see cref="DllGetClassObject"/>, also called by code that hosts the codecs without COM registration.</summary>
    /// <param name="clsid">The CLSID of a decoder or of an encoder.</param>
    /// <param name="iid">The interface of the class factory to return.</param>
    /// <param name="ppv">Receives the class factory.</param>
    /// <returns>An HRESULT.</returns>
    internal static int GetClassObject(Guid* clsid, Guid* iid, nint* ppv)
    {
        if (ppv is null)
        {
            return HResults.E_POINTER;
        }

        *ppv = 0;
        if (clsid is null || iid is null)
        {
            return HResults.E_POINTER;
        }

        try
        {
            if (!FormatRegistry.TryFindClass(*clsid, out var format, out var isEncoder))
            {
                return HResults.CLASS_E_CLASSNOTAVAILABLE;
            }

            *ppv = CodecComWrappers.GetInterface(new ClassFactory(format, isEncoder), *iid);
            return HResults.S_OK;
        }
        catch (Exception e)
        {
            return ErrorMapper.ToHResult(e);
        }
    }
}
