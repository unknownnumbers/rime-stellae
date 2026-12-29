# SPDX-License-Identifier: GPL-3.0-only
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$TestSource
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$null = New-Item -ItemType Directory -Path $OutputDirectory -Force
$name = if($TestSource){'SettingsSurface.exe'}else{'StellaeSettings.exe'}
$parameters = @(
    '/nologo', '/platform:x64', '/optimize+', '/warnaserror+', '/codepage:65001',
    ('/out:' + (Join-Path $OutputDirectory $name)),
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'Settings.manifest')),
    ('/win32icon:' + (Join-Path $root 'assets/icon/star-core.ico')),
    ('/resource:' + (Join-Path $PSScriptRoot 'Center.xaml') + ',Center.xaml'),
    ('/resource:' + (Join-Path $root 'scripts/fonts/extra-fonts.tsv') + ',extra-fonts.tsv'),
    ('/resource:' + (Join-Path $root 'scripts/fonts/collection-members.tsv') + ',collection-members.tsv'),
    ('/lib:' + (Join-Path $framework 'WPF')),
    '/r:WindowsBase.dll', '/r:PresentationCore.dll', '/r:PresentationFramework.dll',
    '/r:System.Xaml.dll', '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Windows.Forms.dll'
)
if($TestSource){
    $parameters += @('/target:exe','/main:SettingsSurface',(Resolve-Path -LiteralPath $TestSource).Path)
}else{
    $parameters += '/target:winexe'
}
$parameters += Join-Path $root 'scripts/fonts/CandidateFontNative.cs'
$parameters += Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName
$version = (Get-Content (Join-Path $root 'installer/bundle-inputs.json') -Raw -Encoding UTF8 | ConvertFrom-Json).bundleVersion
$metadata = Join-Path $OutputDirectory 'SettingsVersion.g.cs'
@(
    ('[assembly:System.Reflection.AssemblyVersion("' + [version]$version + '")]'),
    '[assembly:System.Reflection.AssemblyTitle("Stellae Settings")]',
    '[assembly:System.Reflection.AssemblyProduct("Rime Stellae")]'
) | Set-Content -LiteralPath $metadata -Encoding ASCII
try {
    & $compiler @parameters $metadata
    if($LASTEXITCODE){throw "Settings compiler exited with $LASTEXITCODE"}
} finally {
    Remove-Item -LiteralPath $metadata -Force
}

# CI simulation of a settings build and installer test change. Check the installer and profile evidence in their own VM.
