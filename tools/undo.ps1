param([string]$Exe)
# Archives, trashes and stars conversations in a sample copy of Gmail Reader with real key presses, undoes them
# with Control+Z, and prints the focused item after each key.
# Stops if the app isn't in front, so keys never go to another program.
Add-Type -AssemblyName System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Fg { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid); }
"@
$ws = New-Object -ComObject WScript.Shell
function InFront { [uint32]$fgPid = 0; $null = [Fg]::GetWindowThreadProcessId([Fg]::GetForegroundWindow(), [ref]$fgPid); $fgPid -eq $script:target }
function Press([string]$k, [string]$label) {
    if (-not (InFront)) { Write-Output "STOPPED: Gmail Reader isn't in front"; Stop-Process -Id $script:target -Force; exit 1 }
    [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 900
    $name = [System.Windows.Automation.AutomationElement]::FocusedElement.Current.Name
    Write-Output ("{0,-26} {1}" -f $label, $name.Substring(0, [Math]::Min(70, $name.Length)).Replace("`n", " ")) }

$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
$script:target = $p.Id
Start-Sleep 4
$null = $ws.AppActivate($p.Id); Start-Sleep 1
Press "{HOME}" "Home"
Press "{DOWN}" "Down"
Press "e" "E"
Press "{#}" "Number sign"
Press "^z" "Control+Z"
Press "^z" "Control+Z"
Press "^z" "Control+Z, nothing left"
Press "{ENTER}" "Enter, open it"
Press "e" "E in the conversation"
Press "^z" "Control+Z"
Press "{ESC}" "Escape, home"
Press "^z" "Control+Z at home"
Stop-Process -Id $p.Id -Force
