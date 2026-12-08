# Exports the iOS Xcode project on this VDS (where the Unity Personal license is active)
# and drops it as a tarball at an unguessable URL on okey.shivassai.com. The GitHub
# macOS job downloads it via the UNITY_IOS_EXPORT_URL secret, then archives and uploads.
# Usage: ./publish-ios-export.ps1   (stop heavy services first: heavy-mode.ps1 -Mode on)
param([string]$Unity = 'C:\Unity\6000.3.30f1\Editor\Unity.exe',
      [string]$DropRoot = 'C:\SokakOkey\iis\www\ci-drop',
      [string]$TokenFile = 'C:\SokakOkey\ci\export-token.txt')
$ErrorActionPreference = 'Stop'
$proj = $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $proj 'Logs'), (Split-Path $TokenFile) | Out-Null
if (-not (Test-Path $TokenFile)) {
  $b = New-Object byte[] 24; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
  -join ($b | ForEach-Object { $_.ToString('x2') }) | Set-Content $TokenFile -NoNewline
}
$token = (Get-Content $TokenFile -Raw).Trim()
$out = Join-Path $proj 'Builds\iOS'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
$log = Join-Path $proj 'Logs\export.log'
$p = Start-Process $Unity -Wait -PassThru -ArgumentList @('-batchmode', '-nographics', '-quit', '-projectPath', "`"$proj`"",
  '-buildTarget', 'iOS', '-executeMethod', 'Sokak.Editor.BuildScript.ExportIOS', '-logFile', "`"$log`"")
if ($p.ExitCode -ne 0) { Select-String $log -Pattern 'error|Exception' | Select-Object -First 15 | ForEach-Object { $_.Line }; throw "export failed ($($p.ExitCode))" }
$dir = Join-Path $DropRoot $token
New-Item -ItemType Directory -Force $dir | Out-Null
$tgz = Join-Path $dir 'unity-ios.tgz'
tar -czf $tgz -C $out .
if ($LASTEXITCODE -ne 0) { throw 'tar failed' }
$sha = (Get-FileHash $tgz -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content (Join-Path $dir 'unity-ios.tgz.sha256') $sha -NoNewline
"{0:N0} MB  sha256 {1}" -f ((Get-Item $tgz).Length / 1MB), $sha
"URL: https://okey.shivassai.com/ci-drop/$token/unity-ios.tgz"
