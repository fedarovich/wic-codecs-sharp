using System.Text;

namespace WicCodecsSharp.Formats;

/// <summary>
/// A byte pattern WIC uses to pick the decoders of a stream: the bytes at <see cref="Position"/> (from the start, or from
/// the end of the stream) must equal <see cref="Pattern"/> where <see cref="Mask"/> has bits set.
/// </summary>
/// <param name="Position">The offset of the pattern, from the start of the stream or from its end.</param>
/// <param name="Pattern">The expected bytes.</param>
/// <param name="Mask">The bits of each byte that are compared.</param>
/// <param name="EndOfStream">Whether <see cref="Position"/> counts from the end of the stream.</param>
internal sealed record SignaturePattern(int Position, byte[] Pattern, byte[] Mask, bool EndOfStream = false)
{
    /// <summary>Creates a pattern of exact bytes.</summary>
    /// <param name="position">The offset from the start of the stream.</param>
    /// <param name="bytes">The expected bytes.</param>
    /// <returns>The pattern.</returns>
    public static SignaturePattern Bytes(int position, params byte[] bytes)
    {
        var mask = new byte[bytes.Length];
        mask.AsSpan().Fill(0xFF);
        return new SignaturePattern(position, bytes, mask);
    }

    /// <summary>Creates a pattern of exact ASCII characters.</summary>
    /// <param name="position">The offset from the start of the stream.</param>
    /// <param name="text">The expected characters.</param>
    /// <returns>The pattern.</returns>
    public static SignaturePattern Ascii(int position, string text) => Bytes(position, System.Text.Encoding.ASCII.GetBytes(text));

    /// <summary>Creates a pattern in which some bytes are ignored.</summary>
    /// <param name="position">The offset from the start of the stream.</param>
    /// <param name="bytes">The expected bytes; <see langword="null"/> entries match any byte.</param>
    /// <returns>The pattern.</returns>
    public static SignaturePattern Masked(int position, params byte?[] bytes)
    {
        var pattern = new byte[bytes.Length];
        var mask = new byte[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            pattern[i] = bytes[i] ?? 0;
            mask[i] = bytes[i].HasValue ? (byte)0xFF : (byte)0;
        }

        return new SignaturePattern(position, pattern, mask);
    }

    /// <summary>Tells whether a file matches the pattern, the way WIC evaluates it.</summary>
    /// <param name="data">The whole content of the file.</param>
    /// <returns><see langword="true"/> when the pattern matches.</returns>
    public bool Matches(ReadOnlySpan<byte> data)
    {
        var start = EndOfStream ? data.Length - Position : Position;
        if (start < 0 || start + Pattern.Length > data.Length)
        {
            return false;
        }

        for (var i = 0; i < Pattern.Length; i++)
        {
            if ((data[start + i] & Mask[i]) != (Pattern[i] & Mask[i]))
            {
                return false;
            }
        }

        return true;
    }
}
