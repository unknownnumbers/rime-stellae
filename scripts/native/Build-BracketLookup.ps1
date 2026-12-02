# SPDX-License-Identifier: GPL-3.0-only
# Build the x64 Lua module against the same N01 engine and headers in the bundle.
param(
    [Parameter(Mandatory)][string]$Engine,
    [Parameter(Mandatory)][string]$EngineSources,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$out = [IO.Path]::GetFullPath($OutputDirectory)
[void][IO.Directory]::CreateDirectory($out)
$include = Join-Path $out 'include'
[void][IO.Directory]::CreateDirectory($include)
$archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $EngineSources).Path)
try {
    $headers = @('src/rime_api.h', 'src/rime_api_stdbool.h', 'src/rime_api_deprecated.h',
        'plugins/lua/thirdparty/lua5.4/lua.h', 'plugins/lua/thirdparty/lua5.4/luaconf.h',
        'plugins/lua/thirdparty/lua5.4/lauxlib.h')
    foreach ($name in $headers) {
        $entry = $archive.GetEntry($name)
        if (!$entry) { throw "Required N01 source header missing: $name" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $include ([IO.Path]::GetFileName($name))), $true)
    }
} finally { $archive.Dispose() }
$exports = & dumpbin.exe /nologo /exports $Engine
if ($LASTEXITCODE) { throw 'Could not read the N01 exports.' }
$names = @(foreach ($line in $exports) {
    if ($line -match '^\s*\d+\s+[0-9A-Fa-f]+\s+[0-9A-Fa-f]+\s+([A-Za-z_]\w*)\s*$') { $Matches[1] }
})
if ($names -cnotcontains 'rime_get_api' -or $names -cnotcontains 'luaL_checkinteger') { throw 'Required N01 exports are missing.' }
$definition = Join-Path $out 'rime.def'
[IO.File]::WriteAllLines($definition, (@('LIBRARY rime.dll', 'EXPORTS') + $names), [Text.Encoding]::ASCII)
$lib = Join-Path $out 'rime.lib'
& lib.exe /nologo /machine:x64 ("/def:"+$definition) ("/out:"+$lib)
if ($LASTEXITCODE) { throw 'Could not build the N01 import library.' }
$source = (Resolve-Path (Join-Path $PSScriptRoot '../../native/brackets/BracketLookup.cpp')).Path
$image = Join-Path $out 'stellae_bracket_lookup.dll'
& cl.exe /nologo /utf-8 /O2 /MT /EHsc /LD $source ("/I"+$include) ("/Fo"+(Join-Path $out 'lookup.obj')) /link /Brepro $lib ("/out:"+$image) ("/implib:"+(Join-Path $out 'lookup.lib'))
if ($LASTEXITCODE) { throw 'Could not build the bracket lookup module.' }
