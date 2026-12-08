param([string]$Exe)
# Opens compose in a sample copy and prints the on-screen size of each field.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
$ws = New-Object -ComObject WScript.Shell
$p = Start-Process $Exe -ArgumentList "--sample" -PassThru
Start-Sleep 5
$null = $ws.AppActivate($p.Id); Start-Sleep 1
[System.Windows.Forms.SendKeys]::SendWait("c"); Start-Sleep 2
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)) {
  "WINDOW '$($w.Current.Name)' $($w.Current.BoundingRectangle)"
  foreach ($e in $w.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
    if ($e.Current.ControlType.ProgrammaticName -match 'Edit|Document|Window|Pane|ComboBox') { "  $($e.Current.ControlType.ProgrammaticName) '$($e.Current.Name)' $($e.Current.BoundingRectangle) class=$($e.Current.ClassName)" }
  }
}
Stop-Process -Id $p.Id -Force
