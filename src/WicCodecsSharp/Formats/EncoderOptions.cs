using System.Runtime.InteropServices;
using Meziantou.Framework.Imaging;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Formats;

/// <summary>The automation type of an encoder option.</summary>
internal enum OptionType : ushort
{
    /// <summary>VT_BOOL.</summary>
    Boolean = VARIANT.VT_BOOL,

    /// <summary>VT_UI1: small numbers and enumerations, as the options of the Windows codecs.</summary>
    Byte = VARIANT.VT_UI1,

    /// <summary>VT_I4.</summary>
    Int32 = VARIANT.VT_I4,

    /// <summary>VT_UI4.</summary>
    UInt32 = VARIANT.VT_UI4,

    /// <summary>VT_R4.</summary>
    Single = VARIANT.VT_R4,

    /// <summary>VT_BSTR.</summary>
    String = VARIANT.VT_BSTR,
}

/// <summary>An option of a frame encoder, exposed through its <c>IPropertyBag2</c>.</summary>
/// <param name="Name">The name of the property.</param>
/// <param name="Type">The automation type of the property.</param>
/// <param name="Default">The value of the property when the caller does not set it.</param>
/// <param name="Description">A description for the documentation.</param>
internal sealed record OptionDefinition(string Name, OptionType Type, object? Default, string Description);

/// <summary>
/// Gives an encoder factory the values of its options. A factory is written once and run two ways: with an
/// <see cref="OptionCollector"/> to list the options and their defaults, and with <see cref="OptionValues"/> to build
/// the encoder from the property bag of a caller.
/// </summary>
internal abstract class OptionSource
{
    /// <summary>
    /// Gets or sets the size of the image the encoder is built for, when it is known. A default that does not fit every
    /// image is decided with it.
    /// </summary>
    public Size? ImageSize { get; set; }

    /// <summary>Reads a VT_BOOL option.</summary>
    public abstract bool Boolean(string name, bool defaultValue, string description);

    /// <summary>Reads a VT_UI1 option.</summary>
    public abstract byte Byte(string name, byte defaultValue, string description);

    /// <summary>Reads a VT_I4 option.</summary>
    public abstract int Int32(string name, int defaultValue, string description);

    /// <summary>Reads a VT_UI4 option.</summary>
    public abstract uint UInt32(string name, uint defaultValue, string description);

    /// <summary>Reads a VT_R4 option.</summary>
    public abstract float Single(string name, float defaultValue, string description);

    /// <summary>Reads a VT_BSTR option.</summary>
    public abstract string? String(string name, string? defaultValue, string description);

    /// <summary>Reads an enumeration stored as VT_UI1; the description lists the values.</summary>
    public TEnum Enum<TEnum>(string name, TEnum defaultValue, string description)
        where TEnum : struct, Enum
    {
        var names = System.Enum.GetNames<TEnum>();
        var values = System.Enum.GetValues<TEnum>();
        var list = new string[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            list[i] = $"{Convert.ToInt32(values[i])} = {names[i]}";
        }

        var value = Byte(name, Convert.ToByte(defaultValue), $"{description} ({string.Join(", ", list)})");
        foreach (var candidate in values)
        {
            if (Convert.ToInt32(candidate) == value)
            {
                return candidate;
            }
        }

        throw new WicException(HResults.WINCODEC_ERR_INVALIDPARAMETER, $"{value} is not a value of the option {name}.");
    }

    /// <summary>Reads a VT_R4 quality from 0 to 1 (the WIC convention) as a quality from 1 to 100.</summary>
    public int Quality(string name, int defaultValue, string description)
    {
        var value = Single(name, defaultValue / 100f, description + " From 0 to 1.");
        return float.IsNaN(value) ? defaultValue : Math.Clamp((int)MathF.Round(value * 100f), 1, 100);
    }

    /// <summary>Reads a VT_I4 option whose value 0 means "chosen by the encoder".</summary>
    public int? Optional(string name, int? defaultValue, string description)
    {
        var value = Int32(name, defaultValue ?? 0, description + " 0 = automatic.");
        return value == 0 ? null : value;
    }

    /// <summary>Reads a color stored as VT_UI4 0xAARRGGBB; an alpha of 0 means "no color".</summary>
    public Rgba64? Color(string name, Rgba64? defaultValue, string description)
    {
        var packed = defaultValue is { } c
            ? ((uint)(c.A >> 8) << 24) | ((uint)(c.R >> 8) << 16) | ((uint)(c.G >> 8) << 8) | (uint)(c.B >> 8)
            : 0u;
        var value = UInt32(name, packed, description + " 0xAARRGGBB; alpha 0 = none.");
        if (value >> 24 == 0)
        {
            return null;
        }

        return new Rgba64(
            (ushort)(((value >> 16) & 0xFF) * 257),
            (ushort)(((value >> 8) & 0xFF) * 257),
            (ushort)((value & 0xFF) * 257),
            (ushort)((value >> 24) * 257));
    }
}

