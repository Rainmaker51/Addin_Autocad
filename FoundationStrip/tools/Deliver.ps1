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
foreach($name in @('partial-grid-preview.png','partial-grid-fixture.dwg','curved-background-fixture.dwg')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $working 'NOTES.md')
Copy-Item -LiteralPath (Join-Path $project 'docs/SPEC.md') -Destination (Join-Path $working 'SPEC.md')
$utf8=New-Object Text.UTF8Encoding($false)
Push-Location $workspace
try{
 $base=(& git rev-parse HEAD).Trim()
 $sourceFiles=@(& rg --files --hidden FoundationStrip|ForEach-Object {$_.Replace('\','/')}|Sort-Object)
 $patch=New-Object Text.StringBuilder
 foreach($file in $sourceFiles){$lines=& git -c core.autocrlf=false diff --no-index -- NUL $file 2>$null;if($LASTEXITCODE -gt 1){throw ('Cannot capture source '+$file)};[void]$patch.Append(($lines -join "`n")+"`n")}
 $patchPath=Join-Path $working 'source.patch';[IO.File]::WriteAllText($patchPath,$patch.ToString(),$utf8)
 $check='.tools/test-runs/'+$RunId+'/patch-check'
 New-Item -ItemType Directory -Path $check -Force|Out-Null
 & git apply --check ('--directory='+$check) $patchPath
 if($LASTEXITCODE -ne 0){throw 'Source patch cannot reconstruct clean tree'}
 $catalogFile=Join-Path $warehouse 'Tools/catalog.json';$catalog=Get-Content -LiteralPath $catalogFile -Raw -Encoding UTF8|ConvertFrom-Json
 $domainLines=[IO.File]::ReadAllLines((Join-Path $run 'domain-result.txt'))
 $nativeLines=[IO.File]::ReadAllLines((Join-Path $run 'native-result.txt'))
 $manifest=@{
  name='FoundationStrip';version=$version;state='candidate';createdUtc=[DateTime]::UtcNow.ToString('o');autoCAD='2021';framework='net48';architecture='x64';
  source=@{baseCommit=$base;dirty=$true;patch='source.patch';patchSha256=(Get-FileHash -LiteralPath $patchPath -Algorithm SHA256).Hash.ToLowerInvariant();patchCheck='passed';files=@($sourceFiles|ForEach-Object {@{path=$_;sha256=(Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant()}})};
  bundleFingerprint=$fingerprint;fingerprintAlgorithm='SHA-256 of OrdinalIgnoreCase filename TAB lowercase SHA-256 LF';files=$items;
  catalog=@{revision=$catalog.Revision;sha256=(Get-FileHash -LiteralPath $catalogFile -Algorithm SHA256).Hash.ToLowerInvariant();selected=$false;toolId=($catalog.Items|Where-Object {$_.RelativePath -like '*FoundationStrip.dll' -and -not $_.DeletedUtc}|Select-Object -First 1 -ExpandProperty Id)};
  validation=@{domain=$domainLines[-1];native=(@($nativeLines|Where-Object {$_ -like 'PASS*'}).Count.ToString()+' workflows passed');wpf='actual DataGrid commit/cancel, isolated edits and invalid-value rollback, axis bay/total dimensions, responsive fields, compact section, batch edit, Undo/Redo, two rendered sizes and partial-axis preview passed';axisAdapter='read-only Axis NOD schemas 1/2; native schema-2 complete and partial fixtures tested';background='Arc, bulged Polyline/Polyline2d, scaled/rotated block, ignored annotation and change detection tested';guiManager='not yet verified';secondMachine='not tested'}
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
