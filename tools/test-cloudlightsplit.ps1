# Offline checks of Sky/CloudLightSplit.cs (Light and Shade's lift shared between the clouds' sun and sky light).
# A pure class: the SOURCE is compiled directly, no game and no built DLL needed.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-cloudlightsplit.ps1
#
# Check the original rainbow and distant layer split separately from the volume.
# Both keep unmarked profiles, the game alone and the end of twilight unchanged.
# The volume also varies the ambient light smoothly with cover and camera height.
$ErrorActionPreference = "Stop"

$src = Join-Path $PSScriptRoot "..\VolumetricClouds\Sky\CloudLightSplit.cs"

$tests = @'
using System;
using System.Collections.Generic;
using VolumetricClouds.Sky;

public static class SplitTests
{
    static List<string> lines = new List<string>();

    static void Check(string name, bool ok, string detail)
    {
        lines.Add((ok ? "ok    " : "FAIL  ") + name + "  " + detail);
    }

    static bool Same(float a, float b)
    {
        return BitConverter.ToInt32(BitConverter.GetBytes(a), 0) == BitConverter.ToInt32(BitConverter.GetBytes(b), 0);
    }

    public static string[] Run()
    {
        float sun, sky;
        float[] shares = { 0f, 0.25f, 0.5f, 1f, 2f, float.NaN, -1f };

        // ---- no Light and Shade: the lift reads 1 ------------------------------------------------------------------------
        bool none = true;
        foreach (float s in shares)
        {
            CloudLightSplit.Lifts(1f, s, out sun, out sky);
            none &= Same(sun, 1f) && Same(sky, 1f);
        }
        Check("no Light and Shade (lift 1): both lights x1 bit for bit, whatever the share", none, "");

        // ---- Light and Shade's lift, clouds not on its picture's curve (night, twilight from 4 degrees down) -------------
        bool whole = true;
        foreach (float lift in new[] { 1.3f, 3.2f, 3.91f, 5.4f, 16f })
        {
            CloudLightSplit.Lifts(lift, 0f, out sun, out sky);
            whole &= Same(sun, lift) && Same(sky, lift);
            CloudLightSplit.Lifts(lift, float.NaN, out sun, out sky);
            whole &= Same(sun, lift) && Same(sky, lift);
            CloudLightSplit.Lifts(lift, -0.5f, out sun, out sky);
            whole &= Same(sun, lift) && Same(sky, lift);
        }
        Check("share 0, NaN or below: the whole lift on both lights, bit for bit", whole, "");

        // ---- by day -------------------------------------------------------------------------------------------------
        CloudLightSplit.Lifts(5.4f, 1f, out sun, out sky);
        Check("by day, x5.40: sun x2.50, sky light x1", Math.Abs(sun - 2.496f) < 0.005f && Same(sky, 1f),
              "sun x" + sun.ToString("F3") + " sky x" + sky.ToString("F3"));

        float sun2, sky2;
        CloudLightSplit.Lifts(5.4f, 3f, out sun2, out sky2);
        Check("a share over 1 counts as 1", Same(sun, sun2) && Same(sky, sky2), "");

        // ---- the twilight's ease: no step, never under 1, sun never under the sky light -----------------------------
        bool smooth = true, floor = true, order = true;
        float lastSun = 5.4f, lastSky = 5.4f, worst = 0f;
        for (int i = 0; i <= 1000; i++)
        {
            float share = i / 1000f;
            CloudLightSplit.Lifts(5.4f, share, out sun, out sky);
            worst = Math.Max(worst, Math.Max(Math.Abs(sun - lastSun), Math.Abs(sky - lastSky)));
            smooth &= sun <= lastSun + 1e-6f && sky <= lastSky + 1e-6f;
            floor &= sun >= 1f && sky >= 1f;
            order &= sun >= sky;
            lastSun = sun;
            lastSky = sky;
        }
        Check("share 0 -> 1: both ease down, no step", smooth && worst < 0.01f, "largest step x" + worst.ToString("F4") + " per 0.001");
        Check("never under x1", floor, "");
        Check("the sun never under the sky light", order, "");

        // The volume alone gets the second correction. The inputs here are the
        // original split for the distant layer and rainbow, checked above.
        bool unchanged = true;
        foreach (float lift in new float[] { 0.5f, 1f, 1.01f, 5.21f })
        foreach (float share in shares)
        {
            if (lift > 1f && share > 0f) continue;
            CloudLightSplit.Lifts(lift, share, out sun, out sky);
            CloudLightSplit.VolumeLifts(lift, share, 0.62f, 0f, ref sun, ref sky);
            unchanged &= Same(sun, lift) && Same(sky, lift);
        }
        Check("volume unchanged without picture or lift", unchanged, "");

        // 2026-12-30: the sun whole while the clouds are scattered, eased to a closed deck's with no step and no dip on the way,
        // the same from below and from above; half cover (everyday weather) never under twice the game's sun again.
        bool bounded = true, fair = true, falls = true, sides = true, over = true;
        foreach (float share in new float[] { 0.1f, 0.5f, 1f })
        {
            lastSun = 0f;
            for (int i = 0; i <= 1000; i++)
            {
                float cover = i / 1000f;
                CloudLightSplit.Lifts(5.21f, share, out sun, out sky);
                CloudLightSplit.VolumeLifts(5.21f, share, cover, 0f, ref sun, ref sky);
                CloudLightSplit.Lifts(5.21f, share, out sun2, out sky2);
                CloudLightSplit.VolumeLifts(5.21f, share, cover, 1f, ref sun2, ref sky2);
                sides &= Same(sun, sun2) && sky >= sky2;
                if (i > 0)
                {
                    falls &= sun <= lastSun;
                    bounded &= lastSun - sun < 0.0065f;
                }
                if (share == 1f)
                {
                    if (cover <= CloudLightSplit.FairCover) fair &= Math.Abs(sun - CloudLightSplit.FairSun) < 1e-5f;
                    if (cover <= 0.5f) fair &= sun >= 2f;
                    over &= sky > 0.7f && sky < 1.3f;
                }
                lastSun = sun;
            }
            CloudLightSplit.Lifts(5.21f, 1f, out sun, out sky);
            CloudLightSplit.VolumeLifts(5.21f, 1f, 1f, 0f, ref sun, ref sky);
            fair &= Math.Abs(sun - CloudLightSplit.DeckSun) < 1e-5f && Math.Abs(sky - 1.25f) < 1e-5f;
        }
        Check("scattered clouds take the whole sun, a closed deck its own, half cover at least x2", fair, "");
        Check("the sun only falls as the cover closes", falls, "");
        Check("no step in it", bounded, "");
        Check("the same sun from below and above, the sky light more from below", sides, "");
        Check("the sky light stays near the game's own (x0.7 to x1.3)", over, "");

        smooth = true;
        lastSun = lastSky = 5.21f;
        for (int i = 0; i <= 1000; i++)
        {
            float share = i / 1000f;
            CloudLightSplit.Lifts(5.21f, share, out sun, out sky);
            CloudLightSplit.VolumeLifts(5.21f, share, 0.62f, 0f, ref sun, ref sky);
            smooth &= sun <= lastSun && sky <= lastSky && lastSun - sun < 0.01f && lastSky - sky < 0.01f;
            lastSun = sun;
            lastSky = sky;
        }
        Check("volume fades smoothly through twilight", smooth, "");

        return lines.ToArray();
    }
}
'@

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("test-cloudlightsplit-" + [Guid]::NewGuid().ToString("N") + ".cs")
Set-Content -Path $tmp -Value $tests -Encoding UTF8
try {
    Add-Type -Path @($src, $tmp)
} finally {
    Remove-Item $tmp -ErrorAction SilentlyContinue
}

