<#
.SYNOPSIS
  Runs Unity EditMode tests of this worktree without a window and prints what failed.

.DESCRIPTION
  scripts/run-tests.ps1 -Suites UnityEdit runs the whole suite; this one takes a filter, which is what one needs while working on a
  mesher golden. Start it through the queue. The tests are the only ones that see the real Unity meshes, and no pull request check runs them.

.EXAMPLE
  uv run --no-project python tools/workbench/job_queue.py heavy goldens -- pwsh -NoProfile -File tools/workbench/unity_edit_tests.ps1 -Filter ChunkMesherTierGolden
#>
param(
    [Parameter(Mandatory)][string]$Filter,                    # part of a test or class name; several with ;
    [string]$Out = "$PSScriptRoot/../../artifacts/unity-edit-tests",
    [switch]$Graphics,                                        # tests that render need a graphics device
    [switch]$NoSync                                           # the shared libraries in client/Assets/Plugins are up to date
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path.Replace('\', '/')
$editor = & "$repo/scripts/resolve-unity.ps1" -Repo $repo
if (-not $NoSync) {
    & "$repo/scripts/sync-client-libs.ps1" | Out-Host
    & "$repo/scripts/sync-velopack-libs.ps1" | Out-Host
}

New-Item -ItemType Directory -Force $Out | Out-Null
$name = "$((Resolve-Path $Out).Path.Replace('\', '/'))/$(Get-Date -Format 'yyyyMMdd-HHmmss')"
$arguments = @('-batchmode', '-projectPath', "$repo/client", '-runTests', '-testPlatform', 'EditMode', '-testFilter', "`"$Filter`"",
    '-testResults', "`"$name.xml`"", '-logFile', "`"$name.log`"")
if (-not $Graphics) { $arguments = @('-nographics') + $arguments }
$unity = Start-Process -FilePath $editor -PassThru -Wait -ArgumentList $arguments
if (-not (Test-Path "$name.xml")) {
    Select-String -Path "$name.log" -Pattern 'error CS\d+', 'Aborting batchmode' | ForEach-Object Line | Select-Object -Unique -First 30 | Out-Host
    Write-Host "No results, Unity exit $($unity.ExitCode), log $name.log"
    exit 1
}

[xml]$results = Get-Content "$name.xml" -Raw
foreach ($case in $results.SelectNodes("//test-case[@result='Failed']")) {
    Write-Host "FAILED $($case.fullname)`n$($case.failure.message.InnerText)"
}

$run = $results.'test-run'
Write-Host "$($run.passed) passed, $($run.failed) failed, $($run.skipped) skipped, results $name.xml"
exit ([int]$run.failed -gt 0 -or [int]$run.total -eq 0 ? 1 : 0)
