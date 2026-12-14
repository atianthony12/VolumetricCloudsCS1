# Offline checks of Sky/EmptySky.cs -- the 1.5.0 "skip the empty sky" map the cloud march jumps
# over empty cells with. The class has no Unity dependency, so the SOURCE is compiled directly (as
# test-fogoptions does), no game and no built DLL needed.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-emptysky.ps1
#
# What it guards -- the one promise that keeps the picture the same: wherever a point lies, the
# weather the GPU reads there (bilinear between decoded texels, wrapping) is never above its fine
# cell's bound, nor its coarse cell's; the same for the Cumulus score. Then the pieces: a cell takes
# the texels round it, across the wrap too; a bound is never below what it bounds and at most two
# steps above; the share of empty cells.

$source = Join-Path $PSScriptRoot "..\VolumetricClouds\Sky\EmptySky.cs"
Add-Type -TypeDefinition (Get-Content $source -Raw)

$E = [VolumetricClouds.Sky.EmptySky]
$failed = 0

function Check([string]$name, [bool]$ok, [string]$detail = "") {
    if ($ok) { Write-Host "ok    $name  $detail" }
    else { Write-Host "FAIL  $name  $detail"; $script:failed++ }
}

function Decode([double]$b, [bool]$srgb) {
    $v = $b / 255.0
    if (-not $srgb) { return $v }
    if ($v -le 0.04045) { return $v / 12.92 }
    return [math]::Pow(($v + 0.055) / 1.055, 2.4)
}

function Wrap([int]$i, [int]$n) { $r = $i % $n; if ($r -lt 0) { $r += $n }; return $r }

# ---- the bound, by brute force -------------------------------------------------------------------

$n = 64
$m = $n / $E::CellTexels
$rng = New-Object System.Random 4242
foreach ($srgb in $true, $false) {
    # Lumpy: mostly low, a few high blobs, so cells differ.
    $weather = New-Object 'byte[]' ($n * $n)
    $score = New-Object 'byte[]' ($n * $n)
    for ($i = 0; $i -lt $weather.Length; $i++) {
        $weather[$i] = [byte]([math]::Min(255, [math]::Pow($rng.NextDouble(), 4) * 300))
        $score[$i] = [byte]($rng.Next(256))
    }

    $rgba = $E::Build($weather, $score, $n, $srgb)
    $worst = -1.0
    $ok = $true
    for ($k = 0; $k -lt 6000; $k++) {
        $u = $rng.NextDouble() * 3 - 1   # any tile: the map wraps
        $v = $rng.NextDouble() * 3 - 1

        # The GPU's bilinear read at (u, v): texel centres at (i + 0.5) / n, decoded THEN filtered.
        $x = $u * $n - 0.5; $y = $v * $n - 0.5
        $x0 = [math]::Floor($x); $y0 = [math]::Floor($y)
        $fx = $x - $x0; $fy = $y - $y0
        $w = 0.0; $s = 0.0
        foreach ($dy in 0, 1) { foreach ($dx in 0, 1) {
            $wt = ($(if ($dx) { $fx } else { 1 - $fx })) * ($(if ($dy) { $fy } else { 1 - $fy }))
            $idx = (Wrap ([int]$y0 + $dy) $n) * $n + (Wrap ([int]$x0 + $dx) $n)
            $w += $wt * (Decode $weather[$idx] $srgb)
            $s += $wt * ($score[$idx] / 255.0)
        } }

        # Its fine cell, as the shader finds it: floor of the position in cells, wrapped.
        $cell = (Wrap ([int][math]::Floor($v * $m)) $m) * $m + (Wrap ([int][math]::Floor($u * $m)) $m)
        $fine = $rgba[$cell * 4] / 255.0
        $coarse = $rgba[$cell * 4 + 1] / 255.0
        $fineScore = $rgba[$cell * 4 + 2] / 255.0
        $coarseScore = $rgba[$cell * 4 + 3] / 255.0

        if ($w -gt $fine + 1e-9 -or $w -gt $coarse + 1e-9 -or $s -gt $fineScore + 1e-9 -or $s -gt $coarseScore + 1e-9) { $ok = $false }
        $worst = [math]::Max($worst, $w - $fine)
    }
    Check ("no point reads above its cells' bounds (" + $(if ($srgb) { "decoded" } else { "undecoded" }) + ")") $ok ("closest {0:F4} under" -f (-$worst))
    Check ("the coarse bound is never below the fine one (" + $(if ($srgb) { "decoded" } else { "undecoded" }) + ")") (& {
        for ($i = 0; $i -lt $m * $m; $i++) { if ($rgba[$i * 4 + 1] -lt $rgba[$i * 4] -or $rgba[$i * 4 + 3] -lt $rgba[$i * 4 + 2]) { return $false } }
        return $true })
}

