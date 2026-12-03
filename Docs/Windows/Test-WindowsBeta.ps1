#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)][string]$ArchivePath,
    [string]$ValidationPath,
    [ValidateRange(1,9)][int]$SessionTimeoutMinutes = 9,
    [ValidateRange(1,4)][int]$SimulationSpeed = 2
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$run = Join-Path $project ('Builds/ReleaseQA/Beta-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($run)
$reportPath = Join-Path $run 'beta-result.json'
$report = [ordered]@{
    status='running'; startedUtc=[DateTime]::UtcNow.ToString('o'); finishedUtc=$null
    qaProfile=[guid]::NewGuid().ToString('N')
    device=[ordered]@{ hostName=[Environment]::MachineName; os=[Runtime.InteropServices.RuntimeInformation]::OSDescription
        arch=[Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString(); cpu=$env:PROCESSOR_IDENTIFIER
        logicalProcessors=[Environment]::ProcessorCount; powershell=$PSVersionTable.PSVersion.ToString(); gpu=$null }
    archive=[ordered]@{}; extractedFiles=@(); sessions=[Collections.Generic.List[object]]::new(); errors=@()
}
function Write-Result {
    $writing = "$reportPath.writing"
    [IO.File]::WriteAllText($writing, ($report | ConvertTo-Json -Depth 12), [Text.UTF8Encoding]::new($false))
    [IO.File]::Move($writing,$reportPath,$true)
}
function File-SHA([string]$File) {
    (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Read-Archive {
    $zipFile = Get-Item -LiteralPath $ArchivePath
    if (!$ValidationPath) { $manifestFile = Get-Item -LiteralPath ($zipFile.FullName + '.validation.json') }
    else { $manifestFile = Get-Item -LiteralPath $ValidationPath }
    $manifest = Get-Content -LiteralPath $manifestFile.FullName -Encoding UTF8 -Raw | ConvertFrom-Json
    $sha = File-SHA $zipFile.FullName
    $report.archive = [ordered]@{ path=$zipFile.FullName; bytes=$zipFile.Length; sha256=$sha
        validationManifest=$manifestFile.FullName; manifestSha256=(File-SHA $manifestFile.FullName)
        expectedSha256=$manifest.sha256; buildGuid=$manifest.build.buildGuid; fileCount=0 }
    if ($zipFile.Name -cne $manifest.archive -or $zipFile.Length -ne $manifest.archiveBytes -or
        $sha -ne $manifest.sha256 -or $manifest.build.target -ne 'StandaloneWindows64') {
        throw 'The selected ZIP does not match its Windows packaging validation manifest.'
    }
    $expected = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($item in $manifest.files) {
        $key = [string]$item.path
        if (!$key.StartsWith('ProjectF/',[StringComparison]::Ordinal) -or $key -match '(^|/)(\.|\.\.)(/|$)|[:\\]|^/|//$' -or
            $key.EndsWith('/') -or $item.sha256 -notmatch '^[a-fA-F0-9]{64}$' -or !$expected.TryAdd($key,$item)) {
            throw "Invalid or duplicate entry in packaging manifest: $key"
        }
    }
    if ($expected.Count -ne $manifest.verifiedFileCount -or !$expected.ContainsKey('ProjectF/ProjectF.exe')) {
        throw 'The package file manifest is incomplete.'
    }
    $extract = [IO.Directory]::CreateDirectory((Join-Path $run 'Extracted')).FullName
    $prefix = $extract + [IO.Path]::DirectorySeparatorChar
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $rows = [Collections.Generic.List[object]]::new()
    $zip = [IO.Compression.ZipFile]::OpenRead($zipFile.FullName)
    try {
        if ($zip.Entries.Count -ne $expected.Count) { throw 'ZIP and manifest entry counts differ.' }
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName
            if (!$expected.ContainsKey($name) -or !$seen.Add($name)) { throw "Unexpected or duplicate ZIP entry: $name" }
            $entryPath = [IO.Path]::GetFullPath((Join-Path $extract $name))
            if (!$entryPath.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) { throw "Invalid ZIP extraction path: $name" }
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($entryPath))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$entryPath,$false)
            $actual = Get-Item -LiteralPath $entryPath
            $actualHash = File-SHA $entryPath
            $spec = $expected[$name]
            if ($actual.Length -ne $spec.bytes -or $actualHash -ne $spec.sha256) { throw "Extracted file differs: $name" }
            $rows.Add([ordered]@{path=$name;bytes=$actual.Length;sha256=$actualHash})
        }
    } finally { $zip.Dispose() }
    $report.extractedFiles = $rows.ToArray()
    $report.archive.fileCount = $rows.Count
    $stamp = Get-Content -LiteralPath (Join-Path $extract 'ProjectF/ProjectF-build.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if (!$stamp.buildGuid -or $stamp.buildGuid -ne $manifest.build.buildGuid) { throw 'Extracted Unity build GUID mismatch.' }
    Write-Result
    (Get-Item -LiteralPath (Join-Path $extract 'ProjectF/ProjectF.exe')).FullName
}
function Match-Line([string[]]$Lines,[string]$Pattern,[string]$Label) {
    foreach ($line in $Lines) {
        $m = [regex]::Match($line,$Pattern,[Text.RegularExpressions.RegexOptions]::IgnoreCase)
        if ($m.Success) { return $m }
    }
    throw "Missing player evidence: $Label"
}
function Read-Image([string]$File,[int]$Width,[int]$Height,[bool]$CheckWorld=$false) {
    if (!(Test-Path -LiteralPath $File -PathType Leaf)) { throw "Screenshot missing: $File" }
    $bitmap = [Drawing.Bitmap]::new($File)
    try {
        if ($bitmap.Width -ne $Width -or $bitmap.Height -ne $Height) { throw "Unexpected screenshot size: $File ($($bitmap.Width)x$($bitmap.Height))" }
        $colors = [Collections.Generic.HashSet[int]]::new()
        $sum=0.0; $square=0.0; $magenta=0; $samples=0
        for ($y=4;$y -lt $Height;$y+=17) {
            for ($x=4;$x -lt $Width;$x+=17) {
                $p=$bitmap.GetPixel($x,$y)
                [void]$colors.Add((([int]$p.R -shr 3) -shl 10) -bor (([int]$p.G -shr 3) -shl 5) -bor ([int]$p.B -shr 3))
                $l=.2126*$p.R+.7152*$p.G+.0722*$p.B
                $sum+=$l; $square+=$l*$l; $samples++
                if ($p.R -gt 212 -and $p.B -gt 209 -and $p.G -lt 53) {$magenta++}
            }
        }
        $sd=[math]::Sqrt([math]::Max(0,$square/$samples-[math]::Pow($sum/$samples,2)))
        if ($colors.Count -lt 18 -or $sd -lt 7 -or $magenta/$samples -gt .25) { throw "Blank, damaged, or shader-error screenshot: $File" }
        $worldColors=[Collections.Generic.HashSet[int]]::new()
        if ($CheckWorld) {
            # Sample between the HUD and the central announcement so overlays cannot mask a lost world camera.
            for ($y=[int]($Height*.17);$y -lt $Height*.36;$y+=13) {
                for ($x=[int]($Width*.16);$x -lt $Width*.82;$x+=13) {
                    $p=$bitmap.GetPixel($x,$y)
                    [void]$worldColors.Add((([int]$p.R -shr 3) -shl 10) -bor (([int]$p.G -shr 3) -shl 5) -bor ([int]$p.B -shr 3))
                }
            }
            if ($worldColors.Count -lt 25) { throw "Raid camera lost the arena behind the HUD: $File" }
        }
        [ordered]@{path=$File;width=$Width;height=$Height;bytes=(Get-Item -LiteralPath $File).Length
            sha256=(File-SHA $File);colors=$colors.Count;worldColors=$worldColors.Count;lumaStd=[math]::Round($sd,2);magentaFraction=[math]::Round($magenta/$samples,5)}
    } finally { $bitmap.Dispose() }
}
function Free-Port {
    $udp=[Net.Sockets.UdpClient]::new([Net.IPEndPoint]::new([Net.IPAddress]::Loopback,0))
    try { $udp.Client.LocalEndPoint.Port } finally { $udp.Dispose() }
}
function Run-Session([string]$Name,[string]$Map,[string]$Hero,[int]$Rounds,[string]$Exe) {
    $out=[IO.Directory]::CreateDirectory((Join-Path $run $Name)).FullName
    $log=Join-Path $out 'Player.log'; $shot=Join-Path $out 'screen.png'
    $stats=[ordered]@{name=$Name;map=$Map;hero=$Hero;requestedRounds=$Rounds;status='running';startUtc=[DateTime]::UtcNow.ToString('o')
        endUtc=$null;elapsedSeconds=$null;arguments=@();exitCode=$null;port=$null;log=$log;logSha256=$null
        captures=@();roundResults=@();frames=$null;runtimeEvidence=@();errors=@()}
    $report.sessions.Add($stats);Write-Result
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $process=$null
    try {
        $argv=@('-batchmode','-force-d3d11','-screen-fullscreen','0','-screen-width','1920','-screen-height','1080',
            '-qa-profile',$report.qaProfile,'-logFile',$log)
        if ($Rounds -eq 0) { $argv+=@('-shot',$shot,'3','-quit','8') }
        else {
            $stats.port=Free-Port
            $argv+=@('-host','-qa-map',$Map,'-qa-port',([string]$stats.port),'-character',$Hero,
                '-autostart','1','-rounds',([string]$Rounds),'-timescale',([string]$SimulationSpeed),
                '-qalog','7','-frameqa','-shot',$shot,'18')
            if ($Map -eq 'TempestFoundry') { $argv+=@('-raidbot','-soundqa','-foundryviews',$out) }
            else { $argv+='-bot' }
        }
        $stats.arguments=$argv
        $start=[Diagnostics.ProcessStartInfo]::new()
        $start.FileName=$Exe; $start.WorkingDirectory=[IO.Path]::GetDirectoryName($Exe)
        $start.UseShellExecute=$false; $start.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
        foreach ($word in $argv) { $start.ArgumentList.Add($word) }
        $process=[Diagnostics.Process]::Start($start)
        if (!$process.WaitForExit($SessionTimeoutMinutes*60000)) {
            $process.Kill($true); [void]$process.WaitForExit(10000)
            throw "Session exceeded $SessionTimeoutMinutes minutes of wall time."
        }
        $stats.exitCode=$process.ExitCode
        if ($stats.exitCode -ne 0) { throw "Player exited with code $($stats.exitCode)." }
        $lines=@(Get-Content -LiteralPath $log -Encoding UTF8)
        $errors=@($lines | Where-Object { $_ -match '(?i)^\s*(?:[\w.]+Exception\b|(?:unhandled|unobserved) exception|fatal error|crash!!!|assertion failed|error initializing|shader error|\[(?:BETA|MATCH) QA\].*(?:failed|without a result|retained|incomplete|missing|unknown))' })
        if ($errors.Count) { throw ($errors -join ' | ') }
        $captureLog=Match-Line $lines ('^\[QA\] UI shot saved '+[regex]::Escape($shot)+' \(1920 x 1080, ([1-9]\d*) active canvases\)$') 'native title/HUD 1080p capture'
        $stats.runtimeEvidence+=@($captureLog.Value)
        $stats.captures+=@(Read-Image $shot 1920 1080)
        if ($Rounds) {
            $mapLog=Match-Line $lines ('^\[BETA QA\] map='+[regex]::Escape($Map)+' build='+[regex]::Escape($report.archive.buildGuid)+'$') 'packaged map and build GUID'
            $heroLog=Match-Line $lines ('^\[BETA QA\] hero='+[regex]::Escape($Hero)+' vertices=([1-9]\d*) pigment=2048 normal=2048 surface=1024$') 'rendered selected character with all textures'
            $net=Match-Line $lines '^\[QA\] server=True client=True players=1 .*phase=TeamBattle\b' 'one local host and its client'
            $ai=Match-Line $lines '^\[TEAM QA\] active=True .*bots=([1-9]\d*)\b' 'active AI combatants'
            $begins=@($lines | Where-Object {$_ -match '^\[TEAM QA\] match started: blue=5 red=5 objectives=3$'})
            if ($begins.Count -ne $Rounds) { throw "Expected $Rounds complete 5v5 starts; got $($begins.Count)." }
            $stats.runtimeEvidence+=@($mapLog.Value,$heroLog.Value,$net.Value,$ai.Value)
            for ($i=1;$i -le $Rounds;$i++) {
                $result=Match-Line $lines ("^\[MATCH QA\] round=$i winner=([01]) wounds=(\d+),(\d+)$") "round $i winner"
                $lobby=Match-Line $lines ("^\[MATCH QA\] round=$i clean lobby$") "round $i empty lobby"
                if ([array]::IndexOf($lines,$lobby.Value) -le [array]::IndexOf($lines,$result.Value)) {throw "Invalid round $i event ordering."}
                $stats.roundResults+=@([ordered]@{round=$i;winner=[int]$result.Groups[1].Value
                    wounds=@([int]$result.Groups[2].Value,[int]$result.Groups[3].Value);cleanLobby=$true})
            }
            [void](Match-Line $lines '^\[MATCH QA\] requested rounds complete$' 'all requested rounds completed')
            $timing=Match-Line $lines '^\[FRAME QA\] synchronized world camera, (.+) 1920x1080, samples=(\d+), mean=([\d.,]+)ms median=([\d.,]+)ms p95=([\d.,]+)ms$' 'GPU-synchronized frames from the 1080p world camera'
            function Number([string]$s) { [double]::Parse($s.Replace(',','.'),[Globalization.CultureInfo]::InvariantCulture) }
            $stats.frames=[ordered]@{gpu=$timing.Groups[1].Value;width=1920;height=1080;samples=[int]$timing.Groups[2].Value
                meanMs=(Number $timing.Groups[3].Value);medianMs=(Number $timing.Groups[4].Value);p95Ms=(Number $timing.Groups[5].Value)}
            if ($stats.frames.samples -lt 240 -or $stats.frames.medianMs -le 0 -or $stats.frames.p95Ms -lt $stats.frames.medianMs) {throw 'Incomplete GPU timing sample.'}
            $report.device.gpu=$stats.frames.gpu
            if ($Map -eq 'TempestFoundry') {
                $rally=Match-Line $lines '^\[RALLY\] issued Raid, allies=2$' 'two allied AI responding to the raid order'
                $arrival=Match-Line $lines '^\[RAID BOT\] reached altar distance=' 'the local fighter reaches the raid on foot or by vent'
                $hit=Match-Line $lines '^\[RAID BOT\] warden registered local hit state=' 'the Warden records damage from the local player'
                $exposed=Match-Line $lines '^\[TEMPEST\] both coils broken, core exposed$' 'boss exposed through coil breaks'
                $claimed=Match-Line $lines '^\[TEMPEST\] warden claimed team=[01] reward=\d+$' 'boss defeated and reward granted'
                $raid=Match-Line $lines '^\[RAID QA\] native raid claimant=[01], exposed=True$' 'natural exposed-and-defeated boss'
                $sound=Match-Line $lines '^\[SOUND QA\] events=11 clips=22 decoded=22 sampleRate=48000 library=.+$' 'eleven sound events and twenty-two decoded 48 kHz clips in the active library'
                $stats.runtimeEvidence+=@($rally.Value,$arrival.Value,$hit.Value,$exposed.Value,$claimed.Value,$raid.Value,$sound.Value)
                foreach($photo in 'raid-stagger','raid-collapse','raid-landing','raid-recovery') { $stats.captures+=@(Read-Image (Join-Path $out "$photo.png") 1920 1080 $true) }
                foreach($photo in 'foundry','south-gate','west-gallery','canyon-spillway','arach','raid-cover','fighter') {
                    $stats.captures+=@(Read-Image (Join-Path $out "$photo.png") 1280 720)
                }
            }
        }
        if (@($stats.captures.sha256 | Sort-Object -Unique).Count -ne $stats.captures.Count) { throw 'Different expected views have identical pixels/files.' }
        $stats.status='passed'
    } catch {
        $stats.status='failed';$stats.errors+=@($_.Exception.Message)
        $report.errors+=@("$Name — $($_.Exception.Message)")
    } finally {
        if ($process) { $process.Dispose() }
        if (Test-Path -LiteralPath $log -PathType Leaf) { $stats.logSha256=File-SHA $log }
        $stats.elapsedSeconds=[math]::Round($clock.Elapsed.TotalSeconds,2); $stats.endUtc=[DateTime]::UtcNow.ToString('o')
        Write-Result
    }
    Write-Host "$Name $($stats.status) in $($stats.elapsedSeconds)s"
}
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    Add-Type -AssemblyName System.Drawing.Common
    $exe=Read-Archive
    Write-Host "Verified $($report.archive.fileCount) unpacked files. Evidence: $run"
    Run-Session '01-Title' '' '' 0 $exe
    Run-Session '02-Foundry-Owl' 'TempestFoundry' 'owl' 2 $exe
    Run-Session '03-Arena-Fox' 'GuardianArena' 'fox' 1 $exe
    $shots=@($report.sessions | ForEach-Object {if ($_.captures.Count) { $_.captures[0].sha256 }})
    if ($shots.Count -eq 3 -and @($shots | Sort-Object -Unique).Count -ne 3) { $report.errors+=@('Title and match screenshots must show different frames.') }
} catch { $report.errors+=@($_.Exception.Message) }
finally {
    $report.status=if ($report.errors.Count) {'failed'} else {'passed'}
    $report.finishedUtc=[DateTime]::UtcNow.ToString('o')
    Write-Result
}
if ($report.status -ne 'passed') { throw "Windows beta failed. $($report.errors -join ' / ') Report: $reportPath" }
[pscustomobject]@{Result='Passed';SHA256=$report.archive.sha256;Report=$reportPath}
