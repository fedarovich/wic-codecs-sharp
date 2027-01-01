<#
.SYNOPSIS
Records the profile the native AOT compiler optimizes the codecs with (WicCodecsSharp.mibc, next to this script).

.DESCRIPTION
Runs the decode, encode and thumbnail benchmarks of every format on the managed codec, with the JIT compiler
instrumenting the code, and records the events of the runtime. dotnet-pgo turns the recording into the profile.

The codecs that were measured to get slower with their own profile are left out of it (see -Exclude). The profile is
used for the x64 build for processors with AVX2 (-p:IlcInstructionSet=x86-64-v3). After recording, measure: publish
that build once as it is and once with -p:UseCodecProfile=false, and compare them with the benchmarks
(WICCODECSSHARP_NATIVE_DLL). A profile is only worth committing if it is faster.

dotnet-pgo is a tool of the .NET runtime repository that is not published on nuget.org. Pass its path with -PgoTool,
or let -InstallTool install it into artifacts/tools from the feed the runtime builds are published on.

.PARAMETER PgoTool
The path of dotnet-pgo.exe. By default the one in the tool folder.

.PARAMETER InstallTool
Installs dotnet-pgo into the tool folder if it is not there, in the version of the installed runtime.

.PARAMETER ToolPath
The folder dotnet-pgo is installed into and looked for in. By default artifacts/tools/dotnet-pgo.

.PARAMETER Feed
The NuGet feed dotnet-pgo is installed from. By default the transport feed of the major version of the runtime.

.PARAMETER Output
The profile to write. By default WicCodecsSharp.mibc next to this script.

.PARAMETER Sizes
The image sizes the benchmarks run with (WICCODECSSHARP_BENCH_SIZES).

.PARAMETER Exclude
A regular expression: methods whose name matches get no profile.

.EXAMPLE
./record-profile.ps1 -InstallTool
#>
[CmdletBinding()]
param(
    [string] $PgoTool,
    [switch] $InstallTool,
    [string] $ToolPath,
    [string] $Feed,
    [string] $Output = (Join-Path $PSScriptRoot 'WicCodecsSharp.mibc'),
    [string] $Sizes = '1024',
    # Measured with the profile of 2026-12-31: JPEG encoding 7 to 10 % slower, lossless WebP encoding 5 % slower and
    # JPEG XL decoding 4 to 5 % slower than without a profile; without their part of the profile they are as before.
    [string] $Exclude = 'Internals\.(JpegBandWriter|JpegBitWriter|JpegBlockBitWriter|JpegEncoderCodec|JpegEncodingTables|JpegForwardDct|JpegHuffmanEncoder|JpegHuffmanCodeBuilder|JpegLosslessEncoderSession|JpegMetadataWriter|JpegRowWriter|JpegXl\w*|Vp8LEncoder\w*|WebPEncoderCodec|WebPNearLossless)\b'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$work = Join-Path $repo 'artifacts\profile'
if (-not $ToolPath) { $ToolPath = Join-Path $repo 'artifacts\tools\dotnet-pgo' }
if (-not $PgoTool) { $PgoTool = Join-Path $ToolPath 'dotnet-pgo.exe' }

if (-not (Test-Path $PgoTool)) {
    if (-not $InstallTool) { throw "dotnet-pgo was not found at $PgoTool. Pass -PgoTool, or -InstallTool to install it into artifacts/tools." }

    # The tool reads what the runtime of the same version wrote: take the newest build of the tool for that version
    $runtime = dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.NETCore\.App (\d+\.\d+\.\d+) ' } | ForEach-Object { [version] $Matches[1] } | Sort-Object | Select-Object -Last 1
    if (-not $runtime) { throw 'No .NET runtime was found.' }
    if (-not $Feed) { $Feed = "https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet$($runtime.Major)-transport/nuget/v3/index.json" }
    $versions = (Invoke-RestMethod ($Feed -replace 'index\.json$', 'flat2/dotnet-pgo/index.json')).versions
    $version = $versions | Where-Object { $_ -like "$runtime-*" } |
        Sort-Object { $parts = $_ -split '\.'; [long] $parts[-2] * 1000 + [long] $parts[-1] } | Select-Object -Last 1
    if (-not $version) { throw "The feed $Feed has no dotnet-pgo for the runtime $runtime." }
    Write-Host "Installing dotnet-pgo $version into $ToolPath"
    dotnet tool install dotnet-pgo --tool-path $ToolPath --version $version --add-source $Feed
    if ($LASTEXITCODE -ne 0) { throw 'dotnet-pgo could not be installed.' }
    $PgoTool = Join-Path $ToolPath 'dotnet-pgo.exe'
}

Write-Host 'Building the benchmarks'
dotnet build (Join-Path $repo 'src\WicCodecsSharp.Benchmarks\WicCodecsSharp.Benchmarks.csproj') -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'The benchmarks could not be built.' }
$benchmarks = Get-ChildItem (Join-Path $repo 'src\WicCodecsSharp.Benchmarks\bin\Release') -Recurse -Filter WicCodecsSharp.Benchmarks.exe | Select-Object -First 1
if (-not $benchmarks) { throw 'WicCodecsSharp.Benchmarks.exe was not found.' }

