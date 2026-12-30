using System.Collections;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using WicCodecsSharp.Diagnostics;

namespace WicCodecsSharp.Interop;

/// <summary>A managed object the codecs expose to COM callers.</summary>
internal interface IComExposedObject
{
    /// <summary>Gets the COM interfaces of the object.</summary>
    VtableSet Vtables { get; }

    /// <summary>
    /// Called when the last COM reference to the object is released. The object must release its native resources
    /// (streams, pixel buffers) here: COM callers expect a file to be closed when they release its decoder, not when a
    /// garbage collection happens to run.
    /// </summary>
    void OnFinalRelease();
}

/// <summary>One COM interface of an <see cref="IComExposedObject"/>.</summary>
/// <param name="Iid">The interface identifier answered by QueryInterface.</param>
/// <param name="InterfaceType">The source-generated interface that provides the virtual method table.</param>
/// <param name="SlotCount">The number of entries of the virtual method table, the three of IUnknown included.</param>
internal readonly record struct ComInterfaceDefinition(Guid Iid, Type InterfaceType, int SlotCount);

/// <summary>
/// The virtual method tables of a class exposed to COM: the tables of the source-generated interfaces, with
/// <c>IUnknown::Release</c> replaced by a function that notifies the object of its final release.
/// </summary>
internal sealed unsafe class VtableSet
{
    private VtableSet(ComWrappers.ComInterfaceEntry* entries, int count)
    {
        Entries = entries;
        Count = count;
    }

    /// <summary>Gets the interface entries given to <see cref="ComWrappers"/>.</summary>
    public ComWrappers.ComInterfaceEntry* Entries { get; }

    /// <summary>Gets the number of entries.</summary>
    public int Count { get; }

    /// <summary>Builds the tables of a class. The memory lives as long as the process.</summary>
    /// <param name="interfaces">The interfaces of the class.</param>
    /// <returns>The tables.</returns>
    public static VtableSet Create(params ReadOnlySpan<ComInterfaceDefinition> interfaces)
    {
        var count = interfaces.Length + 1;
        var entries = (ComWrappers.ComInterfaceEntry*)NativeMemory.AllocZeroed((nuint)count, (nuint)sizeof(ComWrappers.ComInterfaceEntry));

        // IUnknown itself: with CreateComInterfaceFlags.CallerDefinedIUnknown the identity pointer uses this table too
        ComWrappers.GetIUnknownImpl(out var queryInterface, out var addRef, out _);
        var unknown = (void**)NativeMemory.Alloc(3, (nuint)sizeof(void*));
        unknown[0] = (void*)queryInterface;
        unknown[1] = (void*)addRef;
        unknown[2] = CodecComWrappers.ReleaseHook;
        entries[0].IID = WicGuids.IID_IUnknown;
        entries[0].Vtable = (nint)unknown;

        var strategy = StrategyBasedComWrappers.DefaultIUnknownInterfaceDetailsStrategy;
        for (var i = 0; i < interfaces.Length; i++)
        {
            var definition = interfaces[i];
            var details = strategy.GetIUnknownDerivedDetails(definition.InterfaceType.TypeHandle)
                ?? throw new InvalidOperationException($"{definition.InterfaceType.Name} is not a generated COM interface.");
            var source = details.ManagedVirtualMethodTable;
            var table = (void**)NativeMemory.Alloc((nuint)definition.SlotCount, (nuint)sizeof(void*));
            new ReadOnlySpan<nint>(source, definition.SlotCount).CopyTo(new Span<nint>(table, definition.SlotCount));
            table[2] = CodecComWrappers.ReleaseHook;
            entries[i + 1].IID = definition.Iid;
            entries[i + 1].Vtable = (nint)table;
        }

        return new VtableSet(entries, count);
    }
}

/// <summary>
/// The <see cref="ComWrappers"/> of the objects the codecs expose (COM-callable wrappers). It differs from
/// <see cref="StrategyBasedComWrappers"/> in one way: the object is told when its last COM reference goes away.
/// </summary>
internal sealed unsafe class CodecComWrappers : ComWrappers
{
    private static readonly delegate* unmanaged[MemberFunction]<nint, uint> s_release = GetRuntimeRelease();

    /// <summary>Gets the instance that creates every COM-callable wrapper of the codecs.</summary>
    public static CodecComWrappers Instance { get; } = new();

    /// <summary>Gets the replacement of <c>IUnknown::Release</c>.</summary>
    public static void* ReleaseHook => (delegate* unmanaged[MemberFunction]<nint, uint>)&Release;

    /// <summary>Returns an owned COM reference to an interface of <paramref name="instance"/>.</summary>
    /// <param name="instance">The object to expose.</param>
    /// <param name="iid">The interface to return.</param>
    /// <returns>An interface pointer the caller must release.</returns>
    public static nint GetInterface(IComExposedObject instance, in Guid iid)
    {
        var unknown = Instance.GetOrCreateComInterfaceForObject(instance, CreateComInterfaceFlags.CallerDefinedIUnknown);
        var hresult = Marshal.QueryInterface(unknown, in iid, out var result);
        Marshal.Release(unknown);
        WicException.ThrowIfFailed(hresult);
        return result;
    }

    /// <inheritdoc />
    protected override ComInterfaceEntry* ComputeVtables(object obj, CreateComInterfaceFlags flags, out int count)
    {
        if (obj is IComExposedObject exposed)
        {
            var vtables = exposed.Vtables;
            count = vtables.Count;
            return vtables.Entries;
        }

        count = 0;
        return null;
    }

    /// <inheritdoc />
    protected override object? CreateObject(nint externalComObject, CreateObjectFlags flags) => null;

