param(
    [string]$Unity = 'D:\Downloads\App\UnityHub\2022.3.62f3\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$game = Join-Path $root 'Builds\NarutoOpenWorld_Win64\NarutoOpenWorld.exe'
$logs = Join-Path $root ('Logs\Release_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
New-Item -ItemType Directory -Path $logs | Out-Null
Write-Output $logs

function Invoke-ReleaseStep {
    param([string]$Program, [string]$Step, [string]$Options)
    $log = Join-Path $logs "$Step.log"
    Write-Output "Running $Step"
    $arguments = "$Options -force-d3d11 -logFile `"$log`""
    $process = Start-Process -FilePath $Program -WorkingDirectory $root -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $log)) {
        throw "$Step failed with code $($process.ExitCode). See $log"
    }
    if (Select-String -LiteralPath $log -Pattern '^(Shader error|\w+Exception:|.*\[FAIL\])' -Quiet) {
        throw "$Step reported errors. See $log"
    }
    Write-Output "Passed $Step"
}

Invoke-ReleaseStep $Unity 'Build' "-batchmode -quit -projectPath `"$root`" -buildTarget Win64 -executeMethod NarutoGame.EditorTools.Gate7QAAndReleaseBuilder.BuildFinalWindows64Release"
$buildLog = Join-Path $logs 'Build.log'
$manifest = Join-Path $root 'Builds\NarutoOpenWorld_Win64\NarutoOpenWorld_Data\globalgamemanagers'
# Incremental builds can reuse the scene without logging its name.
$playerData = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($manifest))
if (!(Select-String -LiteralPath $buildLog -Pattern '\[GATE7_RELEASE\] SUCCEEDED' -Quiet) -or
    !$playerData.Contains('Assets/Game/Scenes/VerticalSlice_KonohaNaruto.unity') -or
    $playerData.Contains('Assets/Game/Scenes/OpenWorld_Shinobi.unity') -or
    !(Test-Path -LiteralPath $game)) {
    throw "Expected the six-village release. See $buildLog"
}

$screen = '-screen-fullscreen 0 -screen-width 1280 -screen-height 720'
Invoke-ReleaseStep $game 'Interface' "$screen -vsuitest -vsout `"$logs`""
Invoke-ReleaseStep $game 'Travel' "-batchmode $screen -vsmovetest -vsdoortest -vscollisiontest -vsworldtest -vsout `"$logs`""
Invoke-ReleaseStep $game 'Skills' "-batchmode $screen -skillqa -skillframes -skillout `"$logs`""
Invoke-ReleaseStep $game 'Atmosphere' "-batchmode $screen -vsatmosphere -vsout `"$logs`""
foreach ($tier in @('Low','Medium','High')) {
    $shots = @('Konoha','Portrait','River')
    if ($tier -eq 'Medium') { $shots += @('Iwa','Kumo','Ame','Kiri','Suna') }
    foreach ($shot in $shots) {
        $file = Get-Item -LiteralPath (Join-Path $logs ("${tier}_${shot}.png"))
        if ($file.Length -lt 40000) { throw "Empty or incomplete capture $file" }
    }
}
foreach ($name in @('ui_qa_report','movement_audit_report','collision_qa_report','door_interior_report','shinobi_world_qa_report','skills')) {
    $result = Get-Content -LiteralPath (Join-Path $logs "$name.txt") -Tail 1
    if ($result -notmatch '([, ]0 FAILED ===|^Errors = 0$)') { throw "Unexpected report $name. See $logs" }
    Write-Output "$name $result"
}
Write-Output "Verified $game"
