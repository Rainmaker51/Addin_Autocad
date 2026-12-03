param([string]$SourceFile=(Join-Path ([Environment]::GetFolderPath('Desktop')) 'Mẫu chi tiết dầm.dwg'))
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$runId='beamslab-register-'+[guid]::NewGuid().ToString('N');$run=Join-Path $workspace ('.tools/diagnostics/'+$runId)
New-Item -ItemType Directory -Path $run | Out-Null
@{runId=$runId;component='BeamSlab';purpose='Read-only prototype registration';sourceHash=(Get-FileHash -LiteralPath $SourceFile).Hash} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'diagnostic-run.json') -Encoding UTF8
foreach($file in @('BeamSlab.dll','CAD.Contracts.dll','Newtonsoft.Json.dll','Rainmaker.Library.Reader.dll')){Copy-Item -LiteralPath (Join-Path $workspace ('BeamSlab/tests/bin/Release/net48/'+$file)) -Destination $run}
Copy-Item -LiteralPath (Join-Path $workspace 'BeamSlab/tests/bin/Release/net48/BeamSlab.Tests.exe') -Destination (Join-Path $run 'BeamSlab.Tests.dll')
Copy-Item -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/content/launch/blank-mm.dwg') -Destination (Join-Path $run 'blank.dwg')
@('_NETLOAD',('"'+(Join-Path $run 'BeamSlab.dll')+'"'),'_NETLOAD',('"'+(Join-Path $run 'BeamSlab.Tests.dll')+'"'),'BSDIAGREAD','_QUIT','_Y') | Set-Content -LiteralPath (Join-Path $run 'read.scr') -Encoding ASCII
$oldMode=$env:BEAMSLAB_DIAG_MODE;$oldRoot=$env:BEAMSLAB_DIAG_ROOT;$oldSource=$env:BEAMSLAB_DIAG_SOURCE;$process=$null
try{
 $env:BEAMSLAB_DIAG_MODE='beam-register';$env:BEAMSLAB_DIAG_ROOT=$run;$env:BEAMSLAB_DIAG_SOURCE=$SourceFile
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+(Join-Path $run 'blank.dwg')+'" /s "'+(Join-Path $run 'read.scr')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log')
 if(-not $process.WaitForExit(55000)){throw 'Registration timeout'}
 $run
 Get-Content -LiteralPath (Join-Path $run 'result.txt')
 if(-not(Test-Path -LiteralPath (Join-Path $run 'registered.json'))){throw 'Prototype registration failed'}
 $marker=Get-Content -LiteralPath (Join-Path $run 'diagnostic-run.json') -Raw|ConvertFrom-Json
 if((Get-FileHash -LiteralPath $SourceFile).Hash -ne $marker.sourceHash){throw 'Source changed'}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};$env:BEAMSLAB_DIAG_MODE=$oldMode;$env:BEAMSLAB_DIAG_ROOT=$oldRoot;$env:BEAMSLAB_DIAG_SOURCE=$oldSource;if($process){$process.Dispose()}}
