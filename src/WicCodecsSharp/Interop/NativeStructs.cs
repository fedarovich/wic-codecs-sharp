using System.Runtime.InteropServices;

namespace WicCodecsSharp.Interop;

/// <summary>The WICRect structure: a rectangle in pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WICRect
{
    public int X;
    public int Y;
    public int Width;
    public int Height;
}

/// <summary>The PROPBAG2 structure that describes one property of an <see cref="IPropertyBag2"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PROPBAG2
{
    public const uint PROPBAG2_TYPE_DATA = 1;

    public uint dwType;
    public ushort vt;
    public ushort cfType;
    public uint dwHint;
    public char* pstrName;
    public Guid clsid;
}

/// <summary>The STATSTG structure returned by <see cref="IStream.Stat"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct STATSTG
{
    public nint pwcsName;
    public uint type;
    public ulong cbSize;
    public long mtime;
    public long ctime;
    public long atime;
    public uint grfMode;
    public uint grfLocksSupported;
    public Guid clsid;
    public uint grfStateBits;
    public uint reserved;
}

/// <summary>The automation VARIANT structure (16 bytes on 32-bit Windows, 24 bytes on 64-bit Windows).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct VARIANT
{
    public const ushort VT_EMPTY = 0;
    public const ushort VT_I2 = 2;
    public const ushort VT_I4 = 3;
    public const ushort VT_R4 = 4;
    public const ushort VT_R8 = 5;
    public const ushort VT_BSTR = 8;
    public const ushort VT_BOOL = 11;
    public const ushort VT_I1 = 16;
    public const ushort VT_UI1 = 17;
    public const ushort VT_UI2 = 18;
    public const ushort VT_UI4 = 19;
    public const ushort VT_I8 = 20;
    public const ushort VT_UI8 = 21;
    public const ushort VT_INT = 22;
    public const ushort VT_UINT = 23;

    public ushort vt;
    private ushort _reserved1;
    private ushort _reserved2;
    private ushort _reserved3;
    public VariantValue value;
}

/// <summary>The value union of a <see cref="VARIANT"/>.</summary>
[StructLayout(LayoutKind.Explicit)]
internal struct VariantValue
{
    [FieldOffset(0)] public long i8;
    [FieldOffset(0)] public double r8;
    [FieldOffset(0)] public float r4;
    [FieldOffset(0)] public int i4;
    [FieldOffset(0)] public short i2;
    [FieldOffset(0)] public byte u1;
    [FieldOffset(0)] public nint ptr;
    [FieldOffset(0)] private Record _record;

    [StructLayout(LayoutKind.Sequential)]
    private struct Record
    {
        public nint Value;
        public nint Info;
    }
}
