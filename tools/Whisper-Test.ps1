param([switch]$Preview, [switch]$Commands)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $out = if ($Preview) { 'bin\preview' } else { 'bin' }
    [IO.Directory]::CreateDirectory((Join-Path $PWD $out)) | Out-Null
    Add-Type -AssemblyName System.Speech
    $speech = [System.Speech.Synthesis.SpeechSynthesizer].Assembly.Location
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /warnaserror "/out:$out\WhisperTests.exe" "/reference:$speech" /codepage:65001 src\Whisper.cs src\PackLease.cs src\LiveRequest.cs src\Command.cs tests\WhisperTests.cs
    if ($LASTEXITCODE) { throw 'Whisper tests failed to build.' }
    & ".\$out\WhisperTests.exe" "$Commands"
    if ($LASTEXITCODE) { throw 'Whisper tests failed.' }
} finally { Pop-Location }
