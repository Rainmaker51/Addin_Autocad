param([Parameter(Mandatory=$true)][string]$StructuralBuild,[Parameter(Mandatory=$true)][string]$FoundationBuild,[Parameter(Mandatory=$true)][string[]]$RunIds)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'));$testRoot=Join-Path $workspace '.tools/test-runs'
$manager=[IO.Path]::GetFullPath((Join-Path $workspace '../AI-CAD-MCP'));$warehouse=(Get-Content -LiteralPath (Join-Path $manager 'warehouse.local.json') -Raw|ConvertFrom-Json).path
$builds=@($StructuralBuild,$FoundationBuild)
foreach($build in $builds){$manifest=Get-Content -LiteralPath (Join-Path $build 'manifest.json') -Raw -Encoding UTF8|ConvertFrom-Json;foreach($f in $manifest.files){if((Get-FileHash -LiteralPath (Join-Path $build ('package/'+$f.name))).Hash.ToLowerInvariant() -ne $f.sha256){throw 'Package verification failed'}};if((Get-FileHash -LiteralPath (Join-Path $build 'source.patch')).Hash.ToLowerInvariant() -ne $manifest.source.patchSha256){throw 'Source patch verification failed'}}
$catalog=Get-Content -LiteralPath (Join-Path $warehouse 'Tools/catalog.json') -Raw -Encoding UTF8
$processes=@(Get-CimInstance Win32_Process|Where-Object {$_.ProcessId -ne $PID -and $_.Name -in @('accoreconsole.exe','FoundationStrip.UiTests.exe','StructuralDetails.UiTests.exe')})
$targets=@()
foreach($id in $RunIds){
 if($id -notmatch '^(foundation|structural)-[a-zA-Z0-9-]+$'){throw 'Invalid owned run ID'}
 $path=[IO.Path]::GetFullPath((Join-Path $testRoot $id));if(-not $path.StartsWith($testRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Cleanup target outside test root'}
 if(-not(Test-Path -LiteralPath $path)){continue}
 $owner=Get-Content -LiteralPath (Join-Path $path 'test-run.json') -Raw|ConvertFrom-Json;$expected=if($id.StartsWith('foundation-')){'FoundationStrip'}else{'StructuralDetails'};if($owner.component -ne $expected){throw ('Ownership mismatch: '+$id)}
 if((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Reparse root refused'}
 if($processes|Where-Object {$_.CommandLine -and $_.CommandLine.IndexOf($path,[StringComparison]::OrdinalIgnoreCase) -ge 0}){throw ('Owned process still active: '+$id)}
 if($catalog.IndexOf($path,[StringComparison]::OrdinalIgnoreCase) -ge 0 -or $catalog.IndexOf($path.Replace('\','\\'),[StringComparison]::OrdinalIgnoreCase) -ge 0){throw 'Manager references cleanup target'}
 $children=@(Get-ChildItem -LiteralPath $path -Recurse -Force);if($children|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}){throw ('Reparse descendant refused: '+$id)}
 $files=@($children|Where-Object {-not $_.PSIsContainer});$targets+=@{path=$path;runId=$id;component=$expected;bytes=($files|Measure-Object Length -Sum).Sum;files=$files.Count}
}
$record=Join-Path $warehouse ('Tools/dotnet/_Development/StructuralDetails/cleanup-records/final-'+(Get-Date -Format 'yyyyMMdd-HHmmss'));New-Item -ItemType Directory -Path $record|Out-Null
$evidence=@(foreach($build in $builds){Get-ChildItem -LiteralPath $build -Recurse -File|ForEach-Object {@{path=$_.FullName;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}}})
@{createdUtc=[DateTime]::UtcNow.ToString('o');targets=$targets;builds=$builds;evidence=$evidence;managerCatalogSha256=(Get-FileHash -LiteralPath (Join-Path $warehouse 'Tools/catalog.json')).Hash}|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $record 'before.json') -Encoding UTF8
foreach($target in $targets){Remove-Item -LiteralPath $target.path -Recurse -Force;if(Test-Path -LiteralPath $target.path){throw 'Cleanup incomplete'}}
$bytes=($targets|ForEach-Object {$_.bytes}|Measure-Object -Sum).Sum
@{removedBytes=$bytes;removedMiB=[Math]::Round($bytes/1MB,2);remainingTargetBytes=0;removedRuns=$targets.Count;record=$record}|ConvertTo-Json|Tee-Object -FilePath (Join-Path $record 'after.json')
