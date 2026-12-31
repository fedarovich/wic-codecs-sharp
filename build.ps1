<#
.SYNOPSIS
    Builds the WIC codecs: native AOT DLLs, the ARM64X forwarder and the MSI installers.

.DESCRIPTION
    Publishes src/WicCodecsSharp with native AOT for the requested architectures and builds one installer per
    architecture. Requires the .NET 11 SDK and the MSVC build tools (x86/x64, and ARM64 for the arm64 installer).

.PARAMETER Architecture
    The installers to build: x86, x64 and/or arm64. The x64 installer also carries the x86 codec; the arm64 installer
    carries the arm64, x64 and x86 codecs.

.PARAMETER NoHeic
    Builds the flavor without HEIC support (defines NO_HEIC_SUPPORT).

.PARAMETER Configuration
    The build configuration. Default: Release.

.PARAMETER SkipInstaller
    Publishes the codec DLLs only.

.PARAMETER AcceptWixEula
    States that you accept the licence of WiX Toolset 7 (the Open Source Maintenance Fee EULA,
    https://docs.firegiant.com/wix/osmf/) and passes AcceptEula=wix7 to the installer build. Without it the installer
    only builds when the licence was accepted for your user account before (wix eula accept wix7).

.EXAMPLE
    ./build.ps1 -Architecture x64
    ./build.ps1 -Architecture x86,x64,arm64 -NoHeic
#>
[CmdletBinding()]
param(
    [ValidateSet('x86', 'x64', 'arm64')]
    [string[]] $Architecture = @('x64'),
    [switch] $NoHeic,
    [string] $Configuration = 'Release',
    [string] $Version = '1.0.0',
    [switch] $SkipInstaller,
    [switch] $AcceptWixEula
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$flavor = if ($NoHeic) { 'noheic' } else { 'heic' }
$artifacts = Join-Path $root "artifacts/$flavor"
$noHeicValue = if ($NoHeic) { 'true' } else { 'false' }

function Invoke-Checked([string] $File, [string[]] $Arguments) {
    Write-Host "> $File $($Arguments -join ' ')" -ForegroundColor DarkGray
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File failed with exit code $LASTEXITCODE" }
}

# The codec DLLs each installer needs
$needed = [System.Collections.Generic.HashSet[string]]::new()
foreach ($arch in $Architecture) {
    [void] $needed.Add($arch)
    if ($arch -ne 'x86') { [void] $needed.Add('x86') }
    if ($arch -eq 'arm64') { [void] $needed.Add('x64') }
}

foreach ($arch in $needed) {
    Invoke-Checked dotnet @(
        'publish', (Join-Path $src 'WicCodecsSharp/WicCodecsSharp.csproj'),
        '-c', $Configuration, '-r', "win-$arch",
        "-p:NoHeicSupport=$noHeicValue", "-p:Version=$Version",
        '-o', (Join-Path $artifacts "bin/$arch"), '--nologo')
}

if ($SkipInstaller) { return }

# The registration of the installer is generated from the format table of the codec
$generated = Join-Path $artifacts 'generated'
Invoke-Checked dotnet @(
    'run', '--project', (Join-Path $src 'WicCodecsSharp.RegGen/WicCodecsSharp.RegGen.csproj'),
    '-c', $Configuration, "-p:NoHeicSupport=$noHeicValue", '--',
    'wxs', (Join-Path $generated 'Formats.g.wxs'))

foreach ($arch in $Architecture) {
    if ($arch -eq 'arm64') {
        & (Join-Path $src 'WicCodecsSharp.Forwarder/build-forwarder.ps1') -OutputDirectory (Join-Path $artifacts 'bin/arm64x')
        if ($LASTEXITCODE -ne 0) { throw 'The ARM64X forwarder build failed.' }
    }

    $arguments = @(
        'build', (Join-Path $src 'WicCodecsSharp.Installer/WicCodecsSharp.Installer.wixproj'),
        '-c', $Configuration, "-p:Platform=$arch",
        "-p:NoHeicSupport=$noHeicValue", "-p:Version=$Version",
        "-p:CodecBinRoot=$(Join-Path $artifacts 'bin')", "-p:GeneratedWxs=$(Join-Path $generated 'Formats.g.wxs')",
        "-p:OutputPath=$(Join-Path $artifacts 'msi')/", '--nologo')
    if ($AcceptWixEula) { $arguments += '-p:AcceptEula=wix7' }
    Invoke-Checked dotnet $arguments
}

Write-Host "Done: $artifacts" -ForegroundColor Green
