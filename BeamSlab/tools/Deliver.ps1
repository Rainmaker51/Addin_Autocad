param(
    [Parameter(Mandatory=$true)][string]$RunId,
    [string]$ManagerRepo
)
$ErrorActionPreference='Stop'
if($RunId -notmatch '^beamslab-native-[0-9a-f]{32}$'){throw 'Invalid BeamSlab run ID'}
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(-not $ManagerRepo){$ManagerRepo=Join-Path $PSScriptRoot '../../../AI-CAD-MCP'}
$workspace=Split-Path -Parent $project
$run=Join-Path $workspace ('.tools/test-runs/'+$RunId)
$marker=Get-Content -LiteralPath (Join-Path $run 'test-run.json') -Raw | ConvertFrom-Json
if($marker.runId -ne $RunId -or $marker.component -ne 'BeamSlab'){throw 'Wrong test-run owner'}
$report=Get-Content -LiteralPath (Join-Path $run 'native-result.txt') -Raw
if($report -notmatch '^PASS [0-9]+ checks'){throw 'Native checks must pass before delivery'}
$dll=Join-Path $project 'src/bin/Release/net48/BeamSlab.dll'
$packageHash=(Get-FileHash -LiteralPath $dll).Hash.ToLowerInvariant()
if((Get-FileHash -LiteralPath (Join-Path $run 'BeamSlab.dll')).Hash.ToLowerInvariant() -ne $packageHash){throw 'Tested DLL differs from release DLL'}
$version=[Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion.Split('+')[0]
$bytes=[Text.Encoding]::UTF8.GetBytes("BeamSlab.dll`t$packageHash`n")
$algorithm=[Security.Cryptography.SHA256]::Create()
try{$fingerprint=[BitConverter]::ToString($algorithm.ComputeHash($bytes)).Replace('-','').ToLowerInvariant()}
finally{$algorithm.Dispose()}
$warehouse=(Get-Content -LiteralPath (Join-Path $ManagerRepo 'warehouse.local.json') -Raw | ConvertFrom-Json).path
if(-not $warehouse -or -not (Test-Path -LiteralPath $warehouse -PathType Container)){throw 'Configured warehouse is unavailable'}
$dotnet=Join-Path $warehouse 'Tools/dotnet'
$target=Join-Path $dotnet ('_Development/BeamSlab/versions/'+$version+'/build-'+$fingerprint.Substring(0,12))
if(Test-Path -LiteralPath $target){throw "Sealed build already exists: $target"}
$catalogPath=Join-Path $warehouse 'Tools/catalog.json'
$before=(Get-FileHash -LiteralPath $catalogPath).Hash
$stage=Join-Path $dotnet ('_Development/BeamSlab/working/'+$RunId)
if(Test-Path -LiteralPath $stage){throw "Working directory already exists: $stage"}
$package=Join-Path $stage 'package'
$validation=Join-Path $stage 'validation'
New-Item -ItemType Directory -Path $package,$validation | Out-Null
Copy-Item -LiteralPath $dll -Destination $package
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $stage 'NOTES.md')
foreach($name in @('native-result.txt','palette.png','output.dwg','opening-apply.dwg')){
    Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation
}
Copy-Item -LiteralPath (Join-Path $project ('docs/RELEASE-'+$version+'.md')) -Destination (Join-Path $stage 'RELEASE.md')
if(Test-Path -LiteralPath (Join-Path $run 'display.png')){Copy-Item -LiteralPath (Join-Path $run 'display.png') -Destination $validation}
if(Test-Path -LiteralPath (Join-Path $run 'layout-fixed.png')){Copy-Item -LiteralPath (Join-Path $run 'layout-fixed.png') -Destination $validation}
if(Test-Path -LiteralPath (Join-Path $run 'layout-validation.json')){Copy-Item -LiteralPath (Join-Path $run 'layout-validation.json') -Destination $validation}
foreach($name in @('names-validation.json','names-preserved.dwg','names-frame-preserved.dwg','actual-names-preserved.dwg')){if(Test-Path -LiteralPath (Join-Path $run $name)){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}}
if(Test-Path -LiteralPath (Join-Path $run 'type-picker.png')){Copy-Item -LiteralPath (Join-Path $run 'type-picker.png') -Destination $validation}
foreach($name in @('junctions.png','sections.png','type-manager.png')){Copy-Item -LiteralPath (Join-Path $run $name) -Destination $validation}
$oldEncoding=[Console]::OutputEncoding
Push-Location $workspace
try {
    [Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
    $head=(git rev-parse HEAD).Trim()
    if($head -ne $marker.commit){throw 'Source commit changed since test'}
    $tracked=@(git diff --binary HEAD -- BeamSlab StructuralDetails)
    $untracked=@(git -c core.quotepath=false ls-files --others --exclude-standard -- BeamSlab StructuralDetails)
    $patch=@($tracked)
    foreach($file in $untracked){
        $patch+=@(git -c core.quotepath=false diff --binary --no-index -- /dev/null $file)
        if($LASTEXITCODE -gt 1){throw "Unable to capture source patch for $file"}
    }
    if($patch.Count -eq 0){throw 'Expected source patch for current candidate'}
    [IO.File]::WriteAllText((Join-Path $stage 'source.patch'),(($patch -join "`n")+"`n"),(New-Object Text.UTF8Encoding($false)))
    git apply --stat (Join-Path $stage 'source.patch') | Out-Null
    if($LASTEXITCODE -ne 0){throw 'Invalid source patch'}
} finally {
    [Console]::OutputEncoding=$oldEncoding
    Pop-Location
}
$evidence=@(Get-ChildItem -LiteralPath $validation -File | ForEach-Object {
    @{name=$_.Name;size=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant()}
})
$manifest=[ordered]@{
    addin='BeamSlab';version=$version;createdUtc=[DateTime]::UtcNow.ToString('o');status='candidate';catalogSelected=$false
    sourceCommit=$head;sourceState='patch';sourcePatchSha256=(Get-FileHash -LiteralPath (Join-Path $stage 'source.patch')).Hash.ToLowerInvariant()
    target='AutoCAD 2021 x64 / net48';fingerprint=$fingerprint;algorithm='SHA-256 of sorted filename TAB lowercase SHA-256 LF'
    files=@(@{name='BeamSlab.dll';size=(Get-Item -LiteralPath $dll).Length;sha256=$packageHash})
    validation=@{fixtureSHA256=(Get-FileHash -LiteralPath (Join-Path $run 'fixture.dwg')).Hash.ToLowerInvariant();
        native=$report.Trim();livePlanReplay=(Test-Path -LiteralPath (Join-Path $run 'layout-live-result.json'));scope='Synthetic fixtures, optional captured live-plan replay, and WPF render via Core Console. Manager and AutoCAD GUI not verified.';files=$evidence}
}
$manifest | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $stage 'manifest.json') -Encoding UTF8
if((Get-FileHash -LiteralPath (Join-Path $package 'BeamSlab.dll')).Hash.ToLowerInvariant() -ne $packageHash){throw 'Staged DLL hash mismatch'}
$stageResolved=(Resolve-Path -LiteralPath $stage).Path
$expectedWorking=(Resolve-Path -LiteralPath (Join-Path $dotnet '_Development/BeamSlab/working')).Path
if((Split-Path -Parent $stageResolved) -ne $expectedWorking){throw 'Wrong working directory'}
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
Move-Item -LiteralPath $stageResolved -Destination $target
if((Get-FileHash -LiteralPath (Join-Path $target 'package/BeamSlab.dll')).Hash.ToLowerInvariant() -ne $packageHash){throw 'Delivered DLL hash mismatch'}
foreach($item in $evidence){
    if((Get-FileHash -LiteralPath (Join-Path $target ('validation/'+$item.name))).Hash.ToLowerInvariant() -ne $item.sha256){throw 'Evidence hash mismatch'}
}
if((Get-FileHash -LiteralPath $catalogPath).Hash -ne $before){throw 'Manager catalog changed during delivery'}
Write-Output $target
