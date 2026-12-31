using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using WicCodecsSharp.Interop;
using WicCodecsSharp.Tests.Infrastructure;

namespace WicCodecsSharp.Tests;

/// <summary>
/// The loader of the x64 codec: the registered DLL that looks at the processor and loads one of two builds of the
/// codec. These tests only do something when <c>WICCODECSSHARP_NATIVE_DLL</c> names a loader, which is a DLL with the
/// two builds next to it; every other test then runs through the loader too.
/// </summary>
public class LoaderTests
{
    private const string BaselineName = "WicCodecsSharp_x64.dll";
    private const string Avx2Name = "WicCodecsSharp_x64_avx2.dll";
    private const string BaselineVariable = "WICCODECSSHARP_NO_AVX2";

    [Test]
    public async Task Loader_hands_out_the_build_for_the_processor()
    {
        if (LoaderFolder() is not { } folder)
        {
            return;
        }

        // The first call makes the loader choose
        var png = Samples.Format("Png");
        var hresult = CodecHost.TryGetClassFactory(png.DecoderClsid, out var factory);
        if (factory != 0)
        {
            Marshal.Release(factory);
        }

        var forced = Environment.GetEnvironmentVariable(BaselineVariable) is { Length: > 0 } value && value != "0";
        var expected = SupportsAvx2Build && !forced ? Avx2Name : BaselineName;
        var loaded = LoadedCodecs(folder);

        await Assert.That(hresult).IsEqualTo(0);
        await Assert.That(string.Join(", ", loaded)).IsEqualTo(expected);
    }

    [Test]
    public async Task Loader_keeps_the_class_factory_contract_of_the_codec()
    {
        if (LoaderFolder() is null)
        {
            return;
        }

        var unknownClass = CodecHost.TryGetClassFactory(Guid.NewGuid(), out var factory);

        await Assert.That(unknownClass).IsEqualTo(HResults.CLASS_E_CLASSNOTAVAILABLE);
        await Assert.That(factory).IsEqualTo((nint)0);
    }

    // What the loader asks of the processor, as far as .NET tells: the level x86-64-v3
    private static bool SupportsAvx2Build =>
        Avx2.IsSupported && Bmi1.IsSupported && Bmi2.IsSupported && Fma.IsSupported && Lzcnt.IsSupported && Popcnt.IsSupported && Sse42.IsSupported;

    private static string? LoaderFolder()
    {
        if (CodecHost.NativePath is not { } path || Path.GetDirectoryName(path) is not { } folder)
        {
            return null;
        }

        return File.Exists(Path.Combine(folder, BaselineName)) && File.Exists(Path.Combine(folder, Avx2Name)) ? folder : null;
    }

    private static string[] LoadedCodecs(string folder)
    {
        using var process = Process.GetCurrentProcess();
        return
        [
            .. process.Modules.Cast<ProcessModule>()
                .Where(module => string.Equals(Path.GetDirectoryName(module.FileName), folder, StringComparison.OrdinalIgnoreCase))
                .Select(module => Path.GetFileName(module.FileName))
                .Where(name => name is BaselineName or Avx2Name),
        ];
    }
}