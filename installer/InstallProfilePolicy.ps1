#Requires -Version 5.1
[CmdletBinding()]
param(
  [Parameter(Mandatory)][ValidateSet('Capture','Finalize')][string]$Action,
  [Parameter(Mandatory)][string]$StateFile,
  [string]$Group
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
trap {
  if($env:GITHUB_ACTIONS -eq 'true' -and $env:STELLAE_INSTALLER_POLICY_TRACE -eq '1' -and $env:GITHUB_WORKSPACE){
    $folder=Join-Path $env:GITHUB_WORKSPACE 'policy-diagnostics'
    $null=New-Item -ItemType Directory -Path $folder -Force
    [ordered]@{Action=$Action;Error=$_.Exception.Message;Position=$_.InvocationInfo.PositionMessage;ExceptionType=$_.Exception.GetType().FullName}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $folder ($Action+'-error.json')) -Encoding UTF8
  }
  break
}
. (Join-Path $PSScriptRoot 'NativeProfileSnapshot.ps1') -LibraryOnly
$ownClass='{0230F8DE-23D2-4E61-B45B-B6DB84E71145}'
$ownProfile='{73E8015B-B517-45EE-8584-38C01CEDD224}'
function Read-KeyboardValues([string]$Subkey) {
  $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Keyboard Layout\'+$Subkey)
  $rows=@()
  if($key){try{$rows=@(foreach($name in $key.GetValueNames()){[ordered]@{Name=$name;Value=[string]$key.GetValue($name) }})}finally{$key.Dispose()}}
  return $rows
}
function Get-DefaultTip {
  $override=Get-WinDefaultInputMethodOverride
  if($override){return [string]$override.InputMethodTip}
  return ''
}
# Windows NLS returns zh-HK, but the user language list expands the script
# when a new group is saved. Use the list's spelling for the new entry and
# compare both forms identically without changing any other input settings.
function Get-ProfileLanguageTag([string]$Name) {
  if($Name -match '^zh-(CN|SG)$'){return 'zh-Hans-'+$Matches[1]}
  if($Name -match '^zh-(HK|TW|MO)$'){return 'zh-Hant-'+$Matches[1]}
  return $Name
}
function Test-SameLanguageList($Wanted,$Actual) {
  if($Wanted.Count -ne $Actual.Count){return $false}
  for($index=0;$index -lt $Wanted.Count;$index++){
    $entry=$Wanted[$index];$other=$Actual[$index]
    if((Get-ProfileLanguageTag $entry.LanguageTag) -ne (Get-ProfileLanguageTag $other.LanguageTag) -or
       ($entry.InputMethodTips -join ';') -ne ($other.InputMethodTips -join ';') -or
       $entry.Spellchecking -ne $other.Spellchecking -or $entry.Handwriting -ne $other.Handwriting){return $false}
  }
  return $true
}
function Get-PreviousStellaeLayouts {
  # During an upgrade the previous Setup removes its classic layouts. Never
  # re-add them while restoring unrelated keyboards and the current default.
  $layouts=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey('SYSTEM\CurrentControlSet\Control\Keyboard Layouts')
  try {
    foreach($name in $layouts.GetSubKeyNames()){
      if($name -notmatch '^E[0-9A-F]{3}(0404|0804|0C04)$'){continue}
      $item=$layouts.OpenSubKey($name)
      if($item){
        try {
          if($item.GetValue('Ime File') -eq 'stellae.ime'){$name.Substring(4)+':'+$name}
        }finally{$item.Dispose()}
      }
    }
  }finally{$layouts.Dispose()}
}
if($Action -eq 'Capture') {
  [ordered]@{
    SchemaVersion=2;LegacyTips=@(Get-PreviousStellaeLayouts);Before=(Get-StellaeNativeProfileSnapshot);DefaultTip=(Get-DefaultTip)
    Preload=@(Read-KeyboardValues 'Preload');Substitutes=@(Read-KeyboardValues 'Substitutes')
  }|ConvertTo-Json -Depth 12|Set-Content -LiteralPath $StateFile -Encoding UTF8
  exit 0
}
$state=Get-Content -LiteralPath $StateFile -Raw|ConvertFrom-Json
if($Group){
  $id=[Globalization.CultureInfo]::GetCultureInfo($Group).LCID -band 65535
}else{
  $base=[Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::CurrentUser,[Microsoft.Win32.RegistryView]::Registry32)
  try{
    $key=$base.OpenSubKey('Software\RimeStellae')
    if(-not $key){throw 'The installed Stellae preference is missing'}
    try{
      $Group=[string]$key.GetValue('InputLanguage','')
      $id=[int]$key.GetValue('InputLanguageId',0)
    }finally{$key.Dispose()}
  }finally{$base.Dispose()}
}
if(-not $Group -or $id -in @(0,127,4096)){throw 'Select a Windows language with a distinct LANGID'}
$lang=$id.ToString('X4')
$tag=Get-ProfileLanguageTag $Group
$selected=$lang+':'+$ownClass+$ownProfile
$before=$state.Before
$desired=New-WinUserLanguageList 'en-US'
$desired.Clear()
$target=$null
foreach($row in @($before.Languages)) {
  $entryList=New-WinUserLanguageList $row.LanguageTag
  $entry=$entryList[0]
  $entry.InputMethodTips.Clear()
  $targetGroup=(Get-ProfileLanguageTag $entry.LanguageTag) -eq $tag -and $null -eq $target
  if($targetGroup){$target=$entry}
  foreach($tip in $row.Tips){
    if($tip -notmatch [regex]::Escape($ownClass) -and $tip -notin $state.LegacyTips){$entry.InputMethodTips.Add([string]$tip)}
    elseif($targetGroup -and $selected -notin $entry.InputMethodTips){$entry.InputMethodTips.Add($selected)}
  }
  # Drop only a former group made empty by moving this product's own TIP.
  if($row.Tips.Count -gt 0 -and $entry.InputMethodTips.Count -eq 0){continue}
  $entry.Spellchecking=[bool]$row.Spellchecking
  $entry.Handwriting=[bool]$row.Handwriting
  $desired.Add($entry)
}
if(-not $target){
  $entryList=New-WinUserLanguageList $tag
  $target=$entryList[0]
  $target.InputMethodTips.Clear()
  $desired.Add($target)
}
if($selected -notin $target.InputMethodTips){$target.InputMethodTips.Add($selected)}
if(-not (Test-SameLanguageList $desired (Get-WinUserLanguageList))){
  Set-WinUserLanguageList -LanguageList $desired -Force
}
$defaultTip=if($state.DefaultTip -match [regex]::Escape($ownClass) -or $state.DefaultTip -in $state.LegacyTips){$selected}else{[string]$state.DefaultTip}
if($defaultTip -ne (Get-DefaultTip)){
  if($defaultTip){Set-WinDefaultInputMethodOverride -InputTip $defaultTip}
  else{Set-WinDefaultInputMethodOverride}
}
if(-not ('StellaeInstallerPolicy.Native' -as [type])) {
  Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace StellaeInstallerPolicy {
  public static class Native {
    [DllImport("input.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return:MarshalAs(UnmanagedType.Bool)]
    public static extern bool InstallLayoutOrTip(string id,uint flags);
    [DllImport("user32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnloadKeyboardLayout(IntPtr layout);
  }
}
'@
}
$expected=@($before.Enabled|Where-Object {$_.Id -notmatch [regex]::Escape($ownClass) -and $_.Id -notin $state.LegacyTips}|ForEach-Object {$_.Id})+@($selected)
$affectedLanguages=@(@($lang)+@($before.Enabled|Where-Object {$_.Id -match [regex]::Escape($ownClass)}|ForEach-Object {$_.Language})|Sort-Object -Unique)
$current=Get-StellaeNativeProfileSnapshot
foreach($tip in $expected){
  if($tip -notin @($current.Enabled.Id) -and -not [StellaeInstallerPolicy.Native]::InstallLayoutOrTip($tip,0)){throw "Could not preserve input profile: $tip"}
}
$current=Get-StellaeNativeProfileSnapshot
$oldTips=@($current.Enabled|Where-Object {
  $_.Type -eq 1 -and
  $_.Id -ne $selected -and $_.Id -eq ($_.Language+':'+$ownClass+$ownProfile)
})
foreach($row in $oldTips) {
  if(-not [StellaeInstallerPolicy.Native]::InstallLayoutOrTip($row.Id,1)){throw "Could not remove the previous Stellae input profile: $($row.Id)"}
}
if($oldTips.Count){$current=Get-StellaeNativeProfileSnapshot}

function Remove-NewFallbackLayouts($Snapshot) {
  foreach($row in @($Snapshot.Enabled|Where-Object {$_.Type -eq 2 -and $_.Id -notin $expected -and $_.Language -in $affectedLanguages})) {
    $rowLanguage=[string]$row.Language
    $match=[regex]::Match($row.Id,('^'+$rowLanguage+':(0000[0-9A-Fa-f]{4})$'),[Text.RegularExpressions.RegexOptions]::IgnoreCase)
    if(-not $match.Success){continue}
    $klid=$match.Groups[1].Value
    $layout=([uint64][Convert]::ToUInt32($klid,16) -shl 16) -bor [uint64][Convert]::ToUInt32($rowLanguage,16)
    $dependent=@($Snapshot.Dependencies|Where-Object {([Convert]::ToUInt64($_.Layout,16) -band [uint64]4294967295) -eq $layout})
    if(-not $Snapshot.QueriesComplete -or $dependent.Count){throw "A newly added layout has an unresolved dependency: $($row.Id)"}
    if(-not [StellaeInstallerPolicy.Native]::InstallLayoutOrTip($row.Id,0x80)){throw "Could not disable new fallback layout: $($row.Id)"}
    # Windows 11 can also leave a new language-to-layout alias in Preload.
    # Remove only an alias absent in the capture and matching this new layout.
    $alias=('0000'+$rowLanguage).ToLowerInvariant()
    if(-not @($state.Substitutes|Where-Object {$_.Name -eq $alias}).Count) {
      $sub=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Keyboard Layout\Substitutes',$true)
      $pre=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Keyboard Layout\Preload',$true)
      try{
        if($sub -and [string]$sub.GetValue($alias) -eq $klid) {
          if($pre){foreach($name in $pre.GetValueNames()){
            if([string]$pre.GetValue($name) -eq $alias -and -not @($state.Preload|Where-Object {$_.Value -eq $alias}).Count){$pre.DeleteValue($name)}
          }}
          $sub.DeleteValue($alias)
        }
      }finally{if($pre){$pre.Dispose()};if($sub){$sub.Dispose()}}
    }
    $null=[StellaeInstallerPolicy.Native]::UnloadKeyboardLayout([IntPtr]::new([long]$layout))
    $row.Id
  }
}
$disabled=@(Remove-NewFallbackLayouts $current)
$after=Get-StellaeNativeProfileSnapshot
# Windows can add a fallback after applying the language list. Handle a late
# arrival once, using fresh dependency information and the same captured IDs.
$late=@(Remove-NewFallbackLayouts $after)
if($late.Count){
  $disabled=@($disabled+$late|Sort-Object -Unique)
  $after=Get-StellaeNativeProfileSnapshot
}
$actual=@($after.Enabled.Id)
$missing=@($expected|Where-Object {$_ -notin $actual})
$extra=@($actual|Where-Object {$_ -notin $expected})
if($missing.Count -or $extra.Count){throw "Input profiles differ. Missing=[$($missing -join ', ')] Extra=[$($extra -join ', ')]"}
$saved=Get-WinUserLanguageList
if(-not (Test-SameLanguageList $desired $saved)){
  if($env:GITHUB_ACTIONS -eq 'true' -and $env:STELLAE_INSTALLER_POLICY_TRACE -eq '1'){
    $folder=Join-Path $env:GITHUB_WORKSPACE 'policy-diagnostics'
    $null=New-Item -ItemType Directory -Path $folder -Force
    [ordered]@{Wanted=$desired;Actual=$saved}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $folder 'language-lists.json') -Encoding UTF8
  }
  throw 'Windows language options or input group placement were not retained'
}
[ordered]@{Passed=$true;SelectedTip=$selected;DisabledNewLayouts=$disabled;After=$after}|ConvertTo-Json -Depth 12|Set-Content -LiteralPath ($StateFile+'.result.json') -Encoding UTF8
