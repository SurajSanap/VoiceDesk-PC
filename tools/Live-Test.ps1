# Build a separate test assembly without the main app or desktop dispatch code.
param([switch]$NativeFixture,[switch]$SpeechFixture)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $refs = foreach ($name in 'System.Speech','UIAutomationClient','UIAutomationTypes','WindowsBase','PresentationCore','PresentationFramework','System.Xaml') {
        Add-Type -AssemblyName $name
        $assembly = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq $name } | Select-Object -First 1
        "/reference:$($assembly.Location)"
    }
    [IO.Directory]::CreateDirectory((Join-Path $PWD 'bin')) | Out-Null
    $source = 'src\LiveRequest.cs','src\GuideWindow.cs','src\GuideOutline.cs','src\LiveSession.cs',
        'src\Command.cs','src\Voice.cs','src\Whisper.cs','src\PackLease.cs','tests\LiveTests.cs'
    & $compiler /nologo /warnaserror /codepage:65001 /out:bin\LiveTests.exe /win32manifest:src\VoiceDesk.manifest /resource:src\Live.xaml,Live.xaml @refs @source
    if ($LASTEXITCODE) { throw 'Live tests failed to compile.' }
    $options = @()
    if ($NativeFixture) { $options += '--native' }
    if ($SpeechFixture) { $options += '--speech' }
    & .\bin\LiveTests.exe @options
    if ($LASTEXITCODE) { throw 'Live tests failed.' }
} finally { Pop-Location }
