using Microsoft.Win32;
using WicCodecsSharp.Diagnostics;
using WicCodecsSharp.Formats;
using WicCodecsSharp.Interop;

namespace WicCodecsSharp.Registration;

/// <summary>
/// Writes and removes the registration of the codecs: the implementation of <c>DllRegisterServer</c> and
/// <c>DllUnregisterServer</c> for deployments without the installer (<c>regsvr32 WicCodecsSharp.dll</c>).
/// </summary>
/// <remarks>
/// The codecs are registered for the machine when the process may write to HKEY_LOCAL_MACHINE (an elevated
/// <c>regsvr32</c>), otherwise for the current user. The environment variable <c>WICCODECSSHARP_FORMATS</c> chooses the
/// formats: a list of format keys separated by semicolons (<c>Qoi;JpegXl;Avif</c>) or <c>all</c>. Without it, the
/// formats Windows has no codec of its own for are registered.
/// </remarks>
internal static unsafe class Registrar
{
    /// <summary>The environment variable that selects the formats to register.</summary>
    public const string FormatsVariable = "WICCODECSSHARP_FORMATS";

    private const string ClassesKey = @"Software\Classes";

    /// <summary>Registers the selected codecs of this DLL.</summary>
    /// <param name="registeredPath">
    /// The full path of the DLL applications load to get the codecs, where that is not this DLL but one that hands it
    /// out; <see langword="null"/> registers this DLL.
    /// </param>
    public static void RegisterModule(string? registeredPath = null)
    {
        if (registeredPath is not null && !Path.IsPathFullyQualified(registeredPath))
        {
            throw new WicException(HResults.E_INVALIDARG, "The path of the DLL to register is not a full path.");
        }

        var modulePath = registeredPath ?? GetModulePath();
        var formats = SelectFormats(Environment.GetEnvironmentVariable(FormatsVariable));
        using var classes = OpenClasses(out var scope);
        Register(classes, modulePath, formats, shellIntegration: true);
        CodecEventSource.Log.Registration("Register", scope, formats.Count);
    }

