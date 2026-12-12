# Offline checks of Sky/CloudLightSplit.cs (Real Light's lift shared between the clouds' sun and sky light).
# A pure class: the SOURCE is compiled directly, no game and no built DLL needed.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-cloudlightsplit.ps1
#
# What it guards: without Real Light (lift 1), with its sky off, at night and through the twilight's end (share 0) and
# with an unreadable share (NaN) both lights are the lift BIT FOR BIT, so nothing changes for anyone else; by day
# (share 1) the sun takes x2.50 of x5.40 and the sky light x1; between, both ease without a step, never under 1, the
# sun never under the sky light; a share over 1 counts as 1.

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

        // ---- no Real Light: the lift reads 1 ------------------------------------------------------------------------
        bool none = true;
        foreach (float s in shares)
        {
            CloudLightSplit.Lifts(1f, s, out sun, out sky);
            none &= Same(sun, 1f) && Same(sky, 1f);
        }
        Check("no Real Light (lift 1): both lights x1 bit for bit, whatever the share", none, "");

        // ---- Real Light's lift, clouds not on its picture's curve (night, twilight from 4 degrees down) -------------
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

Write-Host ""
if ($failed -gt 0) { Write-Host "$failed check(s) FAILED"; exit 1 }
Write-Host "all checks passed"
