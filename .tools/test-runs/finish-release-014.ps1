$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$warehouse=(Get-Content (Join-Path $workspace '../AI-CAD-MCP/warehouse.local.json') -Raw|ConvertFrom-Json).path
$dev=Join-Path $warehouse 'Tools/dotnet/_Development'
$catalog=Join-Path $warehouse 'Tools/catalog.json';$catalogHash=(Get-FileHash -LiteralPath $catalog).Hash
$runs=@(
 @{component='FoundationStrip';run='foundation-release-014-20261202';build='versions/0.14.0/build-adcbdc4ed0db';note="FoundationStrip 0.14.0 candidate: versions/0.14.0/build-adcbdc4ed0db/package/FoundationStrip.dll. Use with StructuralDetails 0.2.0/build-e6d36729a8e0; update both existing Manager entries and restart AutoCAD. Not activated automatically.`r`n`r`nGrouped Merge / Split menu with separate brick-side flip; center grip; shared plan geometry block and synchronized normal COPYs; 6 canonical MC details (flat/sloped, center/edge/corner); beam bedding junction fix. Table export defaults off under Display. 186 domain checks, 38 native workflows and WPF passed. Schema9 reads1-8; old versions cannot read newly saved schema9. See sealed RELEASE-0.14.0.md and validation. Manager GUI and second machine not verified."},
 @{component='StructuralDetails';run='structural-release-014-20261202';build='versions/0.2.0/build-e6d36729a8e0';note="StructuralDetails 0.2.0 candidate: versions/0.2.0/build-e6d36729a8e0/package/StructuralDetails.dll. Use with FoundationStrip 0.14.0/build-adcbdc4ed0db. Not activated automatically.`r`n`r`nWarehouse r360: 22 active originals, including MC CTKC-0093 through CTKC-0098, 76 retired IDs/history retained. Six calibrated MC originals from the approved DWG; independent B/L/H and column dimensions, original ATT/FIELDs, mesh quantity, hatches and flat variant verified. 28 protocol/WPF checks; legacy16 and MC6 generated/reopened separately; mixed15 inserted into one DWG by FoundationStrip. Source archive CAD/Originals/Chi tiet Mong Don-E2DDC1DFC7FA.dwg. See manifest and evidence."}
)
$processes=@(Get-CimInstance Win32_Process|Where-Object {$_.Name -in @('accoreconsole.exe','FoundationStrip.UiTests.exe','StructuralDetails.UiTests.exe','DomainTests.exe')})
if($processes.Count){throw 'A test process is still running; do not clean'}
$loaderText=New-Object Text.StringBuilder
foreach($key in Get-ChildItem 'HKCU:/Software/Autodesk/AutoCAD' -Recurse -ErrorAction SilentlyContinue){$value=Get-ItemProperty -LiteralPath $key.PSPath -Name LOADER -ErrorAction SilentlyContinue;if($value){[void]$loaderText.AppendLine([string]$value.LOADER)}}
foreach($job in $runs){
 $run=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot $job.run));$prefix=[IO.Path]::GetFullPath($PSScriptRoot)+[IO.Path]::DirectorySeparatorChar
 if(-not $run.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Target outside owned test root'}
 if((Get-Content (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json).component -ne $job.component){throw 'Ownership mismatch'}
 if(@(Get-Item -LiteralPath $run;Get-ChildItem -LiteralPath $run -Recurse -Force|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint})|Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}){throw 'Reparse point in cleanup target'}
 $build=Join-Path (Join-Path $dev $job.component) $job.build
 $manifest=Get-Content (Join-Path $build 'manifest.json') -Raw|ConvertFrom-Json
 foreach($f in $manifest.files){if((Get-FileHash -LiteralPath (Join-Path $build ('package/'+$f.name))).Hash.ToLowerInvariant() -ne $f.sha256){throw 'Package hash mismatch'}}
 if((Get-FileHash -LiteralPath (Join-Path $build 'source.patch')).Hash.ToLowerInvariant() -ne $manifest.source.patchSha256){throw 'Source patch mismatch'}
 foreach($f in $manifest.source.files){if((Get-FileHash -LiteralPath (Join-Path $workspace $f.path)).Hash.ToLowerInvariant() -ne $f.sha256){throw ('Source changed after seal: '+$f.path)}}
 $proof=Get-Content (Join-Path $build 'evidence-hashes.json') -Raw|ConvertFrom-Json
 foreach($f in $proof){if((Get-FileHash -LiteralPath (Join-Path $build ('validation/'+$f.path))).Hash.ToLowerInvariant() -ne $f.sha256){throw 'Evidence mismatch'}}
 if((Get-Content -LiteralPath $catalog -Raw).Contains($run) -or $loaderText.ToString().Contains($run)){throw 'A configured loader/catalog points into the test run'}
 foreach($config in Get-ChildItem (Join-Path $workspace '../AI-CAD-MCP') -Filter '*.json' -File -Force){if([IO.File]::ReadAllText($config.FullName).Contains($run)){throw 'Host configuration points into test run'}}
 $stats=Get-ChildItem -LiteralPath $run -Recurse -File|Measure-Object Length -Sum
 $recordDir=Join-Path (Join-Path $dev $job.component) ('cleanup-records/'+$job.run);New-Item -ItemType Directory -Path $recordDir -Force|Out-Null
 $record=@{component=$job.component;run=$run;build=$build;beforeBytes=$stats.Sum;beforeFiles=$stats.Count;afterBytes=$stats.Sum;state='verified-before-cleanup';catalogSha256=$catalogHash;manifestSha256=(Get-FileHash (Join-Path $build 'manifest.json')).Hash;evidenceIndexSha256=(Get-FileHash (Join-Path $build 'evidence-hashes.json')).Hash;loaderCheck='No matching test-run path';sourcePatch='Reconstruction checked by Deliver, current source hashes checked';utc=[DateTime]::UtcNow.ToString('o')}
 $recordPath=Join-Path $recordDir 'cleanup.json';$record|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $recordPath -Encoding UTF8
 $readme=Join-Path (Join-Path $dev $job.component) 'README.md';$prior=Get-Content -LiteralPath $readme -Raw -Encoding UTF8
 [IO.File]::WriteAllText($readme,('# '+$job.component+' current candidate'+"`r`n`r`n"+$job.note+"`r`n`r`n---`r`n`r`n"+$prior),(New-Object Text.UTF8Encoding($false)))
 Remove-Item -LiteralPath $run -Recurse -Force
 if(Test-Path -LiteralPath $run){throw 'Cleanup incomplete'}
 if((Get-FileHash -LiteralPath $catalog).Hash -ne $catalogHash){throw 'Manager catalog changed during cleanup'}
 foreach($f in $manifest.files){if((Get-FileHash -LiteralPath (Join-Path $build ('package/'+$f.name))).Hash.ToLowerInvariant() -ne $f.sha256){throw 'Sealed package changed during cleanup'}}
 $record.afterBytes=0;$record.state='cleaned';$record|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $recordPath -Encoding UTF8
 Write-Output ($job.component+': verified '+$proof.Count+' evidence files, reclaimed '+[Math]::Round($stats.Sum/1MB,2)+' MB; record '+$recordPath)
}
