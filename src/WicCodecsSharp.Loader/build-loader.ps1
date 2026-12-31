<#
.SYNOPSIS
    Builds the loader of the x64 codec and puts the two codec builds next to it.

.DESCRIPTION
    Native AOT fixes the instruction set of a DLL when it is compiled. The x64 codec is therefore published twice: for
    every x64 processor, and for processors of the level x86-64-v3 (AVX2), where the JPEG codec and several others
    are faster. The second build ends the process on a processor without these instructions.

    The loader is a small DLL written in C (loader.c) that is registered in place of the codec. At the first call it
    looks at the processor and loads the build that fits from its own folder:

        WicCodecsSharp.dll            the loader
        WicCodecsSharp_x64.dll        the codec for every x64 processor
        WicCodecsSharp_x64_avx2.dll   the codec for processors with AVX2

    Requires the Visual Studio component "MSVC x64/x86 build tools" and a Windows SDK.

.PARAMETER OutputDirectory
    The directory that receives the three DLLs.

.PARAMETER Codec
    The published codec for every x64 processor. It is copied to the output directory as WicCodecsSharp_x64.dll.

.PARAMETER Avx2Codec
    The codec published with -p:IlcInstructionSet=x86-64-v3. It is copied as WicCodecsSharp_x64_avx2.dll.

.PARAMETER Version
    The version of the loader, as of the codec. Default: VersionPrefix of src/Directory.Build.props.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [Parameter(Mandatory)] [string] $Codec,
    [Parameter(Mandatory)] [string] $Avx2Codec,
    [string] $Version
)

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
if (-not $Version) {
    $Version = ([xml] (Get-Content -Raw (Join-Path $here '../Directory.Build.props'))).SelectSingleNode('//VersionPrefix').InnerText
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$Codec = [IO.Path]::GetFullPath($Codec)
$Avx2Codec = [IO.Path]::GetFullPath($Avx2Codec)
foreach ($file in $Codec, $Avx2Codec) {
    if (-not (Test-Path $file -PathType Leaf)) { throw "$file does not exist: publish the codec first." }
}

$work = Join-Path $OutputDirectory 'obj'
New-Item -ItemType Directory -Force $work | Out-Null

# 1.2.3 or 1.2.3-beta.1 or 1.2.3+commit: the version resource takes the numbers
if ($Version -notmatch '^(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?') { throw "The version '$Version' does not start with numbers." }
$numbers = @($Matches[1], $Matches[2], $Matches[3], $Matches[4]) | ForEach-Object { if ($_) { [int] $_ } else { 0 } }
Set-Content -Path (Join-Path $work 'version.h') -Encoding ascii -Value @(
    "#define LOADER_VERSION_NUMBERS $($numbers -join ',')",
    "#define LOADER_VERSION_TEXT `"$($Version -replace '[^0-9A-Za-z.+-]', '')`""
)

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw 'vswhere.exe was not found: install Visual Studio or the Build Tools.' }
$vs = & $vswhere -latest -prerelease -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'The Visual Studio component "MSVC x64/x86 build tools" is required to build the loader.' }

$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvarsall.bat'
$environment = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64_amd64' } else { 'amd64' }

# No C runtime (/Zl, /nodefaultlib, /noentry) and no stack cookies (/GS-), which need it: kernel32 is the only import
$commands = @(
    "call `"$vcvars`" $environment >nul",
    "rc /nologo /i `"$work`" /fo `"$work\loader.res`" `"$here\loader.rc`"",
    "cl /nologo /c /O1 /GS- /Zl /W4 /WX /Fo`"$work\loader.obj`" `"$here\loader.c`"",
    "link /nologo /dll /noentry /nodefaultlib /machine:x64 /def:`"$here\loader.def`" /implib:`"$work\loader.lib`" /out:`"$OutputDirectory\WicCodecsSharp.dll`" `"$work\loader.obj`" `"$work\loader.res`" kernel32.lib"
)

$script = Join-Path $work 'build.cmd'
Set-Content -Path $script -Value (@('@echo off') + ($commands | ForEach-Object { "$_ || exit /b 1" })) -Encoding ascii
& cmd.exe /d /c "`"$script`""
if ($LASTEXITCODE -ne 0) { throw "The loader build failed with exit code $LASTEXITCODE." }

Copy-Item $Codec (Join-Path $OutputDirectory 'WicCodecsSharp_x64.dll') -Force
Copy-Item $Avx2Codec (Join-Path $OutputDirectory 'WicCodecsSharp_x64_avx2.dll') -Force
Write-Host "Built $(Join-Path $OutputDirectory 'WicCodecsSharp.dll') with WicCodecsSharp_x64.dll and WicCodecsSharp_x64_avx2.dll"
