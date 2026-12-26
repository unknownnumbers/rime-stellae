# SPDX-License-Identifier: GPL-3.0-only
# Load the spelling table from the same profile as the dictionary probe.
param([Parameter(Mandatory)][string]$ProfileRoot)

$canonicalForms = @{}
$table = Join-Path $ProfileRoot 'lua/data/cn_forms.lua'
foreach ($line in [IO.File]::ReadLines($table, [Text.Encoding]::UTF8)) {
    if ($line -notmatch '^\s*\["([^"\r\n]+)"\]=\{') { continue }
    $syllable = $Matches[1]
    $forms = @([regex]::Matches($line, '\["([^"\r\n]+)"\]=0') |
        ForEach-Object { $_.Groups[1].Value } | Sort-Object)
    if ($forms.Count) { $canonicalForms[$syllable] = $forms[0] }
}

function Exact-Spelling([string]$code) {
    $parts = foreach ($part in $code.Split(' ')) {
        if ($canonicalForms.ContainsKey($part)) { $canonicalForms[$part] } else { $part }
    }
    # Close the final syllable as well. A quote commits the current composition.
    return ($parts -join '/') + '/'
}
