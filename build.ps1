param([switch]$Test, [switch]$SpeechTest)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    Add-Type -AssemblyName System.Speech,UIAutomationClient,UIAutomationTypes,WindowsBase
    $refs = foreach ($type in @([System.Speech.Recognition.SpeechRecognitionEngine], [Windows.Automation.AutomationElement], [Windows.Automation.AutomationPattern], [Windows.Point])) {
        "/reference:$($type.Assembly.Location)"
    }
    New-Item -ItemType Directory -Force bin | Out-Null
    & $compiler /nologo /warnaserror /target:winexe /out:bin\VoiceDesk.exe @refs src\*.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
    Copy-Item src\App.config bin\VoiceDesk.exe.config
    if ($Test -or $SpeechTest) {
        & $compiler /nologo /warnaserror /out:bin\Tests.exe @refs /reference:bin\VoiceDesk.exe tests\Tests.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & .\bin\Tests.exe "$SpeechTest"
        if ($LASTEXITCODE) { throw 'Tests failed' }
    }
} finally {
    Pop-Location
}
