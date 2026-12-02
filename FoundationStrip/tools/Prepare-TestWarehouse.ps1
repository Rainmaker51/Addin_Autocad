param([Parameter(Mandatory=$true)][string]$RunId)
$ErrorActionPreference='Stop'
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
if(Test-Path -LiteralPath $run){throw 'Choose a new owned run id'}
New-Item -ItemType Directory -Path $run|Out-Null
@{component='FoundationStrip';runId=$RunId;purpose='0.16 regression fixtures only';createdUtc=[DateTime]::UtcNow.ToString('o')}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8
$config=Join-Path $env:LOCALAPPDATA 'StructuralDetails/settings.json'
if(-not(Test-Path -LiteralPath $config)){throw 'StructuralDetails configured root required'}
$source=(Get-Content -LiteralPath $config -Raw|ConvertFrom-Json).Root
$catalogFile=Join-Path $source 'catalog.json'
$catalog=Get-Content -LiteralPath $catalogFile -Raw -Encoding UTF8|ConvertFrom-Json
$latest=@($catalog.Items|Group-Object Id|ForEach-Object {$_.Group|Sort-Object Revision -Descending|Select-Object -First 1}|Where-Object {-not $_.Retired})
$fixture=Join-Path $run 'warehouse';New-Item -ItemType Directory -Path $fixture|Out-Null
$evidence=@()
foreach($t in $latest){
 $inputFile=[IO.Path]::GetFullPath((Join-Path $source $t.Asset));$output=Join-Path $fixture $t.Asset
 if(-not $inputFile.StartsWith([IO.Path]::GetFullPath($source)+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Asset outside warehouse'}
 if((Get-FileHash -LiteralPath $inputFile).Hash.ToLowerInvariant() -ne $t.AssetHash){throw 'Input asset hash mismatch'}
 New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force|Out-Null;Copy-Item -LiteralPath $inputFile -Destination $output
 if((Get-FileHash -LiteralPath $output).Hash.ToLowerInvariant() -ne $t.AssetHash){throw 'Fixture copy hash mismatch'}
 foreach($part in @(@{Name='template.json';Hash=$t.SpecHash},@{Name='preview.json';Hash=$t.PreviewHash})){
  $original=Join-Path (Split-Path -Parent $inputFile) $part.Name;$copy=Join-Path (Split-Path -Parent $output) $part.Name
  if((Get-FileHash -LiteralPath $original).Hash.ToLowerInvariant() -ne $part.Hash){throw 'Input metadata hash mismatch'}
  Copy-Item -LiteralPath $original -Destination $copy
  if((Get-FileHash -LiteralPath $copy).Hash.ToLowerInvariant() -ne $part.Hash){throw 'Fixture metadata hash mismatch'}
 }
 $evidence+=@{Category=$t.Category;Id=$t.Id;Revision=$t.Revision;source=$inputFile;sha256=$t.AssetHash;fixture=$output}
}
$catalog.Items=$latest;$catalog|ConvertTo-Json -Depth 80|Set-Content -LiteralPath (Join-Path $fixture 'catalog.json') -Encoding UTF8
@{source=$source;catalogHash=(Get-FileHash -LiteralPath $catalogFile).Hash;Fixtures=$evidence}|ConvertTo-Json -Depth 12|Set-Content -LiteralPath (Join-Path $run 'warehouse-fixture.json') -Encoding UTF8
Write-Output $run