    /// <inheritdoc />
    protected override void ReleaseObjects(IEnumerable objects) => throw new NotSupportedException();

    private static delegate* unmanaged[MemberFunction]<nint, uint> GetRuntimeRelease()
    {
        GetIUnknownImpl(out _, out _, out var release);
        return (delegate* unmanaged[MemberFunction]<nint, uint>)release;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvMemberFunction)])]
    private static uint Release(nint thisPointer)
    {
        // The object is read before the count drops: the wrapper no longer roots it afterward
        IComExposedObject? instance = null;
        try
        {
            instance = ComInterfaceDispatch.GetInstance<object>((ComInterfaceDispatch*)thisPointer) as IComExposedObject;
        }
        catch (Exception e)
        {
            CodecEventSource.Log.Failure(HResults.WINCODEC_ERR_INTERNALERROR, e.GetType().Name, e.Message);
        }

        var count = s_release(thisPointer);
        if (count == 0 && instance is not null)
        {
            try
            {
                instance.OnFinalRelease();
            }
            catch (Exception e)
            {
                CodecEventSource.Log.Failure(HResults.WINCODEC_ERR_INTERNALERROR, e.GetType().Name, e.Message);
            }
        }

        return count;
    }
}

/// <summary>Helpers for the COM objects the codecs call (runtime-callable wrappers) and for native imports.</summary>
internal static unsafe partial class ComRuntime
{
    private static readonly StrategyBasedComWrappers s_wrappers = new();

    /// <summary>
    /// Wraps a COM pointer in a wrapper that is not shared with any other caller, so that <see cref="Release"/> ends
    /// exactly the reference taken here. The pointer of the caller is not consumed.
    /// </summary>
    /// <typeparam name="T">A source-generated COM interface.</typeparam>
    /// <param name="pointer">The COM pointer.</param>
    /// <returns>The wrapper.</returns>
    public static T Wrap<T>(nint pointer)
        where T : class
    {
        ArgumentNullException.ThrowIfNull((void*)pointer);
        return (T)s_wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
    }

    /// <summary>Wraps a COM pointer and releases the reference of the caller: the wrapper owns the object.</summary>
    /// <typeparam name="T">A source-generated COM interface.</typeparam>
    /// <param name="pointer">The COM pointer, consumed.</param>
    /// <returns>The wrapper.</returns>
    public static T Attach<T>(nint pointer)
        where T : class
    {
        try
        {
            return Wrap<T>(pointer);
        }
        finally
        {
            if (pointer != 0)
            {
                Marshal.Release(pointer);
            }
        }
    }

    /// <summary>Releases the COM references of a wrapper created by <see cref="Wrap"/> or <see cref="Attach"/>.</summary>
    /// <param name="wrapper">The wrapper, or <see langword="null"/>.</param>
    public static void Release(object? wrapper)
    {
        if (wrapper is ComObject comObject)
        {
            comObject.FinalRelease();
        }
    }

    /// <summary>Returns the COM pointer of an interface of a wrapper; the caller must release it.</summary>
    /// <param name="wrapper">A wrapper created by <see cref="Wrap"/> or <see cref="Attach"/>.</param>
    /// <param name="iid">The interface.</param>
    /// <returns>An owned interface pointer.</returns>
    public static nint GetPointer(object wrapper, in Guid iid)
    {
        var unknown = s_wrappers.GetOrCreateComInterfaceForObject(wrapper, CreateComInterfaceFlags.None);
        var hresult = Marshal.QueryInterface(unknown, in iid, out var result);
        Marshal.Release(unknown);
        WicException.ThrowIfFailed(hresult);
        return result;
    }

    /// <summary>Creates the WIC component factory.</summary>
    /// <returns>A factory to release with <see cref="Release"/>.</returns>
    public static IWICComponentFactory CreateFactory()
    {
        var clsid = WicGuids.CLSID_WICImagingFactory;
        var iid = WicGuids.IID_IWICComponentFactory;
        nint factory;
        WicException.ThrowIfFailed(CoCreateInstance(&clsid, 0, 1 /* CLSCTX_INPROC_SERVER */, &iid, &factory));
        return Attach<IWICComponentFactory>(factory);
    }

    /// <summary>Creates a COM memory stream holding a copy of <paramref name="data"/>.</summary>
    /// <param name="data">The content of the stream.</param>
    /// <returns>An owned IStream pointer positioned at its start.</returns>
    public static nint CreateMemoryStream(ReadOnlySpan<byte> data)
    {
        fixed (byte* pointer = data)
        {
            var stream = SHCreateMemStream(pointer, (uint)data.Length);
            return stream != 0 ? stream : throw new OutOfMemoryException();
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, nint* result);

    [LibraryImport("shlwapi.dll")]
    private static partial nint SHCreateMemStream(byte* data, uint length);

    /// <summary>Converts a bitmap source to another pixel format (windowscodecs.dll).</summary>
    [LibraryImport("windowscodecs.dll")]
    public static partial int WICConvertBitmapSource(Guid* destinationFormat, nint source, nint* destination);

    /// <summary>Releases the resources of a VARIANT (oleaut32.dll).</summary>
    [LibraryImport("oleaut32.dll")]
    public static partial int VariantClear(VARIANT* variant);

    /// <summary>Allocates a BSTR (oleaut32.dll).</summary>
    [LibraryImport("oleaut32.dll")]
    public static partial nint SysAllocStringLen(char* text, uint length);

    /// <summary>Retrieves the module that contains an address (kernel32.dll).</summary>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetModuleHandleExW(uint flags, void* address, nint* module);

    /// <summary>Retrieves the path of a module (kernel32.dll).</summary>
    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial uint GetModuleFileNameW(nint module, char* fileName, uint size);
}
