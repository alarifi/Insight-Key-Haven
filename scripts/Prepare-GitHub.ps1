[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$delivery = Join-Path $root "artifacts\github-$stamp"
$stage = Join-Path $delivery 'InsightKeyHaven'
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$excluded = @('bin','obj','node_modules','__pycache__')
$extensions = @('.cs','.xaml','.csproj','.json','.js','.cjs','.html','.css','.png','.ico','.svg','.md','.txt','.props')
$files = [Collections.Generic.List[string]]::new()
foreach ($folder in @('src','tests')) {
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root $folder) -Recurse -File) {
        $relative = [IO.Path]::GetRelativePath($root, $file.FullName)
        if (($relative.Split([IO.Path]::DirectorySeparatorChar) | Where-Object { $_ -in $excluded }).Count -gt 0) { continue }
        if ($file.Extension.ToLowerInvariant() -in $extensions) { $files.Add($relative) }
    }
}
$files.AddRange([string[]]@('InsightKeyHaven.sln','global.json','Directory.Build.props','Directory.Packages.props','.editorconfig','.gitignore','README.md','README_AR.md','SECURITY.md','CONTRIBUTING.md'))
$files.AddRange([string[]]@('scripts\Build-And-Test.ps1','scripts\Build-Release.ps1','scripts\Audit-Dependencies.ps1','scripts\Prepare-GitHub.ps1','scripts\verify_public_source.py','docs\IMPORT_GUIDE_AR.md','docs\RELEASE_NOTES.md','docs\THIRD-PARTY-NOTICES.md','templates\KeyHaven_Canonical_Import_Template.csv','.github\workflows\ci.yml'))
if (Test-Path -LiteralPath (Join-Path $root 'docs\licenses')) {
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root 'docs\licenses') -Recurse -File) { $files.Add([IO.Path]::GetRelativePath($root, $file.FullName)) }
}
foreach ($relative in $files | Sort-Object -Unique) {
    $source = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Required package file missing: $relative" }
    $destination = Join-Path $stage $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $destination
}
$forbidden = Get-ChildItem -LiteralPath $stage -Recurse -File | Where-Object { $_.Extension -in @('.db','.sqlite','.pem','.key','.ikhvault','.khbk','.log','.dat','.exe','.dll','.pdb') }
if ($forbidden) { throw 'Forbidden private/generated payload detected in source package.' }
& python (Join-Path $stage 'scripts\verify_public_source.py')
if ($LASTEXITCODE -ne 0) { throw 'Staged source hygiene failed.' }
$manifest = Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object {
    [ordered]@{ path = [IO.Path]::GetRelativePath($stage, $_.FullName); bytes = $_.Length; sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
}
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $delivery 'source-manifest.json') -Encoding utf8
$zip = Join-Path $delivery 'InsightKeyHaven-Private-Source.zip'
Compress-Archive -LiteralPath $stage -DestinationPath $zip -CompressionLevel Optimal
Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List
Write-Output "SOURCE_STAGE=$stage"
Write-Output "SOURCE_ZIP=$zip"
