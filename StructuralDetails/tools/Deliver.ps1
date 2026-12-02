param([string]$RunId='structural-20261201-05',[string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'))
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'));$project=Join-Path $workspace 'StructuralDetails'
if($RunId -notmatch '^structural-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
$marker=Get-Content -LiteralPath (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json
if($marker.component -ne 'StructuralDetails'){throw 'Test ownership mismatch'}
foreach($name in @('ui-result.txt','native-result.txt')){$proof=Get-Content -LiteralPath (Join-Path $run $name) -Raw -Encoding UTF8;if($proof -notmatch 'PASS' -or $proof -match 'FAIL|Exception'){throw ('Validation incomplete: '+$name)}}
$warehouse=(Get-Content -LiteralPath (Join-Path $ManagerRepo 'warehouse.local.json') -Raw -Encoding UTF8|ConvertFrom-Json).path
$version=([xml](Get-Content -LiteralPath (Join-Path $project 'src/StructuralDetails.csproj') -Raw)).Project.PropertyGroup.Version|Select-Object -First 1
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
$dev=Join-Path $warehouse 'Tools/dotnet/_Development/StructuralDetails';$working=Join-Path $dev ('working/'+$RunId)
if(Test-Path -LiteralPath $working){throw 'Working build already exists'}
$package=Join-Path $working 'package';$sdk=Join-Path $ManagerRepo '.tools/dotnet/dotnet.exe'
& $sdk publish (Join-Path $project 'src/StructuralDetails.csproj') -c Release --no-restore --nologo -o $package
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
$files=@(Get-ChildItem -LiteralPath $package -File|Sort-Object Name)
if(@($files|Where-Object {$_.Name -notin @('StructuralDetails.dll','StructuralDetails.pdb','StructuralDetails.dll.config')}).Count){throw 'Unexpected dependencies'}
if((Get-FileHash -LiteralPath (Join-Path $package 'StructuralDetails.dll')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $run 'StructuralDetails.dll')).Hash){throw 'Published DLL differs from native-tested DLL'}
$items=@($files|ForEach-Object {@{name=$_.Name;length=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}})
$canonical=($items|ForEach-Object {$_.name+"`t"+$_.sha256+"`n"})-join '';$sha=[Security.Cryptography.SHA256]::Create();try{$fingerprint=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical)))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
$target=Join-Path $dev ('versions/'+$version+'/build-'+$fingerprint.Substring(0,12));if(Test-Path -LiteralPath $target){throw 'Sealed build already exists'}
$validation=Join-Path $working 'validation';New-Item -ItemType Directory -Path $validation|Out-Null
foreach($name in @('ui-result.txt','native-result.txt','test-run.json','library-1380.png','library-1000.png','active-templates.json')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
foreach($file in Get-ChildItem -LiteralPath $run -Filter '*-stretch.dwg' -File){Copy-Item -LiteralPath $file.FullName -Destination $validation}
foreach($name in @('release-evidence.json','maintenance-result.txt','masonry-preview.png')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
$inventory=Get-Content -LiteralPath (Join-Path $run 'active-templates.json') -Raw -Encoding UTF8|ConvertFrom-Json
if($inventory.Count -ne 22){throw 'Expected 22 active originals'}
$padRun=Join-Path $workspace '.tools/test-runs/foundation-release-014-20261202'
foreach($name in @('pad-result.txt','pad-publish.txt','pad-inventory-result.txt','mc-ui-result.txt')){$proof=Get-Content -LiteralPath (Join-Path $padRun $name) -Raw -Encoding UTF8;if($proof -notmatch 'PASS' -or $proof -match 'FAIL|Exception'){throw ('MC validation incomplete: '+$name)};Copy-Item -LiteralPath (Join-Path $padRun $name) -Destination $validation}
foreach($name in @('pad-plan.json','pad-jobs.json','mc-jobs.json')){Copy-Item -LiteralPath (Join-Path $padRun $name) -Destination $validation}
Copy-Item -LiteralPath (Join-Path $padRun 'mc-details') -Destination (Join-Path $validation 'mc-details') -Recurse
Get-ChildItem -LiteralPath $padRun -Filter 'prototype-*.dwg' -File|ForEach-Object {Copy-Item -LiteralPath $_.FullName -Destination $validation}
Copy-Item -LiteralPath (Join-Path $padRun 'pad-source.dwg') -Destination $validation
@(Get-ChildItem -LiteralPath $validation -Recurse -File|ForEach-Object {@{path=$_.FullName.Substring($validation.Length+1).Replace('\','/');length=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}})|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $working 'evidence-hashes.json') -Encoding UTF8
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $working 'NOTES.md');Copy-Item -LiteralPath (Join-Path $project 'docs/PROTOCOL.md') -Destination (Join-Path $working 'PROTOCOL.md')
. (Join-Path $PSScriptRoot 'SourceSnapshot.ps1')
$source=Write-StructuralSourceSnapshot $workspace $run $working
$catalogPath=Join-Path $warehouse 'Tools/catalog.json'
$manifest=@{name='StructuralDetails';version=$version;state='candidate';createdUtc=[DateTime]::UtcNow.ToString('o');autoCAD='2021';framework='net48';architecture='x64';source=$source;bundleFingerprint=$fingerprint;fingerprintAlgorithm='SHA-256 of filename TAB lowercase SHA-256 LF';files=$items;catalog=@{selected=$false;sha256=(Get-FileHash -LiteralPath $catalogPath).Hash.ToLowerInvariant()};validation=@{protocolAndUI='28 protocol/WPF checks, atomic rollback/history, sized priority, pad recipe and column parameters; 1380/1000';native='16 legacy originals generated/reopened before MC registration; 6 calibrated MC originals generated/reopened independently plus mixed-15 current-DWG insertion; FIELD/DK/hatches and midpoint spacing verified; published inventory22 and unchanged prior revisions/hash verified';managerGUI='not yet verified';secondMachine='not tested'}}
$manifest|ConvertTo-Json -Depth 9|Set-Content -LiteralPath (Join-Path $working 'manifest.json') -Encoding UTF8
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
$resolved=[IO.Path]::GetFullPath($working);if(-not $resolved.StartsWith([IO.Path]::GetFullPath((Join-Path $dev 'working'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Working path outside component'}
Move-Item -LiteralPath $resolved -Destination $target
foreach($item in $items){if((Get-FileHash -LiteralPath (Join-Path $target ('package/'+$item.name))).Hash.ToLowerInvariant() -ne $item.sha256){throw 'Final package mismatch'}}
Write-Output $target
