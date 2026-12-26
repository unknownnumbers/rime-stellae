# SPDX-License-Identifier: GPL-3.0-only
#Requires -Version 7.2
param(
  [Parameter(Mandatory)][string]$NewInstaller,
  [Parameter(Mandatory)][string]$SchemeSource,
  [Parameter(Mandatory)][ValidateSet('Personal','ProductCopy')][string]$Configuration,
  [ValidateSet('2026.11.24.1','2026.11.27.3','2026.12.02.1','2026.12.08.2','2026.12.10.1','2026.12.13.1','2026.12.20.1','2026.12.21.1','2026.12.24.1','2026.12.26.2')][string]$PreviousVersion='2026.11.24.1',
  [Parameter(Mandatory)][string]$OutputDirectory
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not [Environment]::Is64BitProcess){throw 'Use a fresh hosted x64 runner'}
$program=Join-Path $env:ProgramFiles 'RimeStellae'
$user=Join-Path $env:APPDATA 'RimeStellae'
if((Test-Path -LiteralPath $program) -or (Test-Path -LiteralPath $user) -or (Get-Process StellaeServer -ErrorAction SilentlyContinue)){throw 'The published upgrade test requires a fresh runner'}
$out=[IO.Path]::GetFullPath($OutputDirectory)
if(-not $out.StartsWith(([IO.Path]::GetFullPath($env:RUNNER_TEMP).TrimEnd('\')+'\'),[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $out)){throw 'Use a new result directory under RUNNER_TEMP'}
$null=New-Item -ItemType Directory -Path $out
$new=(Resolve-Path -LiteralPath $NewInstaller).Path
$report=[ordered]@{passed=$false;configuration=$Configuration;previousVersion=$PreviousVersion;syntheticFixtureOnly=$true;physicalKeyboardTested=$false;checks=@()}
$processLogDirectory=Join-Path $out 'processes'
$null=New-Item -ItemType Directory -Path $processLogDirectory
$script:PublicUpgradeProcessIndex=0
$env:STELLAE_BUNDLE_TEST_TRACE=Join-Path $out 'installer.log'
function Check([string]$Name,[bool]$Passed){$report.checks+=@([ordered]@{name=$Name;passed=$Passed});if(-not $Passed){throw $Name}}
function Run([string]$File,[string[]]$Arguments,[string]$Name,[int]$Timeout=600000){
  $start=[Diagnostics.ProcessStartInfo]::new($File)
  $start.UseShellExecute=$false;$start.CreateNoWindow=$true
  $start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
  foreach($argument in $Arguments){$start.ArgumentList.Add($argument)}
  $process=[Diagnostics.Process]::Start($start)
  try{
    $stdout=$process.StandardOutput.ReadToEndAsync();$stderr=$process.StandardError.ReadToEndAsync()
    if(-not $process.WaitForExit($Timeout)){throw ($Name+' timed out')}
    if(-not [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($stdout,$stderr),15000)){throw ($Name+' output streams did not close')}
    $script:PublicUpgradeProcessIndex++
    $prefix=('{0:D2}-' -f $script:PublicUpgradeProcessIndex)+($Name -replace '[^A-Za-z0-9_.-]','-')
    [IO.File]::WriteAllText((Join-Path $processLogDirectory ($prefix+'.stdout.log')),$stdout.GetAwaiter().GetResult(),[Text.UTF8Encoding]::new($false))
    $errorOutput=$stderr.GetAwaiter().GetResult()
    [IO.File]::WriteAllText((Join-Path $processLogDirectory ($prefix+'.stderr.log')),$errorOutput,[Text.UTF8Encoding]::new($false))
    if($process.ExitCode -notin @(0,3010)){
      if($errorOutput){Write-Host $errorOutput}
      throw ($Name+' failed, exit '+$process.ExitCode)
    }
  }finally{$process.Dispose()}
}
function Stop-Frontend {
  if(Get-Process StellaeServer -ErrorAction SilentlyContinue){Run (Join-Path $program 'StellaeServer.exe') @('/quit') 'stop synthetic frontend' 30000}
  $limit=[DateTime]::UtcNow.AddSeconds(20)
  while((Get-Process StellaeServer -ErrorAction SilentlyContinue) -and [DateTime]::UtcNow -lt $limit){Start-Sleep -Milliseconds 100}
  if(Get-Process StellaeServer -ErrorAction SilentlyContinue){throw 'The synthetic frontend remained running'}
}
function Fetch([string]$Name,[string]$Url,[string]$Sha256,[long]$Bytes){
  $path=Join-Path $out $Name
  Invoke-WebRequest -Uri $Url -OutFile $path -TimeoutSec 240
  Check ('Pinned predecessor '+$Name) ((Get-Item -LiteralPath $path).Length -eq $Bytes -and (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() -ceq $Sha256)
  return $path
}
try{
  $legacy = $PreviousVersion -eq '2026.11.24.1'
  $previous = @{
    '2026.11.24.1' = @('42667a7853929f24bea3b7d3b0b8d9405ddadea83d068d454a50b89400dfaf45',122917728,'d5230f72ef5c09b14bbdc3247d372e2497811b79')
    '2026.11.27.3' = @('75af2ed9aba888a482ab99b628bbc73490f1a6827898c881676391b6c8df6534',121825682,'edaa85ba32c3b05818a47dd927cf7bb5e87c6621')
    '2026.12.02.1' = @('74d31f3ae22ce3b07d7d420288e3efdc879722893967dff193dad519055e3340',121631011,'897a87df76501b2d25e10aeb10d22a8831d4a551')
    '2026.12.08.2' = @('2fa917a3405a9621ab3592e695cec7dff7b3d3960123b0ca614483ff5b1d009a',121878878,'b959c3cc41dccc0881ec2d2a9d24acb5b01ffd3f')
    '2026.12.10.1' = @('39849dd2da429cdadffb39e659da9c7a7142ebfdb4ec8205f8959a3755d6fb8f',121903587,'6a9ac3be174a6dc3b20187cfdd37fcab376c9da4')
    '2026.12.13.1' = @('4940ec0d04c3d38413b484971f07065ef8e7fd3ec3248e088b229f911730349e',121925728,'44cdbbe538406dbd9ddad686dd5c50ce2ccdf968')
    '2026.12.20.1' = @('efb8a804ea611945d61979f65a2be89effb7c0a6405dc4c17344bc0ca0a8002f',121911414,'a4813d86671255231ffc89231b7e14d218487c04')
    '2026.12.21.1' = @('d6e519d3ea0e76b04ecd3badaf65c32aaa34d5961c505f4d58d87888ed65b898',122069023,'4f0f7c80df57fce6a0d03b1466d0ded859c6205e')
    '2026.12.24.1' = @('e5027aef9fb0182b679a199d1ca8952bb465ef0a3799e0f33fcea08b5d5a2677',122067205,'391eebad4811dc539e7490b7f7b530c469fa530e')
    '2026.12.26.2' = @('fd68dab643554a323dc4b202a231f7f1cf6868ba74edb922da5e14d03cb3b0b0',122238365,'7dc713764409484d822a02811197d655d121c99b')
  }[$PreviousVersion]
  $report.previousSource=$previous[2]
  $releaseBase='https://github.com/unknownnumbers/rime-stellae/releases/download'
  $old=Fetch 'previous-installer.exe' "$releaseBase/v$PreviousVersion/stellae-$PreviousVersion-installer.exe" $previous[0] $previous[1]
  Run $old @('/S') 'published predecessor installation'
  Stop-Frontend
  $key='HKCU:/Software/RimeStellae'
  $beforePrefs=Get-ItemProperty -LiteralPath $key
  $shared=Join-Path $program 'data'
  $oldPackage=Get-Content -LiteralPath (Join-Path $program 'package-manifest.json') -Raw|ConvertFrom-Json
  Check 'The actual published bundle is installed' ($oldPackage.bundleVersion -ceq $PreviousVersion)
  $oldSchema=if($legacy){'pc_research'}else{'cn_stellae'}
  Check 'The predecessor uses its released Chinese schema' (Test-Path -LiteralPath (Join-Path $user "build/$oldSchema.schema.yaml"))
  $copied=@()
  if($Configuration -ceq 'ProductCopy'){
    $profile=Get-Content -LiteralPath (Join-Path $shared 'config-source-manifest.json') -Raw|ConvertFrom-Json
    foreach($entry in @($profile.source_files)+@($profile.generated_files)){
      if($entry.archive_sha256 -cne $entry.sha256 -or $entry.archive_path -cnotlike 'UserProfile/*'){continue}
      $relative=$entry.archive_path.Substring('UserProfile/'.Length)
      $origin=Join-Path $shared $entry.path
      $target=Join-Path $user $relative
      $null=New-Item -ItemType Directory -Path (Split-Path $target) -Force
      Copy-Item -LiteralPath $origin -Destination $target
      $copied+=@($relative)
    }
    Check 'The canonical released user-copy entrypoint is present' ('rime.lua' -in $copied)
    Check 'The canonical released user-copy defaults are present' ('default.custom.yaml' -in $copied)
  }else{
    [IO.File]::WriteAllText((Join-Path $user 'default.custom.yaml'),"# Synthetic personal switcher setting.`npatch:`n  switcher/abbreviate_options: false`n")
  }
  $defaultBefore=(Get-FileHash -LiteralPath (Join-Path $user 'default.custom.yaml')).Hash
  $oldAppearance=if($legacy){'weasel.custom.yaml'}else{'stellae.custom.yaml'}
  [IO.File]::WriteAllText((Join-Path $user $oldAppearance),"# Synthetic personal appearance setting.`npatch:`n  style/font_point: 17`n  style/horizontal: false`n")
  $appearanceBefore=(Get-FileHash -LiteralPath (Join-Path $user $oldAppearance)).Hash
  $math=if($legacy){Fetch 'previous-math.zip' 'https://github.com/unknownnumbers/rime-stellae/releases/download/v2026.11.24.1/stellae-dlc-math-2026.11.24.1.zip' 'e6b568f0292a62a667bfcf43ec35f18c53219e4883dffc383c09b242437ba922' 2592627}else{Fetch 'previous-math.zip' "$releaseBase/v2026.11.27.3/stellae-dlc-math-2026.11.26.1.zip" '6116444236fb93131f2b4b631e2511a2edb63eb211b3be75cdccf8d9bd22b8ff' 2592686}
  Expand-Archive -LiteralPath $math -DestinationPath $user
  $dlcFixture=@'
import hashlib,json,sys,zlib
from pathlib import Path
user,out=map(Path,sys.argv[1:]);poetry=user/'rymcp_dlc/poetry';poetry.mkdir(parents=True)
payload={}
payload['words.dict.yaml']=b"---\nname: rymcp_dlc/poetry/words\nversion: '1'\nsort: by_weight\nuse_preset_vocabulary: false\npatch:\n  __include: rymcp_dlc/poetry/words_00.dict:/activation\n...\n"
packs=''.join('    - rymcp_dlc_poetry_%02d\n'%i for i in range(32))
for i in range(32):
 activation=('activation:\n  __include: rymcp_dlc/poetry/words_%02d.dict:/activation\n'%(i+1) if i<31 else 'activation:\n  translator/packs/+:\n'+packs)
 header="---\nname: rymcp_dlc/poetry/words_%02d\nversion: '1'\nsort: by_weight\nuse_preset_vocabulary: false\n"%i
 payload['words_%02d.dict.yaml'%i]=(header+activation+'...\n'+chr(0x7532)+chr(0x8bd7)+'\tjia shi\t100\n').encode()
for name,raw in payload.items():(poetry/name).write_bytes(raw)
manifest=['format\t1','id\tpoetry','revision\t1','languages\tcn']+['file\t%s\t%d\t%08x'%(name,len(raw),zlib.adler32(raw)&0xffffffff) for name,raw in sorted(payload.items())]
(poetry/'manifest.tsv').write_text('\n'.join(manifest)+'\n',encoding='utf-8')
rows=[]
for domain in ('math','poetry'):
 root=user/'rymcp_dlc'/domain
 for path in sorted(root.rglob('*')):
  if not path.is_file():continue
  rel=path.relative_to(user/'rymcp_dlc').as_posix();raw=path.read_bytes()
  if path.name.endswith('.dict.yaml'):
   marker=b'\n...\n';assert marker in raw;raw=raw.split(marker,1)[1];kind='dictionary-body'
  elif rel.endswith('manifest.tsv'):continue
  else:kind='byte-exact-resource'
  rows.append({'path':rel,'kind':kind,'sha256':hashlib.sha256(raw).hexdigest()})
out.write_text(json.dumps(rows,indent=2)+'\n',encoding='utf-8')
'@
  if(-not $legacy){$dlcFixture=$dlcFixture.Replace('rymcp_dlc','stellae_dlc')}
  & python -c $dlcFixture $user (Join-Path $out 'dlc-before.json')
  if($LASTEXITCODE){throw 'The synthetic predecessor DLC fixture failed'}
  Run (Join-Path $program 'StellaeDeployer.exe') @('/deploy') 'predecessor DLC deployment'
  Stop-Frontend
  $shell=(Get-Process -Id $PID).Path
  $beforeLearning=@('-NoProfile','-File',(Join-Path $PSScriptRoot 'Test-PublicUpgradeLearning.ps1'),'-Phase','Before','-SchemeSource',$SchemeSource,'-OutputDirectory',(Join-Path $out 'learning-before'))
  if(-not $legacy){$beforeLearning+='-CurrentStores'}
  Run $shell $beforeLearning 'predecessor genuine learning'
  Run $new @('/S') 'published bundle coverage upgrade'
  Stop-Frontend
  $prefs=Get-ItemProperty -LiteralPath $key
  Check 'Settings center is installed' (Test-Path -LiteralPath (Join-Path $program 'StellaeSettings.exe'))
  Check 'Removed legacy download helpers' (-not (Test-Path -LiteralPath (Join-Path $program 'rime-install.bat')) -and -not (Test-Path -LiteralPath (Join-Path $program 'curl.exe')))
  if($beforePrefs.PSObject.Properties['InputLanguageId']){
    Check 'The original Windows group survives the settings upgrade' ($prefs.InputLanguageId -eq $beforePrefs.InputLanguageId -and $prefs.InputLanguage -ceq $beforePrefs.InputLanguage)
    Check 'The original output survives the settings upgrade' ($prefs.OutputScript -ceq $beforePrefs.OutputScript)
    Check 'The original glyphs survive the settings upgrade' ($prefs.GlyphRegion -ceq $beforePrefs.GlyphRegion)
  }else{
    $group=if($beforePrefs.Hant){0x0c04}else{0x0804}
    Check 'The original Windows group survives migration' ($prefs.InputLanguageId -eq $group)
    Check 'Legacy Windows grouping does not request traditional output' ($prefs.OutputScript -ceq 'SC')
  }
  foreach($folder in @($program,"$env:WINDIR/System32","$env:WINDIR/SysWOW64")){
    Check "TSF upgrade removes the legacy client in $folder" (@(Get-ChildItem -LiteralPath $folder -File -Filter 'stellae*.ime').Count -eq 0)
  }
  Check 'Personal appearance bytes migrate exactly' ((Get-FileHash -LiteralPath (Join-Path $user 'stellae.custom.yaml')).Hash -ceq $appearanceBefore)
  Check 'The former appearance filename is archived' (-not (Test-Path -LiteralPath (Join-Path $user 'weasel.custom.yaml')))
  if($Configuration -ceq 'Personal'){
    Check 'Personal default override bytes are preserved' ((Get-FileHash -LiteralPath (Join-Path $user 'default.custom.yaml')).Hash -ceq $defaultBefore)
  }else{
    $migration=Get-Content -LiteralPath (Join-Path $program 'scheme-status.json') -Raw|ConvertFrom-Json
    Check 'The former product default copy is retired' ($migration.passed -and 'default.custom.yaml' -cin @($migration.retiredUserSources))
    $defaultCustom=Join-Path $user 'default.custom.yaml'
    # The upstream deployer creates an empty custom file when it is absent.
    Check 'Any recreated default custom file contains no old patch' (-not (Test-Path -LiteralPath $defaultCustom) -or (Get-Item -LiteralPath $defaultCustom).Length -eq 0)
    Check 'The former product Lua entrypoint is retired' (-not (Test-Path -LiteralPath (Join-Path $user 'rime.lua')))
    $oldLua=@($copied|Where-Object {$_ -like 'lua/*.lua' -and (Test-Path -LiteralPath (Join-Path $user $_))})
    Check 'No old flat product modules shadow the current shared modules' ($oldLua.Count -eq 0)
  }
  Check 'Old user schema copies are retired' (-not (Test-Path -LiteralPath (Join-Path $user 'pc_research.schema.yaml')) -and -not (Test-Path -LiteralPath (Join-Path $user 'jp_sela.schema.yaml')))
  $compiled=Get-Content -LiteralPath (Join-Path $user 'build/default.yaml') -Raw
  Check 'The deployed default schema list uses the current entries' ($compiled -match 'schema: cn_stellae' -and $compiled -match 'schema: jp_stellae' -and $compiled -notmatch 'schema: (?:pc_research|jp_sela)')
  $appearance=Get-Content -LiteralPath (Join-Path $user 'build/stellae.yaml') -Raw
  Check 'Personal font size is effective under the new config ID' ($appearance -match '(?m)^\s+font_point: 17\s*$')
  Check 'The old compiled appearance is archived' (-not (Test-Path -LiteralPath (Join-Path $user 'build/weasel.yaml')))
  $verifyDlc=@'
import hashlib,json,sys
from pathlib import Path
user,before=map(Path,sys.argv[1:]);rows=json.loads(before.read_bytes());root=user/'stellae_dlc'
assert root.is_dir() and not (user/'rymcp_dlc').exists()
for row in rows:
 raw=(root/row['path']).read_bytes()
 if row['kind']=='dictionary-body':raw=raw.split(b'\n...\n',1)[1]
 assert hashlib.sha256(raw).hexdigest()==row['sha256'],row['path']
config=(user/'build/cn_stellae.schema.yaml').read_text('utf-8-sig')
assert 'stellae_dlc_math' in config and 'stellae_dlc_poetry_31' in config
print(json.dumps({'passed':True,'preservedDlcResources':len(rows),'mathAndPoetryReconnected':True}))
'@
  & python -c $verifyDlc $user (Join-Path $out 'dlc-before.json')
  if($LASTEXITCODE){throw 'The predecessor DLC content or activation changed'}
  Run $shell @('-NoProfile','-File',(Join-Path $PSScriptRoot 'Test-PublicUpgradeLearning.ps1'),'-Phase','After','-SchemeSource',$SchemeSource,'-OutputDirectory',(Join-Path $out 'learning-after'),'-Baseline',(Join-Path $out 'learning-before/result.json')) 'migrated genuine learning'
  $manifest=Get-Content -LiteralPath (Join-Path $program 'package-manifest.json') -Raw|ConvertFrom-Json
  foreach($arch in @('x64','x86')){
    $name=if($arch -ceq 'x64'){'stellaex64.dll'}else{'stellae.dll'}
    $record=@($manifest.files|Where-Object {($_.PSObject.Properties['path'] -and $_.path -ceq $name) -or ($_.PSObject.Properties['installed_path'] -and $_.installed_path -ceq $name)})
    Check ('One installed '+$arch+' client provenance record') ($record.Count -eq 1)
    $clientShell=Join-Path $env:WINDIR $(if($arch -ceq 'x64'){'System32/WindowsPowerShell/v1.0/powershell.exe'}else{'SysWOW64/WindowsPowerShell/v1.0/powershell.exe'})
    Run $clientShell @('-NoProfile','-File',(Join-Path $PSScriptRoot 'Probe-InstalledClient.ps1'),'-Architecture',$arch,'-ExpectedSha256',$record[0].sha256,'-ReportFile',(Join-Path $out ('loaded-client-'+$arch+'.json'))) ($arch+' registered image load')
  }
  $report.oldProductUserCopies=$copied
  $report.passed=$true
}finally{
  $report|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $out 'result.json') -Encoding UTF8
}
Write-Output ('PASS actual published bundle upgrade '+$Configuration+': '+$report.checks.Count)
