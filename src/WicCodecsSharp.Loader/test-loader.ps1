<#
.SYNOPSIS
    Checks the loader of the x64 codec: which build it loads, and what it registers.

.DESCRIPTION
    A codec DLL cannot be unloaded, so every check runs in a process of its own:

    - the loader loads the build for AVX2 where the processor has the level x86-64-v3, otherwise the other build
    - with WICCODECSSHARP_NO_AVX2=1 it loads the build for every processor
    - without the build for AVX2 next to it, it loads the build for every processor
    - DllRegisterServer registers the path of the loader, not the path of the build it loaded, and
      DllUnregisterServer removes the registration

    The registration is not written to the registry of the user or of the machine: for the duration of the call the
    process sees a scratch key in their place (RegOverridePredefKey), which is deleted afterwards.

    Run it with PowerShell 7 (pwsh) for x64.

.PARAMETER Loader
    The loader: WicCodecsSharp.dll with WicCodecsSharp_x64.dll and WicCodecsSharp_x64_avx2.dll next to it.

.PARAMETER Scenario
    Used by the script for the processes it starts.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Loader,
    [ValidateSet('All', 'Default', 'Forced', 'Baseline', 'Register')] [string] $Scenario = 'All'
)

$ErrorActionPreference = 'Stop'
$Loader = [IO.Path]::GetFullPath($Loader)
$baselineName = 'WicCodecsSharp_x64.dll'
$avx2Name = 'WicCodecsSharp_x64_avx2.dll'

if ($Scenario -eq 'All') {
    $folder = Split-Path $Loader
    foreach ($name in $baselineName, $avx2Name) {
        if (-not (Test-Path (Join-Path $folder $name))) { throw "$name does not lie next to $Loader." }
    }

    # A folder without the build for AVX2
    $alone = Join-Path ([IO.Path]::GetTempPath()) "WicCodecsSharp.Loader.$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $alone | Out-Null
    Copy-Item $Loader, (Join-Path $folder $baselineName) $alone

    $failed = 0
    try {
        $runs = @(
            @{ Scenario = 'Default'; Loader = $Loader; Variable = $null },
            @{ Scenario = 'Forced'; Loader = $Loader; Variable = '1' },
            @{ Scenario = 'Default'; Loader = $Loader; Variable = '0' },
            @{ Scenario = 'Baseline'; Loader = (Join-Path $alone (Split-Path $Loader -Leaf)); Variable = $null },
            @{ Scenario = 'Register'; Loader = $Loader; Variable = $null }
        )
        foreach ($run in $runs) {
            $env:WICCODECSSHARP_NO_AVX2 = $run.Variable
            & (Get-Process -Id $PID).Path -NoProfile -NonInteractive -File $PSCommandPath -Loader $run.Loader -Scenario $run.Scenario
            if ($LASTEXITCODE -ne 0) { $failed++ }
        }
    }
    finally {
        $env:WICCODECSSHARP_NO_AVX2 = $null
        Remove-Item $alone -Recurse -Force -ErrorAction SilentlyContinue
    }

    if ($failed) { throw "$failed check(s) of the loader failed." }
    Write-Host 'The loader passed every check.'
    return
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

public static class LoaderProbe
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetClassObjectFunction(ref Guid clsid, ref Guid iid, out IntPtr result);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PlainFunction();

    [DllImport("advapi32.dll")]
    public static extern int RegOverridePredefKey(IntPtr key, IntPtr replacement);

    public static int GetClassObject(string loader, Guid clsid)
    {
        var function = Marshal.GetDelegateForFunctionPointer<GetClassObjectFunction>(NativeLibrary.GetExport(NativeLibrary.Load(loader), "DllGetClassObject"));
        var iid = new Guid("00000001-0000-0000-C000-000000000046");
        IntPtr factory;
        var result = function(ref clsid, ref iid, out factory);
        if (factory != IntPtr.Zero)
        {
            Marshal.Release(factory);
        }

        return result;
    }

    public static int Call(string loader, string export)
    {
        return Marshal.GetDelegateForFunctionPointer<PlainFunction>(NativeLibrary.GetExport(NativeLibrary.Load(loader), export))();
    }
}
'@

