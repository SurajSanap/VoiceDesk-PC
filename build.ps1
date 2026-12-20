param([switch]$Test, [switch]$SpeechTest, [switch]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    Add-Type -AssemblyName System.Speech,UIAutomationClient,UIAutomationTypes,WindowsBase
    $refs = foreach ($type in @([System.Speech.Recognition.SpeechRecognitionEngine], [Windows.Automation.AutomationElement], [Windows.Automation.AutomationPattern], [Windows.Point])) {
        "/reference:$($type.Assembly.Location)"
    }
    $out = if ($Preview) { 'bin\preview' } else { 'bin' }
    foreach ($assembly in 'PresentationCore','PresentationFramework','System.Xaml') {
        Add-Type -AssemblyName $assembly
        $loaded = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq $assembly } | Select-Object -First 1
        $refs += "/reference:$($loaded.Location)"
    }
    New-Item -ItemType Directory -Force $out | Out-Null
    & $compiler /nologo /codepage:65001 /warnaserror /target:winexe "/out:$out\VoiceDesk.exe" @refs /reference:System.IO.Compression.dll,System.Net.Http.dll,System.Web.Extensions.dll,System.Runtime.Serialization.dll /win32manifest:src\VoiceDesk.manifest /win32icon:src\VoiceDesk.ico /resource:src\Workspace.xaml,Workspace.xaml /resource:src\Live.xaml,Live.xaml src\*.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
    Copy-Item src\App.config "$out\VoiceDesk.exe.config"
    if ($Test -or $SpeechTest) {
        & $compiler /nologo /codepage:65001 /warnaserror "/out:$out\Tests.exe" @refs "/reference:$out\VoiceDesk.exe" tests\Tests.cs tests\LanguageTests.cs tests\WakeTests.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & ".\$out\Tests.exe" "$SpeechTest"
        if ($LASTEXITCODE) { throw 'Tests failed' }
        & powershell.exe -NoProfile -NonInteractive -STA -File .\tests\WorkspaceTests.ps1 -Executable ".\$out\VoiceDesk.exe"
        if ($LASTEXITCODE) { throw 'Workspace tests failed' }
        & .\tools\Live-Test.ps1
    }
} finally {
    Pop-Location
}
