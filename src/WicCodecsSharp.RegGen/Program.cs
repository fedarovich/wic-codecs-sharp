using System.Globalization;
using WicCodecsSharp.Formats;

namespace WicCodecsSharp.RegGen;

/// <summary>
/// Generates what must agree with the format table of the codecs: the registration of the installer and the reference
/// tables of the README.
/// <code>
/// WicCodecsSharp.RegGen wxs &lt;Formats.g.wxs&gt;     writes the WiX fragment with one feature per format
/// WicCodecsSharp.RegGen readme &lt;README.md&gt;      rewrites the generated sections of the README
/// WicCodecsSharp.RegGen check &lt;README.md&gt;       fails when the generated sections of the README are out of date
/// </code>
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: WicCodecsSharp.RegGen (wxs|readme|check) <file>");
            return 2;
        }

        try
        {
            var path = Path.GetFullPath(args[1]);
            switch (args[0].ToLowerInvariant())
            {
                case "wxs":
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, WxsWriter.Write(FormatRegistry.All));
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{path}: {FormatRegistry.All.Count} formats"));
                    return 0;

                case "readme":
                    File.WriteAllText(path, ReadmeWriter.Update(File.ReadAllText(path)));
                    Console.WriteLine($"{path}: updated");
                    return 0;

                case "check":
                    var current = File.ReadAllText(path);
                    if (ReadmeWriter.Update(current).ReplaceLineEndings() == current.ReplaceLineEndings())
                    {
                        return 0;
                    }

                    Console.Error.WriteLine($"{path} is out of date: run WicCodecsSharp.RegGen readme.");
                    return 1;

                default:
                    Console.Error.WriteLine($"Unknown command '{args[0]}'.");
                    return 2;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }
}
