# SPDX-License-Identifier: GPL-3.0-only
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'DlcSpelling.ps1') -ProfileRoot (Join-Path $PSScriptRoot '../../config/pc')

$cases = @{
    'ying' = 'yin/'
    'yi yi dui ying' = 'yi/yi/duei/yin/'
    'yi ji cheng xing zhu ji ban' = 'yi/ji/chen/xin/zhu/ji/ban/'
}
foreach ($code in $cases.Keys) {
    $actual = Exact-Spelling $code
    if ($actual -cne $cases[$code]) { throw "For '$code' expected '$($cases[$code])', got '$actual'." }
}
"Passed $($cases.Count) exact spelling cases"
