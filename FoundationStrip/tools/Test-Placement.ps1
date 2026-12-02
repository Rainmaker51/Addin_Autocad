param([string]$RunId='foundation-place-20261202-01')
$ErrorActionPreference='Stop'
if($RunId -notmatch '^foundation-place-[a-zA-Z0-9-]+$'){throw 'Invalid run ID'}
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'));$workspace=Split-Path -Parent $project;$manager=[IO.Path]::GetFullPath((Join-Path $workspace '../AI-CAD-MCP'))
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId);New-Item -ItemType Directory -Path $run -Force|Out-Null
@{component='FoundationStrip';runId=$RunId;purpose='Placement regression on synthetic large-coordinate plan';createdUtc=[DateTime]::UtcNow.ToString('o')}|ConvertTo-Json|Set-Content (Join-Path $run 'test-run.json') -Encoding UTF8
foreach($file in @('FoundationStrip.dll')){Copy-Item -LiteralPath (Join-Path $project ('src/bin/Release/net48/'+$file)) -Destination $run -Force}
Copy-Item -LiteralPath (Join-Path $project 'tests/AutoCAD/bin/Release/net48/FoundationStrip.AutoCADTests.dll') -Destination $run -Force
foreach($file in @('CAD.Contracts.dll','Newtonsoft.Json.dll','CAD.Geometry.dll')){Copy-Item -LiteralPath (Join-Path $manager ('src/CAD.Bridge.AutoCAD/bin/Release/net48/'+$file)) -Destination $run -Force}
Copy-Item -LiteralPath (Join-Path $manager 'src/Library.Reader/bin/Release/netstandard2.0/Rainmaker.Library.Reader.dll') -Destination $run -Force
Copy-Item -LiteralPath (Join-Path $manager 'content/launch/blank-mm.dwg') -Destination (Join-Path $run 'seed.dwg') -Force
@('_NETLOAD',('"'+(Join-Path $run 'FoundationStrip.dll')+'"'),'_NETLOAD',('"'+(Join-Path $run 'FoundationStrip.AutoCADTests.dll')+'"'),'FSMPLACETEST','_QUIT','_Y')|Set-Content (Join-Path $run 'test.scr') -Encoding Default
$oldRoot=$env:FSM_TEST_ROOT;$oldApp=$env:FSM_APP_ROOT;$p=$null
try{
 $env:FSM_TEST_ROOT=$run;$env:FSM_APP_ROOT=$manager
 $p=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+(Join-Path $run 'seed.dwg')+'" /s "'+(Join-Path $run 'test.scr')+'" /isolate FoundationPlacement "'+(Join-Path $run 'profile')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
 if(-not $p.WaitForExit(120000)){throw 'Owned Core timed out'}
 $result=Get-Content (Join-Path $run 'placement-result.txt') -Raw;Write-Output $result;if($result -notmatch '^PASS'){throw 'Placement failed'}
}finally{if($p -and -not $p.HasExited){$p.Kill();$p.WaitForExit()};if($p){$p.Dispose()};$env:FSM_TEST_ROOT=$oldRoot;$env:FSM_APP_ROOT=$oldApp}
