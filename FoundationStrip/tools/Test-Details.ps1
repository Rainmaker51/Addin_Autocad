param([Parameter(Mandatory=$true)][string]$TemplateFile,[string]$RunId=('foundation-details-'+(Get-Date -Format 'yyyyMMdd-HHmmss')))
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$workspace=[IO.Path]::GetFullPath((Join-Path $project '..'))
if($RunId -notmatch '^foundation-[a-zA-Z0-9-]+$'){throw 'Invalid run id'}
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
if(Test-Path -LiteralPath $run){throw 'Choose a new owned run id'}
New-Item -ItemType Directory -Path $run|Out-Null
@{component='FoundationStrip';runId=$RunId;createdUtc=[DateTime]::UtcNow.ToString('o');purpose='table snapshot and direct current-DWG detail integration'}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $run 'test-run.json') -Encoding UTF8
& (Join-Path $project 'tests/bin/Release/net48/DomainTests.exe') (Join-Path $run 'schedule-fixture.xlsx')|Set-Content -LiteralPath (Join-Path $run 'domain-result.txt') -Encoding UTF8
if($LASTEXITCODE -ne 0){throw 'Domain checks failed'}
& (Join-Path $project 'tests/UI/bin/Release/net48/FoundationStrip.UiTests.exe') $run $TemplateFile 2>&1|Tee-Object -FilePath (Join-Path $run 'ui-result.txt')
if($LASTEXITCODE -ne 0){throw 'Detail preparation/UI checks failed'}
& (Join-Path $PSScriptRoot 'Test-Native.ps1') -RunId $RunId
if((Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw) -notmatch 'PASS direct CAD save/reopen'){throw 'Direct CAD integration was not verified'}
Write-Output $run
