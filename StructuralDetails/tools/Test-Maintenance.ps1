param([Parameter(Mandatory=$true)][string]$TemplateFile,[Parameter(Mandatory=$true)][string]$LibraryRoot,[string]$RunId=('structural-curate-'+(Get-Date -Format 'yyyyMMdd-HHmmss')),[ValidateSet('SDKCURATE','SDKVERIFYACTIVE')][string]$Command='SDKCURATE')
$ErrorActionPreference='Stop'
if($RunId -notmatch '^structural-[a-zA-Z0-9-]+$'){throw 'Invalid owned run id'}
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'));$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
if(Test-Path -LiteralPath $run){throw 'Run exists; choose a fresh ID'}
New-Item -ItemType Directory -Path $run|Out-Null
@{component='StructuralDetails';runId=$RunId;purpose='read-only source capture and prototype calibration'}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8
$stream=[IO.File]::Open($TemplateFile,'Open','Read',([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete));try{$copy=[IO.File]::Create((Join-Path $run 'source.dwg'));try{$stream.CopyTo($copy)}finally{$copy.Dispose()}}finally{$stream.Dispose()}
foreach($name in @('StructuralDetails.dll','StructuralDetails.NativeTests.dll')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('../tests/bin/Release/net48/'+$name)) -Destination $run}
Copy-Item -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/src/CAD.Bridge.AutoCAD/bin/Release/net48/CAD.Contracts.dll') -Destination $run
@('_NETLOAD',('"'+(Join-Path $run 'StructuralDetails.dll')+'"'),'_NETLOAD',('"'+(Join-Path $run 'StructuralDetails.NativeTests.dll')+'"'),$Command,'_QUIT','_Y')|Set-Content -LiteralPath (Join-Path $run 'test.scr') -Encoding Default
$beforeRoot=$env:SDK_TEST_ROOT;$beforeLibrary=$env:SDK_CURATE_ROOT;$process=$null
try{
 $env:SDK_TEST_ROOT=$run;$env:SDK_CURATE_ROOT=$LibraryRoot
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+(Join-Path $run 'source.dwg')+'" /s "'+(Join-Path $run 'test.scr')+'" /isolate StructuralCurate "'+(Join-Path $run 'profile')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
 $timer=[Diagnostics.Stopwatch]::StartNew();while(-not $process.WaitForExit(500)){if($timer.Elapsed.TotalSeconds -gt 600){throw 'Native calibration timeout'}}
 $resultFile=if($Command -eq 'SDKCURATE'){'maintenance-result.txt'}else{'native-result.txt'};$result=Get-Content -LiteralPath (Join-Path $run $resultFile) -Raw -Encoding UTF8;Write-Output $result;if($result -match 'FAIL'){throw 'Prototype calibration failed'}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:SDK_TEST_ROOT=$beforeRoot;$env:SDK_CURATE_ROOT=$beforeLibrary}
