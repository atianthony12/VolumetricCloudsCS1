using System;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// NATURAL CLASSIC CLOUDS: the Classic layer's clouds shaped as clouds rather than loaves, one shape for every style since
    /// 1.7.1. Before 2026-11-17 every Classic cloud was the same slab (CloudCommon HeightShape: a rounded base, a tapering
    /// top) at its whole thickness wherever the weather map was a little over its cut, so a cloud kept that thickness out to
    /// its edge, where it ended in a hard wall. Now:
    /// <list type="bullet">
    /// <item>How far inside its cloud a point is (<see cref="Inside"/>) sets how much of <see cref="Dome"/> stands there: a
    /// broad base under a narrower crown, widest at <see cref="Middle"/> of the layer, never taller nor denser at any height
    /// than the old slab (it is the cap), so no core is pushed up and the base stays where it was.</item>
    /// <item><see cref="Tall"/> squeezes the crown: half the layer's height at a cloud's edge, all of it where the map is
    /// highest, humped by the 64^3 noise, over a level underside.</item>
    /// <item>The detail's edge ramps in over a deeper skin near the rim (<see cref="EdgeWiden"/>), so a cloud thins to its
    /// edge instead of ending in a wall; its core keeps the old edge.</item>
    /// </list>
    /// All of it back to the slab over <see cref="BodyDeckFrom"/>-<see cref="BodyDeckTo"/> cover: a closed deck stays closed.
    /// Drawn by the Classic style's own program (CloudShaders.ClassicOn, every quality) and, for the layer the other styles
    /// draw beside their own clouds, by the extras' variant (CloudStyle.ClassicShapeDrawn; 1.7.0 had an older dome there, every
    /// cloud of one height). Pure: tools\test-classicshape.ps1 compiles this file. The shader's LayerDensity is its twin:
    /// change one, change the other.
    /// </summary>
    public static class ClassicShape
    {
        /// <summary>How far in from the edge a cloud is all there, in units of the old edge (the map's _Softness): the dome's and the soft rim's width.</summary>
        public const float Span = 2f;

        /// <summary>The widest level, a share of the layer's height.</summary>
        public const float Middle = 0.25f;

        /// <summary>How much wider the detail's edge is right at the rim (0 in the core): 3 = four times as wide.</summary>
        public const float RimSoftness = 3f;

        /// <summary>
        /// The body goes back to the plain layer over this stretch of cover (the shader's smoothstep on _ClassicCover). Under
        /// the Classic style the shadows' total stays within 0.011 of the light up to 100% (measured 2026-12-22).
        /// </summary>
        public const float BodyDeckFrom = 0.95f, BodyDeckTo = 1f;

        /// <summary>How tall a Classic cloud stands at its edge, a share of the layer, and the map's value where it takes all of it.</summary>
        public const float EdgeHeight = 0.5f, FullHeightAt = 0.75f;

        /// <summary>The 64^3 noise's hump on the crown: its strength, the noise's middle inside a cloud, and the lowest crown.</summary>
        public const float CrownNoise = 2.5f, CrownMiddle = 0.62f, LowestCrown = 0.25f;

        /// <summary>The old shape: the slab every Classic cloud had (CloudCommon HeightShape) at height share <paramref name="h"/>.</summary>
        public static float HeightShape(float h)
        {
            return Clamp01(h * 5f) * Clamp01((1f - h) * 2.5f);
        }

        /// <summary>The slab at a point: what the lean program draws under the other styles, and every program over a closed deck.</summary>
        public static float Slab(float excess, float softness, float h)
        {
            return Clamp01(excess / softness) * HeightShape(h);
        }

        /// <summary>How far inside its cloud a point is, 0..1, where the map is <paramref name="excess"/> over its cut and the old edge is <paramref name="softness"/> wide.</summary>
        public static float Inside(float excess, float softness)
        {
            return Clamp01(excess / (softness * Span));
        }

        /// <summary>How much of the shape is drawn at a cover: all of it to <see cref="BodyDeckFrom"/>, none over a closed deck.</summary>
        public static float Weight(float cover)
        {
            float t = Clamp01((cover - BodyDeckFrom) / (BodyDeckTo - BodyDeckFrom));
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary>What the detail's edge is times at a point (the shader's classicEdge, outside the fragments).</summary>
        public static float EdgeWiden(float excess, float softness, float cover)
        {
            return 1f + Weight(cover) * RimSoftness * (1f - Inside(excess, softness));
        }

        /// <summary>How tall the cloud stands at a point (0.25..1 of the layer): the map there, its cut, and the 64^3 noise as read.</summary>
        public static float Tall(float weather, float threshold, float noise)
        {
            float grown = Clamp01((weather - threshold) / Math.Max(0.05f, FullHeightAt - threshold));
            float tall = EdgeHeight + (1f - EdgeHeight) * grown + CrownNoise * (noise - CrownMiddle);
            return Math.Max(LowestCrown, Math.Min(1f, tall));
        }

        /// <summary>
        /// How much a cloud's crown narrows, beside the other styles' clouds, per time the layer stands thicker than its slider
        /// (CloudStyle.LayerFactor, up to 1.75x) over the same narrow edge: without it those clouds were blocks, their walls up
        /// to 1.75x as steep as Classic's.
        /// </summary>
        public const float CrownPerThickness = 5f;

        /// <summary>The narrowing at a thickness factor (the shader's LayerCrown): none at 1 or under, and none under Classic.</summary>
        public static float Crown(float thicker)
        {
            return CrownPerThickness * Math.Max(0f, thicker - 1f);
        }

        /// <summary>A broad base under a narrower crown, at the layer's whole height: the shader's ClassicDome.</summary>
        public static float Dome(float inside, float h, float crown)
        {
            float below = Clamp01(1f - 4f * h);
            float above = Clamp01((h - Middle) / (1f - Middle));
            return Math.Min(Clamp01(2.85f * inside / (1f + crown * above) - below * below - above * (0.7f + 0.6f * above)), HeightShape(h));
        }

        /// <summary>
        /// The layer's cloud body: <see cref="Dome"/> squeezed to <see cref="Tall"/> above its widest level, so neighbouring
        /// clouds and one cloud's humps differ in height over a level underside. The plain layer over a closed deck.
        /// CloudCommon LayerDensity's twin.
        /// </summary>
        public static float Body(float weather, float threshold, float softness, float h, float cover, float noise, float crown)
        {
            float slab = Slab(weather - threshold, softness, h);
            float level = h > Middle ? Middle + (h - Middle) / Tall(weather, threshold, noise) : h;
            return slab + (Dome(Inside(weather - threshold, softness), level, crown) - slab) * Weight(cover);
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }
    }
}
