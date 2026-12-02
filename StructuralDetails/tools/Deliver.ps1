param([string]$RunId='structural-20261203-release03-verified',[string]$FoundationRunId='foundation-20261203-release17',[string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'))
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
foreach($name in @('ui-result.txt','native-result.txt','test-run.json','library-1380.png','library-1000.png','annotation-manager.png','seed-catalog.json')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
foreach($file in Get-ChildItem -LiteralPath $run -Filter '*.dwg' -File|Where-Object {$_.Name -ne 'source.dwg'}){Copy-Item -LiteralPath $file.FullName -Destination $validation}
if($FoundationRunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid foundation evidence run'}
$consumer=Join-Path $workspace ('.tools/test-runs/'+$FoundationRunId)
foreach($name in @('annotation-result.txt','annotation-publish-result.txt')){$proof=Get-Content -LiteralPath (Join-Path $consumer $name) -Raw -Encoding UTF8;if($proof -notmatch 'PASS' -or $proof -match 'FAIL|Exception'){throw ('Annotation validation incomplete: '+$name)}}
foreach($name in @('annotation-result.txt','annotation-publish-result.txt','annotation-published.json','annotation-input.json','warehouse-before.json','warehouse-unchanged.json','annotation-export.png','annotation-export.dwg')){Copy-Item -LiteralPath (Join-Path $consumer $name) -Destination $validation}
@(Get-ChildItem -LiteralPath $validation -Recurse -File|ForEach-Object {@{path=$_.FullName.Substring($validation.Length+1).Replace('\','/');length=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}})|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $working 'evidence-hashes.json') -Encoding UTF8
Copy-Item -LiteralPath (Join-Path $project 'docs/RELEASE-0.3.0.md') -Destination (Join-Path $working 'RELEASE-0.3.0.md');Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $working 'NOTES.md');Copy-Item -LiteralPath (Join-Path $project 'docs/PROTOCOL.md') -Destination (Join-Path $working 'PROTOCOL.md')
. (Join-Path $PSScriptRoot 'SourceSnapshot.ps1')
$source=Write-StructuralSourceSnapshot $workspace $run $working
$catalogPath=Join-Path $warehouse 'Tools/catalog.json'
$manifest=@{name='StructuralDetails';version=$version;state='candidate';createdUtc=[DateTime]::UtcNow.ToString('o');autoCAD='2021';framework='net48';architecture='x64';source=$source;bundleFingerprint=$fingerprint;fingerprintAlgorithm='SHA-256 of filename TAB lowercase SHA-256 LF';files=$items;catalog=@{selected=$false;sha256=(Get-FileHash -LiteralPath $catalogPath).Hash.ToLowerInvariant()};validation=@{protocolAndUI='30 protocol/WPF checks including real annotation metadata rename and window reopen';native='Current legacy native capture/stretch/publish regression; five annotation groups and six GC_MBKC references exported by the same linked native source in FoundationStrip; FIELD, ATT layers/styles, width30 leaders, unchanged original text and save/reopen verified; five label groups published to independent annotations catalog; main detail catalog unchanged';managerGUI='not yet verified';secondMachine='not tested'}}
$manifest|ConvertTo-Json -Depth 9|Set-Content -LiteralPath (Join-Path $working 'manifest.json') -Encoding UTF8
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
$resolved=[IO.Path]::GetFullPath($working);if(-not $resolved.StartsWith([IO.Path]::GetFullPath((Join-Path $dev 'working'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Working path outside component'}
Move-Item -LiteralPath $resolved -Destination $target
foreach($item in $items){if((Get-FileHash -LiteralPath (Join-Path $target ('package/'+$item.name))).Hash.ToLowerInvariant() -ne $item.sha256){throw 'Final package mismatch'}}
Write-Output $target
