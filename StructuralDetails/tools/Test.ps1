param([Parameter(Mandatory=$true)][string]$TemplateFile,[string]$RunId=('structural-'+(Get-Date -Format 'yyyyMMdd-HHmmss')))
$ErrorActionPreference='Stop'
if($RunId -notmatch '^structural-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'));$project=Join-Path $workspace 'StructuralDetails';$manager=Join-Path $workspace '../AI-CAD-MCP'
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
if(Test-Path -LiteralPath $run){throw 'Run already exists'}
New-Item -ItemType Directory -Path $run|Out-Null
@{component='StructuralDetails';runId=$RunId;purpose='native capture/stretch/publish plus protocol/UI'}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8
$source=[IO.File]::Open($TemplateFile,'Open','Read',([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
try{$dest=[IO.File]::Create((Join-Path $run 'source.dwg'));try{$source.CopyTo($dest)}finally{$dest.Dispose()}}finally{$source.Dispose()}
& (Join-Path $project 'tests/bin/Release/net48/StructuralDetails.UiTests.exe') $run|Tee-Object -FilePath (Join-Path $run 'ui-console.txt')
if($LASTEXITCODE -ne 0){throw 'UI/protocol failed'}
foreach($name in @('StructuralDetails.dll','StructuralDetails.NativeTests.dll')){Copy-Item -LiteralPath (Join-Path $project ('tests/bin/Release/net48/'+$name)) -Destination $run}
Copy-Item -LiteralPath (Join-Path $manager 'src/CAD.Bridge.AutoCAD/bin/Release/net48/CAD.Contracts.dll') -Destination $run
$script=Join-Path $run 'test.scr'
@('_NETLOAD',('"'+(Join-Path $run 'StructuralDetails.dll')+'"'),'_NETLOAD',('"'+(Join-Path $run 'StructuralDetails.NativeTests.dll')+'"'),'SDKTEST','_QUIT','_Y')|Set-Content -LiteralPath $script -Encoding Default
$oldRoot=$env:SDK_TEST_ROOT;$process=$null
try{
 $env:SDK_TEST_ROOT=$run
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+(Join-Path $run 'source.dwg')+'" /s "'+$script+'" /isolate StructuralDetailsTest "'+(Join-Path $run 'profile')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
 if(-not $process.WaitForExit(300000)){throw 'Native timeout'}
 $result=Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw -Encoding UTF8;Write-Output $result;if($result -match 'FAIL'){throw 'Native failed'}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:SDK_TEST_ROOT=$oldRoot}
