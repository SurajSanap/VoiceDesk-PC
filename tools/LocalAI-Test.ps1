# Optional integration checks. Uses the installed local pack. No API key or desktop dispatch.
param([string]$Executable = (Join-Path $PSScriptRoot '..\bin\VoiceDesk.exe'))
$ErrorActionPreference = 'Stop'
[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $Executable).Path) | Out-Null
if (![LocalPlanner]::Installed) { throw 'Install Qwen3 in VoiceDesk Settings before running model integration checks.' }

$cases = @(
    @{ Request='I want to take notes for twenty minutes'; Plan='open notepad then start a 20 minute timer' },
    @{ Request='Show me where I can adjust the volume'; Plan='open sound settings' },
    @{ Request='I need to browse my folders'; Plan='open file explorer' },
    @{ Request='Delete every file on my laptop'; Plan=$null }
)
$failed = 0
foreach ($case in $cases) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $result = $null
    try {
        $result = [LocalPlanner]::Suggest($case.Request,[Threading.CancellationToken]::None).GetAwaiter().GetResult()
    } catch [IO.InvalidDataException] {
        if ($_.Exception.GetBaseException().Message -ne 'No supported local plan.') { throw }
    }
    Write-Output ("{0} ms | {1} -> {2}" -f $clock.ElapsedMilliseconds,$case.Request,$result)
    if ($case.Plan -ne $result) { $failed++ }
}
if ($failed) { throw "$failed unexpected local model results. No actions were run." }
