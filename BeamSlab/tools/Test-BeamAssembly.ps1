param([Parameter(Mandatory=$true)][string]$SourceFile,[string]$SectionSourceFile,[switch]$RegisterOnly)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$runId='beam-assembly-'+[guid]::NewGuid().ToString('N');$run=Join-Path $workspace ('.tools/test-runs/'+$runId)
New-Item -ItemType Directory -Path $run|Out-Null
$hash=(Get-FileHash -LiteralPath $SourceFile).Hash
@{runId=$runId;component='BeamSlab';sourceHash=$hash;commit=(git -C $workspace rev-parse HEAD);purpose='Owned source copy, full native beam assembly proof'}|ConvertTo-Json|Set-Content -Encoding UTF8 -LiteralPath (Join-Path $run 'diagnostic-run.json')
Copy-Item -LiteralPath $SourceFile -Destination (Join-Path $run 'source-copy.dwg')
$runtime=Join-Path $workspace 'BeamSlab/tests/bin/Release/net48'
foreach($file in @('BeamSlab.dll','BeamSlab.pdb','CAD.Contracts.dll','Newtonsoft.Json.dll','Rainmaker.Library.Reader.dll')){Copy-Item -LiteralPath (Join-Path $runtime $file) -Destination $run}
Copy-Item -LiteralPath (Join-Path $runtime 'BeamSlab.Tests.exe') -Destination (Join-Path $run 'BeamSlab.Tests.dll')
Copy-Item -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/content/launch/blank-mm.dwg') -Destination (Join-Path $run 'blank.dwg')
$commands=@('_NETLOAD',('"'+$run+'/BeamSlab.dll"'),'_NETLOAD',('"'+$run+'/BeamSlab.Tests.dll"'),'BSDIAGREAD')
if(-not $RegisterOnly){$commands+='BSASSEMBLYTEST'}
$commands+=@('_QUIT','_Y');$commands|Set-Content -Encoding ASCII -LiteralPath (Join-Path $run 'test.scr')
$oldRoot=$env:BEAMSLAB_DIAG_ROOT;$oldSource=$env:BEAMSLAB_DIAG_SOURCE;$oldMode=$env:BEAMSLAB_DIAG_MODE;$process=$null
$oldSection=$env:BEAMSLAB_SECTION_SOURCE
if($SectionSourceFile){Copy-Item -LiteralPath $SectionSourceFile -Destination (Join-Path $run 'section-source-copy.dwg');$env:BEAMSLAB_SECTION_SOURCE=Join-Path $run 'section-source-copy.dwg'}else{$env:BEAMSLAB_SECTION_SOURCE=$null}
try{
 $env:BEAMSLAB_DIAG_ROOT=$run;$env:BEAMSLAB_DIAG_SOURCE=Join-Path $run 'source-copy.dwg';$env:BEAMSLAB_DIAG_MODE='beam-assembly'
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+$run+'/blank.dwg" /s "'+$run+'/test.scr"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
 if(-not $process.WaitForExit(55000)){throw ('Native run timed out: '+$run)}
 $run;Get-Content -Encoding UTF8 -LiteralPath (Join-Path $run 'result.txt')
 if(-not(Test-Path -LiteralPath (Join-Path $run 'registered.json'))){throw 'Registration failed'}
 if(-not $RegisterOnly){$report=Get-Content -Encoding UTF8 -LiteralPath (Join-Path $run 'assembly-result.txt') -Raw;$report;if($report -notmatch '^PASS'){throw 'Assembly proof failed'}}
 if((Get-FileHash -LiteralPath $SourceFile).Hash -ne $hash){throw 'Source changed'}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:BEAMSLAB_DIAG_ROOT=$oldRoot;$env:BEAMSLAB_DIAG_SOURCE=$oldSource;$env:BEAMSLAB_DIAG_MODE=$oldMode;$env:BEAMSLAB_SECTION_SOURCE=$oldSection}
