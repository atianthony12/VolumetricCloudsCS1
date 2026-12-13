# Offline checks of Sky/SmootherSize.cs -- how large Smoother clouds marches the clouds (the row "Cloud drawing
# size", SmootherCloudsSize). The class has no Unity dependency, so the SOURCE is compiled directly.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-smoothersize.ps1
#
# What it guards: the default (0, half the screen) gives exactly the size Smoother clouds always made,
# (pixels + 1) / 2, at every size; "by screen size" is half up to 1440 lines and a third above; the sizes round up
# and are never 0; an unknown value (a newer file) is half.

$source = Join-Path $PSScriptRoot "..\VolumetricClouds\Sky\SmootherSize.cs"
Add-Type -TypeDefinition (Get-Content $source -Raw)

$S = [VolumetricClouds.Sky.SmootherSize]
$failed = 0

function Check([string]$name, [bool]$ok, [string]$detail = "") {
    if ($ok) { Write-Host "ok    $name  $detail" }
    else { Write-Host "FAIL  $name  $detail"; $script:failed++ }
}

# ---- never of more lines than the screen has (2026-11-18) --------------------------------------------------
function Basis([int]$rw, [int]$rh, [int]$screen) { $w = 0; $h = 0; $S::Basis($rw, $rh, $screen, [ref]$w, [ref]$h); "${w}x${h}" }
Check "render = screen: the render" ((Basis 3840 2160 2160) -eq "3840x2160")
Check "render under the screen (dynamic resolution 75%): the render" ((Basis 2880 1620 2160) -eq "2880x1620")
Check "render at twice the screen: the screen's lines, shape kept" ((Basis 7680 4320 2160) -eq "3840x2160")
Check "render at 150%: the screen's lines" ((Basis 5760 3240 2160) -eq "3840x2160")
Check "another shape keeps its shape (21:9 at 200% on 1440 lines)" ((Basis 6880 2880 1440) -eq "3440x1440")
Check "screen unknown (0): the render" ((Basis 7680 4320 0) -eq "7680x4320")
Check "never 0 wide" ((Basis 1 4000 100) -eq "1x100")
$bad = 0
foreach ($f in 100..400) {
    $rw = [int][math]::Round(3840 * $f / 100); $rh = [int][math]::Round(2160 * $f / 100)
    $w = 0; $h = 0; $S::Basis($rw, $rh, 2160, [ref]$w, [ref]$h)
    if ($h -ne 2160 -or [math]::Abs($w - 3840) -gt 1) { $bad++ }
}
Check "every factor from 100% to 400% on a 4K screen marches for 4K" ($bad -eq 0) "($bad differ)"

# ---- the default is the old size, bit for bit -------------------------------------------------------------
$bad = 0
foreach ($h in 1..5000) {
    $old = [math]::Max(1, [math]::Floor(($h + 1) / 2))
    if ($S::Size($h, $S::Divisor(0, $h)) -ne $old) { $bad++ }
}
Check "half = (pixels + 1) / 2 for 1..5000" ($bad -eq 0) "($bad differ)"

# ---- the choices ---------------------------------------------------------------------------------------------
Check "values append-only (0 half, 1 by screen, 2 third, 3 quarter)" (($S::Half -eq 0) -and ($S::ByScreen -eq 1) -and ($S::Third -eq 2) -and ($S::Quarter -eq 3))
Check "third divides by 3" ($S::Divisor(2, 2160) -eq 3 -and $S::Divisor(2, 720) -eq 3)
Check "quarter divides by 4" ($S::Divisor(3, 2160) -eq 4 -and $S::Divisor(3, 480) -eq 4)
Check "unknown value -> half" ($S::Divisor(7, 2160) -eq 2 -and $S::Divisor(-1, 2160) -eq 2)

# ---- by screen size --------------------------------------------------------------------------------------------
Check "by screen: 1080 lines -> half" ($S::Divisor(1, 1080) -eq 2)
Check "by screen: 1440 lines -> half (up to and with 1440)" ($S::Divisor(1, 1440) -eq 2)
Check "by screen: 1441 lines -> a third" ($S::Divisor(1, 1441) -eq 3)
Check "by screen: 2160 lines -> a third" ($S::Divisor(1, 2160) -eq 3)
$w4 = $S::Size(3840, $S::Divisor(1, 2160)); $h4 = $S::Size(2160, $S::Divisor(1, 2160))
$w1 = $S::Size(2560, $S::Divisor(1, 1440)); $h1 = $S::Size(1440, $S::Divisor(1, 1440))
Check "by screen: a 4K render marches what a 1440p one does" (($w4 -eq $w1) -and ($h4 -eq $h1)) "4K ${w4}x${h4}, 1440p ${w1}x${h1}"

