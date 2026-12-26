# SPDX-License-Identifier: GPL-3.0-only
# These tests create their own synthetic inputs. Keep report paths shared with bundle.
param([Parameter(Mandatory)][string]$WorkDirectory)
$ErrorActionPreference = 'Stop'
$tests = [ordered]@{
    BundleData = 'shared-policy'
    BundleNotices = 'notices-policy'
    BundleSourceLayout = 'source-layout-policy'
    AppearanceConfig = 'appearance-config-policy'
    DlcNamespace = 'dlc-namespace-policy'
}
foreach ($case in $tests.Keys) {
    $script = "native/tests/installer/Test-$case.ps1"
    $output = Join-Path $WorkDirectory $tests[$case]
    & "./$script" -OutputDirectory $output
    if ($case -in 'AppearanceConfig', 'DlcNamespace') {
        $ps5 = Join-Path $env:WINDIR 'System32/WindowsPowerShell/v1.0/powershell.exe'
        & $ps5 -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $script -OutputDirectory "$output-ps5"
        if ($LASTEXITCODE) { throw "Windows PowerShell 5 $case tests failed" }
    }
}
