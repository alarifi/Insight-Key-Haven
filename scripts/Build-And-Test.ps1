[CmdletBinding()]
param(
    [ValidateSet('Debug','Release')]
    [string]$Configuration = 'Release',
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Assert-NativeSuccess {
    param([Parameter(Mandatory = $true)][string]$Step)

    if ($LASTEXITCODE -ne 0) {
        throw "$Step failed with exit code $LASTEXITCODE."
    }
}

Write-Host '=== Insight KeyHaven: environment ===' -ForegroundColor Cyan
$dotnetVersion = (& dotnet --version)
Assert-NativeSuccess 'dotnet --version'
$dotnetVersion = $dotnetVersion.Trim()
Write-Host "dotnet SDK: $dotnetVersion"
if (-not $dotnetVersion.StartsWith('10.')) {
    throw "Insight KeyHaven requires .NET 10 SDK. Detected: $dotnetVersion"
}

& dotnet --info
Assert-NativeSuccess 'dotnet --info'

Write-Host '=== Restore ===' -ForegroundColor Cyan
& dotnet restore .\InsightKeyHaven.sln
Assert-NativeSuccess 'dotnet restore'

Write-Host "=== Build ($Configuration) ===" -ForegroundColor Cyan
& dotnet build .\InsightKeyHaven.sln -c $Configuration --no-restore
Assert-NativeSuccess 'dotnet build'

Write-Host "=== Tests ($Configuration) ===" -ForegroundColor Cyan
& dotnet test .\InsightKeyHaven.sln -c $Configuration --no-build
Assert-NativeSuccess 'dotnet test'

if (-not (Get-Command python -ErrorAction SilentlyContinue)) { throw 'Python 3 is required for the developer source checks.' }
& python .\scripts\verify_public_source.py
Assert-NativeSuccess 'verify_public_source.py'
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { throw 'Node.js is required for the browser extension developer tests.' }
& node --test .\tests\BrowserExtension\save-prompt.test.cjs
Assert-NativeSuccess 'browser extension tests'

if (-not $NoLaunch) {
    Write-Host '=== Launch ===' -ForegroundColor Cyan
    & dotnet run --project .\src\InsightKeyHaven.App.Wpf\InsightKeyHaven.App.Wpf.csproj -c $Configuration --no-build
    Assert-NativeSuccess 'dotnet run'
}
