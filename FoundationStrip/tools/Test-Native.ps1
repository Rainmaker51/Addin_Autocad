param([string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'),[string]$RunId='foundation-20261129-01')
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$workspace=[IO.Path]::GetFullPath((Join-Path $project '..'))
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
New-Item -ItemType Directory -Path $run -Force|Out-Null
if(-not(Test-Path -LiteralPath (Join-Path $run 'test-run.json'))){@{component='FoundationStrip';runId=$RunId;createdUtc=[DateTime]::UtcNow.ToString('o')}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8}
$runtime=Join-Path $run 'runtime';New-Item -ItemType Directory -Path $runtime -Force|Out-Null
Copy-Item -LiteralPath (Join-Path $project 'src/bin/Release/net48/FoundationStrip.dll') -Destination $runtime
Copy-Item -LiteralPath (Join-Path $project 'tests/AutoCAD/bin/Release/net48/FoundationStrip.AutoCADTests.dll') -Destination $runtime
foreach($name in @('CAD.Contracts.dll','Newtonsoft.Json.dll','CAD.Geometry.dll')){Copy-Item -LiteralPath (Join-Path $ManagerRepo ('src/CAD.Bridge.AutoCAD/bin/Release/net48/'+$name)) -Destination $runtime}
Copy-Item -LiteralPath (Join-Path $ManagerRepo 'src/Library.Reader/bin/Release/netstandard2.0/Rainmaker.Library.Reader.dll') -Destination $runtime
$seed=Join-Path $run 'seed.dwg';Copy-Item -LiteralPath (Join-Path $ManagerRepo 'content/launch/blank-mm.dwg') -Destination $seed
$script=Join-Path $run 'test.scr'
$commands=@('_NETLOAD',('"'+(Join-Path $runtime 'FoundationStrip.dll')+'"'),'_NETLOAD',('"'+(Join-Path $runtime 'FoundationStrip.AutoCADTests.dll')+'"'),'FSMTEST','_QUIT','_Y')
[IO.File]::WriteAllText($script,($commands -join "`r`n")+"`r`n")
$oldRoot=$env:FSM_TEST_ROOT;$oldApp=$env:FSM_APP_ROOT
$process=$null
try{
 $result=Join-Path $run 'native-result.txt'
 if(Test-Path -LiteralPath $result){Remove-Item -LiteralPath $result -Force}
 $env:FSM_TEST_ROOT=$run;$env:FSM_APP_ROOT=[IO.Path]::GetFullPath($ManagerRepo)
 $start=New-Object Diagnostics.ProcessStartInfo
 $start.FileName=Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe'
 $start.Arguments='/i "'+$seed+'" /s "'+$script+'" /isolate FoundationStrip "'+(Join-Path $run 'profile')+'"'
 $start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true
 $process=[Diagnostics.Process]::Start($start)
 $stdout=$process.StandardOutput.ReadToEndAsync();$stderr=$process.StandardError.ReadToEndAsync()
 if(-not $process.WaitForExit(120000)){throw 'Core Console timed out'}
 [IO.File]::WriteAllText((Join-Path $run 'core.log'),($stdout.Result+$stderr.Result).Replace([string][char]0,''))
 if(-not(Test-Path -LiteralPath $result)){throw ('No native result. Inspect '+(Join-Path $run 'core.log'))}
 $text=Get-Content -LiteralPath $result -Raw -Encoding UTF8
 Write-Output $text
 if($text -match 'FAIL'){throw 'Native test failed'}
}finally{
 if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()}
 if($process){$process.Dispose()}
 $env:FSM_TEST_ROOT=$oldRoot;$env:FSM_APP_ROOT=$oldApp
}