# ---- the pieces --------------------------------------------------------------------------------------

$one = New-Object 'byte[]' (16 * 16)
$one[8 * 16 + 8] = 200
$max = $E::CellMax($one, 16, 4)
$hot = @()
for ($i = 0; $i -lt 16; $i++) { if ($max[$i] -gt 0) { $hot += $i } }
Check "one hot texel lights its cell and the ones whose border it is in" (($hot -join ",") -eq "5,6,9,10") ($hot -join ",")

$corner = New-Object 'byte[]' (16 * 16)
$corner[0] = 99
$max = $E::CellMax($corner, 16, 4)
Check "the border wraps: texel (0,0) is in the last cell's border" (($max[0] -eq 99) -and ($max[15] -eq 99) -and ($max[3] -eq 99) -and ($max[12] -eq 99) -and ($max[5] -eq 0))

$fine = [byte[]](0..15 | ForEach-Object { [byte]$_ })
$coarse = $E::Coarse($fine, 4, 2)
Check "a coarse cell is the most of its fine cells, in each of them" ((($coarse | ForEach-Object { $_ }) -join ",") -eq "5,5,7,7,5,5,7,7,13,13,15,15,13,13,15,15")

$bound = $true
foreach ($srgb in $true, $false) {
    for ($b = 0; $b -le 255; $b++) {
        $up = $E::AsDrawnUp([byte]$b, $srgb) / 255.0
        $d = Decode $b $srgb
        if ($b -lt 255 -and ($up -lt $d + 0.5 / 255 -or $up -gt $d + 2.0 / 255 + 1e-9)) { $bound = $false }
    }
}
Check "a bound is at least half a step above what it bounds, and at most two" $bound
Check "255 stays 255" ($E::AsDrawnUp([byte]255, $true) -eq 255)

$rgba = New-Object 'byte[]' (4 * 4)
$rgba[0] = 10; $rgba[4] = 100; $rgba[8] = 200; $rgba[12] = 255
Check "empty share at a threshold" ([math]::Abs($E::EmptyShare($rgba, 0.5) - 0.5) -lt 1e-6) ("" + $E::EmptyShare($rgba, 0.5))

# ---- the share from the table (2026-12-14): the per-cell walk's answer to the last bit -------------------

function Bits([single]$f) { return [BitConverter]::ToInt32([BitConverter]::GetBytes([single]$f), 0) }
function FromBits([int]$i) { return [BitConverter]::ToSingle([BitConverter]::GetBytes([int]$i), 0) }
function NextUp([single]$f) {
    if ($f -eq 0) { return (FromBits 1) }
    $i = Bits $f; if ($f -gt 0) { $i++ } else { $i-- }; return (FromBits $i)
}
function NextDown([single]$f) {
    if ($f -eq 0) { return (FromBits ([int]-2147483647)) }   # the negative denormal next to 0
    $i = Bits $f; if ($f -gt 0) { $i-- } else { $i++ }; return (FromBits $i)
}

$script:tableCases = 0; $script:tableBad = 0; $script:tableBetween = 0; $script:tableFirstBad = ""
function Same($table, [byte[]]$cells, [single]$th, [bool]$cu, [single]$la, [single]$lb) {
    $script:tableCases++
    $a = $table.EmptyShare($th, $cu, $la, $lb)
    $b = $E::EmptyShare($cells, $th, $cu, $la, $lb)
    if ((Bits $a) -ne (Bits $b)) {
        $script:tableBad++
        if ($script:tableFirstBad -eq "") { $script:tableFirstBad = "threshold $th cumulus $cu lineA $la lineB $lb : table $a, walk $b" }
    }
    elseif ($b -gt 0 -and $b -lt 1) { $script:tableBetween++ }
}

