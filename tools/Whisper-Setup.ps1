# Windows PowerShell 5.1. Explicit setup only. The application never invokes this script.
param(
    [string]$Destination = (Join-Path $PSScriptRoot '..\bin\whisper'),
    [string]$Archive,
    [string]$Model,
    [ValidateSet('Turbo','Base')][string]$Variant = 'Turbo'
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if (-not [Environment]::Is64BitOperatingSystem) { throw 'Requires x64 Windows.' }
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if ([IO.Path]::GetFileName($target) -ne 'whisper' -or (Test-Path -LiteralPath $target)) {
    throw 'Specify a new directory named whisper next to VoiceDesk.exe. Existing files are never replaced.'
}
$parent = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)).FullName
$stage = [IO.Directory]::CreateDirectory((Join-Path $parent ("whisper-stage-" + [Guid]::NewGuid().ToString('N')))).FullName
$cache = Join-Path $stage 'archive.zip'

function Get-WhisperFile($source, $uri, $output, $digest) {
    if ($source) { Copy-Item -LiteralPath $source -Destination $output }
    else { Invoke-WebRequest -UseBasicParsing -Uri $uri -OutFile $output -TimeoutSec 600 }
    if ((Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash -ne $digest) {
        throw "Failed SHA256 check for $output."
    }
}

Write-Host "Preparing verified whisper.cpp CPU binaries, the $Variant model and license notices."
Get-WhisperFile $Archive 'https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip' $cache 'ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b'
if ($Variant -eq 'Turbo') {
    Get-WhisperFile $Model 'https://huggingface.co/ggerganov/whisper.cpp/resolve/fb5ed9369c26eaf08392504d8446da431e0fffb9/ggml-large-v3-turbo-q5_0.bin' (Join-Path $stage 'ggml-large-v3-turbo-q5_0.bin') '394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2'
} else {
    Get-WhisperFile $Model 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.bin' (Join-Path $stage 'ggml-base.bin') '60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe'
}
Get-WhisperFile $null 'https://raw.githubusercontent.com/ggml-org/whisper.cpp/b5907/LICENSE' (Join-Path $stage 'LICENSE-whisper-cpp.txt') '94F29BBED6A22C35B992C5C6EBF0E7C92F13B836B90F36F461C9CF2F0F1D010D'
Get-WhisperFile $null 'https://raw.githubusercontent.com/openai/whisper/86098128c0b4f24f0e2aa2994de830614b474227/LICENSE' (Join-Path $stage 'LICENSE-openai.txt') 'B5D65A59060E68C4FF940E1EDDFA6F94B2D68FDF58ED7F4DD57721C997E35E9D'

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($cache)
try {
    $files = @($zip.Entries | Where-Object { $_.FullName -match '^Release/(whisper-cli\.exe|whisper\.dll|ggml[-a-z0-9]*\.dll)$' })
    if ($files.Count -ne 13) { throw 'Unexpected binary manifest.' }
    foreach ($file in $files) {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($file, (Join-Path $stage $file.Name))
    }
} finally { $zip.Dispose() }
Remove-Item -LiteralPath $cache
if ([IO.Path]::GetDirectoryName($stage) -ne $parent -or [IO.Path]::GetDirectoryName($target) -ne $parent) {
    throw 'Unexpected staging path.'
}
# Windows can briefly keep newly extracted files open. Never overwrite another installation.
for ($attempt = 1; $attempt -le 6; $attempt++) {
    try {
        [IO.Directory]::Move($stage, $target)
        break
    } catch [IO.IOException], [UnauthorizedAccessException] {
        if ($attempt -eq 6 -or (Test-Path -LiteralPath $target)) { throw }
        Start-Sleep -Milliseconds (250 * $attempt)
    }
}
Write-Host "Local pack installed at $target. Restart VoiceDesk to use it."
