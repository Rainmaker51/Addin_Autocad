param([string]$RunId='foundation-20261203-leader-fix',[string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'))
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'));$workspace=Split-Path -Parent $project
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
if((Get-Content (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json).component -ne 'FoundationStrip'){throw 'Invalid fixture ownership'}
$version=([xml](Get-Content (Join-Path $project 'src/FoundationStrip.csproj') -Raw)).Project.PropertyGroup.Version|Select-Object -First 1
if($version -ne '0.17.0'){throw 'This correction explicitly keeps version 0.17.0'}
foreach($name in @('annotation-quick-result.txt','annotation-result.txt','domain-result.txt')){$proof=Get-Content (Join-Path $run $name) -Raw -Encoding UTF8;if($proof -notmatch 'PASS' -or $proof -match 'FAIL|Exception'){throw ('Incomplete proof: '+$name)}}
$warehouse=(Get-Content (Join-Path $ManagerRepo 'warehouse.local.json') -Raw -Encoding UTF8|ConvertFrom-Json).path
$dev=Join-Path $warehouse 'Tools/dotnet/_Development/FoundationStrip'
$baseline=Join-Path $dev 'versions/0.17.0/build-c2120d733596';$prior=Get-Content (Join-Path $baseline 'manifest.json') -Raw -Encoding UTF8|ConvertFrom-Json
$allowed=@('FoundationStrip/src/AnnotationExport.cs','FoundationStrip/tests/AutoCAD/Release17Tests.cs','FoundationStrip/src/Domain.cs','FoundationStrip/src/Cad.cs','FoundationStrip/src/PlanBlock.cs','FoundationStrip/src/PlanMove.cs','FoundationStrip/src/AnnotationRecovery.cs')
foreach($file in $prior.source.files){if((Get-FileHash (Join-Path $workspace $file.path)).Hash.ToLowerInvariant() -ne $file.sha256 -and $file.path -notin $allowed){throw ('Out-of-scope source change: '+$file.path)}}
$working=Join-Path $dev ('working/'+$RunId);if(Test-Path $working){throw 'Working package exists'}
$package=Join-Path $working 'package';$sdk=Join-Path $ManagerRepo '.tools/dotnet/dotnet.exe'
& $sdk publish (Join-Path $project 'src/FoundationStrip.csproj') -c Release --no-restore --nologo -o $package
if($LASTEXITCODE){throw 'Publish failed'}
if((Get-FileHash (Join-Path $package 'FoundationStrip.dll')).Hash -ne (Get-FileHash (Join-Path $run 'runtime/FoundationStrip.dll')).Hash){throw 'Published DLL differs from tested DLL'}
$items=@(Get-ChildItem $package -File|Sort-Object Name|ForEach-Object {@{name=$_.Name;length=$_.Length;sha256=(Get-FileHash $_.FullName).Hash.ToLowerInvariant()}})
if(@($items|Where-Object {$_.name -notin @('FoundationStrip.dll','FoundationStrip.pdb','FoundationStrip.dll.config')}).Count){throw 'Unexpected package dependencies'}
$canonical=($items|ForEach-Object {$_.name+"`t"+$_.sha256+"`n"})-join '';$sha=[Security.Cryptography.SHA256]::Create();try{$fingerprint=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical)))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
$target=Join-Path $dev ('versions/0.17.0/build-'+$fingerprint.Substring(0,12));if(Test-Path $target){throw 'Sealed build exists'}
$validation=Join-Path $working 'validation';New-Item -ItemType Directory $validation|Out-Null
foreach($name in @('test-run.json','annotation-input.json','annotation-result.txt','annotation-quick-result.txt','domain-result.txt','build.log','native-build.log','annotation-export.dwg','annotation-leader-preview.dwg','annotation-leader-preview.png','source-unchanged.json')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
Copy-Item -LiteralPath (Join-Path $project 'docs/FIX-0.17.0-ATT-LEADER.md') -Destination (Join-Path $working 'NOTES.md')
. (Join-Path $workspace 'StructuralDetails/tools/SourceSnapshot.ps1')
$source=Write-StructuralSourceSnapshot $workspace $run $working
@(Get-ChildItem $validation -Recurse -File|ForEach-Object {@{path=$_.FullName.Substring($validation.Length+1).Replace('\','/');sha256=(Get-FileHash $_.FullName).Hash.ToLowerInvariant();length=$_.Length}})|ConvertTo-Json -Depth 5|Set-Content (Join-Path $working 'evidence-hashes.json') -Encoding UTF8
$catalog=Join-Path $warehouse 'Tools/catalog.json'
@{name='FoundationStrip';version='0.17.0';state='candidate';createdUtc=[DateTime]::UtcNow.ToString('o');autoCAD='2021';framework='net48';architecture='x64';source=$source;baseline=@{path=$baseline;fingerprint=$prior.bundleFingerprint;scope='Only annotation leader geometry, ByBlock formatting compatibility and related tests/documentation/packaging'};bundleFingerprint=$fingerprint;files=$items;catalog=@{selected=$false;sha256=(Get-FileHash $catalog).Hash.ToLowerInvariant()};validation=@{domain='221 checks passed';native='Annotation capture/export/save/reopen regression: five groups, six blocks, five width30 leaders; own FIELD/ATT/layers/names and original text retained; parallel/adjacent strokes reach footprint; horizontal/vertical/rotated members and nine large-coordinate center/eccentric cases';byBlock='Managed geometry accepts ByBlock-only formatting; changed-section regeneration and save/reopen retain ByBlock; geometric edit/background color edit rejected; legacy ByLayer snapshots supported; move/reconnect/basepoint/recovery regression passed';wpf='Unchanged, baseline evidence retained in prior build; not rerun for this correction';managerGUI='Not verified interactively';secondMachine='Not tested'}}|ConvertTo-Json -Depth 10|Set-Content (Join-Path $working 'manifest.json') -Encoding UTF8
$resolved=[IO.Path]::GetFullPath($working);if(-not $resolved.StartsWith([IO.Path]::GetFullPath((Join-Path $dev 'working'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Working path outside component'}
Move-Item -LiteralPath $resolved -Destination $target
foreach($item in $items){if((Get-FileHash (Join-Path $target ('package/'+$item.name))).Hash.ToLowerInvariant() -ne $item.sha256){throw 'Final package hash mismatch'}}
Write-Output $target
