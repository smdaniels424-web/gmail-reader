param([string]$Exe, [string]$Log = "")
# Selects the last line of the compose body of a sample copy of Gmail Reader with real key presses (Home, then
# Shift+End or Shift+Down) and prints what got selected, plus what NVDA spoke and brailled if a log is given.
# Stops if the app isn't in front, so keys never go to another program.
Add-Type -AssemblyName System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Fg { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, out int a, out int b); }
"@
$ws = New-Object -ComObject WScript.Shell
function InFront { [uint32]$fgPid = 0; $null = [Fg]::GetWindowThreadProcessId([Fg]::GetForegroundWindow(), [ref]$fgPid); $fgPid -eq $script:target }
function Keys([string]$k, [int]$pause = 700) {
    if (-not (InFront)) { Write-Output "STOPPED: Gmail Reader isn't in front"; Stop-Process -Id $script:target -Force; exit 1 }
    [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds $pause }
function Sel([string]$label) {
    $el = [System.Windows.Automation.AutomationElement]::FocusedElement
    $text = $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
    $a = 0; $b = 0; $null = [Fg]::SendMessage([IntPtr]$el.Current.NativeWindowHandle, 0xB0, [ref]$a, [ref]$b)
    Write-Output ("{0,-30} selected [{1}]" -f $label, $text.Substring($a, $b - $a).Replace("`r`n", " / ")) }

$start = if ($Log) { (Get-Content $Log -ErrorAction SilentlyContinue).Count } else { 0 }
$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
$script:target = $p.Id
Start-Sleep 5
$null = $ws.AppActivate($p.Id); Start-Sleep 1
Keys "c" 2500
Keys "{TAB}" ; Keys "{TAB}" ; Keys "{TAB}" 1200
Keys "First line.{ENTER}Middle line.{ENTER}Last line."
Keys "{HOME}" ; Keys "+{END}" ; Sel "last line: Home, Shift+End"
Keys "{HOME}" ; Keys "+{DOWN}" ; Sel "last line: Home, Shift+Down"
Keys "{END}" ; Keys "+{UP}" ; Keys "+{UP}" ; Sel "last line: End, Shift+Up twice"
Keys "+{UP}" ; Sel "then Shift+Up on first line"
Keys "+{DOWN}" ; Sel "then Shift+Down"
Keys "^{HOME}{END}" ; Keys "+{DOWN}" ; Keys "+{DOWN}" ; Keys "+{DOWN}" ; Sel "first line end: Shift+Down x3"
Start-Sleep 1
if ($Log) {
    $c = Get-Content $Log
    $c[$start..($c.Count - 1)] | Where-Object { $_ -match '^(Speaking|Braille regions|Input:|ERROR)' } | Get-Unique }
Stop-Process -Id $p.Id -Force
