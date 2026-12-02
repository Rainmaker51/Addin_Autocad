param([string]$RunId='foundation-recovery-20261202')
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'));$workspace=Split-Path -Parent $project;$manager=[IO.Path]::GetFullPath((Join-Path $workspace '../AI-CAD-MCP'))
if($RunId -notmatch '^foundation-recovery-[a-zA-Z0-9-]+$'){throw 'Invalid owned survey ID'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId);$marker=Get-Content (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json;if($marker.component -ne 'FoundationStrip'){throw 'Wrong ownership'}
$runtime=Join-Path $run 'runtime';New-Item -ItemType Directory -Path $runtime -Force|Out-Null
Copy-Item -LiteralPath (Join-Path $project 'src/bin/Release/net48/FoundationStrip.dll'),(Join-Path $project 'tests/AutoCAD/bin/Release/net48/FoundationStrip.AutoCADTests.dll') -Destination $runtime -Force
foreach($name in @('CAD.Contracts.dll','Newtonsoft.Json.dll','CAD.Geometry.dll')){Copy-Item -LiteralPath (Join-Path $manager ('src/CAD.Bridge.AutoCAD/bin/Release/net48/'+$name)) -Destination $runtime -Force}
Copy-Item -LiteralPath (Join-Path $manager 'src/Library.Reader/bin/Release/netstandard2.0/Rainmaker.Library.Reader.dll') -Destination $runtime -Force
Copy-Item -LiteralPath (Join-Path $manager 'content/launch/blank-mm.dwg') -Destination (Join-Path $run 'blank.dwg') -Force
@('_NETLOAD',('"'+(Join-Path $runtime 'FoundationStrip.dll')+'"'),'_NETLOAD',('"'+(Join-Path $runtime 'FoundationStrip.AutoCADTests.dll')+'"'),'FSMSURVEYRECOVERY','_QUIT','_Y')|Set-Content (Join-Path $run 'survey.scr') -Encoding Default
$prior=$env:FSM_RECOVERY_ROOT;$p=$null
try{
 $env:FSM_RECOVERY_ROOT=$run
 $p=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+(Join-Path $run 'blank.dwg')+'" /s "'+(Join-Path $run 'survey.scr')+'" /isolate FoundationRecovery "'+(Join-Path $run 'profile')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'survey-core.log') -RedirectStandardError (Join-Path $run 'survey-core.err')
 if(-not $p.WaitForExit(120000)){throw 'Read-only survey timed out'}
 Get-Content (Join-Path $run 'survey.json') -Raw -Encoding UTF8
}finally{if($p -and -not $p.HasExited){$p.Kill();$p.WaitForExit()};if($p){$p.Dispose()};$env:FSM_RECOVERY_ROOT=$prior}
