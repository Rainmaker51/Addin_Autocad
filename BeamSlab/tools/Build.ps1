param([string]$ManagerRepo=(Join-Path $PSScriptRoot '../../../AI-CAD-MCP'))
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$ManagerRepo=[IO.Path]::GetFullPath($ManagerRepo)
$sdk=Join-Path $ManagerRepo '.tools/dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $sdk)) { $sdk='dotnet' }
$packages=Join-Path $ManagerRepo '.tools/nuget/packages'
$env:DOTNET_CLI_HOME=Join-Path $root 'src/obj/dotnet-home'
& $sdk build (Join-Path $root 'worker/BeamSlab.DetailWorker.csproj') -c Release --nologo "-p:RestorePackagesPath=$packages" "-p:RestoreSources=$packages" -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Detail worker build failed' }
& $sdk build (Join-Path $root 'tests/BeamSlab.Tests.csproj') -c Release --nologo "-p:ManagerRepo=$ManagerRepo" "-p:RestorePackagesPath=$packages" "-p:RestoreSources=$packages" -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
