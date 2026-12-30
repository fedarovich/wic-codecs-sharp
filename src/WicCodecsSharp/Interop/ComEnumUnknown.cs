using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WicCodecsSharp.Interop;

/// <summary>A COM enumerator (IEnumUnknown) over a fixed list of interface pointers.</summary>
[GeneratedComClass]
internal sealed unsafe partial class ComEnumUnknown : IEnumUnknown, IComExposedObject
{
    private static readonly VtableSet s_vtables = VtableSet.Create(new ComInterfaceDefinition(WicGuids.IID_IEnumUnknown, typeof(IEnumUnknown), 7));

    private readonly Lock _lock = new();
    private nint[] _items;
    private int _position;

    /// <summary>Initializes a new instance of the <see cref="ComEnumUnknown"/> class.</summary>
    /// <param name="items">The interface pointers; the enumerator takes a reference of its own on each.</param>
    /// <param name="position">The index of the next item.</param>
    public ComEnumUnknown(ReadOnlySpan<nint> items, int position = 0)
    {
        _items = items.ToArray();
        _position = position;
        foreach (var item in _items)
        {
            Marshal.AddRef(item);
        }
    }

    /// <inheritdoc />
    public VtableSet Vtables => s_vtables;

    /// <inheritdoc />
    public int Next(uint celt, nint* rgelt, uint* fetched)
    {
        if (rgelt is null || (fetched is null && celt != 1))
        {
            return HResults.E_POINTER;
        }

        uint count = 0;
        lock (_lock)
        {
            while (count < celt && _position < _items.Length)
            {
                var item = _items[_position++];
                Marshal.AddRef(item);
                rgelt[count++] = item;
            }
        }

        if (fetched is not null)
        {
            *fetched = count;
        }

        return count == celt ? HResults.S_OK : HResults.S_FALSE;
    }

    /// <inheritdoc />
    public int Skip(uint celt)
    {
        lock (_lock)
        {
            var remaining = (uint)(_items.Length - _position);
            _position += (int)Math.Min(celt, remaining);
            return celt <= remaining ? HResults.S_OK : HResults.S_FALSE;
        }
    }

    /// <inheritdoc />
    public int Reset()
    {
        lock (_lock)
        {
            _position = 0;
        }

        return HResults.S_OK;
    }

    /// <inheritdoc />
    public int Clone(nint* enumerator)
    {
        if (enumerator is null)
        {
            return HResults.E_POINTER;
        }

        *enumerator = 0;
        try
        {
            ComEnumUnknown clone;
            lock (_lock)
            {
                clone = new ComEnumUnknown(_items, _position);
            }

            *enumerator = CodecComWrappers.GetInterface(clone, WicGuids.IID_IEnumUnknown);
            return HResults.S_OK;
        }
        catch (Exception e)
        {
            return ErrorMapper.ToHResult(e);
        }
    }

    /// <inheritdoc />
    public void OnFinalRelease()
    {
        nint[] items;
        lock (_lock)
        {
            items = _items;
            _items = [];
            _position = 0;
        }

        foreach (var item in items)
        {
            Marshal.Release(item);
        }
    }
}
