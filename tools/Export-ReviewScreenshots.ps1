#Requires -Version 5.1
<#
.SYNOPSIS
  Builds WindowsRepairTool.exe and exports layout review PNGs (all DPI combos).

.DESCRIPTION
  Run on a Windows PC at your real display scaling (e.g. 120% or 144%) for honest
  high-DPI captures. CI only records 96 DPI PNGs; this script is not invoked in CI.

.PARAMETER OutputDirectory
  Folder to receive PNG files (created if missing).

.PARAMETER SkipPublish
  Use existing publish/WindowsRepairTool.exe instead of rebuilding.
#>
param(
    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory,

    [switch] $SkipPublish
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

$publishDir = Join-Path $repoRoot "publish"
$exe = Join-Path $publishDir "WindowsRepairTool.exe"

if (-not $SkipPublish) {
    Push-Location $repoRoot
  try {
        dotnet publish src/WindowsRepairTool.csproj -c Release -p:DebugType=none -o publish
    }
    finally {
        Pop-Location
    }
}

if (-not (Test-Path $exe)) {
    throw "Missing $exe — build failed or use -SkipPublish with an existing publish."
}

$outFull = [System.IO.Path]::GetFullPath($OutputDirectory)
& $exe --review-screenshots $outFull
if ($LASTEXITCODE -ne 0) { throw "Review screenshot export failed with exit code $LASTEXITCODE" }

Write-Host "Done. PNGs in $outFull"