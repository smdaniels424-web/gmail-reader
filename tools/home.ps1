param([string]$Exe, [string]$Log)
# Goes to the home screen (Escape in an inbox) in a sample copy of Gmail Reader, moves through it and opens
# an account and Settings with real key presses, and prints what NVDA spoke and showed in braille.
Add-Type -AssemblyName System.Windows.Forms
$ws = New-Object -ComObject WScript.Shell
function Keys([string]$k, [int]$pause = 1200) { [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds $pause }

$start = (Get-Content $Log -ErrorAction SilentlyContinue).Count
$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
Start-Sleep 5
$null = $ws.AppActivate($p.Id); Start-Sleep 1
Keys "{ESC}" 2000                  # first inbox -> home, on that account
Keys "{ESC}"                       # nothing more to go back to
Keys "e"                           # mail letters do nothing here
Keys "{END}"                       # Settings, the last item
Keys "{ENTER}" 2000                # sample mode refuses Settings
Keys "{UP}" ; Keys "{ENTER}" 2000  # open the last account's inbox
Keys "u" 2000                      # back home, on that account
Keys "^1" 2000                     # Control+1 from home
Start-Sleep 1
$c = Get-Content $Log
$c[$start..($c.Count - 1)] | Where-Object { $_ -match '^(Speaking|Braille regions|Input:|ERROR)' } | Get-Unique
Stop-Process -Id $p.Id -Force
