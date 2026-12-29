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

        /// <summary>The volume's sun up to <see cref="FairCover"/>, x the game's (the original split's, x2.5) and under a closed deck.</summary>
        public const float FairSun = 2.5f, DeckSun = 0.75f;

        /// <summary>Cloud cover (0..1) up to which the clouds keep the whole <see cref="FairSun"/>.</summary>
        public const float FairCover = 0.42f;

        /// <summary>
        /// Only the raymarched clouds; the distant layer and the rainbow keep the original split. The sun: whole while the
        /// clouds are scattered, eased down to a closed deck's; the sky light: more under a deck and seen from below it.
        /// </summary>
        /// <remarks>
        /// 2026-12-30, the author: "the clouds are still too dark, even at 300% brightness". Two causes. Light and Shade's
        /// last picture step (its Tone pass) took every white down, clouds too: no light at all got a cloud past code ~244, and
        /// the sunlit sides of the author's picture all sat at 226-230 beside a sky of 222-227. Light and Shade 0.1.8 keeps the clouds out of it.
        /// And this split fell from x2.45 at 31% cover to x0.85 at 50%, less than the game's own sun, on a bench that left that
        /// step out. The bench with it: 50% cover, 5 / 50 / 95% of the cloud's codes from 163 / 225 / 234 to about 200 / 246 / 250.
        /// Much over x2.5 and the folds go: the curve is at 246 by a scene level of 2.
        /// </remarks>
        public static void VolumeLifts(float lift, float onPicture, float coverage, float aboveDeck, ref float sun, ref float sky)
        {
            if (!(lift > 1f) || !(onPicture > 0f))
                return;

            float cover2 = coverage * coverage;
            float fill = 0.52f + 0.48f * cover2 * cover2 + 0.25f * (1f - aboveDeck);
            float open = System.Math.Min(1f, System.Math.Max(0f, (1f - coverage) / (1f - FairCover)));
            float direct = DeckSun + (FairSun - DeckSun) * open * open;
            float weight = System.Math.Min(onPicture, 1f) * System.Math.Min(lift - 1f, 1f);
            sun = sun * (1f - weight) + direct * weight;
            sky = sky * (1f - weight) + fill * weight;
        }
    }
}
