using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// The light small things in the air near the ground are drawn in (<see cref="WindDebris"/>'s leaves
    /// and dust): the fog's own, and how much of them the fog in front leaves.
    /// </summary>
    public static class AirLight
    {
        /// <summary>The air's ambient and its sun, as the fog has them (CloudVolume, each frame).</summary>
        public static Color Ambient { get; set; }
        public static Color Sun { get; set; }

        /// <summary>
        /// How much of a thing the fog between it and the camera leaves, roughly: the fog's extinction
        /// over half the way (the camera is mostly above the layer). 1 without fog.
        /// </summary>
        internal static float FogInFront(float distance)
        {
            if (!CloudFog.Active)
                return 1f;

            float density = Mathf.Max(0f, Settings.Now(Settings.FogDensity, Settings.FogDensitySunset, Settings.FogDensityNight,
                Settings.Defaults.FogDensity)) * CloudFog.Look.Density;
            return Mathf.Exp(-CloudFog.BaseExtinction * density * CloudFog.Amount * distance * 0.5f);
        }
    }
}
