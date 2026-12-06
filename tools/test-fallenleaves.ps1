# Offline checks of Sky/LeafStorm.cs and LeafScanSet (Fallen leaves in storms, 2026-12-04), run against the BUILT mod DLL.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-fallenleaves.ps1 [-Dll <scratch build>]
#
# What it guards: nothing below the row's wind, all of it a breeze above, never NaN; up in RiseSeconds, down over the
# row's minutes, snapped to 0 when gone; the shader's density; the kinds' scan sets; every colour choice has a palette;
# the sRGB curve; the half floats of the leaf map's upload; the crowns laid round a trunk; the manifest of the scans.

param(
    [string]$Dll = "$env:LOCALAPPDATA\Colossal Order\Cities_Skylines\Addons\Mods\VolumetricClouds\VolumetricClouds.dll"
)

$managed = "C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines\Cities_Data\Managed"

Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Reflection;
public static class LeafTestResolver
{
    public static string[] Dirs;
    [ThreadStatic] static bool busy;
    public static void Install() { AppDomain.CurrentDomain.AssemblyResolve += Resolve; }
    static Assembly Resolve(object sender, ResolveEventArgs e)
    {
        if (busy) return null;
        busy = true;
        try
        {
            string name = new AssemblyName(e.Name).Name;
            foreach (string dir in Dirs)
            {
                string path = Path.Combine(dir, name + ".dll");
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        }
        finally { busy = false; }
    }
}
"@
[LeafTestResolver]::Dirs = @($managed, (Split-Path -Parent $Dll))
[LeafTestResolver]::Install()

[void][System.Reflection.Assembly]::LoadFrom("$managed\UnityEngine.dll")
$asm = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($Dll))
$flags = [System.Reflection.BindingFlags]"Static,Instance,NonPublic,Public"
$failed = 0

function Check([string]$what, [bool]$ok, [string]$detail = "") {
    if ($ok) { "  ok    $what  $detail" } else { "  FAIL  $what  $detail"; $script:failed++ }
}

"=== LeafStorm (Fallen leaves in storms) ==="
$S = $asm.GetType("VolumetricClouds.Sky.LeafStorm")
if ($S -eq $null) { "  FAIL  no LeafStorm in $Dll (a build older than the fallen leaves? pass -Dll)"; exit 1 }
$target = $S.GetMethod("Target", $flags)
$density = $S.GetMethod("DensityOf", $flags)
$sets = $S.GetMethod("SetsOf", $flags)
$palette = $S.GetMethod("PaletteOf", $flags)
$linear = $S.GetMethod("Linear", $flags)
$half = $S.GetMethod("Half", $flags)
$radius = $S.GetMethod("CrownRadius", $flags)
$crowns = $S.GetMethod("Crowns", $flags)
$stepM = $S.GetMethod("Step", $flags)
$amountF = $S.GetField("Amount", $flags)
$rise = [single]$S.GetField("RiseSeconds", $flags).GetValue($null)
$gone = [single]$S.GetField("Gone", $flags).GetValue($null)

function T([single]$b, [single]$from) { [object[]]$a = $b, $from; [single]$target.Invoke($null, $a) }
Check "no leaves below the row's wind" (((T 1.9 2) -eq 0) -and ((T 0 2) -eq 0))
Check "all of them a breeze above it, and beyond" (((T 3 2) -eq 1) -and ((T 6 2) -eq 1))
$mono = $true; $prev = -1.0
for ($b = 1.5; $b -le 3.5; $b += 0.05) { $v = T $b 2; if ($v -lt $prev) { $mono = $false }; $prev = $v }
Check "more wind never fewer leaves" $mono
Check "half way at half a breeze over (smooth)" ([math]::Abs((T 2.5 2) - 0.5) -lt 1e-5)
Check "a NaN wind gives none" ((T ([single]::NaN) 2) -eq 0)

