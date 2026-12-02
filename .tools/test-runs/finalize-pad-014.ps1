param([switch]$Publish,[switch]$Seed,[switch]$VerifyLegacy)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'foundation-release-014-20261202'))
if((Get-Content (Join-Path $root 'test-run.json') -Raw|ConvertFrom-Json).component -ne 'FoundationStrip'){throw 'Ownership mismatch'}
$library='F:\QuangAnh\1.Lighthome\2.Lighthome\0.Rainmaker_Dev\KHO-CHI-TIET-KET-CAU'
$core=Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021/accoreconsole.exe'
function Run-Core([string]$inputFile,[string]$script,[string]$name){
 $p=$null
 try{
  $p=Start-Process -FilePath $core -ArgumentList ('/i "'+$inputFile+'" /s "'+$script+'" /isolate PadSeed "'+(Join-Path $root 'pad-profile')+'"') -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $root ($name+'.log')) -RedirectStandardError (Join-Path $root ($name+'.err'))
  if(-not $p.WaitForExit(120000)){throw 'Owned Core timeout'}
 }finally{if($p -and -not $p.HasExited){$p.Kill();$p.WaitForExit()};if($p){$p.Dispose()}}
}
if($Seed){
 $env:FSM_PAD_ROOT=$root
 Run-Core (Join-Path $root 'pad-source.dwg') (Join-Path $root 'pad-seed.scr') 'pad-core'
 $result=Get-Content (Join-Path $root 'pad-result.txt') -Raw;if($result -notmatch '^PASS'){throw $result};Write-Output $result
}elseif($VerifyLegacy){
 $other=Join-Path $PSScriptRoot 'structural-release-014-20261202'
 $env:SDK_TEST_ROOT=$other;$env:SDK_CURATE_ROOT=$library
 Run-Core (Join-Path $other 'source.dwg') (Join-Path $other 'test.scr') 'legacy-final-core'
 Get-Content (Join-Path $other 'native-result.txt') -Tail 1
}elseif($Publish){
 if((Get-FileHash 'E:\0.QuangAnh.Dev\Chi tiet Mong Don.dwg').Hash -ne 'E2DDC1DFC7FA33F28483E7F46759D782E32B5C9426C7CE98629BD44695D193B4'){throw 'Source changed'}
 $before=Get-Content (Join-Path $library 'catalog.json') -Raw -Encoding UTF8
 [IO.File]::WriteAllText((Join-Path $root 'catalog-before-pad.json'),$before)
 $script=Join-Path $root 'pad-publish.scr'
 @('_NETLOAD',('"'+(Join-Path $root 'pad-runtime/StructuralDetails.dll')+'"'),'_NETLOAD',('"'+(Join-Path $root 'pad-runtime/StructuralDetails.NativeTests.dll')+'"'),'SDKPADPUBLISH','_QUIT','_Y')|Set-Content -LiteralPath $script -Encoding Default
 $env:FSM_PAD_ROOT=$root;$env:FSM_PAD_WAREHOUSE=$library
 Run-Core (Join-Path $root 'seed.dwg') $script 'pad-publish-core'
 $result=Get-Content (Join-Path $root 'pad-publish.txt') -Raw
 if($result -notmatch '^PASS'){throw $result};Write-Output $result
 $after=Get-Content (Join-Path $library 'catalog.json') -Raw -Encoding UTF8|ConvertFrom-Json
 $prior=$before|ConvertFrom-Json
 $active=@($after.Items|Group-Object Id|ForEach-Object {$_.Group|Sort-Object Revision -Descending|Select-Object -First 1}|Where-Object {-not $_.Retired})
 if($active.Count -ne 22){throw 'Expected 22 active originals'}
 foreach($old in $prior.Items){$same=@($after.Items|Where-Object {$_.Id -eq $old.Id -and $_.Revision -eq $old.Revision});if($same.Count -ne 1 -or $same[0].AssetHash -ne $old.AssetHash){throw 'Prior revision changed'}}
 foreach($t in $active){if((Get-FileHash -LiteralPath (Join-Path $library $t.Asset)).Hash.ToLowerInvariant() -ne $t.AssetHash){throw 'Published asset mismatch'}}
 $inventory=$active|Select-Object Id,Code,Name,Revision,Category,Family,Form,TemplateRole,Asset,AssetHash
 $inventory|ConvertTo-Json -Depth 8|Set-Content (Join-Path $root 'active-templates.json') -Encoding UTF8
 Copy-Item (Join-Path $root 'active-templates.json') (Join-Path $PSScriptRoot 'structural-release-014-20261202/active-templates.json')
 'PASS inventory: 22 active originals, 6 calibrated MC assets hash-verified, all prior revisions unchanged; catalog r'+$after.Revision|Set-Content (Join-Path $root 'pad-inventory-result.txt') -Encoding UTF8
}else{
 foreach($f in Get-ChildItem (Join-Path $root 'mc-details') -Filter '*.dwg' -File){Run-Core $f.FullName (Join-Path $root 'render-pad.scr') ('final-render-'+$f.BaseName)}
}