$rng = New-Object System.Random 1214
$arrays = @()

# Uniform bytes.
$u = New-Object 'byte[]' (4 * 3000)
$rng.NextBytes($u)
$arrays += , $u

# Clustered: few byte values, many cells sharing each, the ends of the range among them.
$few = [byte[]](0, 1, 2, 63, 127, 128, 200, 254, 255)
$c = New-Object 'byte[]' (4 * 2500)
for ($i = 0; $i -lt $c.Length; $i++) { $c[$i] = $few[$rng.Next($few.Length)] }
$arrays += , $c

# A real map, as Build makes it.
$wn = New-Object 'byte[]' (64 * 64); $sn = New-Object 'byte[]' (64 * 64)
for ($i = 0; $i -lt $wn.Length; $i++) { $wn[$i] = [byte]([math]::Min(255, [math]::Pow($rng.NextDouble(), 3) * 300)); $sn[$i] = [byte]$rng.Next(256) }
$arrays += , ($E::Build($wn, $sn, 64, $true))

$special = [single[]]([single]::NaN, [single]::PositiveInfinity, [single]::NegativeInfinity, [single]0, (FromBits ([int]-2147483648)), [single]0.5, [single]1, [single]-1, [single]0.3)

foreach ($cells in $arrays) {
    $table = [VolumetricClouds.Sky.EmptySky+ShareTable]::new($cells)

    # Random inputs: thresholds round the bytes' range, heap lines either side of 0, a share with lineB 0 or negative.
    for ($k = 0; $k -lt 3000; $k++) {
        $th = [single]($rng.NextDouble() * 1.4 - 0.2)
        $cu = $rng.Next(2) -eq 1
        $la = [single]($rng.NextDouble() * 3 - 2)
        $r = $rng.Next(10)
        $lb = if ($r -eq 0) { [single]0 } elseif ($r -eq 1) { [single](-$rng.NextDouble()) } else { [single]($rng.NextDouble() * 4) }
        Same $table $cells $th $cu $la $lb
    }

    # Thresholds on the byte boundaries, and the floats either side (two steps: the C# float division may round
    # differently from this double one).
    for ($bb = 0; $bb -le 255; $bb++) {
        $at = [single]($bb / 255.0)
        $d1 = NextDown $at; $d2 = NextDown $d1; $u1 = NextUp $at; $u2 = NextUp $u1
        foreach ($th in $at, $d1, $d2, $u1, $u2) {
            Same $table $cells $th $false 0 0
            Same $table $cells $th $true ([single]-0.5) ([single]1)
        }
    }

    # Heap lines on the score bytes' boundaries: lineA + lineB x s/255 = 0 at score byte sb.
    for ($sb = 0; $sb -le 255; $sb += 5) {
        $lb = [single]2
        $la = [single](-2.0 * $sb / 255.0)
        foreach ($a in $la, (NextDown $la), (NextUp $la)) { Same $table $cells ([single]0.7) $true $a $lb }
    }

    # NaN, infinities, signed zeros in every parameter, each with each.
    foreach ($th in $special) { foreach ($la in $special) { foreach ($lb in $special) { foreach ($cu in $false, $true) {
        Same $table $cells $th $cu $la $lb
    } } } }
}

$none = New-Object 'byte[]' 0
$emptyTable = [VolumetricClouds.Sky.EmptySky+ShareTable]::new($none)
foreach ($th in $special) { foreach ($cu in $false, $true) { Same $emptyTable $none $th $cu ([single]-1) ([single]1) } }
Check "the table's share of an empty map is 0" ($emptyTable.EmptyShare([single]0.5, $false, [single]0, [single]0) -eq 0)

Check "the table's share equals the per-cell walk's, bit for bit" ($script:tableBad -eq 0) ("$($script:tableCases) cases, $($script:tableBetween) strictly between 0 and 1, $($script:tableBad) differ $($script:tableFirstBad)")

Write-Host ""
if ($failed -eq 0) { Write-Host "all passed" } else { Write-Host "$failed FAILED"; exit 1 }
