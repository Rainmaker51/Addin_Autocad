param([Parameter(Mandatory=$true)][string]$AssemblyRunId,[Parameter(Mandatory=$true)][string]$PlanRunId,[Parameter(Mandatory=$true)][string]$StructuralRunId,[Parameter(Mandatory=$true)][string]$ReleaseRunId)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if($AssemblyRunId -notmatch '^beam-assembly-[0-9a-f]{32}$' -or $PlanRunId -notmatch '^beamslab-native-[0-9a-f]{32}$' -or $StructuralRunId -notmatch '^structural-beams-[0-9a-f]{32}$'){throw 'Invalid owned proof IDs'}
$assembly=Join-Path $workspace ('.tools/test-runs/'+$AssemblyRunId)
$plan=Join-Path $workspace ('.tools/test-runs/'+$PlanRunId)
$structural=Join-Path $workspace ('.tools/test-runs/'+$StructuralRunId)
if($ReleaseRunId -notmatch '^beamslab-090-[0-9a-f]{32}$'){throw 'Invalid 0.9 proof ID'}
$releaseProof=Join-Path $workspace ('.tools/test-runs/'+$ReleaseRunId)
if((Get-Content -LiteralPath (Join-Path $releaseProof 'release090-result.txt') -Raw -Encoding UTF8) -notmatch '^PASS'){throw '0.9 proof incomplete'}
if((Get-FileHash -LiteralPath (Join-Path $releaseProof 'BeamSlab.dll')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $workspace 'BeamSlab/src/bin/Release/net48/BeamSlab.dll')).Hash){throw '0.9 DLL differs from tested DLL'}
$marker=Get-Content -Encoding UTF8 -LiteralPath (Join-Path $assembly 'diagnostic-run.json') -Raw|ConvertFrom-Json
if($marker.runId -ne $AssemblyRunId -or $marker.component -ne 'BeamSlab'){throw 'Wrong assembly proof owner'}
foreach($entry in @(@($assembly,'assembly-result.txt'),@($plan,'native-result.txt'),@($structural,'beam-producer-result.txt'),@($structural,'diameter-result.txt'),@($structural,'ui-result.txt'))){
 $report=Get-Content -Encoding UTF8 -LiteralPath (Join-Path $entry[0] $entry[1]) -Raw
 if($report -notmatch '^PASS' -or $report -match 'FAIL|Exception'){throw ('Incomplete proof: '+$entry[1])}
}
foreach($entry in @(@('BeamSlab',$assembly),@('BeamSlab',$plan),@('StructuralDetails',$structural))){
 $current=Join-Path $workspace ($entry[0]+'/src/bin/Release/net48/'+$entry[0]+'.dll')
 if((Get-FileHash -LiteralPath $current).Hash -ne (Get-FileHash -LiteralPath (Join-Path $entry[1] ($entry[0]+'.dll'))).Hash){throw 'Candidate DLL differs from tested DLL'}
}
$manager=[IO.Path]::GetFullPath((Join-Path $workspace '../AI-CAD-MCP'))
$warehouse=(Get-Content -Encoding UTF8 -LiteralPath (Join-Path $manager 'warehouse.local.json') -Raw|ConvertFrom-Json).path
if(-not(Test-Path -LiteralPath $warehouse -PathType Container)){throw 'Configured warehouse unavailable'}
$catalog=Join-Path $warehouse 'Tools/catalog.json';$catalogHash=(Get-FileHash -LiteralPath $catalog).Hash
$models=Get-Content -Encoding UTF8 -LiteralPath (Join-Path $assembly 'beam-models.json') -Raw|ConvertFrom-Json
foreach($m in $models){if($m.AssetHash -ne (Get-FileHash -LiteralPath $m.Asset).Hash.ToLowerInvariant()){throw 'Template proof asset changed'}}
$head=(git -C $workspace rev-parse HEAD).Trim();if($head -ne $marker.commit){throw 'Source commit changed since proof'}
$oldEncoding=[Console]::OutputEncoding
Push-Location $workspace
try{
 [Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
 $patch=@(git diff --binary HEAD -- BeamSlab StructuralDetails)
 foreach($file in @(git -c core.quotepath=false ls-files --others --exclude-standard -- BeamSlab StructuralDetails)){
  $patch+=@(git -c core.quotepath=false diff --binary --no-index -- /dev/null $file)
  if($LASTEXITCODE -gt 1){throw ('Cannot capture source '+$file)}
 }
}finally{[Console]::OutputEncoding=$oldEncoding;Pop-Location}
foreach($name in @('BeamSlab','StructuralDetails')){
 $dll=Join-Path $workspace ($name+'/src/bin/Release/net48/'+$name+'.dll');$hash=(Get-FileHash -LiteralPath $dll).Hash.ToLowerInvariant()
 $version=[Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion.Split('+')[0]
 $sha=[Security.Cryptography.SHA256]::Create()
 try{$fingerprint=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($name+".dll`t"+$hash+"`n"))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
 $dev=Join-Path $warehouse ('Tools/dotnet/_Development/'+$name)
 $stage=Join-Path $dev ('working/'+$AssemblyRunId);$target=Join-Path $dev ('versions/'+$version+'/build-'+$fingerprint.Substring(0,12))
 if(-not [IO.Path]::GetFullPath($target).StartsWith([IO.Path]::GetFullPath((Join-Path $dev 'versions'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid version destination'}
 if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $target)){throw 'Never overwrite a staged or sealed build'}
 $package=Join-Path $stage 'package';$validation=Join-Path $stage 'validation'
 New-Item -ItemType Directory -Path $package,$validation|Out-Null
 Copy-Item -LiteralPath $dll -Destination $package
 $release='RELEASE-'+$version+'.md'
 Copy-Item -LiteralPath (Join-Path $workspace ($name+'/docs/'+$release)) -Destination (Join-Path $stage 'NOTES.md')
 foreach($file in @('assembly-result.txt','AAA.dwg','AABA.dwg','ABA.dwg','ABABABAB.dwg','H800.dwg','COLUMN-WIDTHS.dwg','BEAM-SUPPORTS.dwg','MIXED-SUPPORTS.dwg','secondary-1.dwg','secondary-7.dwg','CAABAC.png','beam-export.png','section-bounds.json')){Copy-Item -LiteralPath (Join-Path $assembly $file) -Destination $validation}
 Copy-Item -LiteralPath (Join-Path $plan 'native-result.txt') -Destination (Join-Path $validation 'plan-native-result.txt')
 Copy-Item -LiteralPath (Join-Path $plan 'wall-layout.png') -Destination $validation
 foreach($file in @('release090-result.txt','slab-publication.json','slab-published.dwg','slab-published.json','floor-list.png','detail-layout.png','plan-tags-output.dwg','framed-details.dwg','slab-tag.json','slab-tag.dwg')){Copy-Item -LiteralPath (Join-Path $releaseProof $file) -Destination $validation}
 Copy-Item -LiteralPath (Join-Path $assembly 'ECCENTRIC-COLUMNS.dwg') -Destination $validation
 foreach($file in @('beam-producer-result.txt','diameter-result.txt','ui-result.txt')){Copy-Item -LiteralPath (Join-Path $structural $file) -Destination (Join-Path $validation ('structural-'+$file))}
 [IO.File]::WriteAllText((Join-Path $stage 'source.patch'),(($patch -join "`n")+"`n"),(New-Object Text.UTF8Encoding($false)))
 git -C $workspace apply --stat (Join-Path $stage 'source.patch')|Out-Null;if($LASTEXITCODE -ne 0){throw 'Source patch invalid'}
 if($name -eq 'StructuralDetails'){
  $templates=Join-Path $stage 'templates';New-Item -ItemType Directory -Path $templates|Out-Null
  foreach($m in $models){$file=if($m.Template.Family -eq 'beam-slab-line'){'beam-main-b220.dwg'}else{'beam-secondary-b220.dwg'};Copy-Item -LiteralPath $m.Asset -Destination (Join-Path $templates $file);$m.Asset='templates/'+$file}
  ConvertTo-Json -InputObject @($models) -Depth 70|Set-Content -Encoding UTF8 -LiteralPath (Join-Path $stage 'registered-models.json')
 }
 $evidence=@(Get-ChildItem -LiteralPath $validation -File|ForEach-Object {@{name=$_.Name;size=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}})
 @{addin=$name;version=$version;versionPinnedByUser=($name -eq 'BeamSlab');state='candidate';catalogSelected=$false;createdUtc=[DateTime]::UtcNow.ToString('o');sourceCommit=$head;sourcePatchSHA256=(Get-FileHash -LiteralPath (Join-Path $stage 'source.patch')).Hash.ToLowerInvariant();sourceScope='Coupled BeamSlab and StructuralDetails source';target='AutoCAD 2021 / net48 / x64';fingerprint=$fingerprint;files=@(@{name=($name+'.dll');sha256=$hash;size=(Get-Item -LiteralPath $dll).Length});validation=@{assembly=(Get-Content -Encoding UTF8 -LiteralPath (Join-Path $assembly 'assembly-result.txt') -Raw).Trim();scope='Owned CAD copies; A/B/C 1..8 spans, H525/H800, column and beam support cases, actual 400/500 column widths, each free reinforcement end break, right H dimension offset, FIELD, valid cut grips after reopen and worker. Native plan checks include D06 two spans, wall layout matching red sketch, rotated/circular CAD column outlines, stale source detection and hatch restore; WPF preview rendered. 0.9 proof additionally verifies source plan ATT/FIELD, slab dynamic state, role DK defaults/nonplot, floor/type/split domain cases and native framed pagination. New build not tested interactively through Manager.';files=$evidence};sourceDWGSHA256=$marker.sourceHash;templatesRequireImport=$false}|ConvertTo-Json -Depth 12|Set-Content -Encoding UTF8 -LiteralPath (Join-Path $stage 'manifest.json')
 New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
 $resolved=[IO.Path]::GetFullPath($stage);$working=[IO.Path]::GetFullPath((Join-Path $dev 'working'))
 if((Split-Path -Parent $resolved) -ne $working){throw 'Invalid stage target'}
 Move-Item -LiteralPath $resolved -Destination $target
 if((Get-FileHash -LiteralPath (Join-Path $target ('package/'+$name+'.dll'))).Hash.ToLowerInvariant() -ne $hash){throw 'Delivered DLL hash mismatch'}
 foreach($entry in $evidence){if((Get-FileHash -LiteralPath (Join-Path $target ('validation/'+$entry.name))).Hash.ToLowerInvariant() -ne $entry.sha256){throw 'Evidence hash mismatch'}}
 $target
}
if((Get-FileHash -LiteralPath $catalog).Hash -ne $catalogHash){throw 'Manager catalog changed'}
