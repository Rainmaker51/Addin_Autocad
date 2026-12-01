function Write-StructuralSourceSnapshot([string]$Workspace,[string]$Run,[string]$Destination){
 $utf8=New-Object Text.UTF8Encoding($false)
 Push-Location $Workspace
 try{
  $base=(& git rev-parse HEAD).Trim()
  $sourceFiles=@(& rg --files --hidden FoundationStrip StructuralDetails|ForEach-Object {$_.Replace('\','/')}|Sort-Object)
  $baseFiles=@(& git ls-tree -r --name-only $base -- FoundationStrip StructuralDetails)
  $check=Join-Path $Run 'structural-source-check'
  if(Test-Path -LiteralPath $check){throw 'Source reconstruction check already exists'}
  New-Item -ItemType Directory -Path $check|Out-Null
  $archiveRoots=@('FoundationStrip','StructuralDetails'|Where-Object {$prefix=$_+'/';@($baseFiles|Where-Object {$_.StartsWith($prefix)}).Count -gt 0})
  if($archiveRoots.Count){$archive=Join-Path $Run 'structural-source-base.tar';& git archive --format=tar ('--output='+$archive) $base -- @archiveRoots;if($LASTEXITCODE -ne 0){throw 'Source archive failed'};& tar -xf $archive -C $check;if($LASTEXITCODE -ne 0){throw 'Source extraction failed'}}
  $checkRelative=$check.Substring($Workspace.TrimEnd('\').Length+1).Replace('\','/')
  $patch=New-Object Text.StringBuilder
  foreach($file in @($sourceFiles+$baseFiles|Sort-Object -Unique)){
   $prior=$checkRelative+'/'+$file;$current=$file
   if(-not(Test-Path -LiteralPath $prior)){$prior='NUL'}
   if(-not(Test-Path -LiteralPath $current)){$current='NUL'}
   if($prior -ne 'NUL' -and $current -ne 'NUL' -and (Get-FileHash -LiteralPath $prior).Hash -eq (Get-FileHash -LiteralPath $current).Hash){continue}
   $start=New-Object Diagnostics.ProcessStartInfo;$start.FileName='git';$start.Arguments='-c core.autocrlf=false diff --binary --no-index --no-renames -- "'+$prior+'" "'+$current+'"';$start.UseShellExecute=$false;$start.CreateNoWindow=$true;$start.RedirectStandardOutput=$true;$start.RedirectStandardError=$true;$start.StandardOutputEncoding=$utf8
   $process=[Diagnostics.Process]::Start($start)
   try{$diff=$process.StandardOutput.ReadToEnd();$err=$process.StandardError.ReadToEnd();$process.WaitForExit();if($process.ExitCode -gt 1){throw $err}}finally{$process.Dispose()}
   [void]$patch.Append($diff.Replace('a/'+$checkRelative+'/','a/').Replace('b/'+$checkRelative+'/','b/'))
  }
  $path=Join-Path $Destination 'source.patch';[IO.File]::WriteAllText($path,$patch.ToString(),$utf8)
  & git -c core.autocrlf=false apply --check ('--directory='+$checkRelative) $path;if($LASTEXITCODE -ne 0){throw 'Patch reconstruction check failed'}
  & git -c core.autocrlf=false apply ('--directory='+$checkRelative) $path;if($LASTEXITCODE -ne 0){throw 'Patch reconstruction failed'}
  $files=@($sourceFiles|ForEach-Object {$hash=(Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant();if($hash -ne (Get-FileHash -LiteralPath (Join-Path $check $_)).Hash.ToLowerInvariant()){throw ('Source mismatch: '+$_)};@{path=$_;sha256=$hash}})
  return @{baseCommit=$base;dirty=$true;patch='source.patch';patchSha256=(Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant();patchCheck='passed';files=$files}
 }finally{Pop-Location}
}
