param([string]$Exe, [string]$Log, [string]$Mark = "run")
# Opens compose in a sample copy of Gmail Reader, types into the body with real key presses,
# and prints what NVDA spoke and showed in braille (from its input/output log).
Add-Type -AssemblyName System.Windows.Forms
$ws = New-Object -ComObject WScript.Shell
function Keys([string]$k, [int]$pause = 700) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds $pause }

$start = (Get-Content $Log -ErrorAction SilentlyContinue).Count
$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
Start-Sleep 5
$null = $ws.AppActivate($p.Id); Start-Sleep 1
Keys "c" 2500                       # compose, focus in To
Keys "{TAB}" ; Keys "{TAB}" ; Keys "{TAB}" 1200   # Cc, Subject, body
Keys "Hello there my friend. This is a test." 1500
Keys "{ENTER}" ; Keys "Second line here." 1500
Keys "{UP}" 1200 ; Keys "{HOME}" ; Keys "{RIGHT}" ; Keys "{RIGHT}" ; Keys "^{RIGHT}" ; Keys "{END}" ; Keys "{DOWN}" 1200
Keys "{LEFT}" ; Keys "{BACKSPACE}" 1000
Start-Sleep 2
$c = Get-Content $Log
$c[$start..($c.Count - 1)] | Where-Object { $_ -match '^(Speaking|Braille regions|Input:|ERROR)' } | Get-Unique
Stop-Process -Id $p.Id -Force
