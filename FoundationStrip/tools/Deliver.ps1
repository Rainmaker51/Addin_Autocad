param([string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'),[string]$RunId='foundation-20261129-01',[string]$BuildId='')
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
if((Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw) -notmatch 'PASS direct CAD save/reopen'){throw 'Direct CAD detail integration must pass before packaging'}
$warehouse=(Get-Content -LiteralPath (Join-Path $ManagerRepo 'warehouse.local.json') -Raw -Encoding UTF8|ConvertFrom-Json).path
$dev=Join-Path $warehouse 'Tools/dotnet/_Development/FoundationStrip'
$working=Join-Path $dev ('working/'+$BuildId)
if(Test-Path -LiteralPath $working){throw 'Working build already exists; do not overwrite'}
$package=Join-Path $working 'package'
$sdk=Join-Path $ManagerRepo '.tools/dotnet/dotnet.exe'
& $sdk publish (Join-Path $project 'src/FoundationStrip.csproj') -c Release --no-restore --nologo -p:NuGetAudit=false -o $package
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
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
foreach($name in @('section-workflow.png','ui-current-result.txt','build-result.txt','library-ui-result.txt','library-dialog-1160.png','library-dialog-850.png','library-jobs.json','library-project.json','library-inserted.dwg','ui-layout-final.txt','extension-input.json')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
if(Test-Path -LiteralPath (Join-Path $run 'library-details/complete.txt')){Copy-Item -LiteralPath (Join-Path $run 'library-details') -Destination (Join-Path $validation 'library-details') -Recurse}
if(Test-Path -LiteralPath (Join-Path $run 'extension/complete.txt')){Copy-Item -LiteralPath (Join-Path $run 'extension') -Destination (Join-Path $validation 'extension') -Recurse}
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $working 'NOTES.md')
Copy-Item -LiteralPath (Join-Path $project 'docs/SPEC.md') -Destination (Join-Path $working 'SPEC.md')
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
  validation=@{sectionWorkflow='0.12.0: real draw-type picker button, persistent group choices, independent beam/pad presets and pad L, type definition edits isolated, multi-beam edits preserve untouched H, compact 7-column table and two-width WPF renders; native centre lines and viewport/off/lock state compatibility with explicit plot mismatch guard';structuralLibrary='Grouped rows/quantity, select-all-valid button, automatic DK/manual blank reset, individual fields dialog, prepared/fallback matching and mixed warehouse/DWG batch, original resource names with conflict guard, hatch/steel layers, pinned ID/revision and identity guard';domain=$domainLines[-1];native=(@($nativeLines|Where-Object {$_ -like 'PASS*'}).Count.ToString()+' workflows passed');wpf='Unified type tab/dropdown commit, category filtering, portable library; named plan controls, beam/brick filter, compact two-column fields, DataGrid commit/cancel, Undo/Redo, independent component presets/insertion, exact left extension and total length, orthogonal constraint and projection snap, two sizes and component/partial-axis previews, detail dialog at 1160/850';details='Twelve table-derived footing/B30/B22/stair/masonry details inserted together into the current DWG fixture; two-column non-overlapping placement at selected anchor, existing CAD preserved; direct-DWG save/reopen verifies original dynamic steel tags/ATT values and FIELD evaluations with symbol-name conflicts, footing/beam/three masonry templates, configurable main-steel count and ATT DK, original native pile-note contents/font/format, shared-code SL and member IDs, tag-4 arrow-to-dot; DM shares footing level, stair top plus/minus zero with original 330x140 base and 530x100 lean layer; placement rollback and detail metadata isolation verified';plans='named complete plans: save/copy/open/rename/delete, separate output handles and rollback; draft-needs-apply persisted';components='Horizontal-then-vertical shared MB/DM codes by rounded L and mirrored construction, DK-driven split, MB-xx/DM-xx/MD-xx/DM-CT/MG-xx numbering, elevation-aware beam rails, eccentric flush lean boundary, schedules and legacy migrations tested';axisAdapter='read-only Axis NOD schemas 1/2; complete and partial fixtures; nested mirrored/non-uniform block transforms, source change guard and refresh';background='Arc, bulged Polyline/Polyline2d, scaled/rotated block, skipped annotations, change detection';guiManager='not yet verified';secondMachine='not tested'}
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
