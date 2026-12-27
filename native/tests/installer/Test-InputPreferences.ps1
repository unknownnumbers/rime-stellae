# SPDX-License-Identifier: GPL-3.0-only
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
if(-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){
  throw 'This test changes input groups and requires a disposable Windows runner.'
}
$program=Join-Path $env:ProgramFiles 'RimeStellae'
$user=Join-Path $env:APPDATA 'RimeStellae'
$out=Join-Path $env:RUNNER_TEMP 'input-preferences'
$setup=Join-Path $program 'StellaeSetup.exe'
$deployer=Join-Path $program 'StellaeDeployer.exe'
$server=Join-Path $program 'StellaeServer.exe'
$key='HKCU:/Software/RimeStellae'
if((Test-Path -LiteralPath $program) -or (Test-Path -LiteralPath $user) -or (Test-Path -LiteralPath $key)){
  throw 'An existing installation is present.'
}
$null=New-Item -ItemType Directory -Path $out
$env:STELLAE_BUNDLE_TEST_TRACE=Join-Path $out 'installer.log'
$checks=[Collections.Generic.List[string]]::new()
function Confirm-Result([bool]$Ok,[string]$Label){
  if(-not $Ok){throw $Label}
  $checks.Add($Label)
  Write-Host "Passed $Label"
}
function Invoke-Tool([string]$Exe,[string[]]$Arguments,[int[]]$Expected=@(0),[switch]$ReadOutput){
  $launch=[Diagnostics.ProcessStartInfo]::new($Exe)
  $launch.UseShellExecute=$false
  $launch.CreateNoWindow=$true
  foreach($argument in $Arguments){$launch.ArgumentList.Add($argument)}
  if($ReadOutput){
    $launch.RedirectStandardOutput=$true
    $launch.StandardOutputEncoding=[Text.Encoding]::UTF8
  }
  $child=[Diagnostics.Process]::Start($launch)
  if($ReadOutput){$pending=$child.StandardOutput.ReadToEndAsync()}
  if(-not $child.WaitForExit(420000)){throw "Timed out running $Exe $Arguments"}
  if($child.ExitCode -notin $Expected){throw "Exit $($child.ExitCode) from $Exe $Arguments"}
  if($ReadOutput){return $pending.GetAwaiter().GetResult().Trim()}
}
function Get-Snapshot([string]$Label){
  $target=Join-Path $out ($Label+'.json')
  Invoke-Tool "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" @('-NoProfile','-NonInteractive','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot '../../../installer/NativeProfileSnapshot.ps1'),'-OutputFile',$target)
  Get-Content -Raw -LiteralPath $target|ConvertFrom-Json
}
function Confirm-Preferences([string]$Label,[int]$Id,[string]$Script,[string]$Glyph){
  $state=Get-ItemProperty -LiteralPath $key
  Confirm-Result ($state.InputLanguageId -eq $Id -and $state.OutputScript -ceq $Script -and $state.GlyphRegion -ceq $Glyph) "$Label saved independent settings"
  $snapshot=Get-Snapshot $Label
  $ours=@($snapshot.Enabled|Where-Object {$_.Id -match '0230F8DE-23D2-4E61-B45B-B6DB84E71145'})
  $tip=$Id.ToString('X4')+':{0230F8DE-23D2-4E61-B45B-B6DB84E71145}{73E8015B-B517-45EE-8584-38C01CEDD224}'
  Confirm-Result ($ours.Count -eq 1 -and $ours[0].Id -eq $tip -and $ours[0].Type -eq 1 -and -not $ours[0].TipSubstituted) "$Label one TSF profile without an IMM substitute"
  $tags=if($Id -eq 0x40c){@('fr-FR')}else{@('zh-HK','zh-Hant-HK')}
  Confirm-Result (@($snapshot.Languages|Where-Object {$_.LanguageTag -in $tags -and $tip -in $_.Tips}).Count -eq 1) "$Label correct Windows language list"
  Confirm-Result (@($baseline.Enabled|Where-Object {$_.Id -notin $snapshot.Enabled.Id}).Count -eq 0) "$Label preserves original keyboards"
  $reset=if($Script -eq 'SC'){1}else{0}
  $schema=Get-Content -LiteralPath (Join-Path $user 'build/cn_stellae.schema.yaml') -Raw
  $style=Get-Content -LiteralPath (Join-Path $user 'build/stellae.yaml') -Raw
  Confirm-Result ($schema -match "(?m)name: simplification\s+reset: $reset\b") "$Label compiled script"
  Confirm-Result ($style -match ('(?m)^  font_face: "?Noto Sans CJK '+$Glyph+'\b')) "$Label compiled glyph"
}

$baseline=Get-Snapshot 'before'
# Simulate the user's last installer choice on this disposable runner.
$null=New-Item -Path $key
Set-ItemProperty -LiteralPath $key -Name InstallRomanFont -Value '0'
$fontKey='HKCU:/Software/Microsoft/Windows NT/CurrentVersion/Fonts'
function Get-TrialFont([string]$Name) {
  $fonts=Get-Item -LiteralPath $fontKey -ErrorAction SilentlyContinue
  if ($fonts) { $fonts.GetValue("$Name (OpenType)", $null) }
}
$romanBefore=Get-TrialFont 'Latin Modern Roman 10'
Invoke-Tool $Installer @('/S','/group:fr-FR','/t','/glyph:HK') @(0,3010)
Confirm-Preferences 'french' 0x040c TC HK
$mathBefore=Get-TrialFont 'Latin Modern Math'
Confirm-Result ((Get-TrialFont 'Latin Modern Roman 10') -eq $romanBefore -and
  (Get-ItemPropertyValue -LiteralPath $key -Name InstallRomanFont) -eq '0') 'Skip the unselected Roman font'
Confirm-Result ($mathBefore -and (Test-Path -LiteralPath $mathBefore)) 'Install the selected math font'
Set-ItemProperty -LiteralPath $key -Name InstallCjkFont -Value '0'
Set-ItemProperty -LiteralPath $key -Name InstallMathFont -Value '0'
# A subsequent silent update must reuse all three independent preferences.
Invoke-Tool $Installer @('/S') @(0,3010)
Confirm-Preferences 'upgrade' 0x040c TC HK
$choices=Get-ItemProperty -LiteralPath $key
Confirm-Result ($choices.InstallCjkFont -eq '0' -and $choices.InstallRomanFont -eq '0' -and
  $choices.InstallMathFont -eq '0') 'Silent upgrade keeps all three opt-outs'
Confirm-Result ((Get-TrialFont 'Latin Modern Math') -eq $mathBefore -and (Test-Path -LiteralPath $mathBefore)) 'Opt-out retains installed Windows fonts'
$glyphPath=Join-Path $user 'stellae_glyph.yaml'
$outputPath=Join-Path $user 'stellae_output.yaml'
[IO.File]::AppendAllText($glyphPath,"`n# local glyph note`n")
Invoke-Tool $setup @('/s')
Confirm-Result ([IO.File]::ReadAllText($glyphPath).Contains('# local glyph note')) 'Changing output preserves glyph edits'
[IO.File]::AppendAllText($outputPath,"`n# local output note`n")
Confirm-Preferences 'script' 0x040c SC HK
foreach($region in 'JP','KR','SC','TC'){
  Invoke-Tool $setup @("/glyph:$region")
  Confirm-Preferences "glyph-$region" 0x040c SC $region
}
Invoke-Tool $setup @('/group:zh-HK')
Confirm-Preferences 'group' 0x0c04 SC TC
Confirm-Result ([IO.File]::ReadAllText($outputPath).Contains('# local output note')) 'Changing glyph and group preserves output edits'
Invoke-Tool $setup @('/group:no-such-locale') @(2)
Invoke-Tool $setup @('/glyph:invalid') @(2)
Invoke-Tool $setup @('/hk') @(2)

foreach($removed in '/eu','/du','/testing','/release'){Invoke-Tool $setup @($removed) @(2)}
Confirm-Result (-not (Test-Path -LiteralPath "$key/Updates")) 'No updater registration'
$groups=Invoke-Tool $setup @('/languages') -ReadOutput
Confirm-Result ($groups -match '(?m)^fr-FR\t' -and $groups -match '(?m)^zh-(Hant-)?HK\t') 'Settings center reads native Windows groups'
$oldOutput=[IO.File]::ReadAllText($outputPath)
$oldGlyph=[IO.File]::ReadAllText($glyphPath)
function Confirm-Rollback([string]$Label){
  Confirm-Result ([IO.File]::ReadAllText($outputPath) -ceq $oldOutput -and [IO.File]::ReadAllText($glyphPath) -ceq $oldGlyph) "$Label restored both patches"
  Confirm-Preferences $Label 0x0c04 SC TC
}
# Reject the second write while the first generated patch has already changed.
$lock=[IO.File]::Open($glyphPath,'Open','Read','Read')
try{Invoke-Tool $setup @('/group:fr-FR','/t','/glyph:JP') @(1)}finally{$lock.Dispose()}
Confirm-Rollback 'locked-file'
# A busy deployer also prevents the recovery deployment. The files must
# still be restored and the caller must receive a distinct recovery status.
$busy=[Threading.Mutex]::new($true,'RimeStellaeDeployerExclusiveMutex')
try{Invoke-Tool $setup @('/group:fr-FR','/t','/glyph:JP') @(3)}finally{$busy.ReleaseMutex();$busy.Dispose()}
Confirm-Rollback 'busy-deployer'
# Exercise a failure after the OS accepted the new group, not just a bad
# command line. Only modify this disposable runner's installed policy.
$policy=Join-Path $program 'InstallProfilePolicy.ps1'
$originalPolicy=[IO.File]::ReadAllBytes($policy)
try{
  Add-Content -LiteralPath $policy -Value ('if($Action -eq ''Finalize'' -and $Group -eq ''fr-FR''){exit 1}') -Encoding utf8
  Invoke-Tool $setup @('/group:fr-FR','/t','/glyph:JP') @(1)
}finally{[IO.File]::WriteAllBytes($policy,$originalPolicy)}
Confirm-Rollback 'placement-failure'

# Inspect the installed preference dialog using ordinary cross-process
# control messages. Check that all three axes can actually be edited.
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class InputDialog {
  [StructLayout(LayoutKind.Sequential)]
  public struct Rect { public int left,top,right,bottom; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
  [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr window, int id);
  [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr window);
  [DllImport("user32.dll")] public static extern IntPtr SendMessageW(IntPtr window, uint code, IntPtr w, IntPtr l);
  [DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=CharSet.Unicode,ExactSpelling=true)]
  public static extern IntPtr ReadText(IntPtr window,uint code,IntPtr index,System.Text.StringBuilder text);
  [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr window, uint code, IntPtr w, IntPtr l);
}
"@
$dialog=Start-Process -FilePath $setup -PassThru
try {
  for($i=0;$i -lt 150;$i++){
    $dialog.Refresh()
    $window=$dialog.MainWindowHandle
    if($window -and [InputDialog]::GetDlgItem($window,1005) -ne [IntPtr]::Zero){break}
    Start-Sleep -Milliseconds 100
  }
  $controls=@{}
  foreach($id in 1000,1001,1005,1006,1008){
    $controls[$id]=[InputDialog]::GetDlgItem($window,$id)
    Confirm-Result ($controls[$id] -ne [IntPtr]::Zero -and [InputDialog]::IsWindowEnabled($controls[$id])) "Preference control $id is enabled after installation"
  }
  $count=[InputDialog]::SendMessageW($controls[1005],0x146,0,0).ToInt32()
  Confirm-Result ($count -gt 100) "System languages available ($count)"
  Confirm-Result ([InputDialog]::SendMessageW($controls[1006],0x146,0,0).ToInt32() -eq 5) 'All five regional glyph choices'
  Confirm-Result ([InputDialog]::SendMessageW($controls[1006],0x147,0,0).ToInt32() -eq 1) 'Reopened glyph is TC'
  Confirm-Result ([InputDialog]::SendMessageW($controls[1000],0xF0,0,0).ToInt32() -eq 1) 'Reopened output is SC'
  $options=for($i=0;$i -lt 5;$i++){
    $label=[Text.StringBuilder]::new(256)
    $null=[InputDialog]::ReadText($controls[1006],0x148,$i,$label)
    $label.ToString()
  }
  Confirm-Result (($options -join ',') -ceq 'SC,TC,HK,JP,KR') 'Exact glyph labels and order'
  # Select French by the language ID stored in the combo box, independent
  # of the localized display name and the OS sort order.
  $fr=-1
  for($n=0;$n -lt $count;$n++){
    if([InputDialog]::SendMessageW($controls[1005],0x150,$n,0).ToInt32() -eq 0x040C){$fr=$n;break}
  }
  Confirm-Result ($fr -ge 0) 'fr-FR is offered by the group selector'
  $null=[InputDialog]::SendMessageW($controls[1005],0x14E,$fr,0)
  $null=[InputDialog]::SendMessageW($controls[1001],0xF5,0,0)
  $null=[InputDialog]::SendMessageW($controls[1006],0x14E,2,0)
  $null=[InputDialog]::SendMessageW($window,0x111,(65536+1006),$controls[1006])
  # Only the synthetic setup dialog is captured, never the entire desktop.
  Add-Type -AssemblyName System.Drawing
  $bounds=[InputDialog+Rect]::new()
  $null=[InputDialog]::GetWindowRect($window,[ref]$bounds)
  $image=[Drawing.Bitmap]::new(($bounds.right-$bounds.left),($bounds.bottom-$bounds.top))
  $graphics=[Drawing.Graphics]::FromImage($image)
  $dc=$graphics.GetHdc()
  try{$rendered=[InputDialog]::PrintWindow($window,$dc,2)}
  finally{$graphics.ReleaseHdc($dc);$graphics.Dispose()}
  if($rendered){$image.Save((Join-Path $out 'input-preferences.png'),[Drawing.Imaging.ImageFormat]::Png)}
  $image.Dispose()
  $ok=[InputDialog]::GetDlgItem($window,1)
  Confirm-Result ($ok -ne [IntPtr]::Zero -and [InputDialog]::PostMessageW($ok,0xF5,0,0)) 'Clicked OK on the installed dialog'
  if(-not $dialog.WaitForExit(90000)){
    $dialog.Refresh()
    $current=Get-ItemProperty -LiteralPath $key
    $children=Get-CimInstance Win32_Process -Filter "ParentProcessId=$($dialog.Id)"|ForEach-Object Name
    throw "Preferences still running. Window=$($dialog.MainWindowTitle) Group=$($current.InputLanguage) Output=$($current.OutputScript) Glyph=$($current.GlyphRegion) Children=$children"
  }
  Confirm-Result ($dialog.ExitCode -eq 0) 'Preferences saved using the installed dialog'
}finally{if(-not $dialog.HasExited){$dialog.Kill()}}
Confirm-Preferences 'dialog' 0x040c TC HK

$dict='stellae_test_words'
# Exercise the backup location as well as the word-list filenames.
$sync=Join-Path $out '临时 同步'
$installation=Join-Path $user 'installation.yaml'
$info=Get-Content -Raw -LiteralPath $installation
$info=$info -replace '(?m)^sync_dir:.*$',('sync_dir: "'+$sync.Replace('\','/')+'"')
[IO.File]::WriteAllText($installation,$info,[Text.UTF8Encoding]::new($false))
$incoming=Join-Path $out '临时 词条.txt'
$exported=Join-Path $out '词库 导出.txt'
$restored=Join-Path $out '词库 还原.txt'
[IO.File]::WriteAllText($incoming,"墨芯测试`tmo xin ce shi`t33`n候选`thou xuan`t11`n",[Text.UTF8Encoding]::new($false))
Invoke-Tool $deployer @('/dict','invalid') @(2)
$count=Invoke-Tool $deployer @('/dict','import',$dict,$incoming) -ReadOutput
Confirm-Result ($count -eq '2') 'Imported two dictionary entries from a Unicode path'
$list=Invoke-Tool $deployer @('/dict','list') -ReadOutput
Confirm-Result ($dict -in ($list -split '\r?\n')) 'Listed the imported dictionary'
$count=Invoke-Tool $deployer @('/dict','export',$dict,$exported) -ReadOutput
Confirm-Result ($count -eq '2' -and (Get-Content -Raw -LiteralPath $exported) -match '墨芯测试') 'Exported both entries'
$snapshot=Invoke-Tool $deployer @('/dict','backup',$dict) -ReadOutput
Confirm-Result ((Test-Path -LiteralPath $snapshot -PathType Leaf) -and [IO.Path]::GetFullPath($snapshot).StartsWith($sync+'\')) 'Backup returned its Unicode snapshot path'
# Move the synthetic store aside to ensure restore recreates it from disk.
Move-Item -LiteralPath (Join-Path $user ($dict+'.userdb')) -Destination (Join-Path $out 'before-restore.userdb')
Invoke-Tool $deployer @('/dict','restore',$snapshot)
$count=Invoke-Tool $deployer @('/dict','export',$dict,$restored) -ReadOutput
$words=@(Get-Content -LiteralPath $restored|Where-Object {$_ -and $_ -notmatch '^#'})
$original=@(Get-Content -LiteralPath $exported|Where-Object {$_ -and $_ -notmatch '^#'})
Confirm-Result ($count -eq '2' -and -not (Compare-Object $original $words)) 'Restored the same two entries and weights'
$running=Get-Process -Name StellaeServer -ErrorAction Stop
$quit=[Diagnostics.ProcessStartInfo]::new($server,'/quit ')
$quit.UseShellExecute=$false
$child=[Diagnostics.Process]::Start($quit)
Confirm-Result ($child.WaitForExit(10000) -and $running.WaitForExit(10000)) 'Server accepts /quit with trailing whitespace'
$probe=Join-Path $PSScriptRoot 'Test-InstalledBundleReady.ps1'
Invoke-Tool (Get-Process -Id $PID).Path @('-NoProfile','-File',$probe,'-EngineDll',(Join-Path $program 'rime.dll'),
  '-SharedData',(Join-Path $program 'data'),'-UserData',$user,'-SchemeSource',(Join-Path $PSScriptRoot '../../../schemes'),
  '-OutputDirectory',(Join-Path $out 'live-output'),'-ExpectedOutput','TC')
Confirm-Result $true 'Traditional output in a new session without redeployment'
[ordered]@{passed=$true;checks=$checks}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $out 'result.json') -Encoding utf8
