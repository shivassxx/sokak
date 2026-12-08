# Runs the Unity tests in batchmode and prints a short summary.
# Usage: ./run-tests.ps1 [-Platform EditMode|PlayMode] [-Unity <path to Unity.exe>]
# PlayMode tests that hit the server need the local server on 127.0.0.1:2567.
param(
  [ValidateSet('EditMode', 'PlayMode')][string]$Platform = 'EditMode',
  [string]$Unity = 'C:\Unity\6000.3.30f1\Editor\Unity.exe',
  # optional -testFilter, e.g. A101TileTheftThroughTheBoard
  [string]$Filter = ''
)
$proj = $PSScriptRoot
$logs = Join-Path $proj 'Logs'
New-Item -ItemType Directory -Force $logs | Out-Null
$results = Join-Path $logs "$Platform.xml"
$log = Join-Path $logs "$Platform.log"
Remove-Item $results -ErrorAction SilentlyContinue
$unityArgs = @(
  '-batchmode', '-nographics', '-projectPath', "`"$proj`"", '-runTests', '-testPlatform', $Platform,
  '-assemblyNames', "Sokak.Tests.$(if ($Platform -eq 'EditMode') {'Editor'} else {'Runtime'})", '-testResults', "`"$results`"", '-logFile', "`"$log`"")
if ($Filter) { $unityArgs += @('-testFilter', $Filter) }
$p = Start-Process $Unity -Wait -PassThru -ArgumentList $unityArgs
if (-not (Test-Path $results)) {
  "No results (exit $($p.ExitCode)). Compile errors:"
  Select-String $log -Pattern 'error CS|Scripts have compiler errors|error:' | Select-Object -First 20 | ForEach-Object { $_.Line.Trim() }
  exit 1
}
[xml]$x = Get-Content $results
$run = $x.'test-run'
"$Platform : $($run.result)  total $($run.total)  passed $($run.passed)  failed $($run.failed)  skipped $($run.skipped)"
$x.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object { "FAIL $($_.fullname): $($_.failure.message.'#cdata-section'.Trim())" }
exit $p.ExitCode