function Get-LoadedCodecs {
    $folder = Split-Path $Loader
    @((Get-Process -Id $PID).Modules | Where-Object { (Split-Path $_.FileName) -eq $folder -and (Split-Path $_.FileName -Leaf) -in $baselineName, $avx2Name } | ForEach-Object { Split-Path $_.FileName -Leaf })
}

function Assert-Equal($actual, $expected, [string] $what) {
    if ("$actual" -ne "$expected") { throw "$what`: expected '$expected', got '$actual'." }
}

$classNotAvailable = [int] 0x80040111

try {
    if ($Scenario -eq 'Register') {
        $scratch = "Software\WicCodecsSharp.Tests\$([guid]::NewGuid().ToString('N'))"
        $user = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("$scratch\user")
        $machine = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("$scratch\machine")
        $currentUser = [IntPtr]::new([int] 0x80000001)
        $localMachine = [IntPtr]::new([int] 0x80000002)

        function Invoke-Redirected([string] $export) {
            Assert-Equal ([LoaderProbe]::RegOverridePredefKey($currentUser, $user.Handle.DangerousGetHandle())) 0 'RegOverridePredefKey'
            try {
                Assert-Equal ([LoaderProbe]::RegOverridePredefKey($localMachine, $machine.Handle.DangerousGetHandle())) 0 'RegOverridePredefKey'
                return [LoaderProbe]::Call($Loader, $export)
            }
            finally {
                [void] [LoaderProbe]::RegOverridePredefKey($localMachine, [IntPtr]::Zero)
                [void] [LoaderProbe]::RegOverridePredefKey($currentUser, [IntPtr]::Zero)
            }
        }

        function Get-RegisteredPaths {
            $root = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($scratch)
            $pending = [Collections.Generic.Stack[object]]::new()
            $pending.Push($root)
            while ($pending.Count) {
                $key = $pending.Pop()
                foreach ($name in $key.GetSubKeyNames()) {
                    $child = $key.OpenSubKey($name)
                    if ($name -eq 'InprocServer32') { $child.GetValue($null) }
                    $pending.Push($child)
                }
            }
        }

        try {
            Assert-Equal (Invoke-Redirected 'DllRegisterServer') 0 'DllRegisterServer'
            $paths = @(Get-RegisteredPaths)
            if (-not $paths.Count) { throw 'DllRegisterServer registered no codec.' }
            foreach ($path in $paths) { Assert-Equal $path $Loader 'The registered path' }

            Assert-Equal (Invoke-Redirected 'DllUnregisterServer') 0 'DllUnregisterServer'
            Assert-Equal @(Get-RegisteredPaths).Count 0 'Codecs left after DllUnregisterServer'
            Write-Host "ok   Register: $($paths.Count) classes registered with the path of the loader, and removed again"
        }
        finally {
            $user.Dispose()
            $machine.Dispose()
            [Microsoft.Win32.Registry]::CurrentUser.DeleteSubKeyTree($scratch, $false)
        }
    }
    else {
        # What the loader asks of the processor, as far as .NET tells: the level x86-64-v3
        $x86 = 'System.Runtime.Intrinsics.X86'
        $v3 = -not ('Avx2', 'Bmi1', 'Bmi2', 'Fma', 'Lzcnt', 'Popcnt', 'Sse42' | Where-Object { -not ([type] "$x86.$_")::IsSupported })
        $forced = $env:WICCODECSSHARP_NO_AVX2 -and $env:WICCODECSSHARP_NO_AVX2 -ne '0'
        $expected = if ($Scenario -eq 'Baseline' -or $forced -or -not $v3) { $baselineName } else { $avx2Name }

        Assert-Equal (Get-LoadedCodecs).Count 0 'Codecs loaded before the first call'
        Assert-Equal ([LoaderProbe]::GetClassObject($Loader, [guid]::NewGuid())) $classNotAvailable 'DllGetClassObject for a class the codec does not have'
        Assert-Equal ((Get-LoadedCodecs) -join ', ') $expected 'The build the loader loaded'
        Assert-Equal ([LoaderProbe]::Call($Loader, 'DllCanUnloadNow')) 1 'DllCanUnloadNow'
        Write-Host "ok   $Scenario (WICCODECSSHARP_NO_AVX2='$($env:WICCODECSSHARP_NO_AVX2)', x86-64-v3: $v3): $expected"
    }
}
catch {
    Write-Host "FAIL $Scenario`: $($_.Exception.Message)"
    exit 1
}
