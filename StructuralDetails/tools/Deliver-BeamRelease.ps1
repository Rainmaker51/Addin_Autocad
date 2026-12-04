param([Parameter(Mandatory=$true)][string]$BeamRunId,[Parameter(Mandatory=$true)][string]$StructuralRunId,[switch]$PlanRevision,[switch]$ScopeRevision)
$ErrorActionPreference='Stop'
if($ScopeRevision){$PlanRevision=$true}
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$manager=[IO.Path]::GetFullPath((Join-Path $workspace '../AI-CAD-MCP'))
$warehouse=(Get-Content -LiteralPath (Join-Path $manager 'warehouse.local.json') -Raw -Encoding UTF8|ConvertFrom-Json).path
$catalog=Join-Path $warehouse 'Tools/catalog.json';$catalogHash=(Get-FileHash -LiteralPath $catalog).Hash
if($BeamRunId -notmatch '^beamslab-native-[0-9a-f]{32}$' -or $StructuralRunId -notmatch '^structural-beams-[0-9a-f]{32}$'){throw 'Invalid owned run IDs'}
$runs=@{BeamSlab=(Join-Path $workspace ('.tools/test-runs/'+$BeamRunId));StructuralDetails=(Join-Path $workspace ('.tools/test-runs/'+$StructuralRunId))}
foreach($name in @('BeamSlab','StructuralDetails')){
 $run=$runs[$name];$marker=Get-Content -LiteralPath (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json
 if($marker.component -ne $name){throw 'Wrong run owner'}
 $proofs=if($name -eq 'BeamSlab'){if($PlanRevision){@('native-result.txt','release0110-result.txt')}else{@('native-result.txt','beam-detail-result.txt','beam-publish-result.txt')}}else{@('ui-result.txt','diameter-result.txt','beam-producer-result.txt')}
 foreach($p in $proofs){$s=Get-Content -LiteralPath (Join-Path $run $p) -Raw;if($s -notmatch '^PASS' -or $s -match '(?m)^FAIL\b|Exception:'){throw ('Incomplete proof: '+$p)}}
 if($ScopeRevision -and $name -eq 'BeamSlab'){if((Get-Content -LiteralPath (Join-Path $run 'release0120-result.txt') -Raw) -notmatch '^PASS'){throw 'Scope revision validation incomplete'}}
 $dll=Join-Path $workspace ($name+'/src/bin/Release/net48/'+$name+'.dll')
 if((Get-FileHash -LiteralPath $dll).Hash -ne (Get-FileHash -LiteralPath (Join-Path $run ($name+'.dll'))).Hash){throw 'Release DLL differs from tested DLL'}
}
$head=(git -C $workspace rev-parse HEAD).Trim()
$oldEncoding=[Console]::OutputEncoding
Push-Location $workspace
try{
 [Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
 $patch=@(git diff --binary HEAD -- BeamSlab StructuralDetails)
 foreach($file in @(git -c core.quotepath=false ls-files --others --exclude-standard -- BeamSlab StructuralDetails)){
  $patch+=@(git -c core.quotepath=false diff --binary --no-index -- /dev/null $file)
  if($LASTEXITCODE -gt 1){throw ('Source capture failed: '+$file)}
 }
}finally{[Console]::OutputEncoding=$oldEncoding;Pop-Location}
foreach($name in @('BeamSlab','StructuralDetails')){
 $run=$runs[$name];$dll=Join-Path $workspace ($name+'/src/bin/Release/net48/'+$name+'.dll')
 $hash=(Get-FileHash -LiteralPath $dll).Hash.ToLowerInvariant();$version=[Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion.Split('+')[0]
 $sha=[Security.Cryptography.SHA256]::Create();try{$fingerprint=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($name+".dll`t"+$hash+"`n")))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
 $dev=Join-Path $warehouse ('Tools/dotnet/_Development/'+$name)
 $stage=Join-Path $dev ('working/beam-release-'+$fingerprint.Substring(0,12));$target=Join-Path $dev ('versions/'+$version+'/build-'+$fingerprint.Substring(0,12))
 if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $target)){throw 'Sealed/staged build exists'}
 $package=Join-Path $stage 'package';$validation=Join-Path $stage 'validation'
 New-Item -ItemType Directory -Path $package,$validation -Force|Out-Null
 Copy-Item -LiteralPath $dll -Destination $package
 Copy-Item -LiteralPath (Join-Path $workspace ($name+'/docs/RELEASE-'+$version+'.md')) -Destination (Join-Path $stage 'RELEASE.md')
 Copy-Item -LiteralPath (Join-Path $workspace ($name+'/README.md')) -Destination (Join-Path $stage 'NOTES.md')
 $selected=if($name -eq 'BeamSlab'){@('test-run.json','native-result.txt','beam-detail-result.txt','beam-publish-result.txt','palette.png','beam-export.png','main-detail.png','MC-1.dwg','MC-4.dwg','MC-6.dwg','MC-7.dwg','MC-STRETCH.dwg','MAIN.dwg','beam-details-placed.dwg','junctions.png','sections.png','type-manager.png')}else{@('test-run.json','ui-result.txt','diameter-result.txt','beam-producer-result.txt','library-1380.png','library-1000.png','beam-slab-section.dwg','beam-slab-line.dwg')}
 if($PlanRevision -and $name -eq 'BeamSlab'){$selected=@('test-run.json','native-result.txt','release0110-result.txt','palette.png','junctions.png','sections.png','type-manager.png','hatch-regression.dwg','opening-apply.dwg','all-details.dwg','all-details-framed.dwg','R11-0.dwg','R11-1.dwg')}
 if($ScopeRevision -and $name -eq 'BeamSlab'){$selected+=@('release0120-result.txt','finite-axes.png','display.png','isolated-export.dwg','isolated-framed-export.dwg')}
 foreach($file in $selected){$path=Join-Path $run $file;if(-not(Test-Path -LiteralPath $path)){throw ('Missing selected evidence: '+$path)};Copy-Item -LiteralPath $path -Destination $validation}
 if($name -eq 'BeamSlab' -and -not $PlanRevision){Copy-Item -LiteralPath (Join-Path $run 'beam-warehouse-verify.txt') -Destination $validation}
 $modelFile=if($PlanRevision){Join-Path $runs.BeamSlab 'assembly-model.json'}else{Join-Path $runs.BeamSlab 'beam-models.json'}
 $models=Get-Content -LiteralPath $modelFile -Raw -Encoding UTF8|ConvertFrom-Json
 @($models|ForEach-Object {@{id=$_.Template.Id;family=$_.Template.Family;source=$_.Template.Source;sha256=$_.AssetHash}})|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $validation 'registered-models.json') -Encoding UTF8
 [IO.File]::WriteAllText((Join-Path $stage 'source.patch'),(($patch -join "`n")+"`n"),(New-Object Text.UTF8Encoding($false)))
 git -C $workspace apply --stat (Join-Path $stage 'source.patch')|Out-Null;if($LASTEXITCODE -ne 0){throw 'Source patch invalid'}
 $evidence=@(Get-ChildItem -LiteralPath $validation -File|ForEach-Object {@{name=$_.Name;size=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}})
 @{addin=$name;version=$version;state='candidate';catalogSelected=$false;createdUtc=[DateTime]::UtcNow.ToString('o');sourceCommit=$head;sourcePatchSha256=(Get-FileHash -LiteralPath (Join-Path $stage 'source.patch')).Hash.ToLowerInvariant();sourceScope='BeamSlab and StructuralDetails coupled source';target='AutoCAD2021/net48/x64';fingerprint=$fingerprint;files=@(@{name=($name+'.dll');sha256=$hash});validation=@{files=$evidence;scope='Owned synthetic/native fixtures, registered source snapshots and WPF render. Manager/interactive AutoCAD GUI not verified.'}}|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $stage 'manifest.json') -Encoding UTF8
 $resolved=(Resolve-Path -LiteralPath $stage).Path;$working=[IO.Path]::GetFullPath((Join-Path $dev 'working'))
 if((Split-Path -Parent $resolved) -ne $working){throw 'Wrong stage path'}
 New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
 Move-Item -LiteralPath $resolved -Destination $target
 if((Get-FileHash -LiteralPath (Join-Path $target ('package/'+$name+'.dll'))).Hash.ToLowerInvariant() -ne $hash){throw 'Package hash mismatch'}
 foreach($e in $evidence){if((Get-FileHash -LiteralPath (Join-Path $target ('validation/'+$e.name))).Hash.ToLowerInvariant() -ne $e.sha256){throw 'Evidence hash mismatch'}}
 Write-Output $target
}
if((Get-FileHash -LiteralPath $catalog).Hash -ne $catalogHash){throw 'Manager catalog changed'}
