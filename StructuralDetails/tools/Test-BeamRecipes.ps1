param([Parameter(Mandatory=$true)][string]$BeamModels)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$runId='structural-beams-'+[guid]::NewGuid().ToString('N');$run=Join-Path $workspace ('.tools/test-runs/'+$runId)
New-Item -ItemType Directory -Path $run|Out-Null
@{runId=$runId;component='StructuralDetails';commit=(git -C $workspace rev-parse HEAD);purpose='Synthetic regressions plus registered beam fixture assets'}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8
& (Join-Path $workspace 'StructuralDetails/tests/bin/Release/net48/StructuralDetails.UiTests.exe') $run
if($LASTEXITCODE -ne 0){throw 'Protocol/UI failed'}
$models=Get-Content -LiteralPath $BeamModels -Raw -Encoding UTF8|ConvertFrom-Json
$assetRoot=Join-Path $run 'beam-assets';New-Item -ItemType Directory -Path $assetRoot|Out-Null
foreach($m in $models){if($m.AssetHash -notmatch '^[a-fA-F0-9]{64}$'){throw 'Invalid asset hash'};$copy=Join-Path $assetRoot ($m.AssetHash+'.dwg');if(-not(Test-Path -LiteralPath $copy)){Copy-Item -LiteralPath $m.Asset -Destination $copy};$m.Asset=$copy}
ConvertTo-Json -InputObject @($models) -Depth 60|Set-Content -LiteralPath (Join-Path $run 'beam-models.json') -Encoding UTF8
foreach($name in @('StructuralDetails.dll','StructuralDetails.NativeTests.dll')){Copy-Item -LiteralPath (Join-Path $workspace ('StructuralDetails/tests/bin/Release/net48/'+$name)) -Destination $run}
Copy-Item -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/src/CAD.Bridge.AutoCAD/bin/Release/net48/CAD.Contracts.dll') -Destination $run
Copy-Item -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/content/launch/blank-mm.dwg') -Destination (Join-Path $run 'blank.dwg')
@('_NETLOAD',('"'+(Join-Path $run 'StructuralDetails.dll')+'"'),'_NETLOAD',('"'+(Join-Path $run 'StructuralDetails.NativeTests.dll')+'"'),'SDKDIAMETERTEST','SDKBEAMTEST','_QUIT','_Y')|Set-Content -LiteralPath (Join-Path $run 'test.scr') -Encoding ASCII
$old=$env:SDK_TEST_ROOT;$process=$null
try{
 $env:SDK_TEST_ROOT=$run
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+(Join-Path $run 'blank.dwg')+'" /s "'+(Join-Path $run 'test.scr')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log')
 if(-not $process.WaitForExit(55000)){throw 'Structural native timeout'}
 foreach($file in @('beam-producer-result.txt','diameter-result.txt','ui-result.txt')){$text=Get-Content -LiteralPath (Join-Path $run $file) -Raw;if($text -match 'FAIL' -or $text -notmatch 'PASS'){throw ($file+': '+$text)}}
 $run
 Get-Content -LiteralPath (Join-Path $run 'beam-producer-result.txt')
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:SDK_TEST_ROOT=$old}
