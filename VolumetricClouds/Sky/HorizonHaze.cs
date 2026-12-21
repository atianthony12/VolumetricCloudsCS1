using System;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// THE HORIZON HAZE (1.7.0): near the horizon the clouds dissolve into the air instead of ending on a line, in every
    /// cloud style and on every quality. Nothing to set. Curved clouds draw the sky down to the horizon themselves, so the
    /// haze goes as they come in. Not drawn by Simpler clouds. Pure: tools\test-classicshape.ps1 compiles this file; the
    /// twin is in CloudRaymarchPass.cginc's frag (_HorizonHaze): change one, change the other.
    /// </summary>
    public static class HorizonHaze
    {
        /// <summary>The cover (0..1) from which it is all there: an empty sky has nothing to dissolve.</summary>
        public const float FullFrom = 0.2f;

        /// <summary>The cover over which the sky counts as closing into a deck.</summary>
        public const float DeckFrom = 0.55f, DeckTo = 0.95f;

        /// <summary>The ray's height (dir.y) up to which it is whole, and where it is gone: open sky, and what a closed one adds.</summary>
        public const float WholeTo = 0.035f, GoneAt = 0.15f, GoneAtDeck = 0.09f;

        /// <summary>_HorizonHaze.x: 0 (none of it runs) under an empty sky and with Curved clouds all in.</summary>
        public static float Strength(float cover, float curvedShare)
        {
            return Smooth(cover / FullFrom) * (1f - Clamp01(curvedShare));
        }

        /// <summary>_HorizonHaze.y: how closed the sky is, 0..1.</summary>
        public static float Deck(float cover)
        {
            return Smooth((cover - DeckFrom) / (DeckTo - DeckFrom));
        }

        /// <summary>_HorizonHaze.z: the ray's height where it is gone.</summary>
        public static float Gone(float cover)
        {
            return GoneAt + GoneAtDeck * Deck(cover);
        }

        /// <summary>The haze on a ray, 0..1, from <paramref name="gap"/> metres under the cloud base, before the strength.</summary>
        public static float At(float gap, float rayY, float cover)
        {
            float angle = 1f - Smooth((rayY - WholeTo) / (Gone(cover) - WholeTo));
            return angle * Smooth((gap - 1800f * Math.Max(rayY, 0f)) / 280f);
        }

        private static float Smooth(float x)
        {
            x = Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }
    }
}
