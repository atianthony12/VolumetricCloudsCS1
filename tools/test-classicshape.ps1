# Offline checks of Sky/ClassicShape.cs -- "Natural Classic clouds" (2026-11-17), the Classic layer's shape; the shader's
# LayerDensity is its twin. The class has no Unity dependency, so the SOURCE is compiled directly (as test-soft does), no
# game and no built DLL needed.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-classicshape.ps1
#
# What it guards: the row at 0 is the old slab number for number (nobody's clouds change); at any row the shape is never
# over the old slab at any height (no cloud grows taller or denser, no core pushed up, the base stays), never where the
# old shape had no cloud (the footprint, the empty-sky skip and the rain stay inside), and at the widest level where the
# map is over its cut the cloud is still there (the footprint from below holds); a cloud thickens towards its middle (a
# dome) and its underside comes down as it does; every row lies between the old shape and the new one.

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

function Old([double]$e, [double]$h) {
    $cov = [math]::Max(0.0, [math]::Min(1.0, $e / $soft))
    return [float]($cov * $C::HeightShape([float]$h))
}

$excesses = @(); for ($i = -20; $i -le 120; $i++) { $excesses += $i * 0.01 }
$heights = @(); for ($i = 0; $i -le 100; $i++) { $heights += $i * 0.01 }

# ---- the row at 0: the old slab, number for number ---------------------------------------------------
$same = $true; $worst = ""
foreach ($e in $excesses) { foreach ($h in $heights) {
    $a = $C::Shaped([float]$e, [float]$soft, [float]$h, [float]0)
    $b = [float]([math]::Max(0.0, [math]::Min(1.0, [float]$e / [float]$soft)) * $C::HeightShape([float]$h))
    # (PowerShell multiplies the two floats in doubles: one float rounding apart at most.)
    if ([math]::Abs($a - $b) -gt 1e-6) { $same = $false; $worst = "e $e h $h : $a vs $b" }
} }
Check "row 0 = the old slab (141 x 101 points, within one float rounding)" $same $worst

# ---- never over the old slab, never outside its footprint --------------------------------------------
$under = $true; $inside = $true; $w1 = ""; $w2 = ""
foreach ($row in 0.25, 0.5, 0.75, 1.0) { foreach ($e in $excesses) { foreach ($h in $heights) {
    $s = $C::Shaped([float]$e, [float]$soft, [float]$h, [float]$row)
    if ($s -gt $C::HeightShape([float]$h) + 1e-6) { $under = $false; $w1 = "row $row e $e h $h : $s" }
    if ($e -le 0 -and $s -ne 0) { $inside = $false; $w2 = "row $row e $e h $h : $s" }
} } }
Check "never denser than the old slab at any height (never taller, the base stays)" $under $w1
Check "nothing where the map is at or under its cut (footprint, skip and rain inside)" $inside $w2

# ---- the footprint at the widest level ----------------------------------------------------------------
$mid = $C::Middle
$there = $true; $w = ""
foreach ($e in $excesses) {
    if ($e -le 0) { continue }
    $n = $C::Natural([float]$e, [float]$soft, [float]$mid)
    $o = Old $e $mid
    if (-not ($n -gt 0) -or $n -lt $o - 1e-6) { $there = $false; $w = "e $e : new $n old $o" }
}
Check "at the widest level as dense as the old shape wherever the map is over its cut" $there $w

# ---- the dome: thickness grows towards the middle, the underside comes down ---------------------------
function Thickness([double]$e, [double]$row) {
    $n = 0; $low = 1.0; $top = 0.0
    foreach ($h in $heights) { if ($C::Shaped([float]$e, [float]$soft, [float]$h, [float]$row) -gt 0.02) { $n++; if ($h -lt $low) { $low = $h }; if ($h -gt $top) { $top = $h } } }
    return @($n, $low, $top)
}
$grows = $true; $comesDown = $true; $prev = @(0, 1.0, 0.0); $w = ""
foreach ($e in $excesses) {
    if ($e -le 0) { continue }
    $t = Thickness $e 1.0
    if ($t[0] -lt $prev[0]) { $grows = $false; $w = "thinner at e $e ($($t[0]) < $($prev[0]))" }
    if ($t[0] -gt 0 -and $prev[0] -gt 0 -and $t[1] -gt $prev[1] + 1e-9) { $comesDown = $false; $w = "base rises at e $e" }
    $prev = $t
}
Check "row 100: a cloud thickens towards its middle" $grows $w
Check "row 100: its underside comes down towards its middle" $comesDown $w
$rim = Thickness 0.05 1.0; $rimOld = Thickness 0.05 0.0
$core = Thickness 1.0 1.0; $coreOld = Thickness 1.0 0.0
Check "row 100: near the edge (0.05 over the cut) thinner than the old slab" ($rim[0] -lt $rimOld[0]) "($($rim[0]) vs $($rimOld[0]) of 101 levels; base $($rim[1]) vs $($rimOld[1]), top $($rim[2]) vs $($rimOld[2]))"
Check "row 100: deep inside (1.0 over the cut) the old slab's thickness" ($core[0] -eq $coreOld[0]) "($($core[0]) vs $($coreOld[0]))"