$failed = 0
foreach ($line in [SplitTests]::Run()) {
    Write-Host $line
    if ($line.StartsWith("FAIL")) { $failed++ }
}

# Who gets the split: only a look marked for it (CloudsForLightAndShade, set by Light and Shade's profile, off by default,
# carried by profiles), so an update of this mod alone never darkens anyone's clouds. Read from the source: the classes
# need the game.
$mod = Join-Path $PSScriptRoot "..\VolumetricClouds"
function Source([string]$file) { return [IO.File]::ReadAllText((Join-Path $mod $file)) -replace "\r", "" }
function Check([string]$what, [bool]$ok) {
    Write-Host ($(if ($ok) { "ok    " } else { "FAIL  " }) + $what)
    if (-not $ok) { $script:failed++ }
}
$volume = Source "Sky\CloudVolume.cs"
Check "the split asks the mark" ($volume.Contains("madeForIt ? SceneAmbient.CloudsOnPicture : 0f"))
Check "the split is asked for in one place" ([regex]::Matches($volume, "CloudLightSplit\.Lifts\(").Count -eq 1)
$settings = Source "Settings.cs"
Check "the mark is off by default" ($settings.Contains("public const bool CloudsForLightAndShade = false;"))
Check "its name in the file is the one Light and Shade looks for" ($settings.Contains('new BoolSetting("CloudsForLightAndShade", Defaults.CloudsForLightAndShade)'))
$row = [regex]::Match((Source "UI\SettingsCatalog.cs"), 'Add\(new Row\s*\{[^}]*Bool = Settings\.CloudsForLightAndShade,[^}]*\}\);').Value
Check "it is saved, and carried by profiles" ($row.Length -gt 0 -and -not $row.Contains("Profiled = false"))
Check "it shows in neither UI" ($row.Length -gt 0 -and -not ($row -match "Panel\s*=|Options\w*\s*="))

Write-Host ""
if ($failed -gt 0) { Write-Host "$failed check(s) FAILED"; exit 1 }
Write-Host "all checks passed"