# ---- the sizes -------------------------------------------------------------------------------------------------
Check "4K at a third = 1280x720" (($S::Size(3840, 3) -eq 1280) -and ($S::Size(2160, 3) -eq 720))
Check "4K at a quarter = 960x540" (($S::Size(3840, 4) -eq 960) -and ($S::Size(2160, 4) -eq 540))
Check "rounds up (1081 / 3 = 361)" ($S::Size(1081, 3) -eq 361)
Check "never 0 (1 pixel at a quarter = 1)" ($S::Size(1, 4) -eq 1 -and $S::Size(0, 4) -eq 1)
$cover = $true
foreach ($d in 2, 3, 4) { foreach ($p in 1..3000) { if ($S::Size($p, $d) * $d -lt $p) { $cover = $false } } }
Check "a target texel never covers less than its share (size x divisor >= pixels)" $cover
Check "divisor below 1 is taken as 1" ($S::Size(100, 0) -eq 100)

# ---- the smaller march and the finer blend (2026-12-13) ------------------------------------------------------------
# sizes "march -> blend" for a render, as CloudTemporal makes them: blend = Size(basis, divisor), march = Size(blend, up)
function Sizes([int]$choice, [int]$w, [int]$h, [bool]$finer, [int]$from = 1600, [int]$factor = 2) {
    $d = 0; $u = 0; $S::BlendAndUp($choice, $h, $from, $factor, $finer, [ref]$d, [ref]$u)
    $bw = $S::Size($w, $d); $bh = $S::Size($h, $d)
    "{0}x{1}->{2}x{3}" -f $S::Size($bw, $u), $S::Size($bh, $u), $bw, $bh
}
Check "4K third, finer: 640x360 -> 1920x1080" ((Sizes 2 3840 2160 $true) -eq "640x360->1920x1080") (Sizes 2 3840 2160 $true)
Check "4K third, as before: 640x360 -> 1280x720" ((Sizes 2 3840 2160 $false) -eq "640x360->1280x720") (Sizes 2 3840 2160 $false)
Check "4K quarter, finer: 480x270 -> 1920x1080" ((Sizes 3 3840 2160 $true) -eq "480x270->1920x1080") (Sizes 3 3840 2160 $true)
Check "4K half: 960x540 -> 1920x1080 either way" (((Sizes 0 3840 2160 $true) -eq "960x540->1920x1080") -and ((Sizes 0 3840 2160 $false) -eq "960x540->1920x1080"))
Check "4K by screen (= a third there), finer: 640x360 -> 1920x1080" ((Sizes 1 3840 2160 $true) -eq "640x360->1920x1080") (Sizes 1 3840 2160 $true)
Check "1440p untouched by either (under 1600 lines): third 853x480 at its own size" (((Sizes 2 2560 1440 $true) -eq "854x480->854x480") -and ((Sizes 2 2560 1440 $false) -eq "854x480->854x480")) (Sizes 2 2560 1440 $true)
Check "1080p untouched: half 960x540 at its own size" ((Sizes 0 1920 1080 $true) -eq "960x540->960x540")
# the march keeps its size at every render height from 1600 up (finer blend changes only the blend), each choice
$bad = 0; $ex = ""
foreach ($c in 0..3) { foreach ($h in 1600..2400) {
    $w = [int][math]::Round($h * 16 / 9)
    $a = (Sizes $c $w $h $true).Split('-')[0]; $b = (Sizes $c $w $h $false).Split('-')[0]
    $aw = [int]$a.Split('x')[0]; $bw = [int]$b.Split('x')[0]; $ah = [int]$a.Split('x')[1]; $bh2 = [int]$b.Split('x')[1]
    if ([math]::Abs($aw - $bw) -gt 1 -or [math]::Abs($ah - $bh2) -gt 1) { $bad++; if ($ex -eq "") { $ex = "choice $c h $h $a vs $b" } } } }
Check "finer blend: the march within a pixel of before (choices 0-3, 1600..2400 lines)" ($bad -eq 0) "($bad differ $ex)"
$d = 0; $u = 0; $S::BlendAndUp(3, 2160, 1600, 3, $true, [ref]$d, [ref]$u)
Check "factor held to 4 at most (quarter, UpFactor 3)" ($u -eq 4 -and $d -eq 2)
$S::BlendAndUp(2, 2160, 1600, 1, $true, [ref]$d, [ref]$u)
Check "UpFactor 1 (smaller march off): no finer blend either, third at its own size" ($d -eq 3 -and $u -eq 1)

# ---- the log's words -------------------------------------------------------------------------------------------
Check "names" (($S::DivisorName(2) -eq "half") -and ($S::DivisorName(3) -eq "a third") -and ($S::DivisorName(4) -eq "a quarter"))
Check "choice names" (($S::ChoiceName(0) -eq "half the screen") -and ($S::ChoiceName(1) -like "by screen size*1440*"))

if ($failed -gt 0) { Write-Host "$failed FAILED"; exit 1 }
Write-Host "all passed"
