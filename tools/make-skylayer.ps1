# The sky layer's pictures (1.5.0): cuts the clouds out of photographed skies (Poly Haven's CC0 HDRIs,
# unclipped .hdr panoramas) with tools/SkyLayerMaker.cs, and writes one grey picture per sky -- how
# much cloud there is in each direction, the upper half only, the top row straight up -- plus a check
# picture of each (the photo, the cut, the cut over a plain sky).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\make-skylayer.ps1 -Source <folder of .hdr> [-Out VolumetricClouds\Resources\SkyLayer] [-Width 4096] [-Quality 90]
#
# The .hdr files are not in the repo (25 MB each at 4K): download <id>_4k.hdr from polyhaven.com into
# -Source. 4096 wide is all a 4K photo holds (its upper half, at full size; 2048 looked blurry in-game,
# 2026-10-13). -Out gets what ships: <name>.jpg at quality 90 (85 until 1.7.0), the mod's size in mind (a PNG of the
# same picture is 3-4x larger; the author's cap 2026-10-12: the whole mod around 5 MB at most).
# Without -Out the pictures go to the check folder only.

param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Check = (Join-Path $Source "..\check"),
    [string]$Out,
    [int]$Width = 4096,
    [int]$Quality = 90,
    # 1.7.0: the clouds' own light and shade in the photo (SkyLayerMaker.Shade), <name>-shade.jpg beside each picture.
    # Broad shapes: half the width is plenty.
    [int]$ShadeWidth = 2048,
    [int]$ShadeQuality = 80,
    [string[]]$Only,
    [switch]$Views,
    # 2026-11-15 (the author: "more high definition"): which Poly Haven size the sources are, <id>_<Res>.hdr.
    # 8k sources with -Width 8192 = their upper half at full size.
    [string]$Res = "4k"
)

# The skies: what the mod calls each picture, the Poly Haven name, where the cloud starts fading in
# over the horizon (degrees; it takes 3 more; anything standing higher is found and painted over),
# how far round the photo's sun its glare is taken for sky (degrees; 0 = the disc only), and how far
# round it the cloud is filled in smoothly from round it (degrees; 0 = the disc and its glare's core),
# and whether its starburst's rays and veil are taken out (2026-10-13: they showed in-game).
# 1.7.0: Belly = how strongly cloud darker than the clear sky behind it counts as cloud (SkyLayerMaker.Belly: grey
# undersides came out see-through); Fade = degrees the cloud takes to come in over the horizon (3 without it);
# Fix = boxes repainted with the same rows of the picture some columns away, or with nothing (x0, y0, x1, y1, columns
# or 0, soft edge across, soft edge up; texels of 4096 x 1024, row 0 straight up): poles, masts, trees and buildings the
# skyline search missed, its smears, the filled sun, the glow on the horizon that is no cloud.
$skies = @(
    @{ Name = "cirrus-2";  Id = "malagas_ferry_road";          Cut = 1.5; SunClear = 16; SunFill = 0;  Rays = $true
       Fix = @(@(309, 948, 329, 980, 34, 8, 8), @(3490, 962, 3560, 988, 90, 8, 8), @(2320, 780, 2640, 905, 0, 30, 16), @(930, 938, 2840, 1023, 0, 60, 14)) },
    @{ Name = "sheep-1";   Id = "umhlanga_sunrise";            Cut = 4.5; Fade = 5.0; SunClear = 8;  SunFill = 0;  Rays = $false
       Fix = @(,@(500, 908, 890, 1023, -480, 50, 12)) },
    @{ Name = "sheep-2";   Id = "citrus_orchard_road_puresky"; Cut = 2.5; SunClear = 0;  SunFill = 0;  Rays = $false
       Fix = @(@(1500, 945, 3700, 1023, 0, 250, 60), @(2130, 675, 2440, 745, -640, 50, 24), @(2405, 750, 2525, 805, 170, 24, 20)) },
    @{ Name = "far-1";     Id = "rosendal_plains_2";           Cut = 1.5; SunClear = 25; SunFill = 0;  Rays = $true
       Fix = @(@(500, 932, 1660, 1023, 1900, 40, 14), @(2000, 940, 2400, 1023, 700, 40, 14)) },
    @{ Name = "far-2";     Id = "quarry_cloudy";               Cut = 1.5; SunClear = 0;  SunFill = 0;  Rays = $false; Belly = 3.0
       Fix = @(,@(0, 895, 1270, 1023, 1240, 90, 24)) },
    @{ Name = "layers-1";  Id = "cloud_layers";                Cut = 1.5; SunClear = 0;  SunFill = 13; Rays = $false
       Fix = @(@(2684, 925, 2744, 1005, 90, 12, 10), @(3450, 846, 4106, 1023, -2190, 60, 36), @(0, 940, 900, 1023, 1100, 40, 12), @(3330, 215, 3890, 515, -3500, 120, 60)) },
    # Not shipped since 1.7.0: never shown (SkyLayerMix.KindPicks; a filled sun, a pale wedge), 1 MB of the mod.
    @{ Name = "cirrus-1";  Id = "cayley_lookout";              Cut = 3.0; SunClear = 0;  SunFill = 6;  Rays = $false; Skip = $true },
    @{ Name = "cirrus-3";  Id = "limpopo_golf_course";         Cut = 1.5; SunClear = 0;  SunFill = 0;  Rays = $false; Skip = $true },
    # 2026-11-15, more variety (the author's four picks of Poly Haven's pure skies).
    @{ Name = "far-3";     Id = "kloofendal_48d_partly_cloudy_puresky"; Cut = 1.0; SunClear = 0; SunFill = 0; Rays = $false; Ground = $false; Skip = $true },
    @{ Name = "sheep-3";   Id = "sunflowers_puresky";          Cut = 1.0; SunClear = 0;  SunFill = 0;  Rays = $false; Ground = $false; Skip = $true },
    @{ Name = "layers-2";  Id = "wasteland_clouds_puresky";    Cut = 1.0; SunClear = 0;  SunFill = 0;  Rays = $false; Ground = $false; Skip = $true },
    @{ Name = "layers-3";  Id = "kloofendal_overcast_puresky"; Cut = 1.0; SunClear = 0;  SunFill = 0;  Rays = $false; Ground = $false; Skip = $true }
)