    /// <summary>Removes the registration of every codec of this DLL, from the machine (when permitted) and from the user.</summary>
    public static void UnregisterModule()
    {
        using (var user = Registry.CurrentUser.CreateSubKey(ClassesKey, writable: true))
        {
            Unregister(user, FormatRegistry.All);
        }

        try
        {
            using var machine = Registry.LocalMachine.OpenSubKey(ClassesKey, writable: true);
            if (machine is not null)
            {
                Unregister(machine, FormatRegistry.All);
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Not elevated: only the registration of the user can be removed
        }

        CodecEventSource.Log.Registration("Unregister", "All", FormatRegistry.All.Count);
    }

    /// <summary>Selects formats from the value of <see cref="FormatsVariable"/>.</summary>
    /// <param name="selection">A list of format keys, <c>all</c>, or <see langword="null"/> for the default selection.</param>
    /// <returns>The formats.</returns>
    public static List<FormatDescriptor> SelectFormats(string? selection)
    {
        var result = new List<FormatDescriptor>();
        if (string.IsNullOrWhiteSpace(selection))
        {
            foreach (var format in FormatRegistry.All)
            {
                if (!format.InboxOverlap)
                {
                    result.Add(format);
                }
            }

            return result;
        }

        if (selection.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            result.AddRange(FormatRegistry.All);
            return result;
        }

        foreach (var key in selection.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var format = FormatRegistry.Find(key) ?? throw new WicException(HResults.E_INVALIDARG, $"Unknown format '{key}' in {FormatsVariable}.");
            if (!result.Contains(format))
            {
                result.Add(format);
            }
        }

        return result;
    }

    /// <summary>Writes the registration of codecs under a <c>Software\Classes</c> key.</summary>
    /// <param name="classes">The <c>Software\Classes</c> key of the machine or of the user, writable.</param>
    /// <param name="modulePath">The path of the codec DLL.</param>
    /// <param name="formats">The formats to register.</param>
    /// <param name="shellIntegration">Whether Explorer thumbnails are registered for formats Windows does not handle.</param>
    public static void Register(RegistryKey classes, string modulePath, IEnumerable<FormatDescriptor> formats, bool shellIntegration)
    {
        foreach (var format in formats)
        {
            Write(classes, RegistrationModel.GetDecoderEntries(format, modulePath));
            Write(classes, RegistrationModel.GetEncoderEntries(format, modulePath));
            if (shellIntegration)
            {
                foreach (var key in RegistrationModel.GetShellHandlerKeys(format))
                {
                    AddThumbnailHandler(classes, key);
                }
            }
        }
    }

    /// <summary>Removes the registration of codecs from a <c>Software\Classes</c> key.</summary>
    /// <param name="classes">The <c>Software\Classes</c> key of the machine or of the user, writable.</param>
    /// <param name="formats">The formats to unregister.</param>
    public static void Unregister(RegistryKey classes, IEnumerable<FormatDescriptor> formats)
    {
        foreach (var format in formats)
        {
            foreach (var key in RegistrationModel.GetOwnedKeys(format))
            {
                classes.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
            }

            foreach (var key in RegistrationModel.GetShellHandlerKeys(format))
            {
                RemoveThumbnailHandler(classes, key);
            }
        }
    }

    // A thumbnail provider key that exists belongs to Windows or to another application: it is left alone
    private static void AddThumbnailHandler(RegistryKey classes, string key)
    {
        using (var existing = classes.OpenSubKey(key))
        {
            if (existing is not null && existing.GetValue(RegistrationModel.ShellOwnerValue) is null)
            {
                return;
            }
        }

        using var handler = classes.CreateSubKey(key, writable: true);
        handler.SetValue(null, RegistrationModel.PhotoThumbnailProvider, RegistryValueKind.String);
        handler.SetValue(RegistrationModel.ShellOwnerValue, "1", RegistryValueKind.String);
    }

    // Only the keys this product wrote carry its mark
    private static void RemoveThumbnailHandler(RegistryKey classes, string key)
    {
        using (var handler = classes.OpenSubKey(key))
        {
            if (handler?.GetValue(RegistrationModel.ShellOwnerValue) is null)
            {
                return;
            }
        }

        classes.DeleteSubKeyTree(key, throwOnMissingSubKey: false);

        // The parents this registration created are removed when nothing else lives in them
        for (var parent = Path.GetDirectoryName(key); !string.IsNullOrEmpty(parent); parent = Path.GetDirectoryName(parent))
        {
            using (var opened = classes.OpenSubKey(parent))
            {
                if (opened is null || opened.SubKeyCount > 0 || opened.ValueCount > 0 || parent.Equals("SystemFileAssociations", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
            }

            classes.DeleteSubKey(parent, throwOnMissingSubKey: false);
        }
    }

    private static void Write(RegistryKey classes, List<RegistryEntry> entries)
    {
        foreach (var entry in entries)
        {
            using var key = classes.CreateSubKey(entry.Key, writable: true);
            switch (entry.Type)
            {
                case RegistryValueType.String:
                    key.SetValue(entry.Name, (string)entry.Value!, RegistryValueKind.String);
                    break;
                case RegistryValueType.DWord:
                    key.SetValue(entry.Name, (int)entry.Value!, RegistryValueKind.DWord);
                    break;
                case RegistryValueType.Binary:
                    key.SetValue(entry.Name, (byte[])entry.Value!, RegistryValueKind.Binary);
                    break;
            }
        }
    }

    private static RegistryKey OpenClasses(out string scope)
    {
        try
        {
            var machine = Registry.LocalMachine.OpenSubKey(ClassesKey, writable: true);
            if (machine is not null)
            {
                scope = "Machine";
                return machine;
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Not elevated: register for the current user
        }

        scope = "User";
        return Registry.CurrentUser.CreateSubKey(ClassesKey, writable: true);
    }

    private static string GetModulePath()
    {
        // The module that contains this code: the native AOT DLL
        const uint FromAddress = 0x4;
        const uint UnchangedRefCount = 0x2;
        nint module;
        delegate* unmanaged<int> address = &Exports.DllCanUnloadNow;
        if (!ComRuntime.GetModuleHandleExW(FromAddress | UnchangedRefCount, address, &module) || module == 0)
        {
            throw new WicException(HResults.E_FAIL, "Registration is only available from the native codec DLL.");
        }

        var buffer = stackalloc char[1024];
        var length = ComRuntime.GetModuleFileNameW(module, buffer, 1024);
        if (length is 0 or >= 1024)
        {
            throw new WicException(HResults.E_FAIL, "The path of the codec DLL could not be read.");
        }

        return new string(buffer, 0, (int)length);
    }
}
