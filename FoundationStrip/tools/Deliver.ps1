param([string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'),[string]$RunId='foundation-20261203-release17',[string]$BuildId='')
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$workspace=[IO.Path]::GetFullPath((Join-Path $project '..'))
$version=([xml](Get-Content -LiteralPath (Join-Path $project 'src/FoundationStrip.csproj') -Raw)).Project.PropertyGroup.Version | Select-Object -First 1
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid source version'}
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
if(-not $BuildId){$BuildId=$RunId}
if($BuildId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid build id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
$marker=Get-Content -LiteralPath (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json
if($marker.component -ne 'FoundationStrip'){throw 'Wrong test ownership'}
foreach($name in @('domain-result.txt','native-result.txt','ui-result.txt')){
 $result=Get-Content -LiteralPath (Join-Path $run $name) -Raw -Encoding UTF8
 if($result -notmatch 'PASS' -or $result -match 'FAIL|Exception'){throw ('Validation incomplete: '+$name)}
}
foreach($name in @('mc-ui-result.txt','template-spacing-result.txt','ui-current-result.txt')){$result=Get-Content -LiteralPath (Join-Path $run $name) -Raw -Encoding UTF8;if($result -notmatch 'PASS' -or $result -match 'FAIL|Exception'){throw ('MC validation incomplete: '+$name)}}
$buttonResult=Get-Content -LiteralPath (Join-Path $run 'export-button-result.txt') -Raw -Encoding UTF8
if($buttonResult -notmatch 'PASS real async export button' -or $buttonResult -match 'FAIL|Exception'){throw 'Real export button regression missing'}
if((Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw) -notmatch 'PASS 0.16 additional CAD selection move'){throw '0.16 native recovery regression missing'}
if((Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw) -match '^SKIP|\nSKIP'){throw 'Native fixtures incomplete'}
if((Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw) -notmatch 'PASS direct CAD save/reopen'){throw 'Direct CAD detail integration must pass before packaging'}
foreach($name in @('annotation-result.txt','annotation-publish-result.txt')){$proof=Get-Content -LiteralPath (Join-Path $run $name) -Raw -Encoding UTF8;if($proof -notmatch 'PASS' -or $proof -match 'FAIL|Exception'){throw ('Annotation validation incomplete: '+$name)}}
$warehouse=(Get-Content -LiteralPath (Join-Path $ManagerRepo 'warehouse.local.json') -Raw -Encoding UTF8|ConvertFrom-Json).path
$dev=Join-Path $warehouse 'Tools/dotnet/_Development/FoundationStrip'
$working=Join-Path $dev ('working/'+$BuildId)
if(Test-Path -LiteralPath $working){throw 'Working build already exists; do not overwrite'}
$package=Join-Path $working 'package'
$sdk=Join-Path $ManagerRepo '.tools/dotnet/dotnet.exe'
& $sdk publish (Join-Path $project 'src/FoundationStrip.csproj') -c Release --no-restore --nologo -p:NuGetAudit=false -o $package
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
if((Get-FileHash -LiteralPath (Join-Path $package 'FoundationStrip.dll')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $run 'runtime/FoundationStrip.dll')).Hash){throw 'Published DLL differs from native-tested DLL'}
$files=@(Get-ChildItem -LiteralPath $package -File|Sort-Object Name)
if(@($files|Where-Object {$_.Name -notin @('FoundationStrip.dll','FoundationStrip.pdb','FoundationStrip.dll.config')}).Count){throw 'Unexpected dependency in package'}
$items=@($files|ForEach-Object {@{name=$_.Name;length=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}})
$canonical=($items|ForEach-Object {$_.name+"`t"+$_.sha256+"`n"})-join ''
$sha=[Security.Cryptography.SHA256]::Create()
try{$fingerprint=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical)))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
$target=Join-Path $dev ('versions/'+$version+'/build-'+$fingerprint.Substring(0,12))
if(Test-Path -LiteralPath $target){throw 'Sealed build already exists; verify/reuse it instead of overwriting'}
$validation=Join-Path $working 'validation';New-Item -ItemType Directory -Path $validation -Force|Out-Null
foreach($name in @('domain-result.txt','native-result.txt','ui-result.txt','panel-1440.png','panel-1000.png','foundation-fixture.dwg','test-run.json','schedule-fixture.xlsx','beam-schedule.xlsx')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
foreach($name in @('partial-grid-preview.png','partial-grid-fixture.dwg','curved-background-fixture.dwg','components-preview.png','components-fixture.dwg','components-schedule.xlsx','nested-axis-fixture.dwg','type-manager.png','portable-types.json','input-hashes.json','shared-codes-fixture.dwg','dk-field-report.json','mtext-dxf.txt','shared-codes-preview.png')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
foreach($name in @('detail-dialog-1160.png','detail-dialog-850.png','detail-source-project.json','detail-cancel-result.txt','stair-base-result.txt','details-in-current-drawing.dwg','details-in-current-drawing-reopened.dwg','details-in-current-drawing.png')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
if(Test-Path -LiteralPath (Join-Path $run 'details')){
 $batches=@(Get-ChildItem -LiteralPath (Join-Path $run 'details') -Directory|Where-Object {Test-Path -LiteralPath (Join-Path $_.FullName 'complete.txt')})
 if($batches.Count -ne 1){throw 'Expected one complete detail validation batch'}
 $detailEvidence=Join-Path $validation 'details';New-Item -ItemType Directory -Path $detailEvidence|Out-Null
 Get-ChildItem -LiteralPath $batches[0].FullName -File|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $detailEvidence}
}
foreach($name in @('section-workflow.png','ui-current-result.txt','build-result.txt','library-ui-result.txt','release-evidence.json','library-dialog-1160.png','library-dialog-850.png','library-jobs.json','library-project.json','library-inserted.dwg','ui-layout-final.txt','extension-input.json')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
if(Test-Path -LiteralPath (Join-Path $run 'library-details/complete.txt')){Copy-Item -LiteralPath (Join-Path $run 'library-details') -Destination (Join-Path $validation 'library-details') -Recurse}
foreach($name in @('merged-jobs.json','merged-source-project.json','merged-inserted.dwg','merged-bent-plan.dwg','same-level-junction.dwg','stair-at-axis.dwg','asymmetric-cell.dwg','merged-bent-preview.png')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
foreach($side in @(0,1,-1)){foreach($suffix in @('.dwg','-preview.png')){$name='edge-rail-'+$side+$suffix;if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}}
if(Test-Path -LiteralPath (Join-Path $run 'merged-details/complete.txt')){Copy-Item -LiteralPath (Join-Path $run 'merged-details') -Destination (Join-Path $validation 'merged-details') -Recurse}
foreach($name in @('block-copy-restore.dwg','beam-lean-junction.dwg','mc-jobs.json','mc-source-project.json','mc-preview.png','mc-editor-014.png','display-options-014.png','mc-ui-result.txt','mc-inserted.dwg','mixed-inserted.dwg','mixed-jobs.json')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
foreach($folder in @('mc-details','mixed-details')){if(-not(Test-Path -LiteralPath (Join-Path $run ($folder+'/complete.txt')))){throw ('Incomplete '+$folder)};Copy-Item -LiteralPath (Join-Path $run $folder) -Destination (Join-Path $validation $folder) -Recurse}
$fixture=Get-Content -LiteralPath (Join-Path $run 'warehouse-fixture.json') -Raw -Encoding UTF8|ConvertFrom-Json
if(@($fixture.Fixtures|Where-Object Category -eq 'pad').Count -ne 6){throw 'Missing six verified MC fixtures'}
foreach($name in @('move-plan-fixture.dwg','warehouse-fixture.json','template-spacing-result.txt','ui-current-result.txt','build-ui.txt','build-native.txt','type-editor-015.png')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
foreach($name in @('export-button-result.txt','build.log','build-ui.log','build-native.log')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
if(Test-Path -LiteralPath (Join-Path $run 'plots')){
 $plots=Join-Path $validation 'plots';New-Item -ItemType Directory -Path $plots|Out-Null
 Get-ChildItem -LiteralPath (Join-Path $run 'plots') -File|Where-Object {$_.Extension -in @('.png','.log','.err')}|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $plots}
}
if(Test-Path -LiteralPath (Join-Path $run 'extension/complete.txt')){Copy-Item -LiteralPath (Join-Path $run 'extension') -Destination (Join-Path $validation 'extension') -Recurse}
foreach($name in @('annotation-result.txt','annotation-publish-result.txt','annotation-published.json','annotation-input.json','warehouse-before.json','warehouse-unchanged.json','annotation-export.png','annotation-export.dwg')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
@(Get-ChildItem -LiteralPath $validation -Recurse -File|ForEach-Object {@{path=$_.FullName.Substring($validation.Length+1).Replace('\','/');length=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}})|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $working 'evidence-hashes.json') -Encoding UTF8
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $working 'NOTES.md')
Copy-Item -LiteralPath (Join-Path $project 'docs/SPEC.md') -Destination (Join-Path $working 'SPEC.md')
Copy-Item -LiteralPath (Join-Path $project 'docs/RELEASE-0.17.0.md') -Destination (Join-Path $working 'RELEASE-0.17.0.md')
$utf8=New-Object Text.UTF8Encoding($false)
Push-Location $workspace
try{
 $base=(& git rev-parse HEAD).Trim()
 $sourceFiles=@(& rg --files --hidden FoundationStrip StructuralDetails|ForEach-Object {$_.Replace('\','/')}|Sort-Object)
 function Read-GitDiff([string]$gitArguments){
  $start=New-Object Diagnostics.ProcessStartInfo;$start.FileName='git';$start.Arguments=$gitArguments;$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true;$start.StandardOutputEncoding=$utf8
  $process=[Diagnostics.Process]::Start($start);try{$output=$process.StandardOutput.ReadToEnd();$errorText=$process.StandardError.ReadToEnd();$process.WaitForExit();if($process.ExitCode -gt 1){throw $errorText};return $output}finally{$process.Dispose()}
 }
 $check='.tools/test-runs/'+$RunId+'/patch-check-'+$BuildId
 New-Item -ItemType Directory -Path $check -Force|Out-Null
 $baseFiles=@(& git ls-tree -r --name-only $base -- FoundationStrip StructuralDetails)
 if($baseFiles.Count){$archiveRoots=@('FoundationStrip','StructuralDetails'|Where-Object {$prefix=$_+'/';@($baseFiles|Where-Object {$_.StartsWith($prefix)}).Count -gt 0});$archive=Join-Path $run 'source-base.tar';& git archive --format=tar ('--output='+$archive) $base -- @archiveRoots;if($LASTEXITCODE -ne 0){throw 'Cannot archive source base'};& tar -xf $archive -C $check;if($LASTEXITCODE -ne 0){throw 'Cannot reconstruct source base'}}
 $patch=New-Object Text.StringBuilder
 # Compare actual bytes against the archived base. This also captures Windows CRLF
 # accurately, independently of core.autocrlf and whether source was previously untracked.
 foreach($file in @($sourceFiles+$baseFiles|Sort-Object -Unique)){
  if($file.Contains('"')){throw 'Unsupported quote in source filename'}
  $prior=$check+'/'+$file;$current=$file
  if(-not(Test-Path -LiteralPath $prior)){$prior='NUL'}
  if(-not(Test-Path -LiteralPath $current)){$current='NUL'}
  if($prior -ne 'NUL' -and $current -ne 'NUL' -and (Get-FileHash -LiteralPath $prior).Hash -eq (Get-FileHash -LiteralPath $current).Hash){continue}
  $diff=Read-GitDiff ('-c core.autocrlf=false diff --binary --no-index --no-renames -- "'+$prior+'" "'+$current+'"')
  [void]$patch.Append($diff.Replace('a/'+$check+'/','a/').Replace('b/'+$check+'/','b/'))
 }
 $patchPath=Join-Path $working 'source.patch';[IO.File]::WriteAllText($patchPath,$patch.ToString(),$utf8)
 & git -c core.autocrlf=false apply --check ('--directory='+$check) $patchPath
 if($LASTEXITCODE -ne 0){throw 'Source patch cannot reconstruct clean tree'}
 & git -c core.autocrlf=false apply ('--directory='+$check) $patchPath
 if($LASTEXITCODE -ne 0){throw 'Source patch application failed'}
 foreach($file in $sourceFiles){if((Get-FileHash -LiteralPath $file).Hash -ne (Get-FileHash -LiteralPath (Join-Path $check $file)).Hash){throw ('Reconstructed source hash mismatch: '+$file)}}
 if((& git rev-parse HEAD).Trim() -ne $base){throw 'Source base changed during packaging'}
 $catalogFile=Join-Path $warehouse 'Tools/catalog.json';$catalog=Get-Content -LiteralPath $catalogFile -Raw -Encoding UTF8|ConvertFrom-Json
 $domainLines=[IO.File]::ReadAllLines((Join-Path $run 'domain-result.txt'))
 $nativeLines=[IO.File]::ReadAllLines((Join-Path $run 'native-result.txt'))
 $manifest=@{
  name='FoundationStrip';version=$version;state='candidate';createdUtc=[DateTime]::UtcNow.ToString('o');autoCAD='2021';framework='net48';architecture='x64';
  source=@{baseCommit=$base;dirty=$true;patch='source.patch';patchSha256=(Get-FileHash -LiteralPath $patchPath -Algorithm SHA256).Hash.ToLowerInvariant();patchCheck='passed';files=@($sourceFiles|ForEach-Object {@{path=$_;sha256=(Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant()}})};
  bundleFingerprint=$fingerprint;fingerprintAlgorithm='SHA-256 of OrdinalIgnoreCase filename TAB lowercase SHA-256 LF';files=$items;
  catalog=@{revision=$catalog.Revision;sha256=(Get-FileHash -LiteralPath $catalogFile -Algorithm SHA256).Hash.ToLowerInvariant();selected=$false;toolId=($catalog.Items|Where-Object {$_.RelativePath -like '*FoundationStrip.dll' -and -not $_.DeletedUtc}|Select-Object -First 1 -ExpandProperty Id)};
  validation=@{domain=$domainLines[-1];native=(@($nativeLines|Where-Object {$_ -like 'PASS*'}).Count.ToString()+' workflows passed');annotations='Five groups, six one-way GC_MBKC references, only TCK/TD/CD changed; internal ATT layers/styles and own FIELD retained; width30 separate leaders, original text untouched and snapshots survive Apply/save/reopen; independent annotation warehouse rename/retire/integrity tested';geometry='221 domain checks including origin invariance of beam/lean intersections, higher masonry occlusion and merge/unmerge/cut';wpf='0.17 real masonry unmerge/repeat labels/two annotation layer choices; 0.16 invalid sloped MC excluded from ready/select-all; selection-only grips; pad/beam column-edge snaps; existing responsive/picker/edit regressions';details='12 calibrated source, 9 warehouse, 1 merged, 6 MC and 15 mixed details generated, inserted, saved/reopened; FIELD/ATT/DK/hatches retained; real async export button deferred CAD settings callback';warehouse='Read-only hash-verified copy of 22 active originals; main detail templates/catalog unchanged; five separate annotation templates published';drawing='No duplicate axes/dims; move original block plus optional CAD objects without double translation; insertion-point change preserves world geometry; reconnect original block after native MOVE; far labels sync; annotation reset/missing-label recovery without rebuilding foundation geometry; prior move/reopen and boundary regressions';guiManager='not yet verified interactively';secondMachine='not tested'}
 }
 [IO.File]::WriteAllText((Join-Path $working 'manifest.json'),($manifest|ConvertTo-Json -Depth 8),$utf8)
}finally{Pop-Location}
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
# Finalize only this verified working directory; never move an installed package or overwrite a version.
$resolvedWorking=[IO.Path]::GetFullPath($working)
if(-not $resolvedWorking.StartsWith([IO.Path]::GetFullPath((Join-Path $dev 'working'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Working path outside add-in'}
Move-Item -LiteralPath $resolvedWorking -Destination $target
foreach($item in $items){if((Get-FileHash -LiteralPath (Join-Path $target ('package/'+$item.name)) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $item.sha256){throw 'Final package hash mismatch'}}
Write-Output $target