/// <summary>Lists the options of an encoder factory: every read records the option and returns its default.</summary>
internal sealed class OptionCollector : OptionSource
{
    /// <summary>Gets the options read so far, in order.</summary>
    public List<OptionDefinition> Options { get; } = [];

    /// <inheritdoc />
    public override bool Boolean(string name, bool defaultValue, string description) => Add(name, OptionType.Boolean, defaultValue, description);

    /// <inheritdoc />
    public override byte Byte(string name, byte defaultValue, string description) => Add(name, OptionType.Byte, defaultValue, description);

    /// <inheritdoc />
    public override int Int32(string name, int defaultValue, string description) => Add(name, OptionType.Int32, defaultValue, description);

    /// <inheritdoc />
    public override uint UInt32(string name, uint defaultValue, string description) => Add(name, OptionType.UInt32, defaultValue, description);

    /// <inheritdoc />
    public override float Single(string name, float defaultValue, string description) => Add(name, OptionType.Single, defaultValue, description);

    /// <inheritdoc />
    public override string? String(string name, string? defaultValue, string description)
    {
        Options.Add(new OptionDefinition(name, OptionType.String, defaultValue, description));
        return defaultValue;
    }

    private T Add<T>(string name, OptionType type, T defaultValue, string description)
        where T : struct
    {
        Options.Add(new OptionDefinition(name, type, defaultValue, description));
        return defaultValue;
    }
}

/// <summary>The option values a caller left in the property bag of a frame; options that are absent keep their default.</summary>
internal sealed class OptionValues : OptionSource
{
    private readonly Dictionary<string, object> _values;

