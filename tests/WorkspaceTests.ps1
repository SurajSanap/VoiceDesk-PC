# Run inside Windows PowerShell 5.1 after compilation. No capture, network or app dispatch.
param([Parameter(Mandatory)][string]$Executable)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path) | Out-Null
$app = New-Object App
$view = $app.View
$root = $view.FindName('Root')
$inputBox = $view.FindName('Input')
function Invoke-UiButton($id) {
    $control = $view.FindName($id)
    if (!$control.IsEnabled) { throw "Unexpected disabled control $id" }
    $control.RaiseEvent((New-Object Windows.RoutedEventArgs([Windows.Controls.Button]::ClickEvent)))
}
function Assert-Ui($result, $detail) {
    if (!$result) { throw "Workspace check failed $detail" }
}
function Measure-Workspace([double]$width, [double]$height) {
    $adapt = $app.GetType().GetMethod('Adapt',[Reflection.BindingFlags]'Instance,NonPublic')
    $adapt.Invoke($app,@($width,$height))
    $size = New-Object Windows.Size($width,$height)
    $root.Measure($size)
    $root.Arrange((New-Object Windows.Rect($size)))
    $root.UpdateLayout()
    $live = $view.FindName('Live')
    $logo = $view.FindName('Logo')
    $right = $logo.TranslatePoint((New-Object Windows.Point($logo.ActualWidth,0)), $root).X
    $left = $live.TranslatePoint((New-Object Windows.Point(0,0)), $root).X
    Assert-Ui ($right -le $left) "navigation collision at $width"
    Assert-Ui ($inputBox.ActualWidth -ge 190) "composer too narrow at $width"
    Assert-Ui ($view.FindName('Drawer').Visibility -eq 'Collapsed') 'menu hidden by default'
    $scroll = $view.FindName('Scroll')
    if ($width -ge 900 -and $height -ge 790) {
        Assert-Ui ($scroll.ExtentHeight -le $scroll.ViewportHeight + 2) "unnecessary scroll at $width"
    }
}
try {
    Measure-Workspace 1536 818
    Measure-Workspace 1130 790
    Measure-Workspace 900 660
    Measure-Workspace 768 640
    Measure-Workspace 560 480
    $inputBox.Text = 'open cmd'
    Assert-Ui ($view.FindName('PlanText').Text.Contains('local') -or $view.FindName('PlanText').Text.Contains('Qwen3')) 'no direct action for unknown command'
    Assert-Ui (!$view.FindName('Clear').IsEnabled) 'no automatic dispatch'
    Invoke-UiButton Menu
    Assert-Ui ($view.FindName('Drawer').Visibility -eq 'Visible' -and !$inputBox.IsEnabled) 'drawer owns focus'
    Invoke-UiButton CloseMenu
    Assert-Ui ($inputBox.IsEnabled -and $inputBox.Text -eq 'open cmd') 'preserve draft'
    if (![LocalPlanner]::Installed) {
        Invoke-UiButton Review
        Assert-Ui ($view.FindName('DialogTitle').Text.Contains('Download') -and $view.FindName('Cloud').Visibility -eq 'Collapsed') 'consent before installation'
        Invoke-UiButton No
    }
    $inputBox.Text = 'open sound settings'
    Invoke-UiButton Review
    Assert-Ui ($view.FindName('Body').Text.Contains('Sound settings')) 'review system page'
    Invoke-UiButton No
    Invoke-UiButton Menu
    Invoke-UiButton TabSettings
    Assert-Ui ($view.FindName('Drawer').Visibility -eq 'Collapsed' -and $view.FindName('Settings').Visibility -eq 'Visible') 'dismiss menu on navigation'
    Invoke-UiButton Menu
    Invoke-UiButton TabAssistant
    $inputBox.Text = 'set an alarm for 7'
    Assert-Ui ($view.FindName('Clarify').Visibility -eq 'Visible') 'unresolved time'
    Invoke-UiButton Evening
    Assert-Ui ($view.FindName('PlanText').Text.Contains('19:00')) 'PM clarification'
    Invoke-UiButton Review
    Assert-Ui ($view.FindName('Shade').Visibility -eq 'Visible') 'pending confirmation'
    Invoke-UiButton No
    Assert-Ui (!$view.FindName('Clear').IsEnabled) 'denied command did not run'
    $inputBox.Text = 'notepad kholo aur phir pachis minute ka timer lagao'
    Assert-Ui ($view.FindName('PlanText').Text.Contains('25 minute')) 'Hinglish plan'
    Invoke-UiButton Menu
    Invoke-UiButton TabRoutines
    Assert-Ui ($view.FindName('LoadRoutine').IsEnabled) 'preview routine'
    Invoke-UiButton LoadRoutine
    Invoke-UiButton Menu
    Invoke-UiButton AI
    $view.FindName('Key').Password = 'fixture'
    Invoke-UiButton Gemini
    Assert-Ui (!$view.FindName('Yes').IsEnabled) 'clear credentials on provider change'
    Invoke-UiButton No
    Invoke-UiButton Menu
    Invoke-UiButton Wake
    Assert-Ui ($view.FindName('Shade').Visibility -eq 'Visible') 'wake consent'
    Invoke-UiButton No
    $inputBox.Text = 'what time is it'
    Invoke-UiButton Review
    Assert-Ui ($view.FindName('Clear').IsEnabled) 'local query history'
    Invoke-UiButton Menu
    Invoke-UiButton TabActivity
    Invoke-UiButton Clear
    Assert-Ui (!$view.FindName('Clear').IsEnabled) 'history cleared'
    Write-Output 'Workspace checks passed.'
} finally {
    $view.Close()
}
