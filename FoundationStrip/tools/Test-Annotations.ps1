param([string]$RunId='foundation-20261203-release17',[ValidateSet('FSMNOTEQUICKTEST','FSMPUBLISHNOTES')][string]$Command='FSMNOTEQUICKTEST',[string]$PublishRoot='')
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'));$workspace=Split-Path -Parent $project;$manager=[IO.Path]::GetFullPath((Join-Path $workspace '../AI-CAD-MCP'))
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid owned run id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId);$marker=Get-Content -LiteralPath (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json
if($marker.component -ne 'FoundationStrip' -or -not(Test-Path -LiteralPath (Join-Path $run 'annotation-source.dwg'))){throw 'Missing owned annotation fixture'}
if($Command -eq 'FSMPUBLISHNOTES' -and -not $PublishRoot){throw 'Explicit independent warehouse path required'}
$runtime=Join-Path $run 'runtime';New-Item -ItemType Directory -Path $runtime -Force|Out-Null
Copy-Item -LiteralPath (Join-Path $project 'src/bin/Release/net48/FoundationStrip.dll'),(Join-Path $project 'tests/AutoCAD/bin/Release/net48/FoundationStrip.AutoCADTests.dll') -Destination $runtime -Force
foreach($name in @('CAD.Contracts.dll','Newtonsoft.Json.dll','CAD.Geometry.dll')){Copy-Item -LiteralPath (Join-Path $manager ('src/CAD.Bridge.AutoCAD/bin/Release/net48/'+$name)) -Destination $runtime -Force}
Copy-Item -LiteralPath (Join-Path $manager 'src/Library.Reader/bin/Release/netstandard2.0/Rainmaker.Library.Reader.dll') -Destination $runtime -Force
$blank=Join-Path $run 'annotation-blank.dwg';Copy-Item -LiteralPath (Join-Path $manager 'content/launch/blank-mm.dwg') -Destination $blank -Force
$script=Join-Path $run 'annotations.scr';@('_NETLOAD',('"'+(Join-Path $runtime 'FoundationStrip.dll')+'"'),'_NETLOAD',('"'+(Join-Path $runtime 'FoundationStrip.AutoCADTests.dll')+'"'),$Command,'_QUIT','_N')|Set-Content -LiteralPath $script -Encoding Default
$oldRoot=$env:FSM_TEST_ROOT;$oldApp=$env:FSM_APP_ROOT;$oldDestination=$env:FSM_NOTE_PUBLISH_ROOT;$oldAllowed=$env:FSM_NOTE_PUBLISH_ALLOWED;$process=$null
try{
 $env:FSM_TEST_ROOT=$run;$env:FSM_APP_ROOT=$manager;$env:FSM_NOTE_PUBLISH_ROOT=$PublishRoot;$env:FSM_NOTE_PUBLISH_ALLOWED=if($Command -eq 'FSMPUBLISHNOTES'){'1'}else{'0'}
 $start=New-Object Diagnostics.ProcessStartInfo;$start.FileName=Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe';$start.Arguments='/i "'+$blank+'" /s "'+$script+'" /isolate FoundationAnnotations "'+(Join-Path $run 'annotation-profile')+'"';$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
 $process=[Diagnostics.Process]::Start($start);$stdout=$process.StandardOutput.ReadToEndAsync();$stderr=$process.StandardError.ReadToEndAsync();if(-not $process.WaitForExit(60000)){throw 'Annotation native test timed out'}
 [IO.File]::WriteAllText((Join-Path $run ('annotations-'+$Command+'.log')),($stdout.Result+$stderr.Result).Replace([string][char]0,''))
 $file=Join-Path $run $(if($Command -eq 'FSMPUBLISHNOTES'){'annotation-publish-result.txt'}else{'annotation-quick-result.txt'});$result=Get-Content -LiteralPath $file -Raw -Encoding UTF8;Write-Output $result;if($result -match 'FAIL' -or $result -notmatch 'PASS'){throw 'Annotation native check failed'}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:FSM_TEST_ROOT=$oldRoot;$env:FSM_APP_ROOT=$oldApp;$env:FSM_NOTE_PUBLISH_ROOT=$oldDestination;$env:FSM_NOTE_PUBLISH_ALLOWED=$oldAllowed}
