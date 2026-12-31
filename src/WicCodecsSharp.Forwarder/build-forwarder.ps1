<#
.SYNOPSIS
    Builds the ARM64X forwarder DLL of the ARM64 installer.

.DESCRIPTION
    On Windows on ARM a 64-bit process is either ARM64 or emulated x64, and both read the same registry view, so both
    find the same InprocServer32 path. A native AOT DLL holds code for one architecture only. The forwarder is an ARM64X
    DLL without code: loaded into an ARM64 process it forwards its exports to WicCodecsSharp_arm64.dll, loaded into an
    x64 process it forwards them to WicCodecsSharp_x64.dll. Both must lie next to it.

    The steps are the ones of
    https://learn.microsoft.com/windows/arm/arm64x-build#building-an-arm64x-pure-forwarder-dll

    Requires the Visual Studio components "MSVC ARM64/ARM64EC build tools" (Microsoft.VisualStudio.Component.VC.Tools.ARM64
    and Microsoft.VisualStudio.Component.VC.Tools.ARM64EC) and a Windows SDK with the ARM64 libraries.

.PARAMETER OutputDirectory
    The directory that receives WicCodecsSharp.dll.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$work = Join-Path $OutputDirectory 'obj'
New-Item -ItemType Directory -Force $work | Out-Null

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw 'vswhere.exe was not found: install Visual Studio or the Build Tools.' }
$vs = & $vswhere -latest -prerelease -products * `
    -requires Microsoft.VisualStudio.Component.VC.Tools.ARM64 Microsoft.VisualStudio.Component.VC.Tools.ARM64EC `
    -property installationPath
if (-not $vs) {
    throw 'The Visual Studio components "MSVC ARM64/ARM64EC build tools" are required to build the ARM64X forwarder.'
}

$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvarsall.bat'
$environment = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64_arm64' }

# LNK4104: the linker wants the COM exports PRIVATE, but then they would be missing from the import libraries the
# forwarder is linked against.
$commands = @(
    "call `"$vcvars`" $environment >nul",
    "cl /nologo /c /Fo`"$work\empty_arm64.obj`" `"$here\empty.cpp`"",
    "cl /nologo /c /arm64EC /Fo`"$work\empty_x64.obj`" `"$here\empty.cpp`"",
    "link /lib /nologo /ignore:4104 /machine:x64 /def:`"$here\forwarder-x64.def`" /out:`"$work\WicCodecsSharp_x64.lib`"",
    "link /lib /nologo /ignore:4104 /machine:arm64 /def:`"$here\forwarder-arm64.def`" /out:`"$work\WicCodecsSharp_arm64.lib`"",
    "link /nologo /ignore:4104 /dll /noentry /machine:arm64x /defArm64Native:`"$here\forwarder-arm64.def`" /def:`"$here\forwarder-x64.def`" `"$work\empty_arm64.obj`" `"$work\empty_x64.obj`" /out:`"$OutputDirectory\WicCodecsSharp.dll`" `"$work\WicCodecsSharp_arm64.lib`" `"$work\WicCodecsSharp_x64.lib`""
)

$script = Join-Path $work 'build.cmd'
Set-Content -Path $script -Value (@('@echo off') + ($commands | ForEach-Object { "$_ || exit /b 1" })) -Encoding ascii
& cmd.exe /d /c "`"$script`""
if ($LASTEXITCODE -ne 0) { throw "The ARM64X forwarder build failed with exit code $LASTEXITCODE." }

Remove-Item (Join-Path $OutputDirectory 'WicCodecsSharp.exp'), (Join-Path $OutputDirectory 'WicCodecsSharp.lib') -ErrorAction SilentlyContinue
Write-Host "Built $(Join-Path $OutputDirectory 'WicCodecsSharp.dll')"
