param([string]$Exe, [string]$Log = "")
# Types bold and italic into the compose body of a sample copy of Gmail Reader with real key presses, the way
# the user does, and prints the body after each step (read through UI Automation), plus what NVDA spoke and
# brailled if a log is given. Stops if the app isn't in front, so keys never go to another program.
Add-Type -AssemblyName System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Fg { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid); }
"@
$ws = New-Object -ComObject WScript.Shell
function InFront { [uint32]$fgPid = 0; $null = [Fg]::GetWindowThreadProcessId([Fg]::GetForegroundWindow(), [ref]$fgPid); $fgPid -eq $script:target }
function Keys([string]$k, [int]$pause = 700) {
    if (-not (InFront)) { Write-Output "STOPPED: Gmail Reader isn't in front"; Stop-Process -Id $script:target -Force; exit 1 }
    [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds $pause }
function Body([string]$label) {
    $el = [System.Windows.Automation.AutomationElement]::FocusedElement
    $vp = $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    Write-Output ("{0,-34} [{1}]" -f $label, $vp.Current.Value.Replace("`r`n", " / ")) }

$start = if ($Log) { (Get-Content $Log -ErrorAction SilentlyContinue).Count } else { 0 }
$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
$script:target = $p.Id
Start-Sleep 5
$null = $ws.AppActivate($p.Id); Start-Sleep 1
Keys "c" 2500
Keys "{TAB}" ; Keys "{TAB}" ; Keys "{TAB}" 1200
# 1. Control+B, type, Control+B again, keep typing.
Keys "Make this " ; Keys "^b" ; Body "Ctrl+B with no word"
Keys "bold" ; Keys "^b" ; Body "typed bold, Ctrl+B again"
Keys " and go on." ; Body "typed more"
# 2. Type a word, select it, Control+B; another word, select it, Control+I.
Keys "{ENTER}Second " ; Keys "word" ; Keys "^+{LEFT}" ; Keys "^b" ; Body "selected word, Ctrl+B"
Keys "{END}" ; Keys " then " ; Keys "slanted" ; Keys "^+{LEFT}" ; Keys "^i" 1500 ; Body "selected slanted, Ctrl+I"
Keys "{END}" ; Body "End"
Start-Sleep 1
if ($Log) {
    $c = Get-Content $Log
    $c[$start..($c.Count - 1)] | Where-Object { $_ -match '^(Speaking|Braille regions|Input:|ERROR)' } | Get-Unique }
Stop-Process -Id $p.Id -Force
