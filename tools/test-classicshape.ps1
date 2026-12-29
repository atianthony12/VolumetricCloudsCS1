# Offline checks of Sky/ClassicShape.cs -- "Natural Classic clouds" (2026-11-17), the Classic layer's shape; the shader's
# LayerDensity is its twin. The class has no Unity dependency, so the SOURCE is compiled directly (as test-soft does), no
# game and no built DLL needed.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-classicshape.ps1
#
# What it guards: the shape is never over the old slab's cap at any height (no cloud grows taller, no core pushed up, the
# base stays), never where the map is under its cut (the footprint, the empty-sky skip and the rain stay inside), and is the
# plain slab over a closed deck; clouds and one cloud's humps differ in height over a level underside; the shader has the
# same numbers, once, for every style.

$source = Join-Path $PSScriptRoot "..\VolumetricClouds\Sky\ClassicShape.cs"
Add-Type -TypeDefinition (Get-Content $source -Raw)
Add-Type -TypeDefinition (Get-Content (Join-Path $PSScriptRoot "..\VolumetricClouds\Sky\HorizonHaze.cs") -Raw)

$C = [VolumetricClouds.Sky.ClassicShape]
$soft = 0.18
$failed = 0

function Check([string]$name, [bool]$ok, [string]$detail = "") {
    if ($ok) { Write-Host "ok    $name  $detail" }
    else { Write-Host "FAIL  $name  $detail"; $script:failed++ }
}

$heights = @(); for ($i = 0; $i -le 100; $i++) { $heights += $i * 0.01 }

# ---- the slab: what the lean program and a closed deck draw ----------------------------------------------
$same = $true; $worst = ""
for ($i = -20; $i -le 120; $i += 2) { foreach ($h in $heights) {
    $e = $i * 0.01
    $a = $C::Slab([float]$e, [float]$soft, [float]$h)
    $b = [math]::Max(0.0, [math]::Min(1.0, $e / $soft)) * [math]::Max(0.0, [math]::Min(1.0, $h * 5)) * [math]::Max(0.0, [math]::Min(1.0, (1 - $h) * 2.5))
    if ([math]::Abs($a - $b) -gt 1e-5) { $same = $false; $worst = "e $e h $h : $a vs $b" }
} }
Check "the slab is the shader's coverage x HeightShape" $same $worst

# ---- the soft rim -----------------------------------------------------------------------------------------
$wRim = $C::EdgeWiden(0.0001, $soft, 0.6); $wCore = $C::EdgeWiden(1.0, $soft, 0.6)
Check "rim: widest at the rim, the core's edge as before" ([math]::Abs($wRim - (1 + $C::RimSoftness)) -lt 0.01 -and $wCore -eq 1) "($wRim, $wCore)"
Check "rim: the same to 95% cover, none over a closed deck, between in between" ($C::EdgeWiden(0.05, $soft, 0.95) -eq $C::EdgeWiden(0.05, $soft, 0.3) -and $C::EdgeWiden(0.05, $soft, 1) -eq 1 -and $C::EdgeWiden(0.05, $soft, 0.975) -gt 1 -and $C::EdgeWiden(0.05, $soft, 0.975) -lt $C::EdgeWiden(0.05, $soft, 0.95))
$fall = $true; $p = 1e9
foreach ($i in 1..120) { $w = $C::EdgeWiden([float]($i * 0.01), [float]$soft, 0.6); if ($w -gt $p + 1e-6) { $fall = $false }; $p = $w }
Check "rim: never wider further in" $fall

