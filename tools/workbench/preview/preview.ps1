<#
.SYNOPSIS
  Renders preview pictures of the ships, the strangers' hulls, the giants, the vehicles, the buildings or the intro film with the game's own classes - no window.

.DESCRIPTION
  Copies unity/ into <Repo>/client/Assets/ZzPreviewTool, runs Unity in batch mode with a graphics device, and ALWAYS takes the folder
  and everything Unity changed in tracked project files out again. A run that was killed from outside cannot do that itself: the next
  run, or -Clean, does it (running.json in %LOCALAPPDATA%/bbts-workbench says where). The player's data is never touched: -dataDir points to a fresh
  folder that is deleted at the end. Every Unity run (and the library sync) goes through the shared queue (../job_queue.py) by itself;
  BBTS_QUEUE names another copy of that script.
  Normally you call trial.py beside this script: it takes the pictures in a worktree of their own, so nobody is disturbed.

.EXAMPLE
  pwsh -File preview.ps1 -Repo ../my-worktree -Out artifacts/previews/after -What ships
  pwsh -File preview.ps1 -Repo ... -Out ... -What ships -Only hauler,starter
  pwsh -File preview.ps1 -Repo ... -Out ... -What intro -Only 12-20 -Aspects 16:9
  pwsh -File preview.ps1 -Repo ... -Out ... -What intro -Ending short
  pwsh -File preview.ps1 -Repo ... -Out ... -What buildings -Only town_row,ruin_town -Generation 63
  pwsh -File preview.ps1 -Clean
#>
param(
    [Parameter(Mandatory, ParameterSetName = 'Run')][string]$Repo,
    [Parameter(Mandatory, ParameterSetName = 'Run')][string]$Out,
    [Parameter(Mandatory, ParameterSetName = 'Run')][ValidateSet('ships', 'npc', 'giants', 'intro', 'vehicles', 'figures', 'faces', 'buildings')][string]$What,
    [Parameter(Mandatory, ParameterSetName = 'Clean')][switch]$Clean, # only take away what a killed run left behind
    [string[]]$Only = @(),                     # ship keys, vehicle kinds, building scenes and level=Low (ships also level=all), or seconds of the film: 7.5 or 12-20
    [string]$Aspects = '16:9,4:3,21:9',        # intro
    [ValidateSet('full', 'short')][string]$Ending = 'full',
    [string]$Quality = 'High',                 # intro
    [string]$Lang = 'de',
    [int]$Generation = 0,                      # buildings: the terrain generation they are made with, 0 = the current one
    [int]$Timeout = 900,                       # seconds from play mode on
    [switch]$Sync,                             # build and copy the shared libraries and data first (after every change outside client/)
    [switch]$Queued                            # internal: this process already holds the queue
)
$ErrorActionPreference = 'Stop'
$lab = $PSScriptRoot
$queue = if ($env:BBTS_QUEUE) { $env:BBTS_QUEUE } else { "$lab/../job_queue.py" }
$state = "$env:LOCALAPPDATA/bbts-workbench"
New-Item -ItemType Directory -Force $state | Out-Null
$running = "$state/running.json"

# What a killed run left: its folder in the worktree goes, its throwaway data too. Project files that differ from their state before that
# run are only named, for by now they may hold somebody's work.
function Clear-KilledRun {
    if (-not (Test-Path $running)) { return }
    $old = Get-Content $running -Raw | ConvertFrom-Json
    $owner = Get-Process -Id $old.Pid -ErrorAction SilentlyContinue
    if ($owner -and $owner.StartTime.ToString('o') -eq $old.Started) { throw "a run is going on (process $($old.Pid), $($old.Repo))" }
    foreach ($path in "$($old.Repo)/client/Assets/ZzPreviewTool", "$($old.Repo)/client/Assets/ZzPreviewTool.meta") {
        if (Test-Path $path) { Remove-Item $path -Recurse -Force; Write-Host "[preview] taken away after a killed run: $path" }
    }

    foreach ($k in $old.Kept) {
        if ((Test-Path $k.Copy) -and (-not (Test-Path $k.File) -or (Get-FileHash $k.File).Hash -ne $k.Hash)) { Write-Host "[preview] CHANGED since the killed run, please look: $($k.File)" }
    }

    if ($old.Temp -like '*bbts-preview-*') { Remove-Item $old.Temp -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item $running -Force
}

if ($Clean) {
    if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'a Unity is still running: wait until it has ended (a killed run ends by itself after its -Timeout)' }
    Clear-KilledRun
    Write-Host '[preview] clean'
    exit 0
}

