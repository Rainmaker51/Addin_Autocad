param([string]$BeamModels,[string]$AssemblySpec,[string]$LayoutPlan,[string]$ExistingJobs, [string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'),
      [string]$AutoCadDir=(Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021'))
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$workspace=Split-Path -Parent $root
$runId='beamslab-native-'+[guid]::NewGuid().ToString('N')
$run=Join-Path $workspace ('.tools/test-runs/'+$runId)
New-Item -ItemType Directory -Path $run | Out-Null
@{runId=$runId;component='BeamSlab';utc=[DateTime]::UtcNow.ToString('o');commit=(git -C $workspace rev-parse HEAD);purpose='Synthetic DWG plan fixture'} |
  ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8
$runtime=Join-Path $root 'tests/bin/Release/net48'
foreach($file in @('BeamSlab.dll','BeamSlab.Tests.exe','CAD.Contracts.dll','Newtonsoft.Json.dll','Rainmaker.Library.Reader.dll')){
  Copy-Item -LiteralPath (Join-Path $runtime $file) -Destination $run
}
Copy-Item -LiteralPath (Join-Path $ManagerRepo 'content/launch/blank-mm.dwg') -Destination (Join-Path $run 'fixture.dwg')
Move-Item -LiteralPath (Join-Path $run 'BeamSlab.Tests.exe') -Destination (Join-Path $run 'BeamSlab.Tests.dll')
@('_NETLOAD',('"'+(Join-Path $run 'BeamSlab.dll')+'"'),'_NETLOAD',('"'+(Join-Path $run 'BeamSlab.Tests.dll')+'"'),'BSTESTNATIVE','_QUIT','_Y') |
  Set-Content -LiteralPath (Join-Path $run 'test.scr') -Encoding Ascii
if($BeamModels){
 $models=Get-Content -LiteralPath $BeamModels -Raw -Encoding UTF8|ConvertFrom-Json
 $assetRoot=Join-Path $run 'beam-assets';New-Item -ItemType Directory -Path $assetRoot|Out-Null
 foreach($model in $models){$copy=Join-Path $assetRoot ($model.AssetHash+'.dwg');if(-not(Test-Path -LiteralPath $copy)){Copy-Item -LiteralPath $model.Asset -Destination $copy};$model.Asset=$copy}
 ConvertTo-Json -InputObject @($models) -Depth 60|Set-Content -LiteralPath (Join-Path $run 'beam-models.json') -Encoding UTF8
}
$original=$env:BEAMSLAB_TEST_ROOT
if($LayoutPlan){Copy-Item -LiteralPath $LayoutPlan -Destination (Join-Path $run 'layout-live-input.json')}
if($ExistingJobs){
 $sourceJobs=Get-Content -LiteralPath $ExistingJobs -Raw -Encoding UTF8|ConvertFrom-Json
 $jobs=@($sourceJobs|Select-Object -First 2)
 $assets=Join-Path $run 'source-job-assets';New-Item -ItemType Directory -Path $assets|Out-Null
 foreach($job in $jobs){$copy=Join-Path $assets ($job.AssetHash+'.dwg');if(-not(Test-Path -LiteralPath $copy)){Copy-Item -LiteralPath $job.Asset -Destination $copy};$job.Asset=$copy}
 ConvertTo-Json -InputObject $jobs -Depth 90|Set-Content -LiteralPath (Join-Path $run 'source-jobs.json') -Encoding UTF8
}
if($AssemblySpec){
 $spec=Get-Content -LiteralPath $AssemblySpec -Raw -Encoding UTF8|ConvertFrom-Json
 $asset=Join-Path $run 'assembly-source.dwg';Copy-Item -LiteralPath ([IO.Path]::ChangeExtension($AssemblySpec,'.dwg')) -Destination $asset
 @{Template=$spec;Asset=$asset;AssetHash=(Get-FileHash -LiteralPath $asset).Hash.ToLowerInvariant()}|ConvertTo-Json -Depth 70|Set-Content -LiteralPath (Join-Path $run 'assembly-model.json') -Encoding UTF8
}
$process=$null
try {
  $env:BEAMSLAB_TEST_ROOT=$run
  $arguments='/i "'+(Join-Path $run 'fixture.dwg')+'" /s "'+(Join-Path $run 'test.scr')+'"'
  $process=Start-Process -FilePath (Join-Path $AutoCadDir 'accoreconsole.exe') -ArgumentList $arguments -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
  if (-not $process.WaitForExit(55000)) { throw 'AutoCAD Core Console timed out' }
  $report=Join-Path $run 'native-result.txt'
  if (-not (Test-Path -LiteralPath $report)) {
    $log=(Get-Content -LiteralPath (Join-Path $run 'core.log') -Raw).Replace([string][char]0,'')
    throw "No native test report in $run. $log"
  }
  $result=Get-Content -LiteralPath $report -Raw
  $run
  $result
  if ($result -notlike 'PASS*') { throw 'Native tests failed' }
}
finally {
  if ($process -and -not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
  if ($process) { $process.Dispose() }
  $env:BEAMSLAB_TEST_ROOT=$original
}
