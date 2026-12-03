param([Parameter(Mandatory=$true)][string]$AssemblyRunId,[Parameter(Mandatory=$true)][string]$PlanRunId,[Parameter(Mandatory=$true)][string]$RevisionRunId,[Parameter(Mandatory=$true)][string]$SurveyRunId)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
foreach($id in @($AssemblyRunId,$PlanRunId,$RevisionRunId,$SurveyRunId)){if($id -notmatch '^(beam-assembly|beamslab-native|beamslab-090|beamslab-0100)-[0-9a-f]{32}$'){throw 'Invalid owned proof ID'}}
$assembly=Join-Path $workspace ('.tools/test-runs/'+$AssemblyRunId);$plan=Join-Path $workspace ('.tools/test-runs/'+$PlanRunId);$revision=Join-Path $workspace ('.tools/test-runs/'+$RevisionRunId);$survey=Join-Path $workspace ('.tools/test-runs/'+$SurveyRunId)
$dll=Join-Path $workspace 'BeamSlab/src/bin/Release/net48/BeamSlab.dll';$hash=(Get-FileHash -LiteralPath $dll).Hash.ToLowerInvariant();$version=[Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion.Split('+')[0]
if($version -ne '0.10.0'){throw 'Expected BeamSlab 0.10.0'}
foreach($folder in @($assembly,$plan,$revision)){if((Get-FileHash -LiteralPath (Join-Path $folder 'BeamSlab.dll')).Hash.ToLowerInvariant() -ne $hash){throw 'DLL differs from native tested DLL'}}
foreach($entry in @(@($assembly,'assembly-result.txt'),@($plan,'native-result.txt'),@($revision,'release090-result.txt'),@($revision,'revision-result.txt'))){if((Get-Content -LiteralPath (Join-Path $entry[0] $entry[1]) -Raw -Encoding UTF8) -notmatch '^PASS'){throw 'Missing proof'}}
$warehouse=(Get-Content -LiteralPath (Join-Path $workspace '../AI-CAD-MCP/warehouse.local.json') -Raw -Encoding UTF8|ConvertFrom-Json).path
$catalog=Join-Path $warehouse 'Tools/catalog.json';$catalogHash=(Get-FileHash -LiteralPath $catalog).Hash
$head=(git -C $workspace rev-parse HEAD).Trim();$patch=@(git -C $workspace diff --binary HEAD -- BeamSlab StructuralDetails)
foreach($file in @(git -C $workspace -c core.quotepath=false ls-files --others --exclude-standard -- BeamSlab StructuralDetails)){$patch+=@(git -C $workspace -c core.quotepath=false diff --binary --no-index -- /dev/null $file);if($LASTEXITCODE -gt 1){throw 'Cannot capture source'}}
$sha=[Security.Cryptography.SHA256]::Create();try{$fingerprint=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes('BeamSlab.dll'+"`t"+$hash+"`n"))).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose()}
$dev=Join-Path $warehouse 'Tools/dotnet/_Development/BeamSlab';$stage=Join-Path $dev ('working/'+$RevisionRunId);$target=Join-Path $dev ('versions/'+$version+'/build-'+$fingerprint.Substring(0,12))
if((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $target)){throw 'Never overwrite existing build'}
if(-not [IO.Path]::GetFullPath($target).StartsWith([IO.Path]::GetFullPath((Join-Path $dev 'versions'))+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Invalid package path'}
$package=Join-Path $stage 'package';$validation=Join-Path $stage 'validation';New-Item -ItemType Directory -Path $package,$validation|Out-Null
Copy-Item -LiteralPath $dll -Destination $package
Copy-Item -LiteralPath (Join-Path $workspace 'BeamSlab/docs/RELEASE-0.10.0.md') -Destination (Join-Path $stage 'NOTES.md')
[IO.File]::WriteAllText((Join-Path $stage 'source.patch'),(($patch -join "`n")+"`n"),[Text.UTF8Encoding]::new($false))
git -C $workspace apply --stat (Join-Path $stage 'source.patch')|Out-Null;if($LASTEXITCODE -ne 0){throw 'Patch invalid'}
foreach($entry in @(@($assembly,'assembly-result.txt'),@($assembly,'ECCENTRIC-COLUMNS.dwg'),@($assembly,'AABA.dwg'),@($assembly,'beam-export.png'),@($plan,'native-result.txt'),@($plan,'wall-layout.png'),@($revision,'release090-result.txt'),@($revision,'revision-result.txt'),@($revision,'levels-openings.png'),@($revision,'detail-layout.png'),@($revision,'floor-opening-output.dwg'),@($revision,'framed-details.dwg'),@($revision,'plan-tags-output.dwg'),@($survey,'opening-survey.json'))){Copy-Item -LiteralPath (Join-Path $entry[0] $entry[1]) -Destination $validation}
$evidence=@(Get-ChildItem -LiteralPath $validation -File|ForEach-Object {@{name=$_.Name;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant();size=$_.Length}})
@{addin='BeamSlab';version=$version;state='candidate';catalogSelected=$false;createdUtc=[DateTime]::UtcNow.ToString('o');sourceCommit=$head;sourcePatchSHA256=(Get-FileHash -LiteralPath (Join-Path $stage 'source.patch')).Hash.ToLowerInvariant();sourceScope='Current release changes BeamSlab; patch includes prior uncommitted BeamSlab/StructuralDetails baseline';compatibleStructuralDetails='0.7.0';target='AutoCAD2021/net48/x64';fingerprint=$fingerprint;files=@(@{name='BeamSlab.dll';sha256=$hash;size=(Get-Item -LiteralPath $dll).Length});validation=@{assembly=(Get-Content -LiteralPath (Join-Path $assembly 'assembly-result.txt') -Raw -Encoding UTF8).Trim();plan=(Get-Content -LiteralPath (Join-Path $plan 'native-result.txt') -Raw -Encoding UTF8).Trim();native=(Get-Content -LiteralPath (Join-Path $revision 'release090-result.txt') -Raw -Encoding UTF8).Trim();revision=(Get-Content -LiteralPath (Join-Path $revision 'revision-result.txt') -Raw -Encoding UTF8).Trim();files=$evidence;interactiveManagerTested=$false};templatesRequireImport=$false}|ConvertTo-Json -Depth 12|Set-Content -LiteralPath (Join-Path $stage 'manifest.json') -Encoding UTF8
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force|Out-Null
if((Split-Path -Parent ([IO.Path]::GetFullPath($stage))) -ne [IO.Path]::GetFullPath((Join-Path $dev 'working'))){throw 'Invalid staging move source'}
Move-Item -LiteralPath ([IO.Path]::GetFullPath($stage)) -Destination ([IO.Path]::GetFullPath($target))
if((Get-FileHash -LiteralPath (Join-Path $target 'package/BeamSlab.dll')).Hash.ToLowerInvariant() -ne $hash){throw 'Delivered hash mismatch'}
foreach($entry in $evidence){if((Get-FileHash -LiteralPath (Join-Path $target ('validation/'+$entry.name))).Hash.ToLowerInvariant() -ne $entry.sha256){throw 'Evidence mismatch'}}
if((Get-FileHash -LiteralPath $catalog).Hash -ne $catalogHash){throw 'Manager catalog changed'}
$target
