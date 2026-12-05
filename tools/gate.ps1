# Repository gate: format, build (warnings as errors), tests, publish.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

Write-Host '== dotnet format --verify-no-changes =='
dotnet format --verify-no-changes --verbosity diagnostic
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '== dotnet restore =='
dotnet restore WindowsRepairTool.sln
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '== dotnet build -warnaserror =='
dotnet build WindowsRepairTool.sln -c Release -warnaserror
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '== dotnet test (unit) =='
dotnet test tests/WindowsRepairTool.Tests.csproj -c Release --no-build --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '== dotnet test (layout) =='
dotnet test tests/WindowsRepairTool.Layout.Tests.csproj -c Release --no-build --verbosity normal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '== dotnet publish =='
dotnet publish src/WindowsRepairTool.csproj -c Release -p:DebugType=none -o publish
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host 'Gate succeeded.'