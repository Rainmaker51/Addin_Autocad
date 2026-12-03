param([string]$TemplateFile,[Parameter(Mandatory=$true)][string]$OutputDirectory,[Parameter(Mandatory=$true)][string]$DataFile,[Parameter(Mandatory=$true)][string]$RunDirectory,[Parameter(Mandatory=$true)][string]$WorkerDirectory)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $OutputDirectory){throw 'Output already exists'}
$decoded=Get-Content -LiteralPath $DataFile -Raw -Encoding UTF8|ConvertFrom-Json
$jobs=New-Object Collections.ArrayList
foreach($item in $decoded){[void]$jobs.Add($item)}
if(-not $jobs.Count){throw 'Empty batch'}
# Read immutable source assets into this run and verify the bytes actually used.
# Core's active drawing also stays outside the published template directory.
$assets=Join-Path $RunDirectory 'assets';New-Item -ItemType Directory -Path $assets|Out-Null
foreach($j in $jobs){
 if($j.AssetHash -notmatch '^[a-fA-F0-9]{64}$'){throw 'Invalid template hash'}
 $copy=Join-Path $assets ($j.AssetHash+'.dwg')
 if(-not(Test-Path -LiteralPath $copy)){Copy-Item -LiteralPath $j.Asset -Destination $copy}
 if((Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash.ToLowerInvariant() -ne $j.AssetHash.ToLowerInvariant()){throw 'Template snapshot hash mismatch'}
 $j.Asset=$copy
}
ConvertTo-Json -InputObject ($jobs.ToArray()) -Depth 40|Set-Content -LiteralPath $DataFile -Encoding UTF8
$script=Join-Path $RunDirectory 'library.scr'
$worker=Join-Path $WorkerDirectory 'FoundationStrip.DetailWorker.dll'
$alias=(New-Object -ComObject Scripting.FileSystemObject).GetFile($worker).ShortPath
@('_NETLOAD',('"'+$alias+'"'),'SDKGENERATE','_QUIT','_Y')|Set-Content -LiteralPath $script -Encoding Default
$oldRoot=$env:SDK_BATCH_ROOT;$oldOutput=$env:SDK_BATCH_OUTPUT;$process=$null
try{
 $env:SDK_BATCH_ROOT=$RunDirectory;$env:SDK_BATCH_OUTPUT=$OutputDirectory
 $process=Start-Process -FilePath (Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe') -ArgumentList ('/i "'+$jobs[0].Asset+'" /s "'+$script+'"') -WorkingDirectory $RunDirectory -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $RunDirectory 'library-core.log') -RedirectStandardError (Join-Path $RunDirectory 'library-core.err')
 $process.Id | Set-Content -LiteralPath (Join-Path $RunDirectory 'core.pid')
 $timer=[Diagnostics.Stopwatch]::StartNew()
 while(-not $process.WaitForExit(250)){if(Test-Path -LiteralPath (Join-Path $RunDirectory 'cancel.flag')){throw 'Cancelled'};if($timer.Elapsed.TotalSeconds -gt 600){throw 'Core timeout'}}
 if(-not(Test-Path -LiteralPath (Join-Path $OutputDirectory 'complete.txt'))){throw ('Library batch failed: '+(Join-Path $RunDirectory 'library-error.txt'))}
 foreach($j in $jobs){Write-Output ('DRAWING '+$j.Name)}
}finally{if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()};if($process){$process.Dispose()};$env:SDK_BATCH_ROOT=$oldRoot;$env:SDK_BATCH_OUTPUT=$oldOutput}
