param(
    [string]$ArchiveName = 'ProjectF-Windows-x64.zip',
    [string[]]$TestResults = @(),
    [string[]]$PlayerLogs = @()
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$build = Get-Item -LiteralPath (Join-Path $project 'Builds/TempestFoundry')
if ([IO.Path]::GetFileName($ArchiveName) -ne $ArchiveName -or [IO.Path]::GetExtension($ArchiveName) -ne '.zip') {
    throw 'ArchiveName must be a zip filename in Builds.'
}
$rootEntry = 'ProjectF/'
$archive = Join-Path $build.Parent.FullName $ArchiveName
$stem = [IO.Path]::GetFileNameWithoutExtension($ArchiveName)
if ((Test-Path -LiteralPath $archive) -or (Test-Path -LiteralPath "$archive.validation.json")) {
    $next = "$stem-$([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))-$([guid]::NewGuid().ToString('N').Substring(0,6)).zip"
    $archive = Join-Path $build.Parent.FullName $next
}
foreach ($required in 'ProjectF.exe','UnityPlayer.dll','ProjectF_Data/level0','ProjectF_Data/level1',
        'ProjectF_Data/globalgamemanagers','ProjectF_Data/sharedassets0.assets','ProjectF-build.json',
        'OFL-DoHyeon.txt','Credits.txt','플레이 안내.txt') {
    $item = Get-Item -LiteralPath (Join-Path $build.FullName $required)
    if ($item.PSIsContainer -or $item.Length -eq 0) { throw "Missing or empty $required" }
}
if (!(Test-Path -LiteralPath (Join-Path $build.FullName 'GameAssembly.dll'))) {
    foreach ($relative in 'ProjectF_Data/Managed/ProjectF.dll','MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll') {
        if ((Get-Item -LiteralPath (Join-Path $build.FullName $relative)).Length -lt 1) { throw "Empty $relative" }
    }
}
$stamp = Get-Content -LiteralPath (Join-Path $build.FullName 'ProjectF-build.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($stamp.target -ne 'StandaloneWindows64' -or !$stamp.buildGuid -or @($stamp.fingerprints).Count -lt 1) {
    throw 'Invalid Windows build stamp.'
}
foreach ($file in $stamp.fingerprints) {
    $actual = Get-FileHash -LiteralPath (Join-Path $build.FullName $file.path) -Algorithm SHA256
    if ($actual.Hash -ne $file.sha256) { throw "File changed after Unity finished the build: $($file.path)" }
}
function EvidenceFile([string]$path) {
    if ([IO.Path]::IsPathRooted($path)) { return Get-Item -LiteralPath $path }
    return Get-Item -LiteralPath (Join-Path $project $path)
}
$tests = @(foreach ($path in $TestResults) {
    $result = EvidenceFile $path
    [xml]$xml = Get-Content -LiteralPath $result.FullName -Encoding UTF8 -Raw
    $run = $xml.DocumentElement
    if ($run.LocalName -ne 'test-run' -or $run.GetAttribute('result') -ne 'Passed' -or [int]$run.GetAttribute('total') -lt 1) {
        throw "Unsuccessful NUnit result: $path"
    }
    [ordered]@{ file=$result.Name; sha256=(Get-FileHash -LiteralPath $result.FullName).Hash;
        passed=[int]$run.GetAttribute('passed'); failed=[int]$run.GetAttribute('failed'); skipped=[int]$run.GetAttribute('skipped') }
})
$players = @(foreach ($path in $PlayerLogs) {
    $log = EvidenceFile $path
    $lines = @(Get-Content -LiteralPath $log.FullName -Encoding UTF8)
    [ordered]@{ file=$log.Name; sha256=(Get-FileHash -LiteralPath $log.FullName).Hash;
        completeRounds=@($lines | Where-Object { $_ -match '^\[MATCH QA\] round=\d+ clean lobby$' }).Count;
        roundsCompleted=$lines.Contains('[MATCH QA] requested rounds complete');
        assertions=@($lines | Where-Object { $_ -match '^\[(FRAME|RAID|MATCH) QA\]' }) }
})
$files = @(Get-ChildItem -LiteralPath $build.FullName -File -Recurse | Where-Object {
    $_.FullName -notlike '*DoNotShip*' -and $_.Extension -notin '.pdb','.log' -and $_.Name -ne 'FishNet.SDK.Id'
} | Sort-Object FullName)
$temporary = "$archive.$([guid]::NewGuid().ToString('N')).partial"
$temporaryJson = "$temporary.json"
try {
    $zip = [IO.Compression.ZipFile]::Open($temporary, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($build.FullName.Length + 1).Replace('\','/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName,
                "$rootEntry$relative", [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
    $read = [IO.Compression.ZipFile]::OpenRead($temporary)
    try {
        if ($read.Entries.Count -ne $files.Count) { throw 'Archive entry count mismatch' }
        $checks = @(foreach ($entry in $read.Entries) {
            $relative = $entry.FullName.Substring($rootEntry.Length)
            $source = Get-Item -LiteralPath (Join-Path $build.FullName $relative)
            if ($source.Length -ne $entry.Length) { throw "Archive length mismatch: $relative" }
            $stream = $entry.Open()
            try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
            if ($hash -ne (Get-FileHash -LiteralPath $source.FullName -Algorithm SHA256).Hash) { throw "Archive mismatch: $relative" }
            [ordered]@{ path=$entry.FullName; bytes=$entry.Length; sha256=$hash.ToLowerInvariant() }
        })
    } finally { $read.Dispose() }
    $archiveHash = (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash.ToLowerInvariant()
    $report = [ordered]@{
        archive=[IO.Path]::GetFileName($archive); sha256=$archiveHash; archiveBytes=(Get-Item -LiteralPath $temporary).Length;
        verifiedUtc=[DateTime]::UtcNow.ToString('o'); build=$stamp; tests=$tests; playerLogs=$players;
        verifiedFileCount=$checks.Count; files=$checks
    }
    [IO.File]::WriteAllText($temporaryJson,($report | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
    Move-Item -LiteralPath $temporary -Destination $archive
    Move-Item -LiteralPath $temporaryJson -Destination "$archive.validation.json"
    [pscustomobject]@{ Path=$archive; SHA256=$archiveHash; Files=$checks.Count; Validation="$archive.validation.json" }
} finally {
    foreach ($part in $temporary,$temporaryJson) {
        if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part }
    }
}