$Repo = (Resolve-Path $Repo).Path.Replace('\', '/')
$Out = [IO.Path]::GetFullPath($Out).Replace('\', '/')

if (-not $Queued) {
    if (-not (Test-Path $queue -PathType Leaf)) { throw "no queue script at $queue (BBTS_QUEUE)" }
    $again = @('-NoProfile', '-File', $PSCommandPath, '-Repo', $Repo, '-Out', $Out, '-What', $What, '-Aspects', $Aspects, '-Ending', $Ending,
        '-Quality', $Quality, '-Lang', $Lang, '-Generation', $Generation, '-Timeout', $Timeout, '-Queued')
    if ($Only.Count) { $again += @('-Only', ($Only -join ',')) }
    if ($Sync) { $again += '-Sync' }
    & uv run --no-project python $queue pictures preview -- pwsh @again
    exit $LASTEXITCODE
}

$editor = & "$Repo/scripts/resolve-unity.ps1" -Repo $Repo
$tool = "$Repo/client/Assets/ZzPreviewTool"
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$temp = "$([IO.Path]::GetTempPath().Replace('\', '/'))bbts-preview-$stamp-$PID"
$log = "$Out/log_${What}_$stamp.txt"
$code = 1

function Get-GitStatus { (& git -C $Repo status --porcelain --untracked-files=all) -join "`n" }

# Tracked files a Unity start may rewrite by itself. They are put back as they were, never from git: the worktree may hold work.
function Get-ProjectFile {
    Get-ChildItem "$Repo/client/ProjectSettings", "$Repo/client/Packages", "$Repo/client/Assets/Settings" -File -Recurse
    Get-ChildItem "$Repo/client/Assets" -File | Where-Object Extension -in '.asset', '.meta'
}

Clear-KilledRun
if (Test-Path $tool) { throw "$tool is still there from another run - is one going on?" }
New-Item -ItemType Directory -Force $Out, "$temp/data", "$temp/project" | Out-Null
$before = Get-GitStatus
$kept = @(Get-ProjectFile | ForEach-Object {
    $copy = "$temp/project/$([guid]::NewGuid().ToString('N'))"
    Copy-Item $_.FullName $copy
    [pscustomobject]@{ File = $_.FullName; Copy = $copy; Hash = (Get-FileHash $_.FullName).Hash }
})
[pscustomobject]@{ Pid = $PID; Started = (Get-Process -Id $PID).StartTime.ToString('o'); Repo = $Repo; Temp = $temp; Kept = $kept } |
    ConvertTo-Json -Depth 4 | Set-Content $running
$clock = [Diagnostics.Stopwatch]::StartNew()
try {
    if ($Sync -or -not (Test-Path "$Repo/client/Assets/StreamingAssets/data/blocks.json") -or -not (Test-Path "$Repo/client/Assets/Plugins/Velopack.dll")) {
        & "$Repo/scripts/sync-client-libs.ps1" | Out-Host
        & "$Repo/scripts/sync-velopack-libs.ps1" | Out-Host
        Write-Host "[preview] libraries synced after $([int]$clock.Elapsed.TotalSeconds) s"
    }

    Copy-Item "$lab/unity" $tool -Recurse
    $arguments = @('-batchmode', '-projectPath', "$Repo/client", '-executeMethod', 'BlocksBeyondTheStars.Client.PreviewTool.PreviewEntry.Run',
        '-logFile', $log, '-dataDir', "$temp/data", '-bbtsPreview', $What, '-bbtsOut', $Out, '-bbtsAspects', $Aspects, '-bbtsEnding', $Ending,
        '-bbtsQuality', $Quality, '-bbtsLang', $Lang, '-bbtsGeneration', $Generation, '-bbtsTimeout', $Timeout)
    if ($Only.Count) { $arguments += @('-bbtsOnly', ($Only -join ',')) }
    $p = Start-Process -FilePath $editor -PassThru -ArgumentList ($arguments | ForEach-Object { if ("$_" -match '\s') { "`"$_`"" } else { "$_" } })
    if (-not $p.WaitForExit(1000 * ($Timeout + 900))) {
        $p.Kill($true) # our own process and its children
        Write-Host '[preview] Unity did not end: stopped'
    }

    $code = $p.ExitCode
    Select-String -Path $log -Pattern '^\[Preview\]', 'error CS\d+', 'Aborting batchmode' | ForEach-Object Line | Select-Object -Unique | Out-Host
    $wrong = @(Select-String -Path $log -Pattern '^(\w+\.)*\w*Exception: ' | ForEach-Object Line | Group-Object | ForEach-Object { "$($_.Count)x $($_.Name)" })
    if ($wrong.Count) { Write-Host "[preview] exceptions in the log:"; $wrong | Out-Host }
    Write-Host "[preview] Unity exit $code after $([int]$clock.Elapsed.TotalSeconds) s, log $log"
}
finally {
    foreach ($path in $tool, "$tool.meta") { if (Test-Path $path) { Remove-Item $path -Recurse -Force } }
    foreach ($k in $kept) {
        if (-not (Test-Path $k.File) -or (Get-FileHash $k.File).Hash -ne $k.Hash) {
            Copy-Item $k.Copy $k.File -Force
            Write-Host "[preview] put back: $($k.File)"
        }
    }

    Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $running -Force -ErrorAction SilentlyContinue
    $after = Get-GitStatus
    if ($after -eq $before) { Write-Host '[preview] git status as before the run' }
    else {
        Write-Host '[preview] LEFTOVERS, git status differs (< before, > after):'
        Compare-Object ($before -split "`n") ($after -split "`n") | ForEach-Object { "$(if ($_.SideIndicator -eq '<=') { '<' } else { '>' }) $($_.InputObject)" } | Out-Host
    }
}

& uv run --no-project --with pillow python "$lab/sheets.py" $Out | Out-Host
exit $code
