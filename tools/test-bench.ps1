# Offline checks of Bench/BenchPlan.cs -- the performance bench's cases and its arithmetic (performance branch only).
# The class has no Unity dependency, so the SOURCE is compiled directly.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-bench.ps1
#
# What it guards: the median and the percentiles; the baseline worked out for a case's own time, and the drift; the
# warning for a capped frame rate; every case of both plans has a unique name, a preset, a weather and a cut that
# exist, and a baseline measured before and after it with at most 12 cases between two measurements; every setting named is
# one the mod has (Settings.cs) with a row of its own (SettingsCatalog.cs) and gets a value of its kind; both plans keep their time.
#
# Not covered, because it needs the game: applying a case, waiting for it, putting the settings back (the log says
# "bench: settings restored, identical to before").

$mod = Join-Path $PSScriptRoot "..\VolumetricClouds"
Add-Type -TypeDefinition (Get-Content (Join-Path $mod "Bench\BenchPlan.cs") -Raw)

$B = [VolumetricClouds.Bench.BenchPlan]
$failed = 0
function Check([string]$name, [bool]$ok, [string]$detail = "") {
    if ($ok) { Write-Host "ok    $name  $detail" }
    else { Write-Host "FAIL  $name  $detail"; $script:failed++ }
}
function Near([double]$a, [double]$b) { return [math]::Abs($a - $b) -lt 1e-9 }

# ---- the median and the percentiles ----------------------------------------------------------

[double[]]$hundred = 1..100
Check "median of 1..100" (Near ($B::Median($hundred, 100)) 50.5)
Check "median of an odd count" (Near ($B::Median([double[]](1, 2, 9), 3)) 2)
Check "median reads only the count" (Near ($B::Median($hundred, 3)) 2)
Check "median of one, of none" ((Near ($B::Median([double[]](7), 1)) 7) -and (Near ($B::Median([double[]]@(), 0)) 0))
Check "95th, 99th, 100th of 1..100" ((Near ($B::Percentile($hundred, 100, 95)) 95) -and (Near ($B::Percentile($hundred, 100, 99)) 99) -and (Near ($B::Percentile($hundred, 100, 100)) 100))
Check "99th of 60 frames is the longest" (Near ($B::Percentile($hundred, 60, 99)) 60)
Check "95th of 60 frames is the 57th" (Near ($B::Percentile($hundred, 60, 95)) 57)
Check "a percentile of one, of none" ((Near ($B::Percentile([double[]](7), 1, 95)) 7) -and (Near ($B::Percentile([double[]]@(), 0, 95)) 0))

# ---- the baseline at a time ------------------------------------------------------------------

[double[]]$times = 0, 10, 30
[double[]]$values = 20, 22, 18
Check "baseline half way" (Near ($B::BaselineAt($times, $values, 5)) 21)
Check "baseline in the second stretch" (Near ($B::BaselineAt($times, $values, 25)) 19)
Check "baseline at a measurement" (Near ($B::BaselineAt($times, $values, 10)) 22)
Check "baseline before the first, after the last" ((Near ($B::BaselineAt($times, $values, -5)) 20) -and (Near ($B::BaselineAt($times, $values, 99)) 18))
Check "baseline from one, from none" ((Near ($B::BaselineAt([double[]](3), [double[]](8), 50)) 8) -and [double]::IsNaN($B::BaselineAt([double[]]@(), [double[]]@(), 1)))
Check "drift is last less first" (Near ($B::Drift($values)) (-2))
Check "no drift from one" ([double]::IsNaN($B::Drift([double[]](8))))

# ---- the cap ---------------------------------------------------------------------------------

$at = 0.0
Check "capped: all at 16.7, the hidden one too" ($B::LooksCapped([double[]](16.6, 16.7, 16.7, 16.8, 16.7, 16.7), [bool[]]($true, $false, $false, $false, $false, $false), [ref]$at)) ("at " + $at)
Check "not capped: the hidden one is faster" (-not $B::LooksCapped([double[]](12.0, 16.7, 16.7, 16.8, 16.7, 16.7), [bool[]]($true, $false, $false, $false, $false, $false), [ref]$at))
Check "not capped: spread" (-not $B::LooksCapped([double[]](12, 14, 16, 18, 20, 22), [bool[]]($true, $false, $false, $false, $false, $false), [ref]$at))
Check "not capped: too few to say" (-not $B::LooksCapped([double[]](16.7, 16.7), [bool[]]($true, $false), [ref]$at))

# ---- the settings there are ------------------------------------------------------------------

# Settings.cs: "Prop = new KindSetting("Name", ...", the name being the settings file's; the catalog names the property.
$kinds = @{}; $props = @{}
foreach ($m in [regex]::Matches((Get-Content (Join-Path $mod "Settings.cs") -Raw), '(\w+)\s*=\s*new (\w+)Setting\(\s*"(\w+)"')) {
    $props[$m.Groups[3].Value] = $m.Groups[1].Value
    $kinds[$m.Groups[3].Value] = $m.Groups[2].Value
}
$catalog = Get-Content (Join-Path $mod "UI\SettingsCatalog.cs") -Raw
Check "the settings are read out of Settings.cs" ($kinds.Count -gt 150) "$($kinds.Count) found"

