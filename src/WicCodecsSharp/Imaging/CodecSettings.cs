using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace WicCodecsSharp.Imaging;

/// <summary>
/// What the user or the administrator of a machine sets for the codecs. A setting is read once per process, when the
/// first codec object is created: an environment variable, then a registry value of the user, then one of the machine.
/// </summary>
internal static unsafe partial class CodecSettings
{
    /// <summary>The environment variable that holds the number of threads an image is decoded or encoded on.</summary>
    public const string ThreadsVariable = "WICCODECSSHARP_THREADS";

    /// <summary>The registry key of the settings, under <c>HKEY_CURRENT_USER</c> and <c>HKEY_LOCAL_MACHINE</c>.</summary>
    public const string SettingsKey = @"Software\WicCodecsSharp";

    /// <summary>The registry value that holds the number of threads: a number (<c>REG_DWORD</c>) or its text (<c>REG_SZ</c>).</summary>
    public const string ThreadsValue = "Threads";

    /// <summary>
    /// The most threads an image takes unless a setting asks for more. The codecs live in the processes of other
    /// programs, which often open several images at a time (a folder of thumbnails), and the formats gain little past
    /// this many.
    /// </summary>
    public const int MaxAutomaticThreads = 8;

    private const int RelationProcessorCore = 0;

    /// <summary>Gets the number of threads an image is decoded or encoded on, at least 1.</summary>
    public static int Threads { get; } = ResolveThreads(
        Environment.GetEnvironmentVariable(ThreadsVariable),
        ReadSetting(RegistryHive.CurrentUser, ThreadsValue),
        ReadSetting(RegistryHive.LocalMachine, ThreadsValue),
        CountProcessorCores(),
        Environment.ProcessorCount);

    /// <summary>Chooses the number of threads from the settings and the processor.</summary>
    /// <param name="environment">The value of the environment variable, if set.</param>
    /// <param name="user">The registry value of the user, if any.</param>
    /// <param name="machine">The registry value of the machine, if any.</param>
    /// <param name="cores">The number of processor cores; 0 when it is not known.</param>
    /// <param name="processors">The number of logical processors the process may use.</param>
    /// <returns>The number of threads, at least 1 and at most <paramref name="processors"/>.</returns>
    /// <remarks>
    /// The first setting that holds a number decides. 1 keeps everything on the calling thread, a larger number allows
    /// that many threads, and 0 or less asks for the default: one thread per core, at most
    /// <see cref="MaxAutomaticThreads"/>. Two logical processors of one core add little to these workloads and are what
    /// the host has left for its own work.
    /// </remarks>
    public static int ResolveThreads(string? environment, object? user, object? machine, int cores, int processors)
    {
        processors = Math.Max(processors, 1);
        var requested = ParseNumber(environment) ?? ParseNumber(user) ?? ParseNumber(machine) ?? 0;
        if (requested > 0)
        {
            return Math.Min(requested, processors);
        }

        // Without the number of cores, half of the logical processors is the guess that fits most desktop processors
        var automatic = cores > 0 ? Math.Min(cores, processors) : (processors + 1) / 2;
        return Math.Clamp(automatic, 1, MaxAutomaticThreads);
    }

    private static int? ParseNumber(object? value) => value switch
    {
        int number => number,
        long number => (int)Math.Clamp(number, int.MinValue, int.MaxValue),
        string text when int.TryParse(text.AsSpan().Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) => number,
        _ => null,
    };

    /// <summary>Reads a setting below a registry key.</summary>
    /// <param name="root">The key that stands for <c>HKEY_CURRENT_USER</c> or <c>HKEY_LOCAL_MACHINE</c>.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The value as the registry stores it, or <see langword="null"/> when there is none.</returns>
    public static object? ReadSetting(RegistryKey root, string name)
    {
        using var key = root.OpenSubKey(SettingsKey);
        return key?.GetValue(name);
    }

    private static object? ReadSetting(RegistryHive hive, string name)
    {
        try
        {
            // One value serves the 32-bit and the 64-bit codec: the 64-bit view is the registry itself on 32-bit Windows
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            return ReadSetting(root, name);
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            // A host that may not read the registry (a sandboxed process) gets the default
            return null;
        }
    }

    private static int CountProcessorCores()
    {
        try
        {
            // The first call gives the size of the list, which holds one record of variable size per core
            uint length = 0;
            GetLogicalProcessorInformationEx(RelationProcessorCore, null, &length);
            if (length == 0)
            {
                return 0;
            }

            var buffer = (byte*)NativeMemory.Alloc(length);
            try
            {
                if (GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, &length) == 0)
                {
                    return 0;
                }

                var count = 0;
                for (uint offset = 0; offset + 8 <= length;)
                {
                    // SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX: Relationship, then Size
                    var size = *(uint*)(buffer + offset + 4);
                    if (size < 8)
                    {
                        break;
                    }

                    count++;
                    offset += size;
                }

                return count;
            }
            finally
            {
                NativeMemory.Free(buffer);
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return 0;
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetLogicalProcessorInformationEx(int relationship, byte* buffer, uint* length);
}
