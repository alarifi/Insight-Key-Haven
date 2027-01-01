[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$json = & dotnet list (Join-Path $root 'InsightKeyHaven.sln') package --vulnerable --include-transitive --format json
if ($LASTEXITCODE -ne 0) { throw 'Dependency advisory query failed.' }
$report = ($json -join "`n") | ConvertFrom-Json
$findings = @()
foreach ($project in $report.projects) {
    foreach ($framework in $project.frameworks) {
        foreach ($package in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
            if ($package -and @($package.vulnerabilities).Count -gt 0) {
                foreach ($vulnerability in $package.vulnerabilities) {
                    $findings += [pscustomobject]@{ Package = $package.id; Severity = $vulnerability.severity; Advisory = $vulnerability.advisoryurl }
                }
            }
        }
    }
}
if ($findings.Count -gt 0) { $findings | Format-Table; throw 'Known vulnerable dependencies reported.' }
Write-Output 'No known vulnerable direct/transitive packages were reported by the NuGet advisory query.'
Write-Output 'This point-in-time advisory check does not certify application security.'
