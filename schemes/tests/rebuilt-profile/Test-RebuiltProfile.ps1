# SPDX-License-Identifier: GPL-3.0-only
# Run in a separate PowerShell process against a fresh generated profile.
param(
  [Parameter(Mandatory)][ValidateSet('pc','official-weasel')][string]$Kind,
  [Parameter(Mandatory)][string]$GeneratedProfile,
  [Parameter(Mandatory)][string]$EnginePath,
  [Parameter(Mandatory)][string]$OutputPath
)
$ErrorActionPreference='Stop'
function Write-Utf8([string]$path,[string]$text){
  [IO.File]::WriteAllText($path,$text,[Text.UTF8Encoding]::new($false))
}
$user=(Resolve-Path -LiteralPath $GeneratedProfile).ProviderPath
$out=[IO.Path]::GetFullPath($OutputPath)
$dll=(Resolve-Path -LiteralPath $EnginePath).ProviderPath
function Contains-Path([string]$root,[string]$path){
  $boundary=$root.TrimEnd([IO.Path]::DirectorySeparatorChar)
  return $path.Equals($boundary,[StringComparison]::OrdinalIgnoreCase) -or $path.StartsWith($boundary+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)
}
foreach($privateRoot in @($env:APPDATA,$env:LOCALAPPDATA)|Where-Object {$_}){
  if((Contains-Path $privateRoot $user) -or (Contains-Path $privateRoot $out)){
    throw 'The native rebuild probe must not read or write an AppData profile.'
  }
}
if((Contains-Path $user $out) -or (Contains-Path $out $user)){
  throw 'The generated profile and report directory must be separate trees.'
}
$shared=$user
$requiredFiles=@('cn_stellae.schema.yaml','cn_stellae.custom.yaml','jp_stellae.schema.yaml','default.custom.yaml','rime.lua')
if($Kind -eq 'official-weasel'){
  # Prepare-ValidationEngines extracts the matching installer next to official-x64.
  $shared=(Resolve-Path -LiteralPath (Join-Path (Split-Path (Split-Path $dll -Parent) -Parent) 'official-extracted/data')).ProviderPath
  if((Contains-Path $user $shared) -or (Contains-Path $shared $user)){throw 'The official shared data must be separate.'}
  foreach($hostFile in 'default.yaml','key_bindings.yaml','luna_pinyin.schema.yaml','stroke.schema.yaml','weasel.yaml'){
    if((Test-Path -LiteralPath (Join-Path $user $hostFile)) -or !(Test-Path -LiteralPath (Join-Path $shared $hostFile) -PathType Leaf)){
      throw ('Expected an unshadowed official host file: '+$hostFile)
    }
  }
  $requiredFiles+='weasel.custom.yaml'
  $converter=Get-Content -LiteralPath (Join-Path $user 'opencc/mdx_t2s.json') -Raw -Encoding UTF8 | ConvertFrom-Json
  foreach($stage in @($converter.segmentation)+$converter.conversion_chain){
    if($stage.dict.type -eq 'group' -and $stage.dict.match_policy -cne 'short_circuit'){throw 'Missing MDX dictionary group policy.'}
  }
}else{$requiredFiles+='default.yaml'}
foreach($required in $requiredFiles){
  if(-not (Test-Path -LiteralPath (Join-Path $user $required) -PathType Leaf)){
    throw ('The fresh generated profile is missing '+$required)
  }
}
if((Split-Path $dll -Leaf) -ine 'rime.dll' -or -not (Test-Path -LiteralPath $dll -PathType Leaf)){
  throw 'EnginePath must identify the target rime.dll.'
}
if(Test-Path -LiteralPath (Join-Path $user 'build')){throw 'A fresh rebuild must start without a build directory.'}
if(@(Get-ChildItem -LiteralPath $user -Recurse -Force | Where-Object { $_.Name -match '\.userdb($|\.)|^(installation|user)\.yaml$|^sync$' }).Count){
  throw 'A fresh rebuild must not contain user metadata or learned data.'
}
if(@(Get-ChildItem -LiteralPath $user -Recurse -File | Where-Object { $_.Name -match '\.(prism|table|reverse)\.bin$' }).Count){
  throw 'A fresh rebuild must not contain prepared native dictionary binaries.'
}
if((Test-Path -LiteralPath $out) -and @(Get-ChildItem -LiteralPath $out -Force).Count){throw 'The report directory must be empty.'}
$emptyPrebuilt=Join-Path $out 'empty-prebuilt'
New-Item -ItemType Directory -Force -Path $out,$emptyPrebuilt|Out-Null
if(@(Get-ChildItem -LiteralPath $emptyPrebuilt -Force).Count){throw 'The explicitly empty prebuilt directory is not empty.'}
$program=Split-Path $dll -Parent
$env:PATH=$program+';'+$env:PATH
$sourceRows=@(Get-ChildItem -LiteralPath $user -Recurse -File | Sort-Object FullName | ForEach-Object {
  [pscustomobject]@{Path=$_.FullName.Substring($user.TrimEnd('\').Length+1).Replace('\','/');Bytes=$_.Length;Sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}
})
Write-Utf8 (Join-Path $out 'sources.json') ($sourceRows|ConvertTo-Json -Depth 4)
$probe=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'RimeProbe.cs'))
$extra=@'
public static class RebuildProbe {
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
  delegate void Notice(IntPtr context, UIntPtr id, IntPtr type, IntPtr value);
  [DllImport(@"__RIME_ENGINE_DLL__", CallingConvention=CallingConvention.Cdecl)]
  static extern void RimeSetNotificationHandler(Notice handler, IntPtr context);
  public static int ReadersOnNewClientThreads() {
    int readers=0;
    Notice observer=delegate(IntPtr ctx, UIntPtr id, IntPtr type, IntPtr value) {
      if (Marshal.PtrToStringAnsi(type)=="option" &&
          Marshal.PtrToStringAnsi(value)=="_stellae_bracket_reader") readers++;
    };
    RimeSetNotificationHandler(observer,IntPtr.Zero);
    try {
      // The Windows service gives every pipe connection its own worker.
      for(int i=0;i<6;i++) {
        Exception error=null;
        var thread=new System.Threading.Thread(delegate() {
          var session=RimeProbe.RimeCreateSession();
          try {
            if(RimeProbe.RimeSelectSchema(session,"cn_stellae")==0) throw new Exception("No Chinese schema");
            RimeProbe.RimeSetOption(session,"ascii_mode",0);
            RimeProbe.RimeSetOption(session,"research_english",0);
            foreach(char key in "haode[ba") {
              RimeProbe.RimeProcessKey(session,key,0);
              RimeProbe.RimeProcessKey(session,key,0x40000000);
            }
            if(RimeProbe.Input(session)!="haode[ba" || PageSize(session)<1)
              throw new Exception("No bracket continuation");
          } catch(Exception e){ error=e; }
          finally { RimeProbe.RimeDestroySession(session); }
        });
        thread.Start(); thread.Join();
        if(error!=null) throw error;
      }
    } finally {
      RimeSetNotificationHandler(null,IntPtr.Zero);
      GC.KeepAlive(observer);
    }
    return readers;
  }
  public static int PageSize(UIntPtr session) {
    var c = new RimeProbe.Context { data_size = Marshal.SizeOf(typeof(RimeProbe.Context))-4 };
    if (RimeProbe.RimeGetContext(session, ref c)==0) return -1;
    int value=c.menu.page_size;
    RimeProbe.RimeFreeContext(ref c);
    return value;
  }
}
'@
Add-Type -TypeDefinition (($probe+"`n"+$extra).Replace('__RIME_ENGINE_DLL__',$dll))
$traits=[RimeProbe+Traits]::new()
$traits.data_size=[Runtime.InteropServices.Marshal]::SizeOf($traits)-4
$traits.min_log_level=1
# Exclude live profiles and prebuilt indexes even when using stock Weasel data.
$values=@{shared_data_dir=$shared;user_data_dir=$user;log_dir=$out;prebuilt_data_dir=$emptyPrebuilt;app_name='rime.synthetic_maintained_rebuild'}
foreach($item in $values.GetEnumerator()){$traits.($item.Key)=[Runtime.InteropServices.Marshal]::StringToHGlobalAnsi($item.Value)}
$checks=[Collections.Generic.List[object]]::new()
$session=[UIntPtr]::Zero
$initialized=$false
$report=[ordered]@{Kind=$Kind;Passed=$false;SourcePath=$user;EngineSha256=(Get-FileHash -LiteralPath $dll).Hash.ToLowerInvariant();SourceFiles=$sourceRows.Count;InitialBuildAbsent=$true;InitialUserDataAbsent=$true;PrebuiltEmpty=$true;SharedDataIsGeneratedSource=($shared -eq $user);DeployPassed=$false;Checks=$checks}
function Record([string]$name,[bool]$passed,$evidence){
  $checks.Add([pscustomobject]@{Case=$name;Passed=$passed;Evidence=$evidence})
}
function Press([int]$code,[int]$mask=0,[int]$releaseMask=$mask){
  $down=[RimeProbe]::RimeProcessKey($script:session,$code,$mask)
  $up=[RimeProbe]::RimeProcessKey($script:session,$code,($releaseMask -bor 0x40000000))
  return [pscustomobject]@{Down=$down;Up=$up}
}
function Type-Text([string]$raw){
  foreach($char in $raw.ToCharArray()){
    [void](Press ([int]$char) $(if([char]::IsUpper($char) -or $char -ceq '"'){1}else{0}))
  }
}
function Compose([string]$raw){
  [RimeProbe]::RimeClearComposition($script:session)
  [void][RimeProbe]::ReadCommit($script:session)
  Type-Text $raw
}
function Snapshot {
  $s=[RimeProbe]::Snapshot($script:session,1000)
  [pscustomobject]@{Raw=[RimeProbe]::Input($session);Caret=[RimeProbe]::Caret($session);Preedit=$s.Preedit;Auxiliary=[string][RimeProbe]::Property($session,'auxiliary_text');Candidates=@($s.Candidates);EarlyCommit=[RimeProbe]::ReadCommit($session)}
}
# Exercise real navigation and the public caret API. Compare the ordered menu
# as well as the absolute index because the frontends use different page sizes.
function Test-LookupNavigation([string]$raw,[string]$marker,[string]$target='',[int]$leftStop=($raw.Length+$marker.Length-1)){
  Compose $raw
  $size=[RebuildProbe]::PageSize($session)
  $initial=[RimeProbe]::Snapshot($session,32)
  $index=if($target){[array]::IndexOf($initial.Candidates,$target)}else{$size+2}
  if($size -lt 1 -or $index -lt $size -or $index -ge $initial.Candidates.Count){
    throw "Missing later-page lookup candidate for $raw"
  }
  for($i=$size;$i -le $index;$i+=$size){[void](Press 0xff56)}
  for($i=0;$i -lt ($index % $size);$i++){[void](Press 0xff54)}
  $steps=[Collections.Generic.List[string]]::new()
  function Check-Position([string]$spelling,[int]$expected,[int]$caret){
    $s=[RimeProbe]::Snapshot($session,32)
    if($s.HighlightedIndex -ne $expected -or $s.Preedit -cne $spelling -or
        [RimeProbe]::Input($session) -cne $spelling -or $s.Cursor -ne $caret -or
        [RimeProbe]::Caret($session) -ne $caret -or [RimeProbe]::ReadCommit($session) -or
        ($s.Candidates -join '|') -cne ($initial.Candidates -join '|')){
      throw "Lookup $spelling at $caret expected row $expected, got $($s.HighlightedIndex) in $($s.Preedit) at $($s.Cursor)"
    }
    $steps.Add("$spelling/$caret/$expected")
    return [string]$s.Comments[$expected]
  }
  $plain=Check-Position $raw $index $raw.Length
  $shown=$raw+$marker
  Type-Text $marker
  $reading=Check-Position $shown $index $shown.Length
  if($marker -and ($plain -ceq $reading -or !$reading)){throw "Missing reading toggle for $shown"}
  [void](Press 0xff51)
  if((Check-Position $shown $index $leftStop) -cne $reading){throw "Lost reading before $marker"}
  [void](Press 0xff56)
  [void](Check-Position $shown ($index+$size) $leftStop)
  [void](Press 0xff55)
  [void](Check-Position $shown $index $leftStop)
  foreach($position in 0,1,3,$shown.Length){
    [RimeProbe]::SetCaret($session,$position)
    if((Check-Position $shown $index $position) -cne $reading){throw "Caret changed reading for $shown"}
  }
  if($marker){
    [void](Press 0xff08)
    if((Check-Position $raw $index $raw.Length) -cne $plain){throw "Backspace did not remove $marker"}
    Type-Text $marker
    [RimeProbe]::SetCaret($session,$raw.Length)
    [void](Press 0xffff)
    if((Check-Position $raw $index $raw.Length) -cne $plain){throw "Delete did not remove $marker"}
  }
  if($target){
    Type-Text $marker
    [RimeProbe]::SetCaret($session,$raw.Length)
    [void](Press 0xff0d 4)
    if([RimeProbe]::ReadCommit($session) -cne '袚 (bo1 / fu2)' -or [RimeProbe]::Input($session)){
      throw 'The reading or suffix was committed incorrectly.'
    }
  }else{
    Type-Text 'a'
    if([RimeProbe]::Snapshot($session,1).HighlightedIndex -gt 0){throw "Kept stale row after editing $raw"}
  }
  Record ('stable lookup '+$shown) $true @{Text=$initial.Candidates[$index];Reading=$reading;Steps=@($steps)}
}
function Has-ModeHint($state,[string]$label){
  if($Kind -eq 'pc'){
    return $state.Preedit -and !$state.Preedit.Contains($label) -and $state.Auxiliary -ceq $label
  }
  return $state.Preedit -and $state.Preedit.Contains($label)
}
function Select-Text([string]$text){
  $choices=@([RimeProbe]::Snapshot($script:session,1500).Candidates)
  $index=[Array]::IndexOf($choices,$text)
  if($index -lt 0 -or -not [RimeProbe]::SelectCandidate($session,$index)){throw "Missing synthetic selection: $text"}
}
function Current-Schema([UIntPtr]$id=$script:session) {
  $bytes=[byte[]]::new(512)
  [void][RimeProbe]::RimeGetCurrentSchema($id,$bytes,[UIntPtr]::new([uint32]512))
  [Text.Encoding]::UTF8.GetString($bytes).Trim([char]0)
}
function Open-PC {
  $script:session=[RimeProbe]::RimeCreateSession()
  if(-not $session -or -not [RimeProbe]::RimeSelectSchema($session,'cn_stellae')){throw 'The rebuilt PC schema could not open.'}
  [RimeProbe]::RimeSetOption($session,'probe_options_ready',1)
  [RimeProbe]::RimeSetOption($session,'ascii_mode',0)
  [RimeProbe]::RimeSetOption($session,'research_english',0)
  [RimeProbe]::RimeSetOption($session,'simplification',1)
}
function Export-OfflineLearning([string]$dictionary,[string]$file){
  # Weasel stops its typing engine before the deployer opens a user dictionary.
  [RimeProbe]::RimeFinalize()
  $script:session=[UIntPtr]::Zero
  $script:initialized=$false
  [RimeProbe]::RimeDeployerInitialize([ref]$traits)
  try {
    $rows=[RimeProbe]::ExportUserDict($dictionary,$file)
    if($rows -lt 0){throw "Could not export the synthetic dictionary $dictionary."}
  }finally{[RimeProbe]::RimeFinalize()}
  [RimeProbe]::RimeInitialize([ref]$traits)
  $script:initialized=$true
}
function Read-SyntheticLearning([string]$label){
  $file=Join-Path $out ('delete-'+$label+'.tsv')
  Export-OfflineLearning 'cn_stellae' $file
  Open-PC
  $counts=@{}
  foreach($line in [IO.File]::ReadLines($file)){
    if($line -and -not $line.StartsWith('#')){
      $row=$line.Split("`t")
      $counts[$row[0]]+=[int]$row[2]
    }
  }
  return $counts
}
function Test-CandidateDeletion {
  # Each shortcut gets its own word, so a previous deletion cannot affect it.
  $fixtures=@(@('gongren','工人',4),@('renmin','人民',6),@('anquan','安全',1),@('shanshui','山水',3))
  foreach($f in $fixtures){
    Compose $f[0];Select-Text $f[1]
    if([RimeProbe]::ReadCommit($session) -cne $f[1]){throw 'Could not seed the deletion fixture.'}
  }
  $before=Read-SyntheticLearning 'before'
  $errors=@(foreach($f in $fixtures){
    Compose $f[0]
    if($f[2] -band 2){[void](Press 0xffe5 0 2)}
    $top=[RimeProbe]::Snapshot($session,1).Candidates[0]
    $key=Press 0xffff $f[2]
    if($top -cne $f[1] -or -not $key.Down -or $key.Up -or [RimeProbe]::ReadCommit($session)){
      [pscustomobject]@{Word=$f[1];Top=$top;Delete=$key}
    }
  })
  [RimeProbe]::RimeClearComposition($session)
  $after=Read-SyntheticLearning 'after'
  $errors
  foreach($f in $fixtures){
    $word=$f[1]
    if($before[$word] -le 0 -or $after[$word] -gt 0){
      [pscustomobject]@{Word=$word;Before=$before[$word];After=$after[$word]}
    }
  }
}
function Test-ReadingDeletion {
  $targets=@(@('minchao','明朝',1),@('xinye','行业',4))
  foreach($pair in @(@('minzhao','明朝'),@('hangye','行业'))+$targets){
    foreach($i in 1..3){
      Compose $pair[0];Select-Text $pair[1]
      if([RimeProbe]::ReadCommit($session) -cne $pair[1]){throw 'Could not seed both readings.'}
    }
  }
  foreach($pair in $targets){
    Compose $pair[0]
    $top=[RimeProbe]::Snapshot($session,1).Candidates[0]
    $key=Press 0xffff $pair[2]
    $state=Snapshot
    Record ('delete current reading '+$pair[0]) ($top -ceq $pair[1] -and $key.Down -and !$key.Up -and !$state.EarlyCommit -and $state.Raw -ceq $pair[0] -and ($pair[0] -ne 'xinye' -or $state.Candidates[0] -ceq '兴业')) $top
    Compose $pair[0];Select-Text $pair[1]
    if([RimeProbe]::ReadCommit($session) -cne $pair[1]){throw 'Could not reselect the word.'}
  }
  $file=Join-Path $out 'reading-reset.tsv'
  Export-OfflineLearning 'cn_stellae' $file
  $words=@([IO.File]::ReadLines($file) | Where-Object {$_ -cmatch '^(明朝|行業)\t'} | Sort-Object)
  $reselected=if($Kind -eq 'pc'){1}else{4}
  $expected=@("明朝`tming chao`t$reselected","明朝`tming zhao`t3","行業`txing ye`t$reselected","行業`thang ye`t3")
  Record ('reselection counts as '+$reselected+' and preserves other readings') ($words.Count -eq 4 -and !(Compare-Object $expected $words -CaseSensitive)) $words
  Open-PC
}
function Test-CapsDraft([string]$mode,[string]$text){
  $keys=[ordered]@{Backspace=0xff08;Delete=0xffff;Left=0xff51;Right=0xff53;Home=0xff50;End=0xff57;Space=32;Return=0xff0d;Escape=0xff1b}
  $modifiers=[ordered]@{CtrlReturn=4;ShiftReturn=1;CtrlShiftReturn=5;CtrlDelete=4}
  if($mode -eq 'Chinese'){$modifiers.ShiftDelete=1}
  foreach($name in $modifiers.Keys){$keys[$name]=if($name.EndsWith('Delete')){0xffff}else{0xff0d}}
  $mismatches=@(foreach($entry in $keys.GetEnumerator()){
    $modifier=[int]$modifiers[$entry.Key]
    $lowercaseSample=$modifier -and $entry.Value -eq 0xff0d -and $mode -ne 'En'
    $sample=if(-not $lowercaseSample){$text}elseif($mode -eq 'Chinese'){'nihao'}else{'vwo'}
    $states=@(foreach($mask in 0,2){
      [RimeProbe]::RimeClearComposition($session)
      [void][RimeProbe]::ReadCommit($session)
      if($lowercaseSample){Type-Text $sample}
      if($mask){[void](Press 0xffe5 0 2)}
      if(-not $lowercaseSample){
        $letterMask=if($mask){2}else{1}
        foreach($letter in $sample.ToCharArray()){[void](Press ([int]$letter) $letterMask)}
      }
      $started=[string][RimeProbe]::Input($session)
      if($entry.Key -in 'Delete','Left','Right','Home','End'){[RimeProbe]::SetCaret($session,1)}
      $key=Press $entry.Value ($mask -bor $modifier)
      [pscustomobject]@{Started=$started;Down=$key.Down;Up=$key.Up;Raw=[string][RimeProbe]::Input($session);Caret=[RimeProbe]::Caret($session);Commit=[RimeProbe]::ReadCommit($session)}
    })
    if($states[0].Started -cne $sample -or (-not $modifier -and -not $states[0].Down) -or $states[0].Up -or
        (ConvertTo-Json $states[0] -Compress) -cne (ConvertTo-Json $states[1] -Compress)){
      [pscustomobject]@{Key=$entry.Key;CapsOff=$states[0];CapsOn=$states[1]}
    }
  })
  [RimeProbe]::RimeClearComposition($session)
  [void][RimeProbe]::ReadCommit($session)
  $consumed=@(foreach($entry in $keys.GetEnumerator()){
    $key=Press $entry.Value (2 -bor [int]$modifiers[$entry.Key])
    if($key.Down -or $key.Up -or [RimeProbe]::ReadCommit($session)){$entry.Key}
  })
  $deleteErrors=@(if($mode -eq 'Chinese'){Test-CandidateDeletion})
  Record ('Caps Lock draft editing and empty passthrough in '+$mode) (-not $mismatches.Count -and -not $consumed.Count -and -not $deleteErrors.Count) ([pscustomobject]@{Mismatches=$mismatches;ConsumedWhenEmpty=$consumed;DeleteErrors=$deleteErrors})
  if($mode -in 'Chinese','Japanese'){
    $errors=@(foreach($lock in 0,2){
      Compose 'QQQZ'
      $before=Snapshot
      if($before.Raw -cne 'QQQZ' -or $before.Candidates.Count -or $before.EarlyCommit){'missing draft without candidates'}
      foreach($key in @(@(0xff52,0),@(0xff54,0),@(0xff55,0),@(0xff56,0),@(0xffff,4),@(0xffff,1))){
        $press=Press $key[0] ($lock -bor $key[1])
        $after=Snapshot
        if(-not $press.Down -or $press.Up -or $after.Raw -cne 'QQQZ' -or $after.Caret -ne $before.Caret -or $after.EarlyCommit){
          [pscustomobject]@{Lock=$lock;Key=$key;Press=$press;After=$after}
        }
      }
      [RimeProbe]::RimeClearComposition($session)
    })
    Record ('Unmatched draft keeps navigation and deletion keys in '+$mode) (-not $errors.Count) $errors
  }
}
function Candidate-Case([string]$raw,[string[]]$want,[string[]]$exclude=@()){
  Compose $raw
  $state=Snapshot
  $missing=@($want|Where-Object {$_ -cnotin $state.Candidates})
  $forbidden=@($exclude|Where-Object {$_ -cin $state.Candidates})
  Record ('candidate '+$raw) ($state.Raw -ceq $raw -and -not $state.EarlyCommit -and -not $missing.Count -and -not $forbidden.Count) ([pscustomobject]@{Raw=$state.Raw;Required=$want;Missing=$missing;Forbidden=$forbidden;Top=@($state.Candidates|Select-Object -First 6)})
}
function Learn-Symbol([string]$glyph,[int]$times){
  for($i=0;$i -lt $times;$i++){
    Compose 'in';Select-Text $glyph
    $commit=[RimeProbe]::ReadCommit($session)
    Record ('symbol commit '+$glyph+' '+$i) ($commit -ceq $glyph) $commit
  }
}
function Symbol-Rank([string]$label,[string]$first,[string]$second){
  Compose 'in';$state=Snapshot
  $a=[Array]::IndexOf(@($state.Candidates),$first)
  $b=[Array]::IndexOf(@($state.Candidates),$second)
  Record $label ($a -ge 0 -and $b -ge 0 -and $a -lt $b) ([pscustomobject]@{Order=@($state.Candidates|Where-Object {$_ -cin @('∈','∞','∫')});FirstIndex=$a;SecondIndex=$b})
}
function Export-Poem([string]$label){
  $file=Join-Path $out ($label+'.tsv')
  Export-OfflineLearning 'cn_stellae' $file
  $rows=@(foreach($line in [IO.File]::ReadLines($file)){
    if($line -and -not $line.StartsWith('#')){
      $pieces=$line.Split("`t")
      if($pieces[0] -ceq '今朝有酒今朝醉'){
        [pscustomobject]@{Text=$pieces[0];Code=$pieces[1];Count=[int]$pieces[2]}
      }
    }
  })
  Open-PC
  return $rows
}
try{
  [RimeProbe]::RimeSetup([ref]$traits)
  [RimeProbe]::RimeInitialize([ref]$traits);$initialized=$true
  $report.EngineVersion=[RimeProbe]::Version()
  [RimeProbe]::RimeDeployerInitialize([ref]$traits)
  Write-Host ('Starting fresh '+$Kind+' native workspace deployment from source.')
  $timer=[Diagnostics.Stopwatch]::StartNew()
  $report.DeployPassed=[bool][RimeProbe]::RimeDeployWorkspace()
  if($Kind -eq 'official-weasel' -and ![RimeProbe]::RimeDeployConfigFile('weasel.yaml','config_version')){
    throw 'Weasel frontend configuration failed to deploy.'
  }
  $timer.Stop();$report.DeployMs=$timer.ElapsedMilliseconds
  Write-Host ('Fresh native deployment completed in '+$report.DeployMs+' ms. Running behavioral checks.')
  [RimeProbe]::RimeFinalize();$initialized=$false
  if(-not $report.DeployPassed){throw 'Fresh native workspace deployment failed. Inspect its saved logs.'}
  $build=Join-Path $user 'build'
  $binaryRows=@(Get-ChildItem -LiteralPath $build -File -Filter '*.bin'|Sort-Object Name|ForEach-Object{
    [pscustomobject]@{Path='build/'+$_.Name;Bytes=$_.Length;Sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}
  })
  Write-Utf8 (Join-Path $out 'rebuilt-binaries.json') ($binaryRows|ConvertTo-Json -Depth 4)
  $report.RebuiltBinaryCount=$binaryRows.Count
  Record 'native dictionaries built from empty workspace' ($binaryRows.Count -gt 0) $binaryRows.Count
  $compiled=[IO.File]::ReadAllText((Join-Path $build 'cn_stellae.schema.yaml'))
  $defaultCompiled=[IO.File]::ReadAllText((Join-Path $build 'default.yaml'))
  $jpCompiled=[IO.File]::ReadAllText((Join-Path $build 'jp_stellae.schema.yaml'))
  $bindingCount=[regex]::Matches($compiled,'(?m)^    - .*accept: "Control\+space".*$').Count
  $expectedBinding=if($Kind -eq 'pc'){1}else{0}
  Record 'rebuilt Ctrl+Space policy' ($bindingCount -eq $expectedBinding) ([pscustomobject]@{Bindings=$bindingCount;Expected=$expectedBinding})
  foreach($entry in @(@('default',$defaultCompiled),@('pc',$compiled),@('jp',$jpCompiled))){
    $caps=[regex]::Match($entry[1],'(?m)^    Caps_Lock: (\S+)').Groups[1].Value
    Record ('rebuilt Caps Lock '+$entry[0]) ($caps -ceq 'noop') $caps
  }
  Record 'main schema display name' ([regex]::IsMatch($compiled,'(?m)^  name: "?墨芯基底"?\r?$')) '墨芯基底'
  Record 'removed mixed schema dependency and configuration' (-not $compiled.Contains('mixed_full') -and -not $compiled.Contains('mixed_native:')) $null
  [RimeProbe]::RimeInitialize([ref]$traits);$initialized=$true
  if($Kind -eq 'official-weasel'){
    # Open-PC selects a scheme and sets options. Verify first launch before either action.
    $frontend=[IO.File]::ReadAllText((Join-Path $build 'weasel.yaml'))
    $session=[RimeProbe]::RimeCreateSession()
    if($session -eq [UIntPtr]::Zero){throw 'No first session.'}
    $report.FirstLaunch=[ordered]@{
      Schema=(Current-Schema)
      Simplified=[bool][RimeProbe]::RimeGetOption($session,'simplification')
      Theme=([regex]::Match($frontend,'(?m)^  color_scheme: "?([^"\s]+)')).Groups[1].Value
    }
    Compose 'nihao'
    $report.FirstLaunch.FirstCandidate=(Snapshot).Candidates[0]
    $report.FirstLaunch.PageSize=[RebuildProbe]::PageSize($session)
    $first=$report.FirstLaunch
    if($first.Schema -cne 'cn_stellae' -or !$first.Simplified -or $first.Theme -cne 'reference_gray' -or
       $first.FirstCandidate -cne '你好' -or $first.PageSize -ne 6){throw 'Incorrect Weasel first session. See proof.json.'}
    [void][RimeProbe]::RimeDestroySession($session)
    $session=[UIntPtr]::Zero
  }
  Open-PC
  if($Kind -eq 'pc'){
    $japanese=[RimeProbe]::RimeCreateSession()
    try{
      if(-not [RimeProbe]::RimeSelectSchema($japanese,'jp_stellae')){throw 'The second window could not select Japanese.'}
      Compose 'haode[ba'
      $choices=@([RimeProbe]::Snapshot($session,10).Candidates)
      $newWindow=[RimeProbe]::RimeCreateSession()
      try{$selected=Current-Schema $newWindow}finally{[void][RimeProbe]::RimeDestroySession($newWindow)}
      Record 'Chinese bracket continuation preserves the Japanese selection for new windows' ($choices -contains '好吧' -and $selected -ceq 'jp_stellae') @($choices,$selected)
      [RimeProbe]::RimeSetOption($japanese,'ascii_mode',0)
      [void][RimeProbe]::RimeProcessKey($japanese,0x2f,0)
      $dot=[RimeProbe]::ReadCommit($japanese)
      Record 'Japanese standalone slash produces its configured middle dot' ($dot -ceq '・') $dot
    }finally{[void][RimeProbe]::RimeDestroySession($japanese)}
    [void][RimeProbe]::RimeSelectSchema($session,'cn_stellae')
  }
  [RimeProbe]::RimeClearComposition($session)
  $reply=Press 0x20 4
  $ascii=[RimeProbe]::RimeGetOption($session,'ascii_mode')
  Record 'Ctrl+Space native engine action' ($ascii -eq $(if($Kind -eq 'pc'){1}else{0})) ([pscustomobject]@{Ascii=$ascii;Reply=$reply;Scope=if($Kind -eq 'pc'){'Frontend clears composition after the schema toggle'}else{'Official frontend owns the key; engine is expected not to toggle'}})
  [RimeProbe]::RimeSetOption($session,'ascii_mode',0)
  [RimeProbe]::RimeSetOption($session,'research_english',0)
  $modeStates=@(foreach($key in @(0xffe1,0xffe2,0xffe2,0xffe1)){
    [void](Press $key)
    [pscustomobject]@{Key=$key;English=[RimeProbe]::RimeGetOption($session,'research_english');Ascii=[RimeProbe]::RimeGetOption($session,'ascii_mode')}
  })
  Record 'both Shift taps use En including quick repeated taps' ((@($modeStates.English)-join ',') -ceq '1,0,1,0' -and @($modeStates|Where-Object Ascii -ne 0).Count -eq 0) $modeStates
  foreach($english in 0,1){
    [RimeProbe]::RimeSetOption($session,'research_english',$english)
    [RimeProbe]::RimeClearComposition($session)
    foreach($letter in 'ABC'.ToCharArray()){[void](Press ([int]$letter) 2)}
    $draft=[string][RimeProbe]::Input($session)
    $edits=@(foreach($expected in 'AB','A',''){
      $key=Press 0xff08 2
      $actual=[string][RimeProbe]::Input($session)
      [pscustomobject]@{Draft=$actual;Down=$key.Down;Passed=($key.Down -ne 0 -and $actual -ceq $expected)}
    })
    $empty=Press 0xff08 2
    $commit=[RimeProbe]::ReadCommit($session)
    $mode=if($english){'En'}else{'Chinese'}
    $passed=$draft -ceq 'ABC' -and @($edits|Where-Object { -not $_.Passed }).Count -eq 0 -and $empty.Down -eq 0 -and $empty.Up -eq 0 -and -not $commit
    Record ('Caps Lock Backspace in '+$mode) $passed ([pscustomobject]@{Initial=$draft;Edits=$edits;Empty=$empty;Commit=$commit})
  }
  [RimeProbe]::RimeSetOption($session,'research_english',1)
  [RimeProbe]::RimeSetOption($session,'ascii_mode',1)
  [void](Press 0xffe1);[void](Press 0xffe2)
  Record 'red A ignores both Shift taps and remembers En' ([RimeProbe]::RimeGetOption($session,'ascii_mode') -eq 1 -and [RimeProbe]::RimeGetOption($session,'research_english') -eq 1) @([RimeProbe]::RimeGetOption($session,'ascii_mode'),[RimeProbe]::RimeGetOption($session,'research_english'))
  [RimeProbe]::RimeSetOption($session,'ascii_mode',0)
  foreach($mode in 'Chinese','En'){
    [RimeProbe]::RimeSetOption($session,'research_english',[int]($mode -eq 'En'))
    Test-CapsDraft $mode 'ABC'
  }
  [RimeProbe]::RimeSetOption($session,'research_english',0)
  foreach($route in @(@('cn_stellae',0x65,'jp_stellae'),@('jp_stellae',0x65,'cn_stellae'),@('jp_stellae',0x72,'cn_stellae'))){
    $schemas=@(foreach($lock in 0,2){
      [void][RimeProbe]::RimeSelectSchema($session,$route[0]);[RimeProbe]::RimeSetOption($session,'ascii_mode',0)
      $letter=if($lock){[int][char]::ToUpperInvariant([char]$route[1])}else{$route[1]}
      [void](Press $letter (4 -bor $lock))
      Current-Schema
    })
    Record ('hotkey '+$route[0]+' Ctrl+'+[char]$route[1]) ($schemas[0] -ceq $route[2] -and $schemas[1] -ceq $route[2]) $schemas
  }
  [RimeProbe]::RimeSetOption($session,'simplification',0)
  $punctBefore=[RimeProbe]::RimeGetOption($session,'ascii_punct')
  $punctErrors=@(foreach($mask in 4,6){
    $key=Press 0x2e $mask
    if($key.Down -or $key.Up -or [RimeProbe]::RimeGetOption($session,'ascii_punct') -ne $punctBefore -or [RimeProbe]::ReadCommit($session)){$mask}
  })
  $form=Press 0x66 7
  $scOn=[RimeProbe]::RimeGetOption($session,'simplification')
  $menu=Press 0x60 6
  $menuSchema=Current-Schema
  $firstItem=[RimeProbe]::Snapshot($session,1).HighlightedIndex
  $move=Press 0xff54 2
  $nextItem=[RimeProbe]::Snapshot($session,1).HighlightedIndex
  $cancel=Press 0xff1b 2
  $afterCancel=Current-Schema
  $menuPassed=$menu.Down -and $menuSchema -ceq '.default' -and $move.Down -and $nextItem -eq ($firstItem+1) -and $cancel.Down -and $afterCancel -ceq 'cn_stellae'
  Record 'Ctrl+period passes through, Caps Lock TC/SC and menu shortcuts work' (-not $punctErrors.Count -and $form.Down -and $scOn -and $menuPassed) @($punctErrors,$scOn,$menuSchema,$firstItem,$nextItem,$afterCancel)
  [void][RimeProbe]::RimeSelectSchema($session,'cn_stellae')
  [RimeProbe]::RimeSetOption($session,'ascii_punct',0)
  [RimeProbe]::RimeSetOption($session,'probe_options_ready',1)
  [RimeProbe]::RimeSetOption($session,'ascii_mode',0);[RimeProbe]::RimeSetOption($session,'research_english',0);[RimeProbe]::RimeSetOption($session,'simplification',1)
  function Open-ExpandedSwitcher([bool]$japanese=$false) {
    [void](Press 0x60 4)
    if(!$japanese -and (Snapshot).Candidates.Count -eq 3){[void](Press 0x32)}
    (Snapshot).Candidates
  }
  foreach($mode in 'Chinese','En','Japanese'){
    $jp=$mode -eq 'Japanese'
    $english=[int]($mode -eq 'En')
    $active=if($jp){'jp_stellae'}else{'cn_stellae'}
    [void][RimeProbe]::RimeSelectSchema($session,$active)
    [RimeProbe]::RimeSetOption($session,'research_english',$english)
    if(!$jp){
      $entries=@(Open-ExpandedSwitcher)
      [void](Press 0x34)
      $onEntries=@(Open-ExpandedSwitcher)
      [void](Press 0x34)
      Record ("calculator stays on key 4, "+$mode) (
        $entries.Count -eq 6 -and ($entries[3..4] -join ',') -ceq '算 off,留痕' -and
        ($onEntries[3..4] -join ',') -ceq '算 on,留痕' -and ![RimeProbe]::RimeGetOption($session,'calculator_mode')
      ) @($entries,$onEntries)
    }
    $count=if($jp){3}else{6}
    $number=if($jp){2}else{5}
    $states=@('留痕','匿名','忘却')
    foreach($step in 0..2){
      $entries=@(Open-ExpandedSwitcher $jp)
      [void](Press (0x30+$number))
      $next=($step+1)%3
      $anonymous=[RimeProbe]::RimeGetOption($session,'privacy_mode')
      $forget=[RimeProbe]::RimeGetOption($session,'forget_mode')
      Compose $(if($jp){'vwo'}elseif($english){'app'}else{'she'})
      $draft=Snapshot
      $hint=if($next){Has-ModeHint $draft ($states[$next]+' input mode')}else{
        ($draft.Auxiliary+$draft.Preedit) -notmatch '留痕|匿名|忘却'
      }
      Record ("learning cycle, {0}, {1}" -f $mode,$step) (
        $entries.Count -eq $count -and $entries[$number-1] -ceq $states[$step] -and
        $anonymous -eq [int]($next -eq 1) -and $forget -eq [int]($next -eq 2) -and
        (Current-Schema) -ceq $active -and $hint -and $draft.Candidates.Count -gt 0 -and
        [RimeProbe]::RimeGetOption($session,'research_english') -eq $english
      ) @($entries,$anonymous,$forget,$draft.Preedit,$draft.Auxiliary)
      [RimeProbe]::RimeClearComposition($session)
    }
  }
  [void][RimeProbe]::RimeSelectSchema($session,'cn_stellae')
  [RimeProbe]::RimeSetOption($session,'research_english',0)
  [RimeProbe]::RimeSetOption($session,'simplification',1)
  Compose 'hao';$coldHao=Snapshot
  Record 'whole normal result precedes cold correction' ($coldHao.Candidates[0] -ceq '好') @($coldHao.Candidates|Select-Object -First 6)
  foreach($case in @(@('she','设','射'),@('shu','书','树'),@('jin','进','近'))){
    Compose $case[0]
    $page=@((Snapshot).Candidates|Select-Object -First 5)
    if($case[0] -ceq 'she'){$coldShe=$page}
    Record ('complete syllable on the first page '+$case[0]) ($page[0] -ceq $case[1] -and $page -ccontains $case[2]) $page
  }
  Compose 'shujia'
  $phrasePage=@((Snapshot).Candidates|Select-Object -First 5)
  Record 'complete phrase competes with abbreviation and correction' ($phrasePage[0] -ceq '暑假' -and $phrasePage -ccontains '睡觉') $phrasePage
  foreach($pair in @(@('xiyou','西游'),@('shishe','试射'),@('shishe','诗社'),@('shujia','书架'),@('moxin','墨芯'))){
    Compose $pair[0]
    $page=@((Snapshot).Candidates|Select-Object -First 5)
    Record ('full spelling on first page '+$pair[1]) ($page -ccontains $pair[1]) $page
  }
  foreach($pair in @(@('zhongguo','种过'),@('zhege','这歌'))){
    Compose $pair[0]
    $page=@((Snapshot).Candidates|Select-Object -First 3)
    Record ('low-weight alternative stays below first three '+$pair[0]) ($page -cnotcontains $pair[1]) $page
  }
  for($i=0;$i -lt 4;$i++){
    Compose 'shihe';Select-Text '适合'
    if([RimeProbe]::ReadCommit($session) -cne '适合'){throw 'Cannot seed abbreviation learning.'}
  }
  Compose 'she'
  $learnedPage=@((Snapshot).Candidates|Select-Object -First 5)
  Record 'learned abbreviation can precede cold complete syllables' ($learnedPage[0] -ceq '适合' -and $learnedPage -ccontains '射') $learnedPage
  foreach($prefix in 'tT','fF'){
    Compose ($prefix+'she')
    $state=Snapshot
    $expected=if($prefix -ceq 'tT'){$learnedPage}else{$coldShe}
    $label=if($prefix -ceq 'tT'){'匿名 input mode'}else{'忘却 input mode'}
    $page=@($state.Candidates|Select-Object -First 5)
    Record ('protected candidate order '+$prefix) ($state.Raw -ceq 'she' -and (Has-ModeHint $state $label) -and ($page -join '|') -ceq ($expected -join '|')) $page
    [void](Press 0xffff 4)
    Select-Text '射'
    $text=[RimeProbe]::ReadCommit($session)
    Compose ($prefix+'haodeba')
    Select-Text '好的'
    $partial=Snapshot
    [void](Press 0x20)
    $sentence=[RimeProbe]::ReadCommit($session)
    Compose 'she'
    $next=Snapshot
    Record ('protected partial selection and return '+$prefix) ($text -ceq '射' -and (Has-ModeHint $partial $label) -and $sentence -ceq '好的吧' -and !$next.Preedit.Contains($label) -and !$next.Auxiliary -and $next.Candidates[0] -ceq '适合') @($partial.Preedit,$partial.Auxiliary,$sentence)
    Compose ($prefix+'cC8/2')
    $tool=Snapshot
    Record ('combined calculator and mode hints '+$prefix) ($tool.Raw -ceq '8/2' -and (Has-ModeHint $tool ($label+'  calculator input mode')) -and $tool.Candidates[0] -ceq '8/2=4') @($tool.Preedit,$tool.Auxiliary)
    Compose ($prefix+'cC1')
    [void](Press 0xff08)
    $calculator=Snapshot
    [void](Press 0xff08)
    $marker=Snapshot
    Type-Text 'n'
    [void](Press 0xff08)
    $again=Snapshot
    [void](Press 0xff08)
    $exitState=Snapshot
    Record ('Backspace restores typed prefixes '+$prefix) (
      $calculator.Raw -ceq 'cC' -and (Has-ModeHint $calculator ($label+'  calculator input mode')) -and
      $marker.Raw -ceq $prefix -and (Has-ModeHint $marker $label) -and
      $again.Raw -ceq $prefix -and (Has-ModeHint $again $label) -and
      !$exitState.Raw -and !$exitState.Auxiliary -and !$calculator.EarlyCommit -and
      !$marker.EarlyCommit -and !$again.EarlyCommit -and !$exitState.EarlyCommit
    ) @($calculator.Preedit,$marker.Preedit,$again.Preedit,$exitState.Preedit)
  }
  [RimeProbe]::RimeClearComposition($session)
  [RimeProbe]::RimeSetOption($session,'calculator_mode',1)
  try {
    Compose '8/2'
    $tool=Snapshot
    Record 'automatic calculator starts at a digit' ((Has-ModeHint $tool 'calculator input mode') -and $tool.Candidates[1] -ceq '4') $tool.Candidates
    Compose '1'
    [void](Press 0xff08)
    $autoState=Snapshot
    Compose 'cC1'
    [void](Press 0xff08)
    $manualState=Snapshot
    [void](Press 0xff08)
    $exitState=Snapshot
    Record 'automatic and explicit calculator Backspace' (
      !$autoState.Raw -and !$autoState.Auxiliary -and !$autoState.EarlyCommit -and
      $manualState.Raw -ceq 'cC' -and (Has-ModeHint $manualState 'calculator input mode') -and
      !$manualState.EarlyCommit -and !$exitState.Raw -and !$exitState.EarlyCommit
    ) @($autoState.Preedit,$manualState.Preedit,$exitState.Preedit)
    Compose 'nihao'
    [void](Press 0x31)
    $word=[RimeProbe]::ReadCommit($session)
    Record 'digits still select words' ($word -ceq '你好') $word
  } finally {
    [RimeProbe]::RimeSetOption($session,'calculator_mode',0)
  }
  Compose 'cC1+1'
  $manualCalc=Snapshot
  Record 'candidate cC1+1' (
    $manualCalc.Raw -ceq '1+1' -and !$manualCalc.EarlyCommit -and
    (Has-ModeHint $manualCalc 'calculator input mode') -and
    $manualCalc.Candidates[0] -ceq '1+1=2' -and '2' -cin $manualCalc.Candidates
  ) @($manualCalc.Raw,$manualCalc.Auxiliary,$manualCalc.Candidates)
  for($i=0;$i -lt 3;$i++){
    Compose 'yao';Select-Text '要'
    $commit=[RimeProbe]::ReadCommit($session)
    Record ('normal word learning '+$i) ($commit -ceq '要') $commit
  }
  Compose 'hao';$learnedHao=Snapshot
  $correctionIndex=[Array]::IndexOf([string[]]$learnedHao.Candidates,'要')
  Record 'whole normal result precedes learned correction' ($learnedHao.Candidates[0] -ceq '好' -and $correctionIndex -gt 0) @($learnedHao.Candidates|Select-Object -First 6)
  foreach($case in @(@('l','了','lambda','λ'),@('z','在','zeta','ζ'))){
    for($i=0;$i -lt 3;$i++){
      Compose $case[0];Select-Text $case[1];[void][RimeProbe]::ReadCommit($session)
    }
    Compose $case[2];Select-Text $case[3];[void][RimeProbe]::ReadCommit($session)
    Compose $case[0];$state=Snapshot
    $normalIndex=[Array]::IndexOf([string[]]$state.Candidates,$case[1])
    $symbolIndex=[Array]::IndexOf([string[]]$state.Candidates,$case[3])
    Record ('Chinese abbreviation and learned symbol share score scale '+$case[0]) ($normalIndex -ge 0 -and $symbolIndex -gt $normalIndex) @($state.Candidates|Select-Object -First 6)
  }
  foreach($case in @(
    @('nihao',@('你好'),@()),@('haode''ba;',@('好的吧'),@()),@('wenti;s',@('问题是'),@()),
    @('bongkui',@('崩溃'),@()),@('pongyou',@('朋友'),@()),@('mongxiang',@('梦想'),@()),
    @('fongge',@('风格'),@()),@('fengong',@('分工'),@()),@('tentong',@('疼痛'),@()),
    @('hangye',@('行业'),@()),@('xinye;',@('兴业','行业'),@()),
    @('minchao',@('明朝'),@()),@('minzhao',@('明朝'),@()),
    @('yuanxiao',@('院校'),@()),@('wojuede',@('我觉得'),@()),@('nijuede',@('你觉得'),@()),
    @('xinyongka',@('信用卡'),@()),@('yinhanghangzhang',@('银行行长'),@()),
    @('mudishi',@('目的是'),@()),@('kuaijishi',@('会计师'),@()),
    @('sanxinwushen',@('三省吾身'),@()),@('chunmianbujuexiao',@('春眠不觉晓'),@()),
    @('uUshanfong',@('峰'),@()),@('uUfongyue',@('青'),@()),
    @('xiao/sr',@('笑死人'),@()),@('xian/ren',@('先人'),@('西安人')),@('xian;r',@('先人','西安人'),@()),
    @('jin/zhaoyoujiujin',@('今朝有酒今朝醉'),@()),@('jinzhaoyoujiujin;',@(),@('今朝有酒今朝醉')),
    @('in',@('∈','∞','∫'),@()),@('int',@('∫'),@()),@('alpha',@('α'),@()),
    @('U68B6',@('梶'),@()),@('uUmuwei',@('梶'),@())
  )){Candidate-Case $case[0] $case[1] $case[2]}
  Compose 'xinye'
  $readings = (Snapshot).Candidates
  Record 'common reading ranks before the rare reading' ($readings[0] -ceq '兴业' -and '行业' -cin $readings) @($readings | Select-Object -First 5)
  foreach($pair in @(@('b','本','崩'),@('p','盆','碰'),@('m','门','梦'),@('f','分','风'))){
    $initial,$short,$long=$pair
    Candidate-Case ($initial+'en/') @($short) @($long)
    Candidate-Case ($initial+'ong/') @($long) @($short)
    Candidate-Case ($initial+'eng;') @() @($long)
    Compose ($initial+'eng')
    Select-Text $short
    $picked=Snapshot
    Record ('keep g after '+$initial+'en') (!$picked.EarlyCommit -and $picked.Preedit -ceq ($short+'g')) $picked.Preedit
  }
  foreach($case in @(
    @('upan',@('U 盘','U 盤')),@('asizhi',@('A4 纸','A4 紙')),
    @('sanddayin',@('3D 打印')),@('windowsban',@('Windows 版')),
    @('wifimima',@('Wi-Fi 密码','Wi-Fi 密碼'))
  )){Candidate-Case $case[0] @() $case[1]}
  foreach($bracket in @(@(0x5b,'你'),@(0x5d,'好'))){
    Compose 'nihao';[void](Press $bracket[0])
    if($Kind -eq 'pc'){
      Record ('bracket stays in draft '+[char]$bracket[0]) (([RimeProbe]::Input($session) -ceq ('nihao'+[char]$bracket[0])) -and ![RimeProbe]::ReadCommit($session)) ([RimeProbe]::Input($session))
      [void](Press 0x20)
    }
    $picked=[RimeProbe]::ReadCommit($session)
    Record ('ordinary Chinese bracket pick '+[char]$bracket[0]) ($picked -ceq $bracket[1]) $picked
  }
  if($Kind -eq 'pc'){
    $newReaders=[RebuildProbe]::ReadersOnNewClientThreads()
    Record 'connection workers reuse the Chinese lookup session' ($newReaders -le 1) $newReaders
    Compose 'haode[]ba'
    $stops=foreach($mask in 0,0,0,1,1,1){
      [void](Press 0xff09 $mask)
      [RimeProbe]::Caret($session)
    }
    Record 'Tab skips bracket runs and retains native syllables' (($stops -join ',') -eq '3,7,9,7,3,0' -and [RimeProbe]::Input($session) -ceq 'haode[]ba' -and ![RimeProbe]::ReadCommit($session)) $stops
    [void](Press 0x5b)
    Record 'bracket at the beginning does not submit the active word' ([RimeProbe]::Input($session) -ceq 'haode[]ba' -and ![RimeProbe]::ReadCommit($session)) ([RimeProbe]::Input($session))
  }
  Candidate-Case 'moxin' @('墨芯')
  Compose 'nihao';$chinesePage=[RebuildProbe]::PageSize($session)
  [RimeProbe]::RimeSetOption($session,'research_english',1)
  Candidate-Case 'hepl' @('help')
  Candidate-Case 'stellae' @('stellae')
  $englishPage=[RebuildProbe]::PageSize($session)
  Record 'profile page-size capability' ($chinesePage -eq $(if($Kind -eq 'pc'){5}else{6}) -and $englishPage -eq 6) ([pscustomobject]@{Chinese=$chinesePage;English=$englishPage})
  foreach($prefix in 'tT','fF'){
    Compose $prefix
    $picked=[RimeProbe]::SelectCandidate($session,0)
    $text=[RimeProbe]::ReadCommit($session)
    Record ('bare English marker never commits letters '+$prefix) ($picked -and !$text -and ![RimeProbe]::Input($session)) $text
    Compose ($prefix+'Stellae')
    $english=[RimeProbe]::Snapshot($session,6)
    Record ('protected English capitalization '+$prefix) ($english.Candidates[0] -ceq 'Stellae') $english.Candidates
  }
  [RimeProbe]::RimeSetOption($session,'research_english',0)
  Compose 'haodeHello';[RimeProbe]::SetCaret($session,5);Select-Text '好的';[void](Press 0xff08)
  $state=Snapshot
  Record 'uppercase pending deletion preserves selection' ($state.Raw -ceq 'haodeHell' -and $state.Preedit -ceq '好的Hell' -and -not $state.EarlyCommit) $state
  Compose 'haodeba';Select-Text '好的';[void](Press 0xff09)
  $firstStop=Snapshot
  [void](Press 0xff09)
  $state=Snapshot
  Record 'selected prefix Tab boundary' ($firstStop.Caret -eq 0 -and $firstStop.Preedit -ceq '好的ba' -and !$firstStop.EarlyCommit -and $state.Caret -eq 5 -and $state.Preedit -ceq '好的ba' -and !$state.EarlyCommit) @($firstStop.Caret,$state.Caret)
  Compose 'haodeshijie';[RimeProbe]::SetCaret($session,5);Select-Text '好的'
  [void](Press 0xff09);[void](Press 0xff09);Type-Text 'jin'
  $inserted=Snapshot
  [void](Press 0xff09);$middle=Snapshot
  [void](Press 0xff09);$last=Snapshot
  Record 'Tab crosses one remaining syllable after a middle insertion' (
    $inserted.Caret -eq 8 -and $middle.Caret -eq 11 -and $last.Caret -eq 14 -and
    $middle.Raw -ceq 'haodejinshijie' -and $middle.Preedit.Replace(' ','') -ceq '好的jinshijie' -and
    !$inserted.EarlyCommit -and !$middle.EarlyCommit -and !$last.EarlyCommit
  ) @($inserted.Caret,$middle.Caret,$last.Caret)
  Test-LookupNavigation 'uUyiba' 'U' '袚'
  Compose 'jinyue'
  [void](Press 0xff09);$firstStop=Snapshot
  [void](Press 0xff09);$secondStop=Snapshot
  Record 'Tab wraps to the start before the first syllable' ($firstStop.Caret -eq 0 -and $secondStop.Caret -eq 3 -and $secondStop.Raw -ceq 'jinyue' -and !$firstStop.EarlyCommit -and !$secondStop.EarlyCommit) @($firstStop.Caret,$secondStop.Caret)
  Select-Text '近';$picked=Snapshot
  [void](Press 0xff09);$firstStop=Snapshot
  [void](Press 0xff09);$secondStop=Snapshot
  Record 'Tab keeps the chosen character at both stops' ($picked.Caret -eq 6 -and $firstStop.Caret -eq 0 -and $secondStop.Caret -eq 3 -and $firstStop.Preedit -ceq '近yue' -and $secondStop.Preedit -ceq '近yue' -and !$picked.EarlyCommit -and !$firstStop.EarlyCommit -and !$secondStop.EarlyCommit) @($picked.Caret,$firstStop.Caret,$secondStop.Caret)
  [void](Press 0xff08);$unpicked=Snapshot
  Select-Text '金';$replacement=Snapshot
  Record 'Backspace at the boundary reopens the selection without editing its code' ($unpicked.Raw -ceq 'jinyue' -and $unpicked.Caret -eq 3 -and $unpicked.Preedit.Replace(' ','') -ceq 'jinyue' -and $replacement.Preedit -ceq '金yue' -and !$unpicked.EarlyCommit -and !$replacement.EarlyCommit) @($unpicked.Preedit,$replacement.Preedit)
  Compose 'jinse';[void](Press 0xff09);[void](Press 0xff09);Select-Text '金'
  [void](Press 0xff1b);$kept=Snapshot
  [void](Press 0xff0d);$keptCommit=[RimeProbe]::ReadCommit($session)
  Compose 'haodeba';[RimeProbe]::SetCaret($session,0)
  $tab=Press 0xff09 2
  $state=Snapshot
  Record 'Caps Lock Tab moves to the next syllable' ($tab.Down -and -not $tab.Up -and $state.Raw -ceq 'haodeba' -and $state.Caret -eq 3) $state.Caret
  [void][RimeProbe]::RimeSelectSchema($session,'jp_stellae');[RimeProbe]::RimeSetOption($session,'ascii_mode',0)
  Test-LookupNavigation 'vVshi' 'v'
  Test-LookupNavigation 'vVshi' 'V'
  foreach($spelling in 'vshi','qkan','qQkan'){Test-LookupNavigation $spelling ''}
  # Left returns to the last matched syllable before the unmatched ZZ.
  Test-LookupNavigation 'qQkanZZ' '' -leftStop 5
  $partialCommits=foreach($mode in 'select','direct'){
    Compose 'qQtaberuZZ'
    foreach($position in 9,3){
      [RimeProbe]::SetCaret($session,$position)
      $view=[RimeProbe]::Snapshot($session,1)
      if($view.Cursor -ne $position -or $view.Preedit -cne 'qQtaberuZZ' -or $view.Candidates[0] -cne '食べる'){
        throw 'The partial Japanese lookup moved the caret or dropped its tail.'
      }
    }
    if($mode -eq 'select'){
      [void](Press 0x20)
      if([RimeProbe]::ReadCommit($session)){throw 'The partial match was committed too early.'}
      [void](Press 0xff0d)
    }else{
      [void][RimeProbe]::RimeCommitComposition($session)
    }
    [RimeProbe]::ReadCommit($session)
  }
  Record 'Partial Japanese selections preserve the unmatched tail' (($partialCommits -join '|') -ceq '食べるZZ|食べるZZ') $partialCommits
  Test-CapsDraft 'Japanese' 'KA'
  Compose 'vwo'
  $pageSize=[RebuildProbe]::PageSize($session)
  $down=Press 0xff56 2
  $next=[RimeProbe]::Snapshot($session,1).HighlightedIndex
  $up=Press 0xff55 2
  $back=[RimeProbe]::Snapshot($session,1).HighlightedIndex
  Record 'Caps Lock pages Japanese candidates in both directions' ($pageSize -gt 0 -and $down.Down -and $up.Down -and $next -eq $pageSize -and $back -eq 0) @($next,$back)
  foreach($case in @(@('kana',@('かな')),@('KANA',@('カナ')),@('qnihon',@('日本')),@('vwo',@('我')),@('vwoni',@('我に')))){
    Candidate-Case $case[0] $case[1]
  }
  Candidate-Case 'vfong' @('風')
  Candidate-Case 'vVmong' @('夢')
  Compose 'wa';$beforeKana=@((Snapshot).Candidates)
  for($i=0;$i -lt 3;$i++){Compose 'wa';Select-Text 'うぁ';[void][RimeProbe]::ReadCommit($session)}
  Compose 'wa';$afterKana=@((Snapshot).Candidates)
  Record 'romaji alternatives retain fixed order after picks' (($beforeKana -join '|') -ceq ($afterKana -join '|') -and $afterKana[0] -ceq 'わ') $afterKana
  for($i=0;$i -lt 3;$i++){Compose 'vwo';Select-Text '我';[void][RimeProbe]::ReadCommit($session)}
  $jpLearning=Join-Path $out 'jp-family-learning.tsv'
  Export-OfflineLearning 'jp_kanji' $jpLearning
  $ownRows=@([IO.File]::ReadLines($jpLearning)|Where-Object {$_ -and -not $_.StartsWith('#')})
  $ownHan=@($ownRows|Where-Object {($_ -split "`t")[0] -ceq '我' -and [int](($_ -split "`t")[2]) -gt 0})
  Record 'Kanji learning remains active' ($ownHan.Count -gt 0) $ownHan
  Record 'removed mixed learning store is not created' (-not (Test-Path -LiteralPath (Join-Path $user 'pc_mixed.userdb'))) $null
  Record 'disabled romaji learning store is not created' (-not (Test-Path -LiteralPath (Join-Path $user 'jp_sela_custom.userdb'))) $null
  Open-PC
  [void][RimeProbe]::RimeSelectSchema($session,'cn_stellae')
  [RimeProbe]::RimeSetOption($session,'probe_options_ready',1);[RimeProbe]::RimeSetOption($session,'ascii_mode',0);[RimeProbe]::RimeSetOption($session,'research_english',0);[RimeProbe]::RimeSetOption($session,'simplification',1)
  $before=@(Export-Poem 'learning-before');$old=@($before|Measure-Object Count -Sum).Sum;if(-not $old){$old=0}
  foreach($code in 'jin/zhaoyoujiujin','jinzhaoyoujiujinzhaozui'){
    Compose $code;Select-Text '今朝有酒今朝醉';$commit=[RimeProbe]::ReadCommit($session)
    $entries=@(Export-Poem ('learning-'+$checks.Count));$count=@($entries|Measure-Object Count -Sum).Sum
    Record ('canonical learning '+$code) ($commit -ceq '今朝有酒今朝醉' -and $entries.Count -eq 1 -and $entries[0].Code -ceq 'jin zhao you jiu jin zhao zui' -and $count -eq $old+1) $entries
    $old=$count
  }
  Compose 'kunjiao'
  $forms=@((Snapshot).Candidates)
  Record 'SC exposes both spellings of kun jiao with the ordinary default' ($forms[0] -ceq '困觉' -and $forms -ccontains '睏觉') ($forms | Select-Object -First 8)
  Select-Text '困觉'
  $ordinary=[RimeProbe]::ReadCommit($session)
  Compose 'kunjiao';Select-Text '睏觉'
  $wholePick=[RimeProbe]::ReadCommit($session)
  Compose 'kunjiao';[void](Press 0xff09);[void](Press 0xff09);Select-Text '睏';Select-Text '觉'
  $segmentedPick=[RimeProbe]::ReadCommit($session)
  $dump=Join-Path $out 'orthography-learning.tsv'
  Export-OfflineLearning 'cn_stellae' $dump
  $learnedPrefix=@([IO.File]::ReadLines($dump) | Where-Object {$_ -match '^(金|近|金色|近月|金月)\t'})
  Record 'Escape drops the suffix and Return learns only the retained character' ($kept.Raw -ceq 'jin' -and $kept.Preedit -ceq '金' -and !$kept.EarlyCommit -and $keptCommit -ceq '金' -and $learnedPrefix.Count -eq 1 -and $learnedPrefix[0] -ceq "金`tjin`t1") $learnedPrefix
  $nativeWords=@([IO.File]::ReadLines($dump) | Where-Object {$_ -match '^(睏覺|睏觉)\tkun jiao\t'})
  Record 'SC whole and segmented choices learn their native spellings' ($ordinary -ceq '困觉' -and $wholePick -ceq '睏觉' -and $segmentedPick -ceq '睏觉' -and $nativeWords -ccontains "睏覺`tkun jiao`t1" -and $nativeWords -ccontains "睏觉`tkun jiao`t2") $nativeWords
  Open-PC
  Compose 'kunjiao';$sc=@((Snapshot).Candidates)
  [RimeProbe]::RimeSetOption($session,'simplification',0)
  Compose 'kunjiao';$tc=@((Snapshot).Candidates)
  Select-Text '睏覺';$tcPick=[RimeProbe]::ReadCommit($session)
  $dump=Join-Path $out 'orthography-tc-learning.tsv'
  Export-OfflineLearning 'cn_stellae' $dump
  $afterTC=@([IO.File]::ReadLines($dump) | Where-Object {$_ -match '^(睏覺|睏觉)\tkun jiao\t'})
  Record 'SC recalls its chosen form and TC still learns its original word' ($sc[0] -ceq '睏觉' -and $sc -ccontains '困觉' -and $tc -ccontains '困覺' -and $tc -cnotcontains '睏觉' -and $tcPick -ceq '睏覺' -and $afterTC -ccontains "睏覺`tkun jiao`t2" -and $afterTC -ccontains "睏觉`tkun jiao`t2") @{SC=$sc[0];TC=$tc[0];Words=$afterTC}
  Open-PC
  Test-ReadingDeletion
  Symbol-Rank 'unlearned exact symbol precedes prefix' '∈' '∞'
  Learn-Symbol '∞' 1
  Symbol-Rank 'learned prefix can exceed unlearned exact symbol' '∞' '∈'
  Learn-Symbol '∈' 1
  Learn-Symbol '∫' 12
  Symbol-Rank 'learned prefix can exceed learned exact symbol' '∫' '∈'
  Symbol-Rank 'native learning reorders symbol prefixes' '∫' '∞'
  $numericErrors=@(foreach($mode in 'Chinese','En','Japanese'){
    foreach($lock in 0,2){
      $schema=if($mode -eq 'Japanese'){'jp_stellae'}else{'cn_stellae'}
      [void][RimeProbe]::RimeSelectSchema($session,$schema)
      [RimeProbe]::RimeSetOption($session,'ascii_mode',0)
      [RimeProbe]::RimeSetOption($session,'research_english',[int]($mode -eq 'En'))
      [RimeProbe]::RimeClearComposition($session)
      [void][RimeProbe]::ReadCommit($session)
      if($lock){[void](Press 0xffe5 0 2)}
      $output=''
      foreach($letter in '1.5'.ToCharArray()){
        $key=Press ([int]$letter) $lock
        if(-not $key.Down){$output+=$letter}
        $output+=[RimeProbe]::ReadCommit($session)
        if($letter -ceq '1' -and ($output -cne '1' -or [RimeProbe]::Input($session))){"$mode/$lock digit did not go directly into the text"}
        if($letter -ceq '.' -and $mode -eq 'Japanese'){
          $point=[RimeProbe]::Snapshot($session,6)
          if($output -cne '1' -or [RimeProbe]::Input($session) -cne '.' -or '．' -cnotin $point.Candidates -or '。' -cnotin $point.Candidates){"$mode/$lock missing ordinary punctuation candidates"}
        }
      }
      if($mode -eq 'Japanese'){
        if($output -cne '1' -or [RimeProbe]::Input($session) -cne '.') {"$mode/$lock period did not stay in the ordinary candidate menu"}
      }elseif($output -cne '1.5' -or [RimeProbe]::Input($session)){"$mode/$lock expected literal 1.5"}
    }
  })
  Record 'Punctuation after a digit follows the current input mode' (-not $numericErrors.Count) $numericErrors
  $sourceChanged=@($sourceRows|Where-Object { $_.Sha256 -cne (Get-FileHash -LiteralPath (Join-Path $user $_.Path)).Hash.ToLowerInvariant() })
  Record 'source files unchanged by native deployment and tests' ($sourceChanged.Count -eq 0) @($sourceChanged.Path)
  $luaErrors=@(Get-ChildItem -LiteralPath $out -File -Filter '*.log*'|Select-String -Pattern 'stack traceback|Lua(?:Processor|Translator|Segmentor|Filter)::.*(?:error|failed)' -CaseSensitive:$false|Select-Object -First 12|ForEach-Object Line)
  Record 'no native Lua error traces' ($luaErrors.Count -eq 0) $luaErrors
  $report.Passed=$report.DeployPassed -and @($checks|Where-Object {-not $_.Passed}).Count -eq 0
}catch{
  $report.Fatal=$_.Exception.Message
  throw
}finally{
  if($session -ne [UIntPtr]::Zero){[void][RimeProbe]::RimeDestroySession($session)}
  if($initialized){[RimeProbe]::RimeFinalize()}
  foreach($name in $values.Keys){[Runtime.InteropServices.Marshal]::FreeHGlobal($traits.$name)}
  Write-Utf8 (Join-Path $out 'proof.json') ($report|ConvertTo-Json -Depth 10)
  [pscustomobject]@{Kind=$Kind;Passed=$report.Passed;DeployPassed=$report.DeployPassed;DeployMs=$report.DeployMs;RebuiltBinaries=$report.RebuiltBinaryCount;Checks=$checks.Count;Failed=@($checks|Where-Object{-not $_.Passed}|ForEach-Object Case);Fatal=$report.Fatal}|ConvertTo-Json -Depth 5
}
if(-not $report.Passed){throw 'The source-built profile did not pass native verification.'}
