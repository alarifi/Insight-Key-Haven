$wscript = New-Object -ComObject WScript.Shell
$shortcut = $wscript.CreateShortcut('C:\Users\hamou\Desktop\Insight KeyHaven (Latest).lnk')
$shortcut.TargetPath = 'E:\PortableApps\insight software\InsightKeyHaven\InsightKeyHaven_App_Executable\InsightKeyHaven.exe'
$shortcut.WorkingDirectory = 'E:\PortableApps\insight software\InsightKeyHaven\InsightKeyHaven_App_Executable'
$shortcut.Description = 'Insight KeyHaven v0.8 Master'
$shortcut.Save()
Write-Output "Shortcut successfully updated to Master executable."