if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory $work | Out-Null
$trace = Join-Path $work 'codec.nettrace'

# The managed codec with instrumented code: no precompiled code of the framework, and methods stay instrumented for
# 10000 calls before they are optimized. The runtime writes its events itself; the method details that dotnet-pgo
# needs are only written at the verbose level (5).
$settings = [ordered]@{
    WICCODECSSHARP_NATIVE_DLL    = $null
    WICCODECSSHARP_THREADS       = $null
    WICCODECSSHARP_BENCH_FORMATS = $null
    WICCODECSSHARP_BENCH_SIZES   = $Sizes
    # One case per format, with the options an application gets when it sets none
    WICCODECSSHARP_BENCH_WAYS    = 'Default'
    DOTNET_TieredPGO             = '1'
    DOTNET_TC_QuickJitForLoops   = '1'
    DOTNET_TC_CallCountThreshold = '10000'
    DOTNET_ReadyToRun            = '0'
    DOTNET_EnableEventPipe       = '1'
    DOTNET_EventPipeConfig       = 'Microsoft-Windows-DotNETRuntime:0x1E000080018:5'
    DOTNET_EventPipeOutputPath   = $trace
    DOTNET_EventPipeCircularMB   = '2048'
}
$previous = @{}
foreach ($name in $settings.Keys) { $previous[$name] = [Environment]::GetEnvironmentVariable($name); [Environment]::SetEnvironmentVariable($name, $settings[$name]) }
try {
    Write-Host 'Running the benchmarks with instrumented code (several minutes)'
    & $benchmarks.FullName --filter '*.DecodeBenchmarks.Codec' '*.EncodeBenchmarks.Codec' '*.ThumbnailBenchmarks.*' --job short --artifacts (Join-Path $work 'benchmarks') *> (Join-Path $work 'benchmarks.log')
    if ($LASTEXITCODE -ne 0) { throw "The benchmarks failed: see $(Join-Path $work 'benchmarks.log')." }
}
finally {
    foreach ($name in $settings.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name]) }
}

Write-Host 'Creating the profile'
$created = Join-Path $work 'WicCodecsSharp.mibc'
$arguments = @('create-mibc', '--trace', $trace, '--output', $created)
if ($Exclude) { $arguments += @('--exclude-methods', $Exclude) }
& $PgoTool @arguments
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $created)) { throw 'dotnet-pgo could not create the profile.' }

Copy-Item $created $Output -Force
Write-Host ('Wrote {0} ({1:N0} bytes). Measure it against a build with -p:UseCodecProfile=false before committing it.' -f $Output, (Get-Item $Output).Length)
