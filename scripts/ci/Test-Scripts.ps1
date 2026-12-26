# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference = 'Stop'
$paths = Get-ChildItem scripts/ci, native/tests, schemes/tests -Recurse -File -Filter '*.ps1'
foreach ($file in $paths) {
    $errors = $null
    $null = [Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$errors)
    if ($errors) { throw "$file $errors" }
}
"Parsed $($paths.Count) PowerShell scripts"
./schemes/tests/schemes/Test-DlcSpelling.ps1
