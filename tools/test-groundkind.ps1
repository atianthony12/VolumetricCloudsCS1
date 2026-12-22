# Offline checks of the kinds of ground (Sky/GroundKind), which decide how dusty a strong wind is, run
# against the BUILT mod DLL -- no game needed.
#
#   dotnet build VolumetricClouds/VolumetricClouds.csproj
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\test-groundkind.ps1

param(
    [string]$Dll = "$env:LOCALAPPDATA\Colossal Order\Cities_Skylines\Addons\Mods\VolumetricClouds\VolumetricClouds.dll"
)

$managed = "C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines\Cities_Data\Managed"

Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Reflection;
public static class GroundTestResolver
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
[GroundTestResolver]::Dirs = @($managed, (Split-Path -Parent $Dll))
[GroundTestResolver]::Install()

[void][System.Reflection.Assembly]::LoadFrom("$managed\UnityEngine.dll")
$asm = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($Dll))
$ground = $asm.GetType("VolumetricClouds.Sky.GroundLook")

$failed = 0
function Check([bool]$ok, [string]$what) {
    if ($ok) { "  ok   $what" } else { "FAIL $what"; $script:failed++ }
}

"=== GroundLook ==="
$classify = $ground.GetMethod("Classify")
function Ground([double]$water, [bool]$winter, [int[]]$v) { return $classify.Invoke($null, @([float]$water, $winter, $v[0], $v[1], $v[2], $v[3], $v[4], $v[5], $v[6], $v[7])).ToString() }
Check ((Ground 3 $true @(0,0,0,0,0,0,0,0)) -eq "Water") "deep water is water, winter or not"
Check ((Ground 0 $true @(0,0,255,0,0,0,0,0)) -eq "Snow") "a winter map's land is snow"
Check ((Ground 0 $false @(0,0,0,0,0,200,0,0)) -eq "City") "pavement: grit"
Check ((Ground 0 $false @(200,0,0,0,0,0,0,0)) -eq "Sand") "sand"
Check ((Ground 0 $false @(0,0,200,0,0,0,0,0)) -eq "Forest") "forest: leaves"
Check ((Ground 0 $false @(0,0,0,0,200,0,0,0)) -eq "Field") "fertile land: dust and chaff"
Check ((Ground 0 $false @(0,0,0,0,0,0,0,0)) -eq "Dust") "anything else: dust"

""
if ($failed -eq 0) { "ALL PASSED" } else { "$failed FAILED"; exit 1 }
