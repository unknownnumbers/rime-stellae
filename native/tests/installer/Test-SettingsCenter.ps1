# SPDX-License-Identifier: GPL-3.0-only
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer,[Parameter(Mandatory)][string]$Pack)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){
    throw 'Run the installation test only on a disposable Windows runner.'
}
$program=Join-Path $env:ProgramFiles 'RimeStellae'
$user=Join-Path $env:APPDATA 'RimeStellae'
$key='HKCU:\Software\RimeStellae'
if((Test-Path -LiteralPath $program) -or (Test-Path -LiteralPath $user) -or (Test-Path -LiteralPath $key)){
    throw 'A pre-existing profile must not be used for this test.'
}
$root=Join-Path $env:RUNNER_TEMP 'settings-checks'
$env:STELLAE_BUNDLE_TEST_TRACE=Join-Path $root 'installer.log'
$null=New-Item -ItemType Directory -Path $root
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$checks=[Collections.Generic.List[string]]::new()
function Confirm-Setting([bool]$Ok,[string]$Label){
    if(-not $Ok){throw $Label}
    $checks.Add($Label)
    Write-Host "Passed $Label"
}
function Wait-Window($Child){
    for($i=0;$i -lt 300;$i++){
        $Child.Refresh()
        if($Child.HasExited){throw ('Unexpected exit '+$Child.ExitCode)}
        if($Child.MainWindowHandle -ne [IntPtr]::Zero){return $Child.MainWindowHandle}
        Start-Sleep -Milliseconds 100
    }
    throw 'No settings window appeared'
}

# Recreate the pre-install chooser using only installer bytes. No Noto
# collection or Stellae group has been registered in this profile yet.
$picker=Join-Path $root 'profile-policy'
$font=Join-Path $root 'font-payload'
& 7z.exe e $Installer '-r' 'StellaeSetup.exe' ('-o'+$picker) '-y' | Out-Null
if($LASTEXITCODE){throw 'Could not extract the chooser'}
& 7z.exe e $Installer '-r' 'NotoSansCJK-Regular.ttc' ('-o'+$font) '-y' | Out-Null
if($LASTEXITCODE){throw 'Could not extract the preview font'}
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SettingsWindows {
    [StructLayout(LayoutKind.Sequential)]
    public struct Bounds { public int left,top,right,bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Bounds r);
    [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h,IntPtr device,uint flags);
    [DllImport("user32.dll")] public static extern IntPtr SendMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
}
'@
$dialog=[Diagnostics.Process]::Start((Join-Path $picker 'StellaeSetup.exe'),'/choose /interactive')
try{
    $hwnd=Wait-Window $dialog
    foreach ($id in 1010,1011,1012) {
        $option=[SettingsWindows]::GetDlgItem($hwnd,$id)
        Confirm-Setting ([SettingsWindows]::SendMessageW($option,0xF0,0,0).ToInt32() -eq 1) "Font option $id starts checked"
    }
    $box=[SettingsWindows]::GetDlgItem($hwnd,1006)
    $sample=[SettingsWindows]::GetDlgItem($hwnd,1008)
    Confirm-Setting ($box -ne [IntPtr]::Zero -and $sample -ne [IntPtr]::Zero) 'Fresh chooser offers the live glyph preview'
    $windowRect=[SettingsWindows+Bounds]::new()
    $sampleRect=[SettingsWindows+Bounds]::new()
    $null=[SettingsWindows]::GetWindowRect($hwnd,[ref]$windowRect)
    $null=[SettingsWindows]::GetWindowRect($sample,[ref]$sampleRect)
    $area=[Drawing.Rectangle]::new(($sampleRect.left-$windowRect.left),($sampleRect.top-$windowRect.top),($sampleRect.right-$sampleRect.left),($sampleRect.bottom-$sampleRect.top))
    $printed=[Collections.Generic.HashSet[string]]::new()
    $index=0
    foreach($code in 'SC','TC','HK','JP','KR'){
        $null=[SettingsWindows]::SendMessageW($box,0x14E,$index,0)
        $null=[SettingsWindows]::SendMessageW($hwnd,0x111,(65536+1006),$box)
        $whole=[Drawing.Bitmap]::new(($windowRect.right-$windowRect.left),($windowRect.bottom-$windowRect.top))
        $g=[Drawing.Graphics]::FromImage($whole)
        $dc=$g.GetHdc()
        try{$ok=[SettingsWindows]::PrintWindow($hwnd,$dc,2)}finally{$g.ReleaseHdc($dc);$g.Dispose()}
        if(-not $ok){throw 'Cannot render the chooser'}
        $whole.Save((Join-Path $root "installer-$code.png"),[Drawing.Imaging.ImageFormat]::Png)
        $crop=$whole.Clone($area,$whole.PixelFormat)
        $buffer=[IO.MemoryStream]::new()
        $crop.Save($buffer,[Drawing.Imaging.ImageFormat]::Png)
        $null=$printed.Add([Convert]::ToBase64String($buffer.ToArray()))
        $buffer.Dispose();$crop.Dispose();$whole.Dispose()
        $index++
    }
    Confirm-Setting ($printed.Count -eq 5) 'All five samples render differently before installation'
    $null=$dialog.CloseMainWindow()
    Confirm-Setting ($dialog.WaitForExit(10000) -and $dialog.ExitCode -eq 1223) 'Cancel from live preview'
}finally{if(-not $dialog.HasExited){$dialog.Kill()}}
Confirm-Setting (-not (Test-Path -LiteralPath (Join-Path $picker 'input.ini')) -and -not (Test-Path -LiteralPath $key)) 'No settings persisted after cancel'

