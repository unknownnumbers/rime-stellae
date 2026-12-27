# SPDX-License-Identifier: GPL-3.0-only
#Requires -Version 7.2
param(
  [Parameter(Mandatory)][string]$OutputDirectory,
  [Parameter(Mandatory)][string]$ModuleDirectory
)
$ErrorActionPreference = 'Stop'
$stage = (Resolve-Path -LiteralPath (Join-Path $OutputDirectory 'stage/output')).Path
$moduleRoot = (Resolve-Path -LiteralPath $ModuleDirectory).Path
$release = Join-Path $OutputDirectory 'release'
$version = (Get-Content -LiteralPath (Join-Path $stage 'bundle-inputs.json') -Raw | ConvertFrom-Json).bundleVersion
$compiler = Join-Path ${env:ProgramFiles(x86)} 'NSIS/Bin/makensis.exe'
$ids = @('math','physics','computer','poetry_mini','poetry_standard','fonts')
$archives = Join-Path $OutputDirectory 'offline'
$null = New-Item -ItemType Directory -Path $archives -Force
foreach ($id in $ids) {
    $name = "stellae-dlc-$id-$version.zip"
    $file = Join-Path $moduleRoot $name
    $zip = [IO.Compression.ZipFile]::OpenRead($file)
    try {
        $domain = $id -replace '^poetry_.*$', 'poetry'
        $manifest = if ($id -eq 'fonts') { 'stellae_fonts/manifest.tsv' } else { "stellae_dlc/$domain/manifest.tsv" }
        if (-not $zip.GetEntry($manifest)) { throw "Missing manifest in $name" }
    } finally { $zip.Dispose() }
    Copy-Item -LiteralPath $file -Destination (Join-Path $archives "$id.zip")
    Copy-Item -LiteralPath $file -Destination $release
}
# Both installers use the same staged programs, engine and profiles.
Push-Location $stage
try {
    & $compiler /INPUTCHARSET UTF8 /DWEASEL_VERSION=0.17.4 /DWEASEL_BUILD=61052 /DPRODUCT_VERSION=0.17.4.61052 "/DBUNDLE_VERSION=$version" "/DSTELLAE_STANDARD=$archives" bundle.nsi 2>&1 |
        Tee-Object (Join-Path $OutputDirectory 'nsis-standard.log')
    if ($LASTEXITCODE) { throw 'Standard installer compilation failed' }
} finally { Pop-Location }
$standard = Join-Path $stage "archives/stellae-$version-standard-installer.exe"
$mini = Join-Path $release "stellae-$version-installer.exe"
function Get-OfflineZipNames([string]$Path) {
    $rows = & 7z.exe l -slt $Path
    if ($LASTEXITCODE) { throw "Cannot read $Path" }
    foreach ($line in $rows) {
        if ($line -match '^Path = (?:.*[\\/])?offline[\\/]([^\\/]+)\.zip$') { $Matches[1] }
    }
}
if (Get-OfflineZipNames $mini) { throw 'Mini contains optional modules' }
$found = @(Get-OfflineZipNames $standard)
if (Compare-Object $ids $found) { throw "Incorrect optional modules in Standard: $found" }
Copy-Item -LiteralPath $standard -Destination $release
[ordered]@{version=$version;defaultFonts=@('Noto Sans CJK Regular','Latin Modern Roman 10','Latin Modern Math');
    mini=@();standard=$ids;preselectedExtras=@()} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $release 'editions.json') -Encoding utf8NoBOM