# Up within RiseSeconds, down over the row's minutes, snapped to 0 when gone.
$st = [Activator]::CreateInstance($S)
for ($i = 0; $i -lt 40; $i++) { [object[]]$a = [single]0.1, [single]1, [single]180; [void]$stepM.Invoke($st, $a) }
Check "up to all of it in $rise s" ([math]::Abs([single]$amountF.GetValue($st) - 1) -lt 1e-5)
for ($i = 0; $i -lt 90; $i++) { [object[]]$a = [single]1, [single]0, [single]180; [void]$stepM.Invoke($st, $a) }
Check "half gone after half the stay (3 min stay, 90 s)" ([math]::Abs([single]$amountF.GetValue($st) - 0.5) -lt 1e-3) ("(" + $amountF.GetValue($st) + ")")
for ($i = 0; $i -lt 100; $i++) { [object[]]$a = [single]1, [single]0, [single]180; [void]$stepM.Invoke($st, $a) }
Check "all gone at the end of the stay, exactly 0" ([single]$amountF.GetValue($st) -eq 0)
[object[]]$a = [single]0, [single]1, [single]180
Check "paused (0 s) changes nothing" ((-not [bool]$stepM.Invoke($st, $a)) -and ([single]$amountF.GetValue($st) -eq 0))
[object[]]$a = [single]1, [single]0.5, [single]180; [void]$stepM.Invoke($st, $a)
[object[]]$a = [single]1, [single]0.3, [single]180; [void]$stepM.Invoke($st, $a)
Check "a falling wind holds what lies (it thins over the stay, not at once)" ([single]$amountF.GetValue($st) -gt 0.24)

function D([single]$row, [single]$amount) { [object[]]$a = $row, $amount; [single]$density.Invoke($null, $a) }
Check "density: none when gone or the row is 0" (((D 1 0.001) -eq 0) -and ((D 0 1) -eq 0) -and ((D 1 ([single]::NaN)) -eq 0))
Check "density: 100% lays what a painted 'under trees' does (1.28)" ([math]::Abs((D 1 1) - 1.28) -lt 1e-5)
Check "density: the row stops at 200%" ([math]::Abs((D 5 1) - 2.56) -lt 1e-5)

function Sets([int]$k) { [object[]]$a = @($k); ,$sets.Invoke($null, $a) }
$s0 = Sets 0; $s1 = Sets 1; $s2 = Sets 2; $s9 = Sets 9
Check "kinds: red oak, maple, both; an unknown value is red oak" (($s0.Length -eq 1) -and ($s0[0] -eq "red_oak") -and ($s1[0] -eq "maple") -and ($s2.Length -eq 2) -and ($s9[0] -eq "red_oak"))

$allPal = $true
for ($c = 0; $c -lt 7; $c++) {
    [object[]]$a = [int]$c, $null
    $p = $palette.Invoke($null, $a)
    if ($p -eq $null -or $p.Length -lt 1 -or [single]$a[1] -lt 0 -or [single]$a[1] -gt 1) { $allPal = $false }
    if ($c -eq 0 -and [single]$a[1] -ne 0) { $allPal = $false }
}
Check "every colour choice has a palette; Natural keeps the scans' own colour" $allPal
[object[]]$a = [int]42, $null; $p = $palette.Invoke($null, $a)
Check "an unknown colour value reads as Fall orange" (($p.Length -eq 1) -and ($p[0] -eq 0xC8691C) -and ([math]::Abs([single]$a[1] - 0.7) -lt 1e-6))

function L([uint32]$rgb) { [object[]]$a = @($rgb); $linear.Invoke($null, $a) }
$w = L 0xFFFFFF; $k = L 0; $g = L 0x808080
Check "sRGB to linear: white 1, black 0, mid grey 0.216" (([math]::Abs($w.x - 1) -lt 1e-5) -and ($k.y -eq 0) -and ([math]::Abs($g.z - 0.2158605) -lt 1e-4))

function HalfOf([single]$f) { [object[]]$a = @($f); [uint16]$half.Invoke($null, $a) }
Check "half: 0, 1, 0.5, -2, 65504" (((HalfOf 0) -eq 0) -and ((HalfOf 1) -eq 0x3C00) -and ((HalfOf 0.5) -eq 0x3800) -and ((HalfOf -2) -eq 0xC000) -and ((HalfOf 65504) -eq 0x7BFF))
Check "half: 300.3 m rounds to 300.25 (the map's height step there)" ((HalfOf 300.3) -eq 0x5CB1)
Check "half: a tiny value goes to a subnormal or 0, a huge one to the largest/inf" (((HalfOf 1e-9) -eq 0) -and ((HalfOf 1e9) -ge 0x7BFF))

function RadiusOf([single]$wd, [single]$a0, [single]$a1) { [object[]]$a = $wd, $a0, $a1; [single]$radius.Invoke($null, $a) }
Check "crown radius: half the mean width, 1.5..12 m, 3 m when unknown" (([math]::Abs((RadiusOf 10 1 1) - 5) -lt 1e-5) -and ((RadiusOf 1 1 1) -eq 1.5) -and ((RadiusOf 100 1 1) -eq 12) -and ((RadiusOf 0 1 1) -eq 3))

