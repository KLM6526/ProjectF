$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = @{
    VFX_HitSpark_01 = @(1024,1024)
    VFX_SlashArc_01 = @(512,256)
    VFX_Telegraph_Circle_01 = @(1024,1024)
    VFX_ImpactRing_01 = @(1024,1024)
    VFX_DashStreak_01 = @(256,64)
    VFX_PerfectDodge_01 = @(512,512)
    VFX_Debris_01 = @(1024,1024)
}
foreach ($name in $sizes.Keys) {
    $bitmap = [System.Drawing.Bitmap]::new((Join-Path $PSScriptRoot "$name.png"))
    try {
        if ($bitmap.Width -ne $sizes[$name][0] -or $bitmap.Height -ne $sizes[$name][1]) { throw "$name dimensions failed" }
        $transparent = 0; $visible = 0; $nonGray = 0; $lastCell = 0
        for ($y=0; $y -lt $bitmap.Height; $y++) {
            for ($x=0; $x -lt $bitmap.Width; $x++) {
                $pixel = $bitmap.GetPixel($x,$y)
                if ($pixel.R -ne $pixel.G -or $pixel.G -ne $pixel.B) { $nonGray++ }
                if ($pixel.A -eq 0) { $transparent++ } else {
                    $visible++
                    if ($x -ge 768 -and $y -ge 768) { $lastCell++ }
                }
            }
        }
        if ($nonGray -ne 0 -or $transparent -eq 0 -or $visible -eq 0) { throw "$name grayscale/alpha failed" }
        Write-Output "$name PASS dimensions/grayscale/alpha; visible=$visible transparent=$transparent"
        if ($name -in @('VFX_HitSpark_01','VFX_Debris_01')) {
            if ($lastCell -ne 0) { Write-Warning "$name frame 16 still contains $lastCell nontransparent pixels" }
            else { Write-Output "$name PASS frame 16 fully transparent" }
        }
    } finally { $bitmap.Dispose() }
}