# ---- the shader's numbers are this class's (LayerDensity and ClassicDome write them out) ---------------------
$hlsl = (Get-Content (Join-Path $PSScriptRoot "..\UnityProject\Assets\VolumetricClouds\CloudCommon.cginc") -Raw)
$inv = [Globalization.CultureInfo]::InvariantCulture
$lines = @(
    ("smoothstep({0}, {1:0.0}, _ClassicCover)" -f $C::BodyDeckFrom.ToString($inv), $C::BodyDeckTo),
    ("weight * {0:0.0} * (1.0 - inside)" -f $C::RimSoftness),
    ("lerp({0}, 1.0, saturate((weather - threshold) / max(0.05, {1} - threshold)))" -f $C::EdgeHeight.ToString($inv), $C::FullHeightAt.ToString($inv)),
    ("clamp(tall + {0} * (base - {1}), {2}, 1.0)" -f $C::CrownNoise.ToString($inv), $C::CrownMiddle.ToString($inv), $C::LowestCrown.ToString($inv)),
    ("return {0:0.0} * max(0.0, thicker - 1.0);" -f $C::CrownPerThickness),
    ("(weather - threshold) * ({0} / _Softness)" -f (1 / $C::Span).ToString($inv)))
$missing = @($lines | Where-Object { -not $hlsl.Contains($_) })
Check "the shader has the same numbers" ($missing.Count -eq 0) ($missing -join " | ")
# The other styles' layer has the shape too (1.7.1): one copy of it, for the extras' variant and the Classic style's.
Check "one shape for every style: the extras' variant and the Classic program share it" ($hlsl -match '#if defined\(VC_PLUS\) \|\| defined\(VC_CLASSIC\)\s+#define VC_SHAPED 1' -and -not $hlsl.Contains("_ClassicShape;"))

# ---- the body, at every cut the styles use -------------------------------------------------------------------
# $cut = the map's cut at about 86% cover; Mixed and Auto move it by place.
$cut = 0.37
$bounds = $true; $closed = $true; $under2 = $true; $level = $true; $w1 = ""; $w2 = ""; $w3 = ""
foreach ($crown in 0, 1.5, 3.75) { foreach ($cut in 0.2, 0.37, 0.74, 0.9) { foreach ($noise in 0.3, 0.62, 0.9) { foreach ($i in 0..20) {
    $h = $i * 0.05
    $prev = 0
    foreach ($j in 0..32) {
        $weather = $cut - 0.02 + $j * 0.02
        $e = $weather - $cut
        $d = $C::Body($weather, $cut, $soft, $h, 0.58, $noise, $crown)
        if ($d -lt $prev - 1e-6 -or $d -gt $C::HeightShape($h) + 1e-6 -or ($e -le 0 -and $d -ne 0)) { $bounds = $false; $w1 = "noise $noise h $h e $e" }
        $prev = $d
        # The shader skips the noise read where the full-height dome is empty: it must never be under the drawn one.
        $full = $C::Dome($C::Inside($e, $soft), $h, $crown)
        if ($d -gt $full + 1e-5) { $under2 = $false; $w2 = "noise $noise h $h e $e : $d over $full" }
        if ($h -le $C::Middle -and [math]::Abs($d - $full) -gt 1e-5) { $level = $false; $w3 = "noise $noise h $h e $e" }
        if ([math]::Abs($C::Body($weather, $cut, $soft, $h, 1, $noise, $crown) - $C::Slab([float]$weather - [float]$cut, $soft, $h)) -gt 1e-6) { $closed = $false }
    }
} } } }
$cut = 0.37
Check "Classic body stays inside the layer and grows monotonically with weather" $bounds $w1
Check "Classic body preserves a closed deck" $closed
Check "Classic body: never over the full-height dome (the shader's skipped noise read misses nothing)" $under2 $w2
Check "Classic body: the noise and the height never move the underside" $level $w3
Check "Classic body replaces the vertical shoulder with a taper" ($C::Body($cut + 0.10, $cut, $soft, 0.55, 0.58, 0.62, 0) -lt $C::Body($cut + 0.10, $cut, $soft, 0.25, 0.58, 0.62, 0))
function Top([double]$weather, [double]$noise) { $t = 0.0; foreach ($h in $heights) { if ($C::Body($weather, $cut, $soft, $h, 0.86, $noise, 0) -gt 0.3) { $t = $h } }; return $t }
$lowCloud = Top ($cut + 0.18) 0.62; $highCloud = Top ($cut + 0.38) 0.62
$lowHump = Top ($cut + 0.28) 0.55; $highHump = Top ($cut + 0.28) 0.75
Check "Classic clouds: a small one stands lower than a big one" ($lowCloud -lt $highCloud - 0.1) "($lowCloud vs $highCloud of the layer)"
Check "Classic clouds: one cloud's crown rises and falls with the noise" ($lowHump -lt $highHump - 0.1) "($lowHump vs $highHump)"
$partly = $C::Body($cut + 0.3, $cut, $soft, 0.7, 0.95, 0.62, 0); $open = $C::Body($cut + 0.3, $cut, $soft, 0.7, 0.86, 0.62, 0)
# Beside the other styles' clouds (1.7.1): the crown narrows with the layer's thickness, the widest level and the base don't.
$base = $true; $narrow = $true
foreach ($i in 0..20) { $h = $i * 0.05; foreach ($j in 1..30) { $n = $j * 0.03
    $a = $C::Dome($n, $h, 0); $b = $C::Dome($n, $h, $C::Crown(1.75))
    if ($h -le $C::Middle -and $a -ne $b) { $base = $false }
    if ($b -gt $a + 1e-6) { $narrow = $false } } }