# ---- each height grows with the map; a row between lies between ----------------------------------------
$mono = $true; $between = $true; $w1 = ""; $w2 = ""
foreach ($h in $heights) {
    $p = -1.0
    foreach ($e in $excesses) {
        $n = $C::Natural([float]$e, [float]$soft, [float]$h)
        if ($n -lt $p - 1e-7) { $mono = $false; $w1 = "h $h e $e" }
        $p = $n
        $o = Old $e $h
        $half = $C::Shaped([float]$e, [float]$soft, [float]$h, [float]0.5)
        if ($half -lt [math]::Min($o, $n) - 1e-6 -or $half -gt [math]::Max($o, $n) + 1e-6) { $between = $false; $w2 = "h $h e $e" }
    }
}
Check "the new shape never shrinks as the map rises (at every height)" $mono $w1
Check "the row at 50% lies between the old shape and the new" $between $w2

# ---- the soft rim -----------------------------------------------------------------------------------------
Check "rim: none with the row at 0, at any cover" ($C::RimAt(0, 0.3) -eq 0 -and $C::RimAt(0, 0.9) -eq 0)
Check "rim: the edge exactly 1x with no rim" ($C::EdgeWiden(0.05, $soft, 0) -eq 1 -and $C::EdgeWiden(-0.1, $soft, 0) -eq 1)
$r0 = $C::RimAt(1, 0.5); $rD = $C::RimAt(1, $C::DeckTo); $rM = $C::RimAt(1, 0.9)
Check "rim: full under the deck's start, none over a closed deck, between in between" ([math]::Abs($r0 - $C::RimSoftness) -lt 1e-6 -and $rD -eq 0 -and $rM -gt 0 -and $rM -lt $r0) "($r0, $rM, $rD)"
Check "rim: the row scales it" ([math]::Abs($C::RimAt(0.5, 0.5) - 0.5 * $r0) -lt 1e-6)
$wRim = $C::EdgeWiden(0.001, $soft, $r0); $wCore = $C::EdgeWiden(1.0, $soft, $r0)
Check "rim: widest at the rim, the core's edge as before" ([math]::Abs($wRim - (1 + $r0)) -lt 0.01 -and $wCore -eq 1) "($wRim, $wCore)"
$fall = $true; $p = 1e9
foreach ($e in $excesses) { if ($e -le 0) { continue }; $w = $C::EdgeWiden([float]$e, [float]$soft, $r0); if ($w -gt $p + 1e-7) { $fall = $false }; $p = $w }
Check "rim: never wider further in" $fall

# ---- the constants the shader is handed -----------------------------------------------------------------
Check "constants: span >= 1, gain >= span (at the widest level never thinner than before), widest level inside (0, 1)" `
    ($C::Span -ge 1 -and $C::Gain -ge $C::Span -and $C::Middle -gt 0 -and $C::Middle -lt 1) "(span $($C::Span), gain $($C::Gain), middle $($C::Middle))"

# ---- the Classic style's own body (the VC_CLASSIC program) --------------------------------------------------
# $cut = the map's cut at about 86% cover.
$cut = 0.37
$bounds = $true; $closed = $true; $under2 = $true; $level = $true; $w1 = ""; $w2 = ""; $w3 = ""
foreach ($noise in 0.3, 0.62, 0.9) { foreach ($i in 0..20) {
    $h = $i * 0.05
    $prev = 0
    foreach ($j in 0..32) {
        $weather = $cut - 0.02 + $j * 0.02
        $e = $weather - $cut
        $d = $C::Body($weather, $cut, $soft, $h, 0.58, $noise)
        if ($d -lt $prev - 1e-6 -or $d -gt $C::HeightShape($h) + 1e-6 -or ($e -le 0 -and $d -ne 0)) { $bounds = $false; $w1 = "noise $noise h $h e $e" }
        $prev = $d
        # The shader skips the noise read where the full-height dome is empty: it must never be under the drawn one.
        $full = $C::Dome($C::Inside($e, $soft), $h)
        if ($d -gt $full + 1e-5) { $under2 = $false; $w2 = "noise $noise h $h e $e : $d over $full" }
        if ($h -le $C::Middle -and [math]::Abs($d - $full) -gt 1e-5) { $level = $false; $w3 = "noise $noise h $h e $e" }
        if ([math]::Abs($C::Body($weather, $cut, $soft, $h, 1, $noise) - $C::Shaped([float]$weather - [float]$cut, $soft, $h, 0)) -gt 1e-6) { $closed = $false }
    }
} }
Check "Classic body stays inside the layer and grows monotonically with weather" $bounds $w1
Check "Classic body preserves a closed deck" $closed
Check "Classic body: never over the full-height dome (the shader's skipped noise read misses nothing)" $under2 $w2
Check "Classic body: the noise and the height never move the underside" $level $w3
Check "Classic body replaces the vertical shoulder with a taper" ($C::Body($cut + 0.10, $cut, $soft, 0.55, 0.58, 0.62) -lt $C::Body($cut + 0.10, $cut, $soft, 0.25, 0.58, 0.62))
function Top([double]$weather, [double]$noise) { $t = 0.0; foreach ($h in $heights) { if ($C::Body($weather, $cut, $soft, $h, 0.86, $noise) -gt 0.3) { $t = $h } }; return $t }
$lowCloud = Top ($cut + 0.18) 0.62; $highCloud = Top ($cut + 0.38) 0.62
$lowHump = Top ($cut + 0.28) 0.55; $highHump = Top ($cut + 0.28) 0.75
Check "Classic clouds: a small one stands lower than a big one" ($lowCloud -lt $highCloud - 0.1) "($lowCloud vs $highCloud of the layer)"
Check "Classic clouds: one cloud's crown rises and falls with the noise" ($lowHump -lt $highHump - 0.1) "($lowHump vs $highHump)"
$partly = $C::Body($cut + 0.3, $cut, $soft, 0.7, 0.95, 0.62); $open = $C::Body($cut + 0.3, $cut, $soft, 0.7, 0.86, 0.62)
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
