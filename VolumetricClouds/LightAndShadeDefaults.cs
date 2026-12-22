using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Plugins;

namespace VolumetricClouds
{
    /// <summary>
    /// THE MOD DEFAULTS UNDER LIGHT AND SHADE'S SKY (1.7.0, the author: "if the mod detects L&amp;S is installed, mod defaults
    /// becomes: On L&amp;S High: the profile we have with cumulus etc; On L&amp;S Medium and Low: the L&amp;S profile but with Classic
    /// clouds only"). That mod's sky is several times brighter than the game's, and the defaults' brightness, rain and fog are
    /// tuned for the game's. <see cref="Rows"/> is laid over the built-in defaults of either kind (Profiles.DefaultsFor): the
    /// cloud style stays the quality preset's, and none of these rows adds work to a frame.
    /// </summary>
    /// <remarks>
    /// "This should only apply to players with L&amp;S", and "only the mod defaults are affected": a saved profile, a sky with
    /// unsaved changes and a sky in no profile are never touched (Profiles.FollowLightAndShade).
    /// </remarks>
    internal static class LightAndShadeDefaults
    {
        private const string AssemblyName = "LightAndShade", TypeName = "RealLight.WeatherLink", PropertyName = "SkyDrawn";

        /// <summary>
        /// Name, value, in the file's words: the look of the profile Light and Shade made for this mod until its 0.1.5, at the
        /// values it gave that profile for 1.7 (its SisterProfiles.WeatherLook with WeatherSplit over it; that mod's
        /// test-sister-profiles compares the two).
        /// </summary>
        internal static readonly string[] Rows =
        {
            "CloudLight", "300", "CloudLightSunset", "185", "CloudLightNight", "65",
            "CloudLightOvercast", "200", "CloudLightSunsetOvercast", "40", "CloudLightNightOvercast", "40",
            "LightInsideClouds", "100", "LightInsideCloudsSunset", "70", "LightInsideCloudsNight", "70",
            "LightInsideCloudsOvercast", "100", "LightInsideCloudsSunsetOvercast", "165", "LightInsideCloudsNightOvercast", "115",
            "CloudsForLightAndShade", "true",
            "SunsetLight", "120",
            "NightGlow", "80",
            "CloudDayOpacity", "100", "CloudSunsetOpacity", "0", "CloudNightOpacity", "100",
            "CloudDayOpacityOvercast", "100", "CloudSunsetOpacityOvercast", "0", "CloudNightOpacityOvercast", "100",
            "CloudLightGap", "0",
            "CloudShadowFullness", "8",
            "RainCurtains", "285",
            "RainCurtainLight", "30", "RainCurtainLightSunset", "30", "RainCurtainLightNight", "10",
            "RainStreakOpacity", "40",
            "LightningBrightness", "100",
            "FogBrightness", "80", "FogBrightnessSunset", "55", "FogBrightnessNight", "20",
            "FogBrightnessOvercast", "65", "FogBrightnessSunsetOvercast", "60", "FogBrightnessNightOvercast", "20",
            "FogTint", "-0.25", "FogTintSunset", "-0.25", "FogTintNight", "-0.1",
            "FogTintOvercast", "-0.25", "FogTintSunsetOvercast", "-0.25", "FogTintNightOvercast", "-0.7",
            "HaloRadius", "40", "HaloFlareFar", "60", "HaloFlareVehicles", "30",
        };

        /// <summary><paramref name="values"/> with <see cref="Rows"/> over them, every other value kept (pure).</summary>
        internal static Dictionary<string, string> Over(Dictionary<string, string> values)
        {
            var over = new Dictionary<string, string>(values);
            for (int i = 0; i + 1 < Rows.Length; i += 2)
                over[Rows[i]] = Rows[i + 1];

            return over;
        }

        /// <summary>
        /// Light and Shade is enabled and set to draw its own sky. It says so itself, from its 0.1.5: an older one, which still
        /// makes a profile here out of these defaults, reads as absent. <paramref name="why"/> is for the log. Never throws.
        /// </summary>
        internal static bool SkyDrawn(out string why)
        {
            why = "Light and Shade is not there";
            try
            {
                foreach (PluginManager.PluginInfo plugin in Singleton<PluginManager>.instance.GetPluginsInfo())
                {
                    if (!plugin.isEnabled)
                        continue;

                    foreach (Assembly assembly in plugin.GetAssemblies())
                    {
                        if (assembly.GetName().Name != AssemblyName)
                            continue;

                        if (Says(assembly, out why))
                            return true;
                    }
                }
            }
            catch (Exception e)
            {
                why = "Light and Shade could not be asked (" + e.Message + ")";
            }

            return false;
        }

        /// <summary>What this Light and Shade says of its sky (<see cref="SkyDrawn"/>); false for one too old to say.</summary>
        internal static bool Says(Assembly lightAndShade, out string why)
        {
            Type type = lightAndShade.GetType(TypeName);
            PropertyInfo property = type != null ? type.GetProperty(PropertyName, BindingFlags.Public | BindingFlags.Static) : null;
            string name = "Light and Shade " + lightAndShade.GetName().Version;
            if (property == null || property.PropertyType != typeof(bool))
            {
                why = name + " is from before 0.1.5";
                return false;
            }

            bool drawn = (bool)property.GetValue(null, null);
            why = name + (drawn ? " draws its own sky" : " leaves the sky to the game");
            return drawn;
        }
    }
}
