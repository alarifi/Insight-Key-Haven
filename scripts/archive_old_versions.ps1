$archiveDir = "C:\Users\hamou\Desktop\KeyHaven_All V\Archived_Desktop_Old_Versions_2026-09-24"

if (!(Test-Path $archiveDir)) {
    New-Item -ItemType Directory -Path $archiveDir | Out-Null
    Write-Output "Created archive directory: $archiveDir"
}

$itemsToMove = @(
    "C:\Users\hamou\Desktop\InsightKeyHaven_Work_v0.4",
    "C:\Users\hamou\Desktop\KeyHaven_v0.5_Final_Verification",
    "C:\Users\hamou\Desktop\InsightKeyHaven_Work_v0.5",
    "C:\Users\hamou\Desktop\KeyHaven_Final_Verification",
    "C:\Users\hamou\Desktop\InsightKeyHaven_Windows_Clean_v0.4.zip",
    "C:\Users\hamou\Desktop\InsightKeyHaven_Windows_Clean_v0.5.zip",
    "C:\Users\hamou\Desktop\InsightKeyHaven_Windows_v0.7_Upgraded.zip",
    "C:\Users\hamou\Desktop\Insight KeyHaven.lnk",
    "C:\Users\hamou\Desktop\InsightKeyHaven_v0.5.lnk"
)

foreach ($item in $itemsToMove) {
    if (Test-Path $item) {
        $name = Split-Path $item -Leaf
        $destination = Join-Path $archiveDir $name
        Write-Output "Moving '$item' -> '$destination'..."
        Move-Item -Path $item -Destination $destination -Force
    } else {
        Write-Output "Item not found (already moved or missing): $item"
    }
}

Write-Output "Archiving process completed safely."
