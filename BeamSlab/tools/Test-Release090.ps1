param([Parameter(Mandatory=$true)][string]$SourceFile,[Parameter(Mandatory=$true)][string]$AssemblyRun,[switch]$SurveyOpenings)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$run=Join-Path $workspace ('.tools/test-runs/beamslab-0100-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run|Out-Null
$hash=(Get-FileHash -LiteralPath $SourceFile).Hash
@{runId=(Split-Path -Leaf $run);component='BeamSlab';purpose='0.10.0 native source annotation and full-size frame proof';sourceSHA256=$hash}|ConvertTo-Json|Set-Content -Encoding UTF8 -LiteralPath (Join-Path $run 'test-run.json')
Copy-Item -LiteralPath $SourceFile -Destination (Join-Path $run 'source-copy.dwg')
$runtime=Join-Path $workspace 'BeamSlab/tests/bin/Release/net48'
foreach($file in @('BeamSlab.dll','CAD.Contracts.dll','Newtonsoft.Json.dll','Rainmaker.Library.Reader.dll')){Copy-Item -LiteralPath (Join-Path $runtime $file) -Destination $run}
Copy-Item -LiteralPath (Join-Path $runtime 'BeamSlab.Tests.exe') -Destination (Join-Path $run 'BeamSlab.Tests.dll')
Copy-Item -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/content/launch/blank-mm.dwg') -Destination (Join-Path $run 'blank.dwg')
@('_NETLOAD',('"'+$run+'/BeamSlab.dll"'),'_NETLOAD',('"'+$run+'/BeamSlab.Tests.dll"'),$(if($SurveyOpenings){'BSOPENINGSURVEY'}else{'BSRELEASE090'}),'_QUIT','_Y')|Set-Content -Encoding ASCII -LiteralPath (Join-Path $run 'test.scr')
$oldRoot=$env:BS090_ROOT;$oldAssembly=$env:BS090_ASSEMBLY;$process=$null
try{
 $env:BS090_ROOT=$run;$env:BS090_ASSEMBLY=[IO.Path]::GetFullPath($AssemblyRun)
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+$run+'/blank.dwg" /s "'+$run+'/test.scr"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
 if(-not $process.WaitForExit(55000)){throw ('Native timeout: '+$run)}
 $run;if($SurveyOpenings){if(Test-Path -LiteralPath (Join-Path $run 'opening-survey-error.txt')){throw (Get-Content -LiteralPath (Join-Path $run 'opening-survey-error.txt') -Raw)};if(-not(Test-Path -LiteralPath (Join-Path $run 'opening-survey.json'))){throw 'Survey missing'};return};$report=Get-Content -Encoding UTF8 -LiteralPath (Join-Path $run 'release090-result.txt') -Raw;$report
 if($report -notmatch '^PASS'){throw '0.9.0 native proof failed'}
 if((Get-FileHash -LiteralPath $SourceFile).Hash -ne $hash){throw 'Source DWG changed'}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:BS090_ROOT=$oldRoot;$env:BS090_ASSEMBLY=$oldAssembly}
