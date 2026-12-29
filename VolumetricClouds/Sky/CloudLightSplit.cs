namespace VolumetricClouds.Sky
{
    /// <summary>
    /// PURE. How Light and Shade's lift on the clouds (<see cref="SceneAmbient.CloudLight"/>, x5.4 by day) is
    /// shared between their two lights, the sun and the sky light that fills their shade, while that mod
    /// shows them through its picture's curve (<see cref="SceneAmbient.CloudsOnPicture"/>).
    /// </summary>
    /// <remarks>
    /// Only for a look made for it (<see cref="Settings.CloudsForLightAndShade"/>, 2026-12-15): the split takes
    /// about half of the clouds' light away, which Light and Shade's own profile gives back with brighter clouds.
    /// Every other look, its older profile included, keeps the whole lift, so an update of this mod alone
    /// never leaves a player with dark clouds.
    ///
    /// 2026-12-10, the author with Light and Shade's sky on: the clouds "lose a LOT of details", and Cloud
    /// brightness did not bring them back. By day Light and Shade shows the clouds over its sky through its
    /// picture's curve (the city's), which is at screen code ~246 by a scene level of 2 and ~252 by 4; at
    /// x5.4 on both lights a whole cloud, shade to sunlit side, sat in ~10 codes (in the game's light, ~80).
    /// Its sky, through the sky's own curve, shows at ~218, so only ~37 codes are left above it: lowering
    /// both lights together (Cloud brightness) brings the detail back but sinks the sunlit tops to the
    /// sky's level and leaves grey cores. The sun taking part of the lift and the sky light none of it keeps
    /// the tops over the sky and lets the shade sit below it, as cumulus does against a bright blue sky
    /// (a 1D model of Light and Shade's two curves: tops ~246, shade ~186 against the sky's 218). Light and Shade
    /// and its sky are left exactly as they are.
    ///
    /// Only while the clouds take the picture's curve: none of it from 4 degrees down, where Light and Shade
    /// shows them through the sky's curve (and at night, the moon's lift), so the twilight and moonlit
    /// clouds keep the whole lift they were tuned with. Without Light and Shade the lift is 1 and both lights
    /// come back as exactly that.
    /// </remarks>
    public static class CloudLightSplit
    {
        /// <summary>The share of the lift above 1 the clouds' sun takes on the picture's curve: x5.40 -> x2.50.</summary>
        public const float SunShare = 0.34f;

        /// <summary>The share the clouds' sky light (their shade) takes there: x5.40 -> x1, the game's own.</summary>
        public const float SkyShare = 0f;

        /// <summary>
        /// The sun's and the sky light's multipliers for a lift and a share of the clouds on the picture's
        /// curve (0..1). Both are the lift itself, exactly, unless it is over 1 and the share over 0.
        /// </summary>
        public static void Lifts(float lift, float onPicture, out float sun, out float sky)
        {
            sun = lift;
            sky = lift;
            if (!(lift > 1f) || !(onPicture > 0f))
                return;

            float share = onPicture < 1f ? onPicture : 1f;
            float above = lift - 1f;
            sun = 1f + above * (1f + (SunShare - 1f) * share);
            sky = 1f + above * (1f + (SkyShare - 1f) * share);
        }

        /// <summary>
        /// Only the raymarched clouds. The distant layer and rainbow keep the original split.
        /// On the daytime picture curve a scene level of two is already almost white. With
        /// the brighter profile, even the game's sun alone puts most tops above that level.
        /// Fit the two inputs before scattering, so a thin rim and a deep shadow stay distinct.
        /// </summary>
        /// <returns>The direct gain over the original 40% fade, for ground bounce.</returns>
        public static float VolumeLifts(float lift, float onPicture, float coverage, float aboveDeck, ref float sun, ref float sky)
        {
            if (!(lift > 1f) || !(onPicture > 0f))
                return 1f;

            // Unity 5.6, 30 and 55 degree sun, cameras above and below. The underside
            // needs more fill. Use the same smooth height transition as CloudBrightness.
            // A closed deck returns to full ambient at the top, with more below.
            float cover2 = coverage * coverage;
            float fill = 0.52f + 0.48f * cover2 * cover2 + 0.25f * (1f - aboveDeck);
            float weight = System.Math.Min(onPicture, 1f) * System.Math.Min(lift - 1f, 1f);
            // Scattered clouds under a high sun looked grey beside the bright sky.
            // Favour direct light over uniform fill, most under the deck where the
            // tops are hidden. Keep the shade on its existing 40 to 65% curve.
            float direct = 0.66f, previous = direct;
            if (coverage < 0.65f)
            {
                float t = System.Math.Min(1f, (0.65f - coverage) / 0.25f);
                float shade = t * t * (3f - 2f * t);
                // Keep the full sun boost through half cover, then ease it out by 65%.
                float u = coverage <= 0.50f ? 1f : (0.65f - coverage) / 0.15f;
                float sunlight = u * u * (3f - 2f * u);
                // Keep the original scattered-cloud response for ground bounce.
                float scattered = System.Math.Min(1f, System.Math.Max(0f, (coverage - 0.30f) / 0.10f));
                float under = 0.05f + 0.09f * scattered * scattered * (3f - 2f * scattered);
                float extra = 0.05f + under * (1f - aboveDeck);
                previous += shade * extra;
                // Thin, scattered clouds need more direct light against a bright sky,
                // especially from below. Return to the half-cover response by 50%.
                float sparse = System.Math.Min(1f, System.Math.Max(0f, (0.50f - coverage) / 0.18f));
                sparse = sparse * sparse * (3f - 2f * sparse);
                direct += sunlight * (0.05f + 0.14f * (1f - aboveDeck))
                        + sparse * (0.94f + 0.66f * (1f - aboveDeck));
                fill -= shade * (0.08f - 0.04f * aboveDeck);
            }
            float oldSun = sun * (1f - weight) + previous * weight;
            sun = sun * (1f - weight) + direct * weight;
            sky = sky * (1f - weight) + fill * weight;
            return sun / oldSun;
        }

        // With Light through clouds turned up, the long tail of scattered sunlight
        // can wash out the folds. Steepen it only for the added sparse-cloud light.
        // The existing gain at and above half cover must leave the tail untouched.
        public static float ThroughScale(float gain, float coverage)
        {
            if (gain <= 1f || coverage >= 0.50f)
                return 1f;

            float t = System.Math.Min(1f, (0.50f - coverage) / 0.10f);
            return 1f + 0.56f * (gain - 1f) * (t * t * (3f - 2f * t));
        }
    }
}
