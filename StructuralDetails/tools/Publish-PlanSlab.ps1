param([Parameter(Mandatory=$true)][string]$ProofDirectory,[switch]$Execute)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$proof=[IO.Path]::GetFullPath($ProofDirectory)
if(-not $proof.StartsWith([IO.Path]::GetFullPath((Join-Path $workspace '.tools/test-runs'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Require owned native proof directory'}
$report=Get-Content -LiteralPath (Join-Path $proof 'release090-result.txt') -Raw -Encoding UTF8
if($report -notmatch '^PASS'){throw 'Slab source capture/export proof must pass'}
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $workspace 'StructuralDetails/tests/bin/Release/net48/StructuralDetails.UiTests.exe'))
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$storeType=$assembly.GetType('StructuralDetails.Protocol.Store',$true);$annotationType=$assembly.GetType('StructuralDetails.Protocol.AnnotationStore',$true);$templateType=$assembly.GetType('StructuralDetails.Protocol.AnnotationTemplate',$true);$json=$assembly.GetType('StructuralDetails.Protocol.Json',$true)
$root=[string]$storeType.GetMethod('ConfiguredRoot',$flags).Invoke($null,@())
$store=[Activator]::CreateInstance($annotationType,$flags,$null,[object[]]@($root),$null)
$catalog=$annotationType.GetMethod('Read',$flags).Invoke($store,@())
$spec=$json.GetMethod('Read',$flags).MakeGenericMethod($templateType).Invoke($null,[object[]]@([IO.File]::ReadAllText((Join-Path $proof 'slab-tag.json'))))
if($spec.Group -ne 'slab' -or $spec.BlockName -ne 'QA_KH_COS CAO DO' -or $spec.Id -ne 'f0dfcfc108ad4ad88ecf33dd4063e029'){throw 'Wrong slab template'}
if(@($catalog.Items|Where-Object {$_.Id -eq $spec.Id -or ($_.Group -eq 'slab' -and -not $_.Retired)}).Count){throw 'Slab template already published; do not create duplicate'}
$mainCatalog=Join-Path $root 'catalog.json';$hash=(Get-FileHash -LiteralPath $mainCatalog).Hash
@{root=$root;annotationRevision=$catalog.Revision;action='Register tested slab annotation, retain dynamic KH_MBKC state, original layers, scale75, CAO_DO and C_DAY_SAN; preserve 24 detail templates';id=$spec.Id}|ConvertTo-Json
if(-not $Execute){return}
$tupleType=[Tuple``2].MakeGenericType($templateType,[string]);$tuple=[Activator]::CreateInstance($tupleType,[object[]]@($spec.PSObject.BaseObject,[string](Join-Path $proof 'slab-tag.dwg')))
$listType=[Collections.Generic.List``1].MakeGenericType($tupleType);$list=[Activator]::CreateInstance($listType);$list.Add($tuple)
$result=$annotationType.GetMethod('Publish',$flags).Invoke($store,[object[]]@($list,[int]$catalog.Revision))
foreach($entry in $result){$null=$annotationType.GetMethod('Resolve',$flags).Invoke($store,[object[]]@([string]$entry.Id,$null))}
if((Get-FileHash -LiteralPath $mainCatalog).Hash -ne $hash){throw 'Detail catalog changed unexpectedly'}
@{state='published';root=$root;items=@($result|Select-Object Id,Code,Revision,Name,Asset,AssetHash);proof='release090-result.txt';detailCatalogSHA256=$hash}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $proof 'slab-publication.json') -Encoding UTF8
Get-Content -LiteralPath (Join-Path $proof 'slab-publication.json') -Encoding UTF8