    /// <summary>Initializes a new instance of the <see cref="OptionValues"/> class.</summary>
    /// <param name="values">The values by option name: <see cref="bool"/>, <see cref="double"/> or <see cref="string"/>.</param>
    public OptionValues(Dictionary<string, object>? values = null)
    {
        _values = values ?? new Dictionary<string, object>(StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public override bool Boolean(string name, bool defaultValue, string description) => _values.TryGetValue(name, out var value)
        ? value switch { bool b => b, double d => d != 0, _ => throw Invalid(name) }
        : defaultValue;

    /// <inheritdoc />
    public override byte Byte(string name, byte defaultValue, string description) => TryGetNumber(name, out var value) ? checked((byte)value) : defaultValue;

    /// <inheritdoc />
    public override int Int32(string name, int defaultValue, string description) => TryGetNumber(name, out var value) ? checked((int)value) : defaultValue;

    /// <inheritdoc />
    public override uint UInt32(string name, uint defaultValue, string description) => TryGetNumber(name, out var value) ? checked((uint)value) : defaultValue;

    /// <inheritdoc />
    public override float Single(string name, float defaultValue, string description) => TryGetNumber(name, out var value) ? (float)value : defaultValue;

    /// <inheritdoc />
    public override string? String(string name, string? defaultValue, string description) => _values.TryGetValue(name, out var value)
        ? value as string ?? throw Invalid(name)
        : defaultValue;

    private static WicException Invalid(string name) => new(HResults.WINCODEC_ERR_INVALIDPARAMETER, $"The option {name} has a value of the wrong type.");

    private bool TryGetNumber(string name, out double value)
    {
        if (!_values.TryGetValue(name, out var boxed))
        {
            value = 0;
            return false;
        }

        value = boxed switch
        {
            double d => d,
            bool b => b ? 1 : 0,
            _ => throw Invalid(name),
        };
        return true;
    }
}

/// <summary>Creates and reads the <c>IPropertyBag2</c> of a frame encoder.</summary>
internal static unsafe class EncoderPropertyBag
{
    /// <summary>Creates a property bag that holds the options of an encoder with their default values.</summary>
    /// <param name="options">The options.</param>
    /// <returns>An owned <c>IPropertyBag2</c> pointer.</returns>
    public static nint Create(IReadOnlyList<OptionDefinition> options)
    {
        var count = options.Count;
        var properties = (PROPBAG2*)NativeMemory.AllocZeroed((nuint)Math.Max(count, 1), (nuint)sizeof(PROPBAG2));
        var values = (VARIANT*)NativeMemory.AllocZeroed((nuint)Math.Max(count, 1), (nuint)sizeof(VARIANT));
        var factory = ComRuntime.CreateFactory();
        IPropertyBag2? bag = null;
        nint result = 0;
        try
        {
            for (var i = 0; i < count; i++)
            {
                properties[i].dwType = PROPBAG2.PROPBAG2_TYPE_DATA;
                properties[i].vt = (ushort)options[i].Type;
                properties[i].pstrName = (char*)Marshal.StringToCoTaskMemUni(options[i].Name);
                SetVariant(ref values[i], options[i]);
            }

            factory.CreateEncoderPropertyBag(properties, (uint)count, &result);
            if (count > 0)
            {
                bag = ComRuntime.Wrap<IPropertyBag2>(result);
                WicException.ThrowIfFailed(bag.Write((uint)count, properties, values));
            }

            return result;
        }
        catch
        {
            if (result != 0)
            {
                Marshal.Release(result);
            }

            throw;
        }
        finally
        {
            ComRuntime.Release(bag);
            ComRuntime.Release(factory);
            for (var i = 0; i < count; i++)
            {
                Marshal.FreeCoTaskMem((nint)properties[i].pstrName);
                ComRuntime.VariantClear(&values[i]);
            }

            NativeMemory.Free(properties);
            NativeMemory.Free(values);
        }
    }

    /// <summary>Reads the options a caller set in a property bag.</summary>
    /// <param name="propertyBag">The <c>IPropertyBag2</c> pointer of the caller.</param>
    /// <param name="options">The options of the encoder.</param>
    /// <returns>The values that are present in the bag.</returns>
    public static OptionValues Read(nint propertyBag, IReadOnlyList<OptionDefinition> options)
    {
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        var bag = ComRuntime.Wrap<IPropertyBag2>(propertyBag);
        try
        {
            foreach (var option in options)
            {
                fixed (char* name = option.Name)
                {
                    PROPBAG2 property = default;
                    property.dwType = PROPBAG2.PROPBAG2_TYPE_DATA;
                    property.vt = (ushort)option.Type;
                    property.pstrName = name;
                    VARIANT value = default;
                    var error = 0;
                    if (bag.Read(1, &property, 0, &value, &error) < 0 || error < 0)
                    {
                        continue;
                    }

                    try
                    {
                        if (TryGetValue(in value, out var converted) && converted is not "")
                        {
                            values[option.Name] = converted;
                        }
                    }
                    finally
                    {
                        ComRuntime.VariantClear(&value);
                    }
                }
            }
        }
        finally
        {
            ComRuntime.Release(bag);
        }

        return new OptionValues(values);
    }

    private static void SetVariant(ref VARIANT variant, OptionDefinition option)
    {
        variant.vt = (ushort)option.Type;
        switch (option.Default)
        {
            case bool b:
                variant.value.i2 = (short)(b ? -1 : 0);
                break;
            case byte b:
                variant.value.u1 = b;
                break;
            case int i:
                variant.value.i4 = i;
                break;
            case uint u:
                variant.value.i4 = unchecked((int)u);
                break;
            case float f:
                variant.value.r4 = f;
                break;
            case string s:
                fixed (char* text = s)
                {
                    variant.value.ptr = ComRuntime.SysAllocStringLen(text, (uint)s.Length);
                }

                break;
            case null when option.Type == OptionType.String:
                // An empty string stands for "not set"
                variant.value.ptr = ComRuntime.SysAllocStringLen(null, 0);
                break;
            default:
                variant.vt = VARIANT.VT_EMPTY;
                break;
        }
    }

    private static bool TryGetValue(in VARIANT variant, out object value)
    {
        switch (variant.vt)
        {
            case VARIANT.VT_BOOL:
                value = variant.value.i2 != 0;
                return true;
            case VARIANT.VT_UI1:
                value = (double)variant.value.u1;
                return true;
            case VARIANT.VT_I1:
                value = (double)unchecked((sbyte)variant.value.u1);
                return true;
            case VARIANT.VT_I2:
                value = (double)variant.value.i2;
                return true;
            case VARIANT.VT_UI2:
                value = (double)unchecked((ushort)variant.value.i2);
                return true;
            case VARIANT.VT_I4 or VARIANT.VT_INT:
                value = (double)variant.value.i4;
                return true;
            case VARIANT.VT_UI4 or VARIANT.VT_UINT:
                value = (double)unchecked((uint)variant.value.i4);
                return true;
            case VARIANT.VT_I8:
                value = (double)variant.value.i8;
                return true;
            case VARIANT.VT_UI8:
                value = (double)unchecked((ulong)variant.value.i8);
                return true;
            case VARIANT.VT_R4:
                value = (double)variant.value.r4;
                return true;
            case VARIANT.VT_R8:
                value = variant.value.r8;
                return true;
            case VARIANT.VT_BSTR when variant.value.ptr != 0:
                value = Marshal.PtrToStringBSTR(variant.value.ptr);
                return true;
            default:
                value = string.Empty;
                return false;
        }
    }
}
