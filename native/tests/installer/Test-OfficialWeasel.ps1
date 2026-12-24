# SPDX-License-Identifier: GPL-3.0-only
#Requires -Version 7.2
param(
  [Parameter(Mandatory)][string]$Installer,
  [Parameter(Mandatory)][string]$Archive,
  [Parameter(Mandatory)][string]$ReportDirectory
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -cne 'true' -or $env:RUNNER_ENVIRONMENT -cne 'github-hosted' -or
    -not [Environment]::Is64BitProcess) {
  throw 'The official installer test runs only on a fresh GitHub-hosted x64 Windows runner.'
}
$programRoot = Join-Path $env:ProgramFiles 'Rime'
$userRoot = Join-Path $env:APPDATA 'Rime'
foreach ($path in @($programRoot, $userRoot, 'HKCU:\Software\Rime\Weasel', $ReportDirectory)) {
  if (Test-Path -LiteralPath $path) { throw "Expected a clean runner. Existing location: $path" }
}
if (Get-Process -Name WeaselServer -ErrorAction SilentlyContinue) { throw 'Existing official service' }
function Assert-FileHash([string]$Path, [string]$Expected) {
  if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() -cne $Expected) {
    throw "Unexpected binary: $Path"
  }
}
function Invoke-WeaselProgram([string]$Path, [string]$Argument, [int]$Seconds) {
  $process = Start-Process -FilePath $Path -ArgumentList $Argument -WindowStyle Hidden -PassThru
  if (-not $process.WaitForExit($Seconds * 1000)) { throw "Timeout running $Path $Argument" }
  if ($process.ExitCode -ne 0) { throw "$Path $Argument returned $($process.ExitCode)" }
}

$null = New-Item -ItemType Directory -Path $ReportDirectory
Assert-FileHash $Installer 'f2eebdc008df4516a3392fb581885974a1af4a66aef8609bbdc9f7910b9943a8'
$staging = Join-Path $env:RUNNER_TEMP 'official-adapter-unpacked'
if (Test-Path -LiteralPath $staging) { throw 'Use a new extraction directory.' }
[IO.Compression.ZipFile]::ExtractToDirectory($Archive, $staging)
$manifest = Get-Content -LiteralPath (Join-Path $staging 'package-manifest.json') -Raw | ConvertFrom-Json
if ($manifest.source_ref -cne $env:GITHUB_SHA -or $manifest.profile -cne 'official-weasel') {
  throw 'Wrong adapter archive'
}
$fresh = Join-Path $staging 'FreshUserProfile'
$files = @($manifest.files | Where-Object { $_.path.StartsWith('FreshUserProfile/') })
if (-not $files.Count -or @(Get-ChildItem -LiteralPath $fresh -File -Recurse).Count -ne $files.Count) {
  throw 'Incomplete fresh profile'
}
foreach ($entry in $files) {
  Assert-FileHash (Join-Path $staging $entry.path) $entry.sha256
}
Write-Host 'Installing the pinned Weasel 0.18.0 package on a clean Windows runner'
Invoke-WeaselProgram $Installer '/S' 600
$servers = @(Get-ChildItem -LiteralPath $programRoot -File -Filter 'WeaselServer.exe' -Recurse)
if ($servers.Count -ne 1) { throw 'Expected one installed Weasel server' }
$server = $servers[0]
$installed = $server.DirectoryName
Assert-FileHash (Join-Path $installed 'rime.dll') '61f5793a3dffd532b06cd9aef4db0314c4abcbf75d007e4b4da813bd910c7e62'
if (-not (Test-Path -LiteralPath (Join-Path $userRoot 'build/default.yaml')) -or
    (Test-Path -LiteralPath (Join-Path $userRoot 'build/cn_stellae.schema.yaml'))) {
  throw 'Expected the initial, unmodified Weasel workspace'
}
$deadline = [DateTime]::UtcNow.AddSeconds(30)
do {
  $running = @(Get-Process -Name WeaselServer -ErrorAction SilentlyContinue | Where-Object Path -eq $server.FullName)
  if ($running.Count -eq 1) { break }
  Start-Sleep -Milliseconds 200
} while ([DateTime]::UtcNow -lt $deadline)
if ($running.Count -ne 1) { throw 'The installer did not start WeaselServer' }
try {
  # Use the stock installer-created directory, including its initial caches.
  foreach ($item in Get-ChildItem -LiteralPath $fresh -Force) {
    Copy-Item -LiteralPath $item.FullName -Destination $userRoot -Recurse -Force
  }
  Write-Host 'Deploying FreshUserProfile once using the installed WeaselDeployer'
  Invoke-WeaselProgram (Join-Path $installed 'WeaselDeployer.exe') '/deploy' 900
  $sessionPath = Join-Path $ReportDirectory 'first-session.json'
  & python (Join-Path $PSScriptRoot 'Probe-OfficialWeasel.py') --server-pid $running[0].Id --output $sessionPath
  if ($LASTEXITCODE) { throw 'First stock server session failed.' }
  $report = [ordered]@{
    passed = $true
    sourceRef = $env:GITHUB_SHA
    archiveSha256 = (Get-FileHash -LiteralPath $Archive).Hash.ToLowerInvariant()
    archiveFilesCopied = $files.Count
    stockInstall = '0.18.0.0'
    stockInstallerExecuted = $true
    adapterDeployments = 1
    session = Get-Content -LiteralPath $sessionPath -Raw | ConvertFrom-Json
  }
  $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'installed.json') -Encoding utf8NoBOM
  $report | ConvertTo-Json -Depth 5
} finally {
  if (-not $running[0].HasExited) { Invoke-WeaselProgram $server.FullName '/quit' 30 }
}
