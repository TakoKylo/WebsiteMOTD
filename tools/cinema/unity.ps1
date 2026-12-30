# Runs one editor method of the cinema's Unity project without a window: unity.ps1 <Class.Method>. Returns at once; the log is unity.log.
param([Parameter(Mandatory)][string]$Method)
$here = $PSScriptRoot
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.2.15f1\Editor\Unity.exe'
Remove-Item "$here\unity.log" -ErrorAction SilentlyContinue
$shell = New-Object -ComObject WScript.Shell
$shell.Run("`"$unity`" -batchmode -nographics -quit -projectPath `"$here\unity`" -executeMethod $Method -logFile `"$here\unity.log`"", 0, $false) | Out-Null
Start-Sleep -Milliseconds 1500
Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $unity } | ForEach-Object { try { $_.PriorityClass = 'BelowNormal' } catch {}; "Unity pid $($_.Id)" }
