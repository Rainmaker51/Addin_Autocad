param(
    [Parameter(Mandatory=$true)][string]$TemplateFile,
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [double]$Width=1200,
    [double]$Height=700,
    [double]$Length=6500,
    [double]$Top=0,
    [double]$Edge=200,
    [double]$Root=400,
    [Alias('UpperDrop')][double]$YardToZero=450,
    [Alias('LowerDrop')][double]$YardToBeam=450,
    [double]$Spacing=150,
    [string]$DataFile='',
    [string]$RunDirectory='',
    [string]$WorkerDirectory=''
)
$ErrorActionPreference='Stop'
$workspace=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../..'))
$runId='foundation-detail-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,8)
$run=if($RunDirectory){[IO.Path]::GetFullPath($RunDirectory)}else{Join-Path $workspace ('.tools/test-runs/'+$runId)}
$cancelFile=Join-Path $run 'cancel.flag'
function Test-Cancel {if(Test-Path -LiteralPath $cancelFile){throw 'Export cancelled.'}}
$output=[IO.Path]::GetFullPath($OutputDirectory)
if(Test-Path -LiteralPath $output){throw 'Output directory already exists. Choose a new directory.'}
if(-not(Test-Path -LiteralPath $TemplateFile -PathType Leaf)){throw 'Template file not found.'}
$expectedHash='D52AA60407A0F2CFA9E1B65A368DB05785DDC2DD3537AA61096D5BE686B8414C'
New-Item -ItemType Directory -Path $run -Force|Out-Null
@{component='FoundationStrip';runId=$runId;purpose='two calibrated detail prototypes'}|ConvertTo-Json|Set-Content (Join-Path $run 'test-run.json') -Encoding UTF8
$sourceStream=[IO.File]::Open($TemplateFile,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
try{$destinationStream=[IO.File]::Create((Join-Path $run 'sample.dwg'));try{$sourceStream.CopyTo($destinationStream)}finally{$destinationStream.Dispose()}}finally{$sourceStream.Dispose()}
if((Get-FileHash -LiteralPath (Join-Path $run 'sample.dwg') -Algorithm SHA256).Hash -ne $expectedHash){throw 'The template revision differs from the calibrated revision. Use the approved source DWG.'}
$acad=Join-Path $env:ProgramFiles 'Autodesk/AutoCAD 2021'
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
if(-not $WorkerDirectory){foreach($name in @('Inspect','Generate','Render')){
    $sources=@((Join-Path $PSScriptRoot ($name+'.cs')));if($name -eq 'Generate'){$sources+=(Join-Path $PSScriptRoot 'GenerateBeam.cs');$sources+=(Join-Path $PSScriptRoot 'GenerateProfiles.cs')}
    & (Join-Path $framework 'csc.exe') /nologo /target:library "/out:$run/$name.dll" "/r:$acad/acdbmgd.dll" "/r:$acad/acmgd.dll" "/r:$acad/accoremgd.dll" "/r:$framework/System.Web.Extensions.dll" @sources
    if($LASTEXITCODE -ne 0){throw "Compile failed for $name"}
}}else{if(-not(Test-Path -LiteralPath (Join-Path $WorkerDirectory 'FoundationStrip.DetailWorker.dll'))){throw 'Missing detail worker.'}}
function Invoke-Core([string]$Drawing,[string]$Assembly,[string]$Command){
    Test-Cancel
    $script=Join-Path $run 'command.scr'
    $worker=if($WorkerDirectory){Join-Path $WorkerDirectory 'FoundationStrip.DetailWorker.dll'}else{Join-Path $run ($Assembly+'.dll')}
    # A short ASCII alias avoids script encoding problems in Windows user paths.
    $alias=(New-Object -ComObject Scripting.FileSystemObject).GetFile($worker).ShortPath
    @('_NETLOAD',('"'+$alias+'"'),$Command,'_QUIT','_Y')|Set-Content $script -Encoding Default
    $process=$null
    try{
        $process=Start-Process -FilePath (Join-Path $acad 'accoreconsole.exe') -ArgumentList ('/i "'+$Drawing+'" /s "'+$script+'" /isolate FoundationStripDetail "'+(Join-Path $run 'profile')+'"') -WorkingDirectory $run -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $run 'core.log') -RedirectStandardError (Join-Path $run 'core.err')
        $timer=[Diagnostics.Stopwatch]::StartNew()
        while(-not $process.WaitForExit(250)){Test-Cancel;if($timer.Elapsed.TotalSeconds -gt 90){throw 'Core Console timed out.'}}
        if($null -ne $process.ExitCode -and $process.ExitCode -ne 0){throw "Core Console failed: $($process.ExitCode). Inspect $run"}
    }finally{
        if($process -and -not $process.HasExited){$process.Kill();$process.WaitForExit()}
        if($process){$process.Dispose()}
    }
}
Invoke-Core (Join-Path $run 'sample.dwg') 'Inspect' 'FSMDETAILINSPECT'
$inspection=Get-Content (Join-Path $run 'inspect.json') -Raw -Encoding UTF8|ConvertFrom-Json
$inputs=@()
foreach($index in 0,1){
    $min=if($index -eq 0){420000}else{433000}
    $max=if($index -eq 0){433000}else{443000}
    $selected=@($inspection.entities|Where-Object {$_.bounds -and $_.bounds[0] -ge $min -and $_.bounds[2] -le $max -and $_.bounds[1] -ge 30000 -and $_.bounds[3] -le 46000})
    $handles=@($selected.handle)+$(if($index -eq 0){@('77E0','77E9','793D','7988')}else{@('7C13','7C1C','7C21','7CA5')})
    $inputs+=@{
        Name=if($index -eq 0){'Mong-can'}else{'Mong-lech'}
        Code=if($index -eq 0){'MB-CAN-THU'}else{'MB-LECH-THU'}
        TitleHandle=if($index -eq 0){'77EF'}else{'7AD5'}
        OutlineHandle=if($index -eq 0){'7978'}else{'7AAE'}
        Center=if($index -eq 0){424976.605091467}else{435710.185190653}
        Handles=$handles;Eccentric=($index -eq 1);Width=$Width;Height=$Height
        Length=$Length;Top=$Top;Quantity=1;Edge=$Edge;Root=$Root;UpperDrop=$YardToZero;LowerDrop=$YardToBeam;Spacing=$Spacing
    }
}
$beamCalibrations=@{
    'beam30-center'=@{Title='A377';Outline='A34D';HeightDim='A35E';WidthDim='A372';Left=411662.4808383031;Top=26361.500029457035;Height=600;Min=410000;Max=416500;Ymin=20500;Ymax=29000;LeftOverhang=50;RightOverhang=50}
    'beam30-edge'=@{Title='A1DB';Outline='A1B1';HeightDim='A1C2';WidthDim='A1D6';Left=403398.71181119303;Top=26361.500029457035;Height=600;Min=400000;Max=408000;Ymin=20500;Ymax=29000;LeftOverhang=0;RightOverhang=100}
    'beam22-center'=@{Title='A6BE';Outline='A694';HeightDim='A6A5';WidthDim='A6B9';Left=411822.4808383031;Top=15186.500029457035;Height=300;Min=410000;Max=416500;Ymin=10500;Ymax=19000;LeftOverhang=50;RightOverhang=50}
    'beam22-edge'=@{Title='A526';Outline='A4FC';HeightDim='A50D';WidthDim='A521';Left=403398.71181119303;Top=15186.500029457035;Height=300;Min=400000;Max=408000;Ymin=10500;Ymax=19000;LeftOverhang=0;RightOverhang=100}
    'stair'=@{Title='B30A';Outline='B3DE';HeightDim='B2F1';WidthDim='B305';Left=403559.5484208334;Top=5771.500029457035;Height=300;Min=400000;Max=408000;Ymin=500;Ymax=9000;LeftOverhang=100;RightOverhang=100}
}
$beamCalibrations['brick1']=@{Title='B4F9';Outline='B5E0';HeightDim='B4DF';WidthDim='B4EE';Left=418521.0649403463;Top=5722.7122270745;Height=550;Min=416700;Max=424500;Ymin=500;Ymax=9300;LeftOverhang=0;RightOverhang=0}
$beamCalibrations['brick2']=@{Title='B835';Outline='B82E';HeightDim='B8FD';WidthDim='B8DC';Left=428452.477364905;Top=5637.14924980345;Height=380;Min=424900;Max=432700;Ymin=500;Ymax=9300;LeftOverhang=100;RightOverhang=100}
$beamCalibrations['brick3']=@{Title='B68D';Outline='B774';HeightDim='B673';WidthDim='B682';Left=434803.1049428256;Top=8206.06274152326;Height=1270;Min=433100;Max=441000;Ymin=500;Ymax=9300;LeftOverhang=0;RightOverhang=50}
if($DataFile){
    $templates=$inputs
    $inputs=@()
    $document=Get-Content -LiteralPath $DataFile -Raw -Encoding UTF8|ConvertFrom-Json
    $records=@($document)
    if($null -ne $document.Footings){
        $records=@($document.Footings)
        foreach($template in $templates){
            if($null -ne $document.Defaults.YardToZero){$template.UpperDrop=$document.Defaults.YardToZero}
            if($null -ne $document.Defaults.YardToBeam){$template.LowerDrop=$document.Defaults.YardToBeam}
            if($null -ne $document.Defaults.Spacing){$template.Spacing=$document.Defaults.Spacing}
        }
    }
    if($records.Count -eq 0){throw 'The input list is empty.'}
    foreach($record in $records){
        if($record.Template -notin @('center','edge','beam30','beam22','stair','brick1','brick2','brick3')){throw 'Unknown calibrated template.'}
        foreach($required in @('Name','Code','Width','Height')){
            if($null -eq $record.$required){throw "Missing input $required"}
        }
        if($record.Template -in @('beam30','beam22','stair','brick1','brick2','brick3')){
            $key=if($record.Template -eq 'stair' -or $record.Template -like 'brick*'){$record.Template}else{$record.Template+$(if($record.Side){'-edge'}else{'-center'})}
            $cal=$beamCalibrations[$key]
            $selected=@($inspection.entities|Where-Object {$_.bounds -and $_.bounds[0] -ge $cal.Min -and $_.bounds[2] -le $cal.Max -and $_.bounds[1] -ge $cal.Ymin -and $_.bounds[3] -le $cal.Ymax})
            if($key -eq 'stair'){$selected=@($selected|Where-Object handle -ne '5745')}
            $extra=if($key -eq 'beam30-center'){@('A44B')}elseif($key -eq 'beam22-center'){@('A792')}else{@()}
            $job=@{Kind=$record.Template;TitleHandle=$cal.Title;OutlineHandle=$cal.Outline;HeightDimension=$cal.HeightDim;WidthDimension=$cal.WidthDim;SourceTop=$cal.Top;SourceHeight=$cal.Height;BeamLeft=$cal.Left;SourceLeftOverhang=$cal.LeftOverhang;SourceRightOverhang=$cal.RightOverhang;Handles=(@($selected.handle)+$extra);Lean=100;Overhang=55;Side=0;TopLevel=0;Quantity=1;Spacing=$(if($record.Template -eq 'stair'){200}else{150})}
        }else{$templateIndex=if($record.Template -eq 'center'){0}else{1};$job=@{}+$templates[$templateIndex]}
        foreach($key in @('Name','Code','Width','Height','Length','Edge','Root','UpperDrop','LowerDrop','Spacing','Quantity','Lean','Overhang','Side','TopLevel','Steel','MainDiameter','Brick','ShowPileNote','PileNote')){
            if($null -ne $record.$key){$job[$key]=$record.$key}
        }
        if($null -ne $record.YardToZero){$job.UpperDrop=$record.YardToZero}
        if($null -ne $record.YardToBeam){$job.LowerDrop=$record.YardToBeam}
        $job.Top=0
        $inputs+=$job
    }
}
$names=@{}
foreach($job in $inputs){
    if([string]::IsNullOrWhiteSpace($job.Name) -or $job.Name.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0 -or $job.Name -in @('.','..') -or $names.ContainsKey($job.Name)){throw 'Each drawing needs a unique valid file name.'}
    $names[$job.Name]=$true
}
if($Top -ne 0){throw 'The first elevation datum is fixed at 0.00.'}
New-Item -ItemType Directory -Path $output|Out-Null
$inputs|ConvertTo-Json -Depth 6|Set-Content (Join-Path $output 'inputs.json') -Encoding UTF8
$summary=@("Template SHA256=$expectedHash", 'First elevation datum=%%p0.00 (plus/minus); transverse-dot quantity follows the original steel-tag FIELD.')
$ordinal=0
foreach($input in $inputs){
    Test-Cancel
    $ordinal++
    Write-Output "DRAWING $ordinal/$($inputs.Count) $($input.Code)"
    ConvertTo-Json -InputObject @($input) -Depth 6|Set-Content (Join-Path $run 'inputs.json') -Encoding UTF8
    Invoke-Core (Join-Path $run 'sample.dwg') 'Generate' 'FSMDETAILCENTER'
    $drawing=Join-Path $run ($input.Name+'.dwg')
    if(-not(Test-Path -LiteralPath $drawing)){throw "Generation failed. Inspect $run"}
    foreach($pass in 1,2){
        Invoke-Core $drawing 'Generate' 'FSMDETAILREFRESH'
        $drawing=[IO.Path]::ChangeExtension($drawing,'.refreshed.dwg')
        if(-not(Test-Path -LiteralPath $drawing)){throw "Refresh failed. Inspect $run"}
    }
    Invoke-Core $drawing 'Inspect' 'FSMDETAILINSPECT'
    $verified=Get-Content (Join-Path $run 'inspect.json') -Raw -Encoding UTF8|ConvertFrom-Json
    $title=$verified.entities|Where-Object handle -eq $input.TitleHandle
    if(($title.attributes|Where-Object tag -eq 'TCK').text -ne $input.Code){throw 'Title did not persist.'}
    if($null -eq $input.Kind){
        $noteHandle=if($input.Eccentric){'7CA5'}else{'7988'}
        $originalNote=$inspection.entities|Where-Object handle -eq $noteHandle
        $actualNote=$verified.entities|Where-Object handle -eq $noteHandle
        if(-not $actualNote -or $actualNote.mtextContents -cne $originalNote.mtextContents -or $actualNote.mtextStyle -cne $originalNote.mtextStyle -or [Math]::Abs($actualNote.mtextWidth-$originalNote.mtextWidth) -gt .001 -or [Math]::Abs($actualNote.mtextHeight-$originalNote.mtextHeight) -gt .001){throw 'Original pile-note text/font/format was changed.'}
    }
    $isBeam=($null -ne $input.Kind)
    if($input.Kind -like 'brick*'){$beamCos=0;$dots=@()}elseif($isBeam){
        $heightDim=$verified.entities|Where-Object handle -eq $input.HeightDimension
        $widthDim=$verified.entities|Where-Object handle -eq $input.WidthDimension
        if([Math]::Abs($heightDim.measurement-$input.Height) -gt 0.01 -or [Math]::Abs($widthDim.measurement-$input.Width) -gt 0.01){throw 'Beam B/H do not match table.'}
        $cos=($title.attributes|Where-Object tag -eq 'COS').text
        if($input.TopLevel -eq 0){if($cos -ne '%%p0.00'){throw 'Stair datum must be plus/minus zero.'}}elseif([Math]::Abs([double]$cos-$input.TopLevel/1000) -gt .0001){throw 'Beam top elevation changed.'}
        $beamCos=$cos;$dots=@()
        $symbols=@($verified.entities|Where-Object blockName -eq 'QA_KH_COS')
        if($symbols.Count -ne 1 -or ($symbols[0].attributes|Where-Object tag -eq 'COS_CD').text -ne $cos){throw 'Beam elevation symbol is missing or differs from title elevation.'}
        if($input.Kind -eq 'stair'){
            foreach($check in @(@('B3F0',330),@('B3E6',140),@('B3FA',530),@('B3EB',100))){
                $dimension=$verified.entities|Where-Object handle -eq $check[0]
                if([Math]::Abs($dimension.measurement-[double]$check[1]) -gt .01){throw 'The approved stair masonry/lean dimensions changed.'}
            }
        }
    }else{
    $datumHandle=if($input.Eccentric){'7C1C'}else{'77E9'}
    $beamHandle=if($input.Eccentric){'7C2B'}else{'7947'}
    $datum=$verified.entities|Where-Object handle -eq $datumHandle
    $beam=$verified.entities|Where-Object handle -eq $beamHandle
    if(($datum.attributes|Where-Object tag -eq 'COS_CD').text -ne '%%p0.00'){throw 'The first elevation must display %%p0.00.'}
    $beamCos=[double](($beam.attributes|Where-Object tag -eq 'COS_CD').text)
    if([Math]::Abs($beamCos+($input.UpperDrop+$input.LowerDrop)/1000) -gt 0.0001){throw 'Incorrect beam elevation after reopening.'}
    $targetBase=41329.590582007-4*($input.UpperDrop+$input.LowerDrop+$input.Height)
    $dots=@($verified.entities|Where-Object {
        $_.type -eq 'Polyline' -and $_.bounds -and
        $_.bounds[1] -gt $targetBase -and $_.bounds[3] -lt $targetBase+400 -and
        ($_.bounds[2]-$_.bounds[0]) -lt 200 -and ($_.bounds[3]-$_.bounds[1]) -lt 200 -and
        @($_.points|Where-Object {[Math]::Abs($_[2]) -gt 0.001}).Count -gt 0
    })
    $widthTagHandle=if($input.Eccentric){'7B25'}else{'7840'}
    $widthTag=$verified.entities|Where-Object handle -eq $widthTagHandle
    $expectedDots=[int](($widthTag.attributes|Where-Object tag -eq 'SL').text)
    if($dots.Count -ne $expectedDots){throw 'The transverse bar-dot count does not match B/a.'}
    }
    $tagChecks=0
    foreach($tag in $verified.entities|Where-Object {$_.blockName -in @('DH_TAGTHEP','DH_TAGTHEP2')}){
        $originalTag=$inspection.entities|Where-Object handle -eq $tag.handle
        if(-not $tag.isDynamic -or $tag.blockName -ne $originalTag.blockName){throw 'The original dynamic steel tag was replaced.'}
        if(($tag.attributes.tag -join '|') -ne ($originalTag.attributes.tag -join '|')){throw 'Steel-tag attribute tags changed.'}
        foreach($attribute in $tag.attributes){
            $originalAttribute=$originalTag.attributes|Where-Object handle -eq $attribute.handle
            if(($attribute.fieldReferences -join '|') -ne ($originalAttribute.fieldReferences -join '|')){throw 'The original steel-tag FIELD links changed.'}
        }
        if((ConvertTo-Json -InputObject $tag.dynamicProperties -Compress) -ne (ConvertTo-Json -InputObject $originalTag.dynamicProperties -Compress)){throw 'Steel-tag dynamic parameters changed.'}
        $tagChecks++
    }
    if($tagChecks -ne $(if($input.Kind -eq 'brick2'){2}elseif($isBeam){3}else{5})){throw 'Original dynamic steel tag count changed.'}
    $hatchChecks=0
    foreach($hatch in $verified.entities|Where-Object type -eq 'Hatch'){
        if($input.Kind -like 'brick*'){if($hatch.hatchArea -le 0){throw 'Invalid brick hatch area'};$hatchChecks++;continue}
        $sourceHandle=if($hatch.hatchSourceHandle){$hatch.hatchSourceHandle}else{$hatch.handle}
        $original=$inspection.entities|Where-Object handle -eq $sourceHandle
        if($hatch.hatchPattern -ne $original.hatchPattern -or $hatch.hatchDefinitions -ne $original.hatchDefinitions){throw 'The source hatch pattern changed.'}
        $sourcePitch=[Math]::Sqrt([Math]::Pow([double]$original.hatchPatternLines[0].OffsetX,2)+[Math]::Pow([double]$original.hatchPatternLines[0].OffsetY,2))
        $actualPitch=[Math]::Sqrt([Math]::Pow([double]$hatch.hatchPatternLines[0].OffsetX,2)+[Math]::Pow([double]$hatch.hatchPatternLines[0].OffsetY,2))
        if([Math]::Abs($actualPitch-$sourcePitch) -gt 0.001){throw 'Hatch pitch changed.'}
        $boundary=$inspection.entities|Where-Object {
            $_.type -eq 'Polyline' -and $_.bounds -and
            [Math]::Abs($_.bounds[0]-$original.bounds[0]) -lt 0.01 -and
            [Math]::Abs($_.bounds[1]-$original.bounds[1]) -lt 0.01 -and
            [Math]::Abs($_.bounds[2]-$original.bounds[2]) -lt 0.01 -and
            [Math]::Abs($_.bounds[3]-$original.bounds[3]) -lt 0.01
        }|Select-Object -First 1
        if($null -eq $boundary){
            if(-not $isBeam -or $original.hatchPattern -ne 'ANSI31'){throw 'The hatch has no calibrated boundary.'}
            foreach($coordinate in 0..3){if([Math]::Abs($hatch.bounds[$coordinate]-$original.bounds[$coordinate]) -gt .01){throw 'Beam wall hatch moved outside calibrated boundary.'}}
            $hatchChecks++;continue
        }
        $targetBoundary=$verified.entities|Where-Object handle -eq $boundary.handle
        $actual=@(
            ($hatch.hatchLoops|ForEach-Object {$_[0]}|Measure-Object -Minimum).Minimum,
            ($hatch.hatchLoops|ForEach-Object {$_[1]}|Measure-Object -Minimum).Minimum,
            ($hatch.hatchLoops|ForEach-Object {$_[0]}|Measure-Object -Maximum).Maximum,
            ($hatch.hatchLoops|ForEach-Object {$_[1]}|Measure-Object -Maximum).Maximum
        )
        foreach($coordinate in 0..3){if([Math]::Abs($actual[$coordinate]-$targetBoundary.bounds[$coordinate]) -gt 0.01){throw "Hatch boundary offset #$($hatch.handle)"}}
        $hatchChecks++
    }
    $alignmentChecks=0
    foreach($block in $verified.entities|Where-Object {$_.blockPosition}){
        $original=$inspection.entities|Where-Object handle -eq $block.handle
        foreach($attribute in $block.attributes|Where-Object {$_.tag -in @('SH','COS_CD')}){
            $sourceAttribute=$original.attributes|Where-Object handle -eq $attribute.handle
            $expectedX=$sourceAttribute.alignment[0]+$block.blockPosition[0]-$original.blockPosition[0]
            $expectedY=$sourceAttribute.alignment[1]+$block.blockPosition[1]-$original.blockPosition[1]
            if([Math]::Abs($attribute.alignment[0]-$expectedX) -gt 0.01 -or [Math]::Abs($attribute.alignment[1]-$expectedY) -gt 0.01){throw "Attribute moved relative to its block: $($attribute.handle)"}
            $alignmentChecks++
        }
    }
    $fieldResults=Get-Content ([IO.Path]::ChangeExtension($drawing,'.validation.txt')) -Encoding UTF8
    if($fieldResults.Count -eq 0 -or @($fieldResults|Where-Object {$_ -notlike '*status=Success'}).Count -gt 0){throw 'FIELD validation failed.'}
    Copy-Item -LiteralPath $drawing -Destination (Join-Path $output ($input.Name+'.dwg'))
    Invoke-Core $drawing 'Render' 'FSMDETAILRENDER'
    $preview=[IO.Path]::ChangeExtension($drawing,'.png')
    if(-not(Test-Path -LiteralPath $preview)){throw 'Native plot preview was not generated.'}
    Copy-Item -LiteralPath $preview -Destination (Join-Path $output ($input.Name+'.png'))
    $summary+=Get-Content (Join-Path $run ($input.Name+'-fields.txt')) -Encoding UTF8 -TotalCount 1
    $summary+=$input.Name+': '+$fieldResults.Count+' FIELD successful after save/reopen.'
    $summary+=$input.Name+': '+$alignmentChecks+' annotation alignment checks passed.'
    $summary+=$input.Name+': '+$tagChecks+' original dynamic steel tags, original ATT tags and dynamic parameters preserved.'
    $summary+=$input.Name+': datum 0.00; beam '+$beamCos+' m; '+$dots.Count+' transverse dots; '+$hatchChecks+' hatch boundaries match.'
}
$summary|Set-Content (Join-Path $output 'validation.txt') -Encoding UTF8
Test-Cancel
Set-Content -LiteralPath (Join-Path $output 'complete.txt') -Value ($inputs.Count.ToString()+' drawings validated') -Encoding UTF8
Write-Output "Output: $output"
Write-Output "Runtime retained for review: $run"