Check "thicker layer: the base and the widest level stay, the crown is never wider" ($base -and $narrow -and $C::Dome(0.6, 0.6, $C::Crown(1.75)) -lt $C::Dome(0.6, 0.6, 0) - 0.1)
Check "thicker layer: nothing narrows at the slider's thickness or under" ($C::Crown(1) -eq 0 -and $C::Crown(0.25) -eq 0 -and $C::Crown(1.75) -eq 3.75)
Check "Classic clouds: the shape holds up to 95% cover" ($partly -eq $open)
$smooth = $true
foreach ($cover in 0,0.58,0.84,1) {
    $prev = 1
    foreach ($i in 0..300) {
        $f = [VolumetricClouds.Sky.HorizonHaze]::At(555, $i / 1000.0, $cover)
        if ($f -gt $prev -or $f -lt 0 -or $prev - $f -gt 0.02) { $smooth = $false }
        $prev = $f
    }
}
Check "horizon haze follows elevation smoothly" $smooth
Check "horizon haze spares near banks and cameras in or above the deck" ([VolumetricClouds.Sky.HorizonHaze]::At(100, 0.1, 1) -eq 0 -and [VolumetricClouds.Sky.HorizonHaze]::At(0, 0, 1) -eq 0 -and [VolumetricClouds.Sky.HorizonHaze]::At(-50, -0.1, 1) -eq 0)

$H = [VolumetricClouds.Sky.HorizonHaze]
Check "horizon haze: none in an empty sky, all there from 20% cover" ($H::Strength(0, 0) -eq 0 -and $H::Strength(0.2, 0) -eq 1 -and $H::Strength(1, 0) -eq 1)
Check "horizon haze: gone with Curved clouds all in, half with them half in" ($H::Strength(0.9, 1) -eq 0 -and [Math]::Abs($H::Strength(0.9, 0.5) - 0.5) -lt 1e-6)
Check "horizon haze: the air never gets whiter with Cloud brightness in an open sky, all of it in a closed one" ([Math]::Abs($H::Air(0.4, 2.75, 1) * 2.75 - 1) -lt 1e-6 -and $H::Air(0.4, 0.5, 1) -eq 1 -and [Math]::Abs($H::Air(1, 2, 1) - 1) -lt 1e-6)
Check "horizon haze: the same air under every cloud style in an open sky" ([Math]::Abs($H::Air(0.4, 2.4, 0.6) * 2.4 * 0.6 - 1) -lt 1e-6 -and [Math]::Abs($H::Air(1, 2, 0.6) - 1) -lt 1e-6)
$near = $true; $falls = $true; $closed = $true; $more = $true; $prev = 1
foreach ($t in 0..300) {
    $m = $t * 100.0; $old = [Math]::Pow(1 - $m / 30000, 2); $new = $H::Late($m, 30000, $H::LateShare(0.5))
    if ($m -le 4000 -and [Math]::Abs($new - $old) -gt 1e-5) { $near = $false }
    if ($new - $prev -gt 0.02) { $falls = $false }
    if ($new -lt $old - 1e-5) { $more = $false }
    if ([Math]::Abs($H::Late($m, 30000, $H::LateShare(1)) - $old) -gt 1e-5) { $closed = $false }
    $prev = $new
}
Check "distance fade: the near clouds and a closed sky as they were, the far ones never less, no step" ($near -and $closed -and $more -and $falls)
Check "distance fade: nothing left at the reach" ($H::Late(30000, 30000, 1) -eq 0 -and $H::Late(40000, 30000, 1) -eq 0)