function Wrong([string[]]$changes) {
    $bad = @()
    if ($changes.Count % 2 -ne 0) { $bad += "an odd count" }
    for ($i = 0; $i + 1 -lt $changes.Count; $i += 2) {
        $name = $changes[$i]; $value = $changes[$i + 1]
        if (-not $kinds.ContainsKey($name)) { $bad += "$name (no such setting)"; continue }
        if ($catalog -notmatch ("\bSettings\." + $props[$name] + "\b")) { $bad += "$name (no row)" }
        $fits = switch ($kinds[$name]) { "Bool" { $value -cmatch '^(true|false)$' } "Int" { $value -match '^\d+$' } "Float" { $value -match '^\d+(\.\d+)?$' } default { $false } }
        if (-not $fits) { $bad += "$name = $value (not a $($kinds[$name]))" }
    }
    return , $bad
}

$bad = Wrong $B::Fixed
Check "the baselines' fixed rows" ($bad.Count -eq 0) ($bad -join "; ")

# ---- the plans -------------------------------------------------------------------------------

$presets = "Player", "Low", "Medium", "High"
foreach ($plan in @(
        @{ Name = "full"; Cases = $B::Full(); Aim = $B::FullAimSeconds },
        @{ Name = "quick"; Cases = $B::Quick(); Aim = $B::QuickAimSeconds })) {
    $cases = @($plan.Cases); $n = $plan.Name
    $names = @($cases | ForEach-Object { $_.Name })
    Check "${n}: every name is unique" (@($names | Select-Object -Unique).Count -eq $names.Count) "$($names.Count) cases"
    Check "${n}: the player's own settings come first" ($cases[0].Preset -eq "Player" -and $cases[0].Weather -eq "game" -and $cases[0].Changes.Count -eq 0)

    $bad = @()
    foreach ($c in $cases) {
        if ($presets -cnotcontains $c.Preset) { $bad += "$($c.Name): preset $($c.Preset)" }
        $w = $B::WeatherOf($c.Weather)
        if ($null -eq $w) { $bad += "$($c.Name): weather $($c.Weather)" } else { $bad += @(Wrong $w.Changes | ForEach-Object { $_ }) }
        if ($c.Cut -and $B::Cuts -cnotcontains $c.Cut) { $bad += "$($c.Name): cut $($c.Cut)" }
        foreach ($need in ($c.Needs -split " ")) { if ($need -and $B::NeedNames -cnotcontains $need) { $bad += "$($c.Name): needs $need" } }
    }
    Check "${n}: every preset, weather, cut and need exists" ($bad.Count -eq 0) ($bad -join "; ")

    $bad = @($cases | ForEach-Object { $c = $_; (Wrong $c.Changes) | ForEach-Object { "$($c.Name): $_" } })
    Check "${n}: every setting changed exists and gets a value of its kind" ($bad.Count -eq 0) ($bad -join "; ")

    # One factor at a time: a case that is no baseline changes something, and only one kind of thing.
    $bad = @($cases | Where-Object { $_.Baseline -and -not $_.IsBaseline } | Where-Object {
            $c = $_; $base = $cases | Where-Object { $_.IsBaseline -and $_.Baseline -eq $c.Baseline } | Select-Object -First 1
            $what = [int]($c.Changes.Count -gt 0) + [int]($c.Cut -ne "") + [int]($null -ne $base -and $c.Weather -ne $base.Weather)
            $what -ne 1 } | ForEach-Object { $_.Name })
    Check "${n}: every case differs from its baseline in one way" ($bad.Count -eq 0) ($bad -join "; ")

    $bad = @(); $open = $null; $since = 0
    for ($i = 1; $i -lt $cases.Count; $i++) {
        $c = $cases[$i]
        if ($c.IsBaseline) {
            if ($open -ne $c.Baseline -and $null -ne $open -and $since -ne 0) { $bad += "$open is not measured at its end" }
            $open = $c.Baseline; $since = 0
        } else {
            if ($open -cne $c.Baseline) { $bad += "$($c.Name): $($c.Baseline) not measured before it" }
            $since++
            if ($since -gt $B::BetweenBaselines) { $bad += "$($c.Name): $since cases since the baseline" }
        }
    }
    if ($since -ne 0) { $bad += "the last group's baseline is not measured at its end" }
    Check "${n}: a baseline before and after every case, at most 12 apart" ($bad.Count -eq 0) ($bad -join "; ")

    $seconds = $B::EstimateSeconds($plan.Cases)
    Check "${n}: inside its time" ($seconds -le $plan.Aim) ("{0:F0} s of {1:F0}" -f $seconds, $plan.Aim)
}

if ($failed -gt 0) { Write-Host "$failed FAILED"; exit 1 }
Write-Host "all passed"
