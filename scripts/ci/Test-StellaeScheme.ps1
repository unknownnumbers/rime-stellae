# SPDX-License-Identifier: GPL-3.0-only
# Run from the repository root with either the released or the freshly built N01.
param(
    [Parameter(Mandatory)][string]$Engine,
    [Parameter(Mandatory)][string]$Lookup,
    [Parameter(Mandatory)][string]$WorkDirectory
)
$ErrorActionPreference = 'Stop'
$generated = Join-Path $WorkDirectory 'source-derived-profiles'
python schemes/scripts/rebuild_profiles.py --profile stellae --output $generated
if ($LASTEXITCODE) { throw 'Stellae profile generation failed' }
$profile = Join-Path $generated 'config/pc'
Copy-Item -LiteralPath $Lookup -Destination (Join-Path $profile 'lua/ui')
$reports = Join-Path $WorkDirectory 'source-profile-tests'
$hostExe = (Get-Process -Id $PID).Path
& $hostExe -NoProfile -File schemes/tests/rebuilt-profile/Test-RebuiltProfile.ps1 -Kind pc -GeneratedProfile $profile -EnginePath $Engine -OutputPath $reports
if ($LASTEXITCODE) { throw 'N01 scheme checks failed' }
$proof = Get-Content -LiteralPath (Join-Path $reports 'proof.json') -Raw | ConvertFrom-Json
$count = @($proof.Checks).Count
if (-not $proof.Passed -or $count -ne 192) { throw "Incomplete N01 scheme evidence ($count checks)" }
if ($env:GITHUB_ENV) { "STELLAE_N01_CHECKS=$count" >> $env:GITHUB_ENV }
& $hostExe -NoProfile -File schemes/tests/schemes/Test-EnglishDlc.ps1 -Profile pc -EngineDll $Engine -OutputDirectory (Join-Path $WorkDirectory 'stellae-english-dlc')
if ($LASTEXITCODE) { throw 'Stellae English DLC checks failed' }
