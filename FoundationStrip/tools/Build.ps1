param([string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'),[string]$PackageDirectory='')
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$sdk=Join-Path $ManagerRepo '.tools/dotnet/dotnet.exe'
if(-not(Test-Path -LiteralPath $sdk)){$sdk='dotnet'}
$packages=Join-Path $ManagerRepo '.tools/nuget/packages'
$argsBuild=@('-c','Release','--nologo',('-p:ManagerRepo='+[IO.Path]::GetFullPath($ManagerRepo)),('-p:RestorePackagesPath='+$packages),('-p:RestoreSources='+$packages),'-p:NuGetAudit=false')
foreach($file in @('src/FoundationStrip.csproj','tests/DomainTests.csproj','tests/AutoCAD/AutoCADTests.csproj','tests/UI/UiTests.csproj')){
 & $sdk build (Join-Path $project $file) @argsBuild
 if($LASTEXITCODE -ne 0){throw ('Build failed: '+$file)}
}
& (Join-Path $project 'tests/bin/Release/net48/DomainTests.exe')
if($LASTEXITCODE -ne 0){throw 'Domain tests failed'}
if($PackageDirectory){
 if(Test-Path -LiteralPath $PackageDirectory){throw 'Package directory already exists; choose a new build path'}
 & $sdk publish (Join-Path $project 'src/FoundationStrip.csproj') @argsBuild -o $PackageDirectory
 if($LASTEXITCODE -ne 0){throw 'Publish failed'}
}
