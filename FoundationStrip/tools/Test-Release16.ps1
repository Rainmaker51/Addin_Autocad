param([string]$RunId='foundation-20261202-release16',[switch]$ResumeAfterLegacy)
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'));$workspace=Split-Path -Parent $project
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
$marker=Get-Content -LiteralPath (Join-Path $run 'test-run.json') -Raw|ConvertFrom-Json
if($marker.component -ne 'FoundationStrip'){throw 'Wrong fixture ownership'}
$fixture=Get-Content -LiteralPath (Join-Path $run 'warehouse-fixture.json') -Raw|ConvertFrom-Json
$sample=Join-Path $fixture.source 'Mau Ket cau mong.dwg';$input=Join-Path $run 'sample-input.dwg'
Copy-Item -LiteralPath $sample -Destination $input
@{source=$sample;sha256=(Get-FileHash -LiteralPath $sample).Hash;copySha256=(Get-FileHash -LiteralPath $input).Hash}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'input-hashes.json') -Encoding UTF8
$oldSdk=$env:SDK_LIBRARY_TEST_ROOT;$oldMc=$env:FSM_MC_LIBRARY
try{
 $env:SDK_LIBRARY_TEST_ROOT=Join-Path $run 'warehouse';$env:FSM_MC_LIBRARY=$env:SDK_LIBRARY_TEST_ROOT
 foreach($name in @('schedule-fixture.xlsx','beam-schedule.xlsx','components-schedule.xlsx')){Remove-Item -LiteralPath (Join-Path $run $name) -ErrorAction SilentlyContinue}
 & (Join-Path $project 'tests/bin/Release/net48/DomainTests.exe') (Join-Path $run 'schedule-fixture.xlsx') 2>&1|Tee-Object -FilePath (Join-Path $run 'domain-result.txt');if($LASTEXITCODE){throw 'Domain regression failed'}
 if($ResumeAfterLegacy){
  if(-not(Test-Path -LiteralPath (Join-Path $run 'details/validated-batch/complete.txt'))){throw 'Legacy fixture incomplete'}
  & (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run 2>&1|Tee-Object -FilePath (Join-Path $run 'ui-result.txt')
 }else{& (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run $input 2>&1|Tee-Object -FilePath (Join-Path $run 'ui-result.txt')}
 if($LASTEXITCODE){throw 'UI/detail regression failed'}
 Copy-Item -LiteralPath (Join-Path $run 'ui-result.txt') -Destination (Join-Path $run 'ui-current-result.txt')
 & (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run --diameters 2>&1|Tee-Object -FilePath (Join-Path $run 'template-spacing-result.txt');if($LASTEXITCODE){throw 'Template A/DK regression failed'}
 & (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run --merged 2>&1|Tee-Object -FilePath (Join-Path $run 'merged-result.txt');if($LASTEXITCODE){throw 'Merged regression failed'}
 & (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run --mc 2>&1|Tee-Object -FilePath (Join-Path $run 'mc-ui-result.txt');if($LASTEXITCODE){throw 'MC regression failed'}
 & (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run --export-button 2>&1|Tee-Object -FilePath (Join-Path $run 'export-button-result.txt');if($LASTEXITCODE){throw 'Real export button failed'}
 & (Join-Path $PSScriptRoot 'Test-Native.ps1') -RunId $RunId
}finally{$env:SDK_LIBRARY_TEST_ROOT=$oldSdk;$env:FSM_MC_LIBRARY=$oldMc}
