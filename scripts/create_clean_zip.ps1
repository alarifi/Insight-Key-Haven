$sourceDir = "C:\Users\hamou\Desktop\InsightKeyHaven_Master_v0.8"
$zipPath = "C:\Users\hamou\Desktop\InsightKeyHaven_Master_v0.8\InsightKeyHaven_Master_v0.8_Source_Clean.zip"

if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

$tempStaging = Join-Path $env:TEMP "KeyHaven_Master_Staging"
if (Test-Path $tempStaging) {
    Remove-Item $tempStaging -Recurse -Force
}
New-Item -ItemType Directory -Path $tempStaging | Out-Null

robocopy $sourceDir $tempStaging /E /XD bin obj .vs InsightKeyHaven_App_Executable /XF *.zip *.user /NFL /NDL /NJH /NJS

Compress-Archive -Path "$tempStaging\*" -DestinationPath $zipPath -CompressionLevel Optimal

Remove-Item $tempStaging -Recurse -Force

Write-Output "Clean source zip created successfully at: $zipPath"
