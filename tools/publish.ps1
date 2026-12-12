<#
.SYNOPSIS
  Builds the portable hts2p07.exe (Windows x64, no .NET install needed) and its release zip.

.DESCRIPTION
  Runs the tests, publishes one self-contained, compressed executable to dist\hts2p07, copies the
  licence and notices next to it, then zips the folder to dist\hts2p07-<version>-win-x64.zip.
#>
param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$out = Join-Path $dist 'hts2p07'

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$short = $version -replace '\.0$', ''

if (-not $SkipTests) {
    dotnet test (Join-Path $root 'hts2p07.sln') -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root 'src\Hts2p07\Hts2p07.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

Copy-Item (Join-Path $root 'LICENSE') $out
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.md') $out
Copy-Item (Join-Path $root 'README.md') $out

$files = Get-ChildItem $out -File
$unexpected = $files | Where-Object { $_.Name -notin 'hts2p07.exe', 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'README.md' }
if ($unexpected) { throw "Unexpected files next to the exe: $($unexpected.Name -join ', ')" }

$zip = Join-Path $dist "hts2p07-$short-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zip

$exe = Join-Path $out 'hts2p07.exe'
'{0}  {1:N1} MB  SHA-256 {2}' -f $exe, ((Get-Item $exe).Length / 1MB), (Get-FileHash $exe -Algorithm SHA256).Hash
'{0}  SHA-256 {1}' -f $zip, (Get-FileHash $zip -Algorithm SHA256).Hash
