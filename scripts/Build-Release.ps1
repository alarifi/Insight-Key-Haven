[CmdletBinding()]
param([switch]$SelfContained)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$destination = Join-Path $root "artifacts\portable-$stamp\InsightKeyHaven"
$selfContainedValue = if ($SelfContained) { 'true' } else { 'false' }
& dotnet publish (Join-Path $root 'src\InsightKeyHaven.App.Wpf') -c Release -r win-x64 --self-contained $selfContainedValue -o $destination --nologo
if ($LASTEXITCODE -ne 0) { throw 'Release publish failed.' }
Copy-Item -LiteralPath (Join-Path $root 'SECURITY.md') -Destination $destination
Copy-Item -LiteralPath (Join-Path $root 'README_AR.md') -Destination $destination
Copy-Item -LiteralPath (Join-Path $root 'docs\THIRD-PARTY-NOTICES.md') -Destination $destination
$extensionSource = Join-Path $root 'src\InsightKeyHaven.BrowserExtension'
Copy-Item -LiteralPath $extensionSource -Destination (Join-Path $destination 'BrowserExtension') -Recurse
if (Test-Path -LiteralPath (Join-Path $root 'docs\licenses')) { Copy-Item -LiteralPath (Join-Path $root 'docs\licenses') -Destination (Join-Path $destination 'licenses') -Recurse }
if ($SelfContained) {
    $runtimeConfig = Get-Content -LiteralPath (Join-Path $destination 'InsightKeyHaven.runtimeconfig.json') -Raw | ConvertFrom-Json
    $packageCache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget\packages' }
    foreach ($framework in $runtimeConfig.runtimeOptions.includedFrameworks) {
        $packageId = switch ($framework.name) {
            'Microsoft.NETCore.App' { 'microsoft.netcore.app.runtime.win-x64' }
            'Microsoft.WindowsDesktop.App' { 'microsoft.windowsdesktop.app.runtime.win-x64' }
            default { throw "Unexpected included framework: $($framework.name)" }
        }
        $packageDirectory = Join-Path (Join-Path $packageCache $packageId) $framework.version
        $notices = @(Get-ChildItem -LiteralPath $packageDirectory -File | Where-Object { $_.Name -match '^(LICENSE|THIRD.PARTY.NOTICES)' })
        if ($notices.Count -eq 0) { throw "Runtime license notices missing for $packageId" }
        $noticeTarget = Join-Path $destination ("licenses\" + $packageId + '-' + $framework.version)
        New-Item -ItemType Directory -Path $noticeTarget -Force | Out-Null
        foreach ($notice in $notices) { Copy-Item -LiteralPath $notice.FullName -Destination $noticeTarget }
    }
}
$parent = Split-Path -Parent $destination
$zip = Join-Path $parent 'InsightKeyHaven-Windows-x64.zip'
Compress-Archive -LiteralPath $destination -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
"$hash  $([IO.Path]::GetFileName($zip))" | Set-Content -LiteralPath (Join-Path $parent 'SHA256SUMS.txt') -Encoding ascii
Write-Output "SELF_CONTAINED=$selfContainedValue"
Write-Output "PORTABLE_ZIP=$zip"