# From the clouds' height and over them (1.7.0; the shader's Aloft and AirAloft).
Check "from the city nothing of the view from above runs, from the base up all of it" ($H::Aloft(1020, 1300) -eq 0 -and $H::Aloft(200, 1300) -eq 0 -and $H::Aloft(1300, 1300) -eq 1 -and $H::Aloft(5000, 1300) -eq 1)
$one = $true; foreach ($y in 1000..1320) { if ([Math]::Abs($H::Aloft($y, 1300) + $H::At(1300 - $y, 0, 1) - 1) -gt 1e-5) { $one = $false } }
Check "the haze from below goes exactly as the view from above comes in" $one
Check "the deck's grey goes with the climb: none under it, all from the layer's middle" ($H::AboveDeck(1020, 1300, 2000) -eq 0 -and $H::AboveDeck(1650, 1300, 2000) -eq 1 -and $H::AboveDeck(1300, 1300, 2000) -gt 0.2 -and $H::AboveDeck(1300, 1300, 2000) -lt 0.7 -and $H::AboveDeck(1300, 1300, 1300) -eq 1)
Check "over a closed deck the air is an open sky's" ([Math]::Abs($H::Air(1, 2.5, 1, 1) * 2.5 - 1) -lt 1e-6 -and $H::Air(1, 2.5, 1, 0) -eq $H::Air(1, 2.5, 1) -and $H::Air(0.4, 2.5, 1, 1) -eq $H::Air(0.4, 2.5, 1))
$none = $true; foreach ($m in 0..864) { if ($H::PastMap($m * 10.0) -ne 0) { $none = $false } }
Check "the air behind the clouds from above: none anywhere on the map (8640 m), all of it 21 km out" ($none -and $H::PastMap(9500) -gt 0 -and $H::PastMap(9500) -lt 0.05 -and $H::PastMap(14820) -gt 0.49 -and $H::PastMap(14820) -lt 0.51 -and $H::PastMap(21000) -eq 1)
Check "the air at night: darker only from the clouds' height up, by day never" ($H::NightAir(1, 0, 0.2) -eq 1 -and $H::NightAir(0, 1, 0.2) -eq 1 -and [Math]::Abs($H::NightAir(1, 1, 0.2) - 0.2) -lt 1e-6)
$clear = $true; $grows = $true; $prev = 0
foreach ($m in 0..300) { $a = $H::AirAloft($m * 100.0, 3000, 1000); if ($a -lt $prev) { $grows = $false }; if ($m -le 90 -and $a -ne 0) { $clear = $false }; $prev = $a }
Check "the air from above: none over the map near by, all of it 21 km out (under two repeats of the pattern)" ($clear -and $grows -and $H::AirAloft(21000, 3000, 1000) -eq 1 -and $H::AirAloft(0, 26500, 1000) -eq 1)

if ($failed -gt 0) { Write-Host "$failed FAILED"; exit 1 }
Write-Host "all passed"
