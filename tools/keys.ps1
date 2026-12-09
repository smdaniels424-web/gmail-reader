param([string]$Exe, [string]$Log)
# Opens the hot key list (F1) in a sample copy of Gmail Reader, moves through it with real key presses,
# and prints what NVDA spoke and showed in braille (from its input/output log).
Add-Type -AssemblyName System.Windows.Forms
$ws = New-Object -ComObject WScript.Shell
function Keys([string]$k, [int]$pause = 1200) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds $pause }

$start = (Get-Content $Log -ErrorAction SilentlyContinue).Count
$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
Start-Sleep 5
$null = $ws.AppActivate($p.Id); Start-Sleep 1
Keys "{F1}" 2000                   # open the list, on the first group
Keys "{DOWN}" ; Keys "{DOWN}"
Keys "{ENTER}" 2000                # open "Writing a message"
Keys "{DOWN}"
Keys "{ESC}" 2000                  # back to the groups
Keys "{UP}" ; Keys "{ENTER}" 2000  # open "Reading one message"
Keys "{END}"
Keys "{BACKSPACE}" 2000            # back to the groups
Keys "{ESC}" 2000                  # close, back to the inbox
Start-Sleep 1
$c = Get-Content $Log
$c[$start..($c.Count - 1)] | Where-Object { $_ -match '^(Speaking|Braille regions|Input:|ERROR)' } | Get-Unique
Stop-Process -Id $p.Id -Force
