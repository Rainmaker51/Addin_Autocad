param([Parameter(Mandatory=$true)][string]$BeamModels,[Parameter(Mandatory=$true)][string]$AuditDirectory,[switch]$Execute)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$audit=[IO.Path]::GetFullPath($AuditDirectory)
if(-not $audit.StartsWith($workspace+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Audit must stay in workspace'}
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $workspace 'StructuralDetails/tests/bin/Release/net48/StructuralDetails.UiTests.exe'))
$flags=[Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$storeType=$assembly.GetType('StructuralDetails.Protocol.Store',$true);$json=$assembly.GetType('StructuralDetails.Protocol.Json',$true)
$templateType=$assembly.GetType('StructuralDetails.Protocol.Template',$true)
$root=$storeType.GetMethod('ConfiguredRoot',$flags).Invoke($null,@())
$store=[Activator]::CreateInstance($storeType,[object[]]@($root))
function Read-Catalog { $storeType.GetMethod('Read').Invoke($store,@()) }
function Current($catalog) { @($catalog.Items|Group-Object Id|ForEach-Object {$_.Group|Sort-Object Revision -Descending|Select-Object -First 1}|Where-Object {-not $_.Retired}) }
function Verify-Current($catalog) {
 $active=Current $catalog
 if($active.Count -ne 24){throw ('Expected exactly 24 active IDs, got '+$active.Count)}
 foreach($entry in $active){$null=$storeType.GetMethod('Resolve').Invoke($store,[object[]]@($entry.PSObject.BaseObject))}
 return $active
}
$before=Read-Catalog;$active=Verify-Current $before
$updates=Get-Content -LiteralPath $BeamModels -Raw -Encoding UTF8|ConvertFrom-Json
if($updates.Count -ne 2 -or @($updates|Where-Object {$_.Template.Recipe.GeometryRevision -ne 6}).Count){throw 'Require two tested geometry-6 beam models'}
foreach($entry in $updates){if((Get-FileHash -LiteralPath $entry.Asset).Hash.ToLowerInvariant() -ne $entry.AssetHash){throw 'Tested asset changed'}}
$latestPaths=@($active|ForEach-Object {[IO.Path]::GetDirectoryName($storeType.GetMethod('InRoot').Invoke($store,[object[]]@($_.Asset)))})
@{library=$root;revision=$before.Revision;records=$before.Items.Count;active=$active.Count;retiredIds=@($before.Items|Group-Object Id).Count-$active.Count;action='Publish two beam templates, permanently retain only 24 current revisions; delete obsolete template files and maintenance recovery data; preserve annotations and source DWG'}|ConvertTo-Json
if(-not $Execute){return}
New-Item -ItemType Directory -Path $audit -Force|Out-Null
$templateRoot=[IO.Path]::GetFullPath((Join-Path $root 'templates'));$maintenance=[IO.Path]::GetFullPath((Join-Path $root 'maintenance'))
foreach($directory in @($templateRoot,$maintenance)){
 if(-not $directory.StartsWith([IO.Path]::GetFullPath($root)+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe cleanup target'}
 if(Test-Path -LiteralPath $directory){if(@(Get-Item -LiteralPath $directory;Get-ChildItem -LiteralPath $directory -Force -Recurse)|Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0}){throw 'Reparse point in cleanup scope'}}
}
$annotationHash=(Get-ChildItem -LiteralPath (Join-Path $root 'annotations') -File -Recurse|ForEach-Object {$_.FullName+':'+(Get-FileHash -LiteralPath $_.FullName).Hash}) -join "`n"
$beforeBytes=(Get-ChildItem -LiteralPath $templateRoot,$maintenance -File -Recurse|Measure-Object Length -Sum).Sum
foreach($entry in $updates){
 $family=$entry.Template.Family;$current=$active|Where-Object Family -eq $family
 if(@($current).Count -ne 1){throw 'Missing stable beam template ID'}
 $entry.Template.Id=$current.Id
 $draft=$json.GetMethod('Read',$flags).MakeGenericMethod($templateType).Invoke($null,[object[]]@([string]($entry.Template|ConvertTo-Json -Depth 80)))
 $snapshot=Read-Catalog
 $published=$storeType.GetMethod('Publish').Invoke($store,[object[]]@($draft.PSObject.BaseObject,[string]$entry.Asset,[int]$snapshot.Revision,$true))
}
$lease=[IO.File]::Open((Join-Path $root '.write.lock'),[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
 $catalog=Read-Catalog;$keep=Verify-Current $catalog
 $catalog.Items.Clear();foreach($entry in $keep){$catalog.Items.Add($entry)};$catalog.Revision++
 $text=$json.GetMethod('Write',$flags).MakeGenericMethod($catalog.GetType()).Invoke($null,[object[]]@($catalog.PSObject.BaseObject))
 $storeType.GetMethod('Atomic',$flags).Invoke($null,[object[]]@([string](Join-Path $root 'catalog.json'),[string]$text))
 $keepDirs=@($keep|ForEach-Object {[IO.Path]::GetDirectoryName($storeType.GetMethod('InRoot').Invoke($store,[object[]]@($_.Asset)))})
 foreach($idDir in Get-ChildItem -LiteralPath $templateRoot -Directory){
  foreach($revisionDir in Get-ChildItem -LiteralPath $idDir.FullName -Directory){
   $target=[IO.Path]::GetFullPath($revisionDir.FullName)
   if(-not $target.StartsWith($templateRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe revision directory'}
   if($target -notin $keepDirs){Remove-Item -LiteralPath $target -Recurse -Force}
  }
  if(@(Get-ChildItem -LiteralPath $idDir.FullName -Force).Count -eq 0){Remove-Item -LiteralPath $idDir.FullName -Force}
 }
 if(Test-Path -LiteralPath $maintenance){Remove-Item -LiteralPath $maintenance -Recurse -Force}
 $final=Read-Catalog;$null=Verify-Current $final
 if($final.Items.Count -ne 24 -or @(Get-ChildItem -LiteralPath $templateRoot -Directory).Count -ne 24){throw 'Compaction count mismatch'}
 $afterBytes=(Get-ChildItem -LiteralPath $templateRoot -File -Recurse|Measure-Object Length -Sum).Sum
 $afterAnnotationHash=(Get-ChildItem -LiteralPath (Join-Path $root 'annotations') -File -Recurse|ForEach-Object {$_.FullName+':'+(Get-FileHash -LiteralPath $_.FullName).Hash}) -join "`n"
 if($afterAnnotationHash -ne $annotationHash){throw 'Annotations changed unexpectedly'}
 $report=@{status='PASS';library=$root;beforeRevision=$before.Revision;afterRevision=$final.Revision;beforeRecords=$before.Items.Count;afterRecords=$final.Items.Count;active=24;beforeBytes=$beforeBytes;afterBytes=$afterBytes;reclaimedBytes=$beforeBytes-$afterBytes;recoveryCopiesKept=$false;annotationsUnchanged=$true;kept=@($final.Items|Select-Object Id,Code,Revision,Family,AssetHash,SpecHash,PreviewHash)}
 $report|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $audit 'result.json') -Encoding UTF8
 [pscustomobject]$report|Select-Object status,beforeRecords,afterRecords,afterRevision,reclaimedBytes|ConvertTo-Json
} finally {$lease.Dispose()}