Add-Type -Path (Join-Path $PSScriptRoot "SkyLayerMaker.cs") -ReferencedAssemblies System.Drawing
New-Item -ItemType Directory -Force $Check | Out-Null
if ($Out) { New-Item -ItemType Directory -Force $Out | Out-Null }

$total = 0
foreach ($s in $skies) {
    if ($Only) { if ($Only -notcontains $s.Name) { continue } } elseif ($s.Skip) { continue }
    $hdr = Join-Path $Source ($s.Id + "_" + $Res + ".hdr")
    if (-not (Test-Path $hdr)) { Write-Host "MISSING $hdr"; continue }

    $watch = [Diagnostics.Stopwatch]::StartNew()
    $sky = [SkyLayerMaker]::ReadUpperHalf($hdr)
    # A pure sky (no ground in the photo): no ground search (its low clouds were taken for hills).
    [SkyLayerMaker]::SkylineMax = $(if ($s.Ground -eq $false) { 0.0 } else { 20.0 })
    [SkyLayerMaker]::Belly = $(if ($s.Belly) { [float]$s.Belly } else { 0.0 })
    $fade = $(if ($s.Fade) { [float]$s.Fade } else { [float]3.0 })
    $cut = [SkyLayerMaker]::Extract($sky, [float]$s.Cut, $fade, [float]$s.SunClear, [float]$s.SunFill, [bool]$s.Rays)
    $shade = [SkyLayerMaker]::Shade($sky, $cut, $ShadeWidth, ($ShadeWidth / 4))
    foreach ($f in $s.Fix) {
        [SkyLayerMaker]::Clone($cut.Cloud, $cut.Width, $cut.Height, 4096, $f[0], $f[1], $f[2], $f[3], $f[4], $f[5], $f[6])
        if ($f[4] -ne 0) { [SkyLayerMaker]::Clone($shade, $ShadeWidth, ($ShadeWidth / 4), 4096, $f[0], $f[1], $f[2], $f[3], $f[4], $f[5], $f[6]) }
    }
    [SkyLayerMaker]::Calm($cut.Cloud, $cut.Width, $cut.Height, 0.12)
    $h = $Width / 4
    $small = [SkyLayerMaker]::Downsample($cut.Cloud, $cut.Width, $cut.Height, $Width, $h)
    $png = Join-Path $Check ($s.Name + ".png")
    $bytes = [SkyLayerMaker]::SaveGray($small, $Width, $h, $png)
    $jpg = [SkyLayerMaker]::SaveGrayJpeg($small, $Width, $h, (Join-Path $Check ($s.Name + ".jpg")), $Quality)
    [SkyLayerMaker]::SaveCheck($sky, $cut, 1024, 256, (Join-Path $Check ($s.Name + "-check.png")))
    if ($Views) {
        # What a 2560 x 1440 screen shows of it, looking 10 degrees up (the game's fov, 45 degrees tall):
        # the stored size against the photo's own.
        [SkyLayerMaker]::SaveView($small, $Width, $h, 2560, 1440, 200, 10, 45, (Join-Path $Check ($s.Name + "-view-" + $Width + ".png")))
        [SkyLayerMaker]::SaveView($cut.Cloud, $cut.Width, $cut.Height, 2560, 1440, 200, 10, 45, (Join-Path $Check ($s.Name + "-view-full.png")))
    }
    $shadeJpg = [SkyLayerMaker]::SaveGrayJpeg($shade, $ShadeWidth, ($ShadeWidth / 4), (Join-Path $Check ($s.Name + "-shade.jpg")), $ShadeQuality)
    if ($Out) { foreach ($part in "", "-shade") { Copy-Item (Join-Path $Check ($s.Name + $part + ".jpg")) (Join-Path $Out ($s.Name + $part + ".jpg")) -Force } }
    $total += $jpg + $shadeJpg

    $mean = 0.0; foreach ($v in $small) { $mean += $v }; $mean /= $small.Length
    "{0,-9} {1,-28} png {2,7:N0} B  jpg {3,7:N0} + {7,6:N0} B  cloud {4,4:P0}  {5:N1} s  {6}" -f $s.Name, $s.Id, $bytes, $jpg, $mean, $watch.Elapsed.TotalSeconds, $cut.Notes, $shadeJpg
}
"total jpg {0:N0} bytes" -f $total
