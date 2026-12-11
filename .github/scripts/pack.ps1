<#
.SYNOPSIS
  Publishes Klondike Deluxe as one self-contained win-x64 exe and zips it with the README.

.DESCRIPTION
  The exe carries the .NET runtime and WPF inside it, so it runs on 64-bit Windows 10/11
  without installing .NET. The zip holds exactly two files, KlondikeDeluxe.exe and
  README.md, and is checked afterwards, so frame recordings (or anything else lying
  around in the repo) can never end up in it.

.EXAMPLE
  ./.github/scripts/pack.ps1 -Version 0.2.0 -OutDir dist
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $OutDir
)
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
New-Item -ItemType Directory -Force $OutDir | Out-Null
$OutDir = (Resolve-Path $OutDir).Path
$publish = Join-Path $OutDir 'publish'
$zip = Join-Path $OutDir 'KlondikeDeluxe-win-x64.zip'
if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
if (Test-Path $zip) { Remove-Item -Force $zip }

dotnet publish (Join-Path $root 'src/KlondikeDeluxe/KlondikeDeluxe.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:Version=$Version -o $publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

# The publish folder should hold the single exe and nothing else.
$exe = Join-Path $publish 'KlondikeDeluxe.exe'
$others = @(Get-ChildItem $publish -Recurse -File | Where-Object FullName -ne $exe)
if (-not (Test-Path $exe)) { throw "publish did not produce $exe" }
if ($others.Count -gt 0) { throw "unexpected files in the publish output: $($others.Name -join ', ')" }

Compress-Archive -Path $exe, (Join-Path $root 'README.md') -DestinationPath $zip

# Check what actually went in.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try { $names = @($archive.Entries | ForEach-Object FullName | Sort-Object) }
finally { $archive.Dispose() }
$expected = @('KlondikeDeluxe.exe', 'README.md')
if (Compare-Object $names $expected) { throw "the zip holds [$($names -join ', ')], expected [$($expected -join ', ')]" }

$mb = (Get-Item $zip).Length / 1MB
Write-Host ("Packed {0} ({1:N1} MB): {2}" -f $zip, $mb, ($names -join ', '))
