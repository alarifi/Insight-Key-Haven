[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host "=== Cleaning build/test artifacts ===" -ForegroundColor Cyan
Get-ChildItem -Path $root -Directory -Recurse -Force |
    Where-Object { $_.Name -in @('bin', 'obj', 'TestResults', '.pytest_cache', '__pycache__') } |
    Sort-Object FullName -Descending |
    ForEach-Object {
        Write-Host "Removing $($_.FullName)"
        Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction Stop
    }

Get-ChildItem -Path $root -File -Recurse -Force -Include *.pyc,*.tmp,*.bak |
    ForEach-Object {
        Write-Host "Removing $($_.FullName)"
        Remove-Item -LiteralPath $_.FullName -Force -ErrorAction Stop
    }

Write-Host "Clean complete." -ForegroundColor Green