# Accept a mixed selection without installing anything. Only the staging INI changes.
$dialog=[Diagnostics.Process]::Start((Join-Path $picker 'StellaeSetup.exe'),'/choose /interactive')
try{
    $hwnd=Wait-Window $dialog
    foreach ($id in 1010,1012,1) {
        $option=[SettingsWindows]::GetDlgItem($hwnd,$id)
        $null=[SettingsWindows]::SendMessageW($option,0xF5,0,0)
    }
    Confirm-Setting ($dialog.WaitForExit(10000) -and $dialog.ExitCode -eq 0) 'Accept individual font choices'
    $ini=Get-Content -LiteralPath (Join-Path $picker 'input.ini')
    Confirm-Setting ($ini -contains 'InstallCjkFont=0' -and $ini -contains 'InstallLatinFont=1' -and
        $ini -contains 'InstallMathFont=0' -and -not (Test-Path -LiteralPath $key)) 'Only Noto Sans staged, Windows unchanged'
}finally{if(-not $dialog.HasExited){$dialog.Kill()}}

$install=[Diagnostics.Process]::Start($Installer,'/S')
Confirm-Setting ($install.WaitForExit(480000) -and $install.ExitCode -in 0,3010) 'Fresh offline installation'
$prefs=Get-ItemProperty -LiteralPath $key
Confirm-Setting ($prefs.InputLanguageId -eq 0x0c04 -and $prefs.OutputScript -ceq 'SC' -and $prefs.GlyphRegion -ceq 'SC') 'HK group with SC output and SC glyphs'
Confirm-Setting ($prefs.InstallCjkFont -eq '1' -and $prefs.InstallLatinFont -eq '1' -and
    $prefs.InstallMathFont -eq '1') 'All default fonts selected on a fresh install'
Add-Type -LiteralPath (Join-Path $program 'CandidateFontNative.cs')
foreach ($family in 'Noto Sans CJK HK','Noto Sans','Latin Modern Math') {
    Confirm-Setting ([StellaeCandidateFontNative]::HasFontFamily($family)) "$family available to Windows"
}
Confirm-Setting ((Get-ChildItem -LiteralPath (Join-Path $program 'font-library') -File).Count -eq 3) 'Default fonts available for offline reinstallation'
Confirm-Setting ((Get-ChildItem -LiteralPath (Join-Path $program 'offline') -Filter '*.zip').Count -eq 6) 'Standard includes six offline archives'
$exe=Join-Path $program 'StellaeSettings.exe'
Confirm-Setting (Test-Path -LiteralPath $exe) 'Settings executable installed'
foreach($removed in 'curl.exe','rime-install.bat','rime-install-config.bat','curl-ca-bundle.crt'){
    Confirm-Setting (-not (Test-Path -LiteralPath (Join-Path $program $removed))) "No $removed in the installed product"
}
$menu=[Environment]::GetFolderPath('CommonPrograms')
$shortcuts=@(Get-ChildItem -LiteralPath $menu -Recurse -File -Filter '*.lnk' | Where-Object {$_.DirectoryName -match 'Stellae|墨芯'})
$links=New-Object -ComObject WScript.Shell
$items=@($shortcuts | ForEach-Object {$links.CreateShortcut($_.FullName)})
Confirm-Setting (@($items | Where-Object {$_.TargetPath -eq $exe -and -not $_.Arguments}).Count -ge 1) 'Start menu opens the settings center'
Confirm-Setting (@($items | Where-Object {$_.Arguments -eq '/update'}).Count -eq 0 -and -not (Test-Path -LiteralPath "$key\Updates")) 'No update shortcut or update preference'
foreach($route in '/input','/modules','/appearance','/dict','/tools'){
    $window=[Diagnostics.Process]::Start($exe,$route)
    try{
        $null=Wait-Window $window
        $window.Refresh()
        Confirm-Setting ($window.MainWindowTitle -match 'Stellae Settings|墨芯') ("Installed route "+$route)
        for($i=0;$i -lt 120 -and -not $window.HasExited;$i++){
            $null=$window.CloseMainWindow()
            $null=$window.WaitForExit(250)
        }
        Confirm-Setting ($window.HasExited -and $window.ExitCode -eq 0) ("Closed route "+$route)
    }finally{if(-not $window.HasExited){$window.Kill()}}
}

# Run the actual WPF events with the installed setup, deployer, font and engine.
# This separate test entry point is not present in the product executable.
& (Join-Path $repo 'scripts/settings/Build-Settings.ps1') -OutputDirectory $root -TestSource (Join-Path $PSScriptRoot 'SettingsSurface.cs')
$testExe=Join-Path $program 'SettingsSurface.exe'
Copy-Item -LiteralPath (Join-Path $root 'SettingsSurface.exe') -Destination $testExe
try{
    & $testExe $root installed $Pack
    if($LASTEXITCODE){throw 'Settings surface or native integration failed'}
}finally{Remove-Item -LiteralPath $testExe -Force}
# The preview process has exited, so even WPF-mapped test fonts must now be removable.
$fontTests = @(Get-ChildItem -LiteralPath (Join-Path $root 'views-installed') -Directory |
    Where-Object { $_.Name -match '^StellaeFontTest-[0-9a-f]{32}$' })
if ($fontTests.Count -ne 1) { throw 'Expected one temporary font fixture' }
foreach ($file in 'renamed.ttf','second.ttf') {
    Remove-Item -LiteralPath (Join-Path $fontTests[0].FullName $file) -ErrorAction Stop
}
[System.IO.Directory]::Delete($fontTests[0].FullName)
Confirm-Setting $true 'Preview released both temporary fonts on exit'
Confirm-Setting $true 'Theme, live preview, input persistence, local pack activation and removal'
[ordered]@{passed=$true;checks=$checks}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $root 'settings-result.json') -Encoding utf8