# One tree of radius 4 at (51, 51) on a 50 x 50 grid of 2 m texels from (0, 0), shifted 2.5 m downwind (+x).
$side = 50
$into = [single[]]::new($side * $side)
[single[]]$trees = 51, 51, 4
[object[]]$a = $trees, [single]0, [single]0, [single]2, [int]$side, [single]2.5, [single]0, $into
[void]$crowns.Invoke($null, $a)
$atTrunk = $into[25 * $side + 26]   # texel centre (53, 51): the shifted trunk
$upwind = $into[25 * $side + 22]    # (45, 51): 8.5 m upwind of the shifted trunk, past 1.4 x 4 m
$far = $into[0]
Check "crowns: full near the (downwind-shifted) trunk, none past 1.4 radii, none far off" (($atTrunk -eq 1) -and ($upwind -eq 0) -and ($far -eq 0))
[single[]]$trees = 51, 51, 4, 53.5, 51, 1
$into2 = [single[]]::new($side * $side)
[object[]]$a = $trees, [single]0, [single]0, [single]2, [int]$side, [single]2.5, [single]0, $into2
[void]$crowns.Invoke($null, $a)
$same = $true; for ($i = 0; $i -lt $into.Length; $i++) { if ($into2[$i] -lt $into[$i]) { $same = $false } }
Check "crowns: a second tree never lowers what the first laid (the strongest kept)" $same
[single[]]$edge = -3, 99, 6
$into3 = [single[]]::new($side * $side)
[object[]]$a = $edge, [single]0, [single]0, [single]2, [int]$side, [single]0, [single]0, $into3
$ok = $true; try { [void]$crowns.Invoke($null, $a) } catch { $ok = $false }
Check "crowns: a tree over the map's edge is clipped, not thrown" ($ok -and ($into3[49 * $side + 0] -gt 0))

"=== LeafScanSet (the scans' manifest) ==="
$Set = $asm.GetType("VolumetricClouds.Sky.LeafScanSet")
$parse = $Set.GetMethod("Parse", $flags)
$far = $Set.GetMethod("Far", $flags)
$manifest = [IO.File]::ReadAllText((Join-Path $PSScriptRoot "..\VolumetricClouds\Resources\Leaves\leaves.txt"))
[object[]]$a = $manifest, $null
$list = $parse.Invoke($null, $a)
Check "leaves.txt reads whole: red oak and maple, no problems" (($list.Count -eq 2) -and ($a[1] -eq $null) -and ($list[0].Key -eq "red_oak") -and ($list[1].Key -eq "maple")) ("(" + $a[1] + ")")
$inside = $true
foreach ($set in $list) {
    foreach ($r in $set.Rects) {
        if ($r.x - $r.z -lt 0 -or $r.x + $r.z -gt 1 -or $r.y - $r.w -lt 0 -or $r.y + $r.w -gt 1) { $inside = $false }
    }
    $png = Join-Path $PSScriptRoot ("..\VolumetricClouds\Resources\Leaves\" + $set.Key + "_leaf.png")
    $pngn = Join-Path $PSScriptRoot ("..\VolumetricClouds\Resources\Leaves\" + $set.Key + "_leafn.png")
    Check ("the " + $set.Key + " scans are there (colour and normals)") ((Test-Path $png) -and (Test-Path $pngn))
}
Check "every leaf's box lies inside its texture" $inside
[object[]]$a = "red_oak|x|y|1024|1024|250|0.1 0.1 0.1|0.1|0.1|0,0,0,0", $null
$bad = $parse.Invoke($null, $a)
Check "a line with too few leaves is left out and said" (($bad.Count -eq 0) -and ($a[1] -ne $null))
$natural = [uint32[]]@(0xC8691C)
[object[]]$a = $list[0], $list[1], $natural, [single]0, [single]0
$f0 = $far.Invoke($null, $a)
[object[]]$a = $list[0], $list[1], $natural, [single]1, [single]0
$f1 = $far.Invoke($null, $a)
Check "far colour: unrecoloured is the scans' mean, recoloured moves to the palette" (([math]::Abs($f0.x - 0.95 * 0.5 * ($list[0].Mean.x + $list[1].Mean.x)) -lt 1e-4) -and ($f1.x -ne $f0.x))
Check "far cover: a share under 0.9" (($f0.w -gt 0) -and ($f0.w -le 0.9))

""
if ($failed -gt 0) { "$failed check(s) FAILED"; exit 1 }
"all checks passed"
