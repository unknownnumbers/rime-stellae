# SPDX-License-Identifier: GPL-3.0-only
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'This test changes Windows fonts on a disposable GitHub runner.'
}
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$library = Join-Path $OutputDirectory 'font-library'
$null = New-Item -ItemType Directory -Path $library -Force
$definition = Join-Path $repo 'installer/default-fonts/font-manifest.json'
Copy-Item -LiteralPath $definition -Destination $library
$font = (Get-Content -LiteralPath $definition -Raw | ConvertFrom-Json).files[0]
Invoke-WebRequest $font.source -OutFile (Join-Path $library $font.file) -MaximumRetryCount 2
foreach ($name in 'NotoSans-VariableFont_wdth,wght.ttf','latinmodern-math.otf') {
    Copy-Item -LiteralPath (Join-Path $repo "installer/script-fonts/$name") -Destination $library
}
& (Join-Path $repo 'scripts/settings/Build-Settings.ps1') -OutputDirectory $OutputDirectory -TestSource (Join-Path $PSScriptRoot 'SettingsSurface.cs')
# Match setup, where the installer and its font handles exit before Settings runs.
& pwsh -NoProfile -File (Join-Path $repo 'scripts/fonts/Install-CandidateFont.ps1') -SourceDirectory $library -UserDirectory (Join-Path $OutputDirectory 'user') -InstallLatin -InstallMath
if ($LASTEXITCODE) { throw 'Could not install default fonts' }
foreach ($mode in '--cold','--warm','--combined') {
    & (Join-Path $OutputDirectory 'SettingsSurface.exe') $OutputDirectory eng 976 674 --font-cycle $mode 2>&1 |
        Tee-Object -FilePath (Join-Path $OutputDirectory 'cycle.log') -Append
    if ($LASTEXITCODE) { throw "Settings exited with $LASTEXITCODE during a font change ($mode)" }
}
