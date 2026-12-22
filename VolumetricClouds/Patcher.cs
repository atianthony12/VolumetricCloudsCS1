using System;
using System.Collections.Generic;
using System.Reflection;
using CitiesHarmony.API;
using HarmonyLib;
using UnityEngine;

namespace VolumetricClouds
{
    /// <summary>
    /// Harmony bootstrap. The CitiesHarmony mod provides the actual Harmony assembly at
    /// runtime, so patching is deferred until it reports ready rather than assumed.
    /// </summary>
    public static class Patcher
    {
        private const string HarmonyId = "volumetricclouds.lighting";

        // Callbacks are live only after every class applied. A partial install still needs cleanup,
        // even when Harmony throws before the first class returns.
        private static volatile bool _patched;
        private static bool _cleanupPending;
        private static bool _enabled;

        public static bool IsPatched => _patched;

        public static void PatchOnReady()
        {
            _enabled = true;
            try
            {
                HarmonyHelper.DoOnHarmonyReady(OnReady);
            }
            catch (Exception e)
            {
                Fail("could not schedule Harmony patching: " + e);
            }
        }

        // Keep the Harmony references in Patch so a failure to JIT it is caught here too.
        private static void OnReady()
        {
            if (!_enabled || _patched || GameUpdate.Off)
                return;

            try
            {
                // Do not install a second copy after an incomplete disable.
                RetryCleanup();
                if (_cleanupPending)
                    throw new InvalidOperationException("Previous patches could not be removed.");
                Patch();
            }
            catch (Exception e)
            {
                Fail("Harmony patching failed: " + e);
                return;
            }

            // Patch can report a failed class without throwing. A saver error is separate from
            // patching and must never roll back an installation after settings were written.
            if (_patched)
            {
                try { SettingsXml.StartSaver(); }
                catch (Exception e) { Log.Error("Could not start the settings saver", e); }
            }
        }

        /// <summary>Prompts the player to subscribe if the Harmony mod is missing.</summary>
        public static void EnsureHarmony()
        {
            try
            {
                if (!HarmonyHelper.IsHarmonyInstalled)
                {
                    Log.Warn("Harmony is NOT installed; light halo options and saving settings and profiles wait for Harmony.");
                    HarmonyHelper.EnsureHarmonyInstalled();
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private static void Patch()
        {
            ModsLibCS1.GameCheck check = GameUpdate.Current;
            if (check == null)
                throw new InvalidOperationException("The game check has not run.");

            Harmony harmony = new Harmony(HarmonyId);

            Type[] patchClasses =
            {
                typeof(Lighting.DrawLightParametersPatch), typeof(Lighting.LampRenderEffectPatch),
                typeof(Lighting.VehicleRenderPatch), typeof(Lighting.DrawLightDataPatch),
                typeof(Sky.SampleRainIntensityPatch),
            };

            _cleanupPending = true;
            foreach (Type patch in patchClasses)
            {
                Type captured = patch;
                if (!check.Patch(patch.Name, () => harmony.CreateClassProcessor(captured).Patch()))
                {
                    Fail(); // GameCheck already logged the class and the exception.
                    return;
                }
            }

            _patched = true;
            Log.Msg("Harmony patches applied (" + HarmonyId + ").");
        }

        private static void Fail(string problem = null)
        {
            try
            {
                Unpatch();
            }
            finally
            {
                GameUpdate.PatchFailed(problem);
            }
        }

        /// <summary>
        /// One line naming every other Harmony ID that patches a method we patch, written with
        /// the system report. A clash on one of these methods is the likeliest way another mod
        /// and ours break each other, and without this line a report cannot say which mod.
        /// Only Harmony patches are visible here: an old mod that detours a method by hand
        /// does not show up.
        /// </summary>
        public static void LogSharedMethods()
        {
            if (!_patched)
                return;

            try
            {
                string shared = "";

                foreach (MethodBase method in new Harmony(HarmonyId).GetPatchedMethods())
                {
                    Patches info = Harmony.GetPatchInfo(method);
                    if (info == null)
                        continue;

                    string others = "";
                    foreach (string owner in info.Owners)
                    {
                        if (owner != HarmonyId)
                            others += (others.Length > 0 ? ", " : "") + owner;
                    }

                    if (others.Length > 0)
                        shared += (shared.Length > 0 ? "; " : "") + method.DeclaringType.Name + "." + method.Name + " by " + others;
                }

                Log.Msg("harmony: other mods patching the methods we patch: " + (shared.Length > 0 ? shared : "none"));
            }
            catch (Exception e)
            {
                Log.Warn("Could not list other mods' patches: " + e.Message);
            }
        }

        public static void Unpatch()
        {
            _enabled = false; // A pending CitiesHarmony callback must not patch after disable.
            _patched = false;
            Lighting.HaloAdjuster.InLampEffect = false;
            Lighting.HaloAdjuster.InVehicle = 0;
            RetryCleanup();
        }

        internal static void RetryCleanup()
        {
            if (!_cleanupPending || _patched)
                return;

            if (RemoveOwned(OwnedMethods, RemoveMethod, line => Log.Error(line)))
            {
                _cleanupPending = false;
                Log.Msg("Harmony patches removed (" + HarmonyId + ").");
            }
            else
            {
                Log.Error("Harmony cleanup incomplete (" + HarmonyId + "). Callbacks are inactive. Cleanup will be retried.");
            }
        }

        // GetPatchedMethods filters by this instance's ID. Snapshot before changing the collection.
        private static MethodBase[] OwnedMethods()
        {
            return new List<MethodBase>(new Harmony(HarmonyId).GetPatchedMethods()).ToArray();
        }

        private static void RemoveMethod(MethodBase method)
        {
            new Harmony(HarmonyId).Unpatch(method, HarmonyPatchType.All, HarmonyId);
        }

        // GameCheck.UndoIfFailed reports whether the check failed, even if its one undo attempt
        // threw. Verify ownership ourselves. One failing target must not strand the others.
        private static bool RemoveOwned(Func<MethodBase[]> owned, Action<MethodBase> remove, Action<string> report)
        {
            for (int pass = 0; pass <= 2; pass++)
            {
                MethodBase[] methods;
                try
                {
                    methods = owned();
                }
                catch (Exception e)
                {
                    report("Harmony cleanup could not check patch ownership: " + e);
                    continue;
                }

                if (methods.Length == 0)
                    return true;
                if (pass == 2)
                {
                    report("Harmony still lists " + methods.Length + " method(s) patched by " + HarmonyId);
                    break;
                }

                foreach (MethodBase method in methods)
                {
                    try
                    {
                        remove(method);
                    }
                    catch (Exception e)
                    {
                        report("Harmony cleanup failed for " + method + ": " + e);
                    }
                }
            }
            return false;
        }
    }
}
