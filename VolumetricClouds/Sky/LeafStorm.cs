using System;
using System.Collections.Generic;
using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// FALLEN LEAVES IN A STORM (2026-12-04, the author: weather belongs in this mod, "with any
    /// customization option possible like wind threshold, amount, colors"): when the wind passes the
    /// row's threshold, leaves come down under every tree round the view within seconds, lying
    /// thickest a breeze above it; when it drops they thin out over the row's minutes of unpaused
    /// play. Sky.FallenLeaves draws them; this is the rule, pure (tools/test-fallenleaves.ps1).
    /// </summary>
    public sealed class LeafStorm
    {
        /// <summary>How far above the threshold (breezes) they lie thickest: a stormy wind's 2 to a gale's 3 by default.</summary>
        public const float FullAbove = 1f;

        /// <summary>Seconds (unpaused) to come all the way.</summary>
        public const float RiseSeconds = 4f;

        /// <summary>Below this they are gone: nothing is drawn, the map is let go.</summary>
        public const float Gone = 0.002f;

        /// <summary>Under every crown, shifted this far downwind (m).</summary>
        public const float WindShift = 2.5f;

        /// <summary>A painted look's "under trees" weight (0.8) x its 1.6 boost: the density 100% lays under a crown.</summary>
        public const float UnderCrowns = 1.28f;

        /// <summary>0 none .. 1 the most: how thick they lie now.</summary>
        public float Amount;

        /// <summary>How much a wind of <paramref name="breezes"/> calls for, 0..1, starting at <paramref name="from"/> (smooth over one breeze).</summary>
        public static float Target(float breezes, float from)
        {
            if (float.IsNaN(breezes) || float.IsNaN(from))
                return 0f;
            float t = Mathf.Clamp01((breezes - from) / FullAbove);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// <paramref name="seconds"/> of unpaused play with the wind calling for <paramref name="target"/>:
        /// up to it within RiseSeconds, down to it over <paramref name="fadeSeconds"/> (all the way). True when it changed.
        /// </summary>
        public bool Step(float seconds, float target, float fadeSeconds)
        {
            if (seconds <= 0f || float.IsNaN(seconds))
                return false;
            target = Mathf.Clamp01(float.IsNaN(target) ? 0f : target);
            fadeSeconds = Mathf.Max(1f, float.IsNaN(fadeSeconds) ? 180f : fadeSeconds);
            float before = Amount;
            if (target > Amount)
                Amount = Mathf.Min(target, Amount + seconds / RiseSeconds);
            else
                Amount = Mathf.Max(target, Amount - seconds / fadeSeconds);
            if (Amount < Gone && target < Gone)
                Amount = 0f;
            return Amount != before;
        }

        public bool Showing
        {
            get { return Amount >= Gone; }
        }

        /// <summary>The shader's density: the row (1 = 100%) x the amount x what a crown lays.</summary>
        public static float DensityOf(float row, float amount)
        {
            if (float.IsNaN(amount) || amount < Gone || float.IsNaN(row) || row <= 0f)
                return 0f;
            return Mathf.Clamp(row, 0f, 2f) * Mathf.Clamp01(amount) * UnderCrowns;
        }

        // ---- the looks the rows pick --------------------------------------------------------

        /// <summary>The "Kind of leaves" choices (append-only: the file holds the value).</summary>
        public const int KindRedOak = 0, KindMaple = 1, KindBoth = 2;

        /// <summary>The scans' keys (Resources/Leaves/leaves.txt) a kind uses: one, or two mixed.</summary>
        public static string[] SetsOf(int kind)
        {
            switch (kind)
            {
                case KindMaple: return new[] { "maple" };
                case KindBoth: return new[] { "red_oak", "maple" };
                default: return new[] { "red_oak" };
            }
        }

        /// <summary>The "Leaf colors" choices (append-only: the file holds the value).</summary>
        public const int ColoursNatural = 0, ColoursAutumn = 1, ColoursGolden = 2, ColoursRed = 3, ColoursBrown = 4, ColoursGreen = 5, ColoursMixed = 6;

        public const int ColourChoices = 7;

        /// <summary>
        /// A colour choice's palette (sRGB 0xRRGGBB, each leaf takes one) and how far each leaf takes its
        /// palette colour over the scan's own (the scan's light and dark kept). Autumn is the painted
        /// leaves' first look: the red oak recoloured 70% to one orange.
        /// </summary>
        public static uint[] PaletteOf(int choice, out float recolour)
        {
            switch (choice)
            {
                case ColoursNatural:
                    recolour = 0f;
                    return new uint[] { 0xC8691Cu };
                case ColoursGolden:
                    recolour = 0.75f;
                    return new uint[] { 0xD9A21Bu, 0xE3B53Fu, 0xC98F1Au };
                case ColoursRed:
                    recolour = 0.75f;
                    return new uint[] { 0xA8321Eu, 0x8E2A1Au, 0xC04A22u };
                case ColoursBrown:
                    recolour = 0.75f;
                    return new uint[] { 0x7A4A23u, 0x6B4226u, 0x8A5A30u };
                case ColoursGreen:
                    recolour = 0.75f;
                    return new uint[] { 0x5E7A2Au, 0x6F8A30u, 0x4F6B25u };
                case ColoursMixed:
                    recolour = 0.7f;
                    return new uint[] { 0xC8691Cu, 0xD9A21Bu, 0xA8321Eu, 0x7A4A23u };
                default:
                    recolour = 0.7f;
                    return new uint[] { 0xC8691Cu };
            }
        }

        /// <summary>An sRGB colour as the shader takes it: linear (the curve worked out here, so tests run it offline).</summary>
        public static Vector4 Linear(uint rgb)
        {
            return new Vector4(ToLinear((byte)(rgb >> 16)), ToLinear((byte)(rgb >> 8)), ToLinear((byte)rgb), 1f);
        }

        private static float ToLinear(byte v)
        {
            float c = v / 255f;
            return c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055f) / 1.055f, 2.4);
        }

        // ---- the crowns ---------------------------------------------------------------------

        /// <summary>Leaves under a crown fall from the trunk out to this many of its radii.</summary>
        public const float CrownReach = 1.4f;

        /// <summary>A tree's crown radius from its generated width at its mean scale: half of it, 1.5 .. 12 m.</summary>
        public static float CrownRadius(float generatedWidth, float minScale, float maxScale)
        {
            float width = generatedWidth > 0f && !float.IsNaN(generatedWidth) ? generatedWidth * 0.5f * (minScale + maxScale) : 6f;
            return Mathf.Clamp(width * 0.5f, 1.5f, 12f);
        }

        /// <summary>
        /// The crowns into <paramref name="into"/> (side x side texels of <paramref name="texel"/> m from
        /// (ox, oz), row by row, z outer): 1 near a trunk shifted (sx, sz) downwind, none past CrownReach
        /// radii, the strongest tree kept. Trees as (x, z, radius) triples.
        /// </summary>
        public static void Crowns(IList<float> trees, float ox, float oz, float texel, int side, float sx, float sz, float[] into)
        {
            Array.Clear(into, 0, into.Length);
            if (trees == null)
                return;
            for (int t = 0; t + 2 < trees.Count; t += 3)
            {
                float r = Mathf.Max(trees[t + 2], 0.5f);
                float cx = trees[t] + sx, cz = trees[t + 1] + sz, reach = r * CrownReach;
                int ix0 = Mathf.Max(0, Mathf.FloorToInt((cx - reach - ox) / texel)), ix1 = Mathf.Min(side - 1, Mathf.CeilToInt((cx + reach - ox) / texel));
                int iz0 = Mathf.Max(0, Mathf.FloorToInt((cz - reach - oz) / texel)), iz1 = Mathf.Min(side - 1, Mathf.CeilToInt((cz + reach - oz) / texel));
                float inner = 0.35f * r;
                for (int iz = iz0; iz <= iz1; iz++)
                {
                    float dz = oz + (iz + 0.5f) * texel - cz;
                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        float dx = ox + (ix + 0.5f) * texel - cx;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d >= reach)
                            continue;
                        float s = Mathf.Clamp01((d - inner) / (reach - inner));
                        float w = 1f - s * s * (3f - 2f * s);
                        int i = iz * side + ix;
                        if (w > into[i])
                            into[i] = w;
                    }
                }
            }
        }

        /// <summary>A float as IEEE half, for the map's raw upload (round to nearest; no NaN in the map).</summary>
        public static ushort Half(float f)
        {
            uint x = new FloatBits { Float = f }.Bits;
            uint sign = (x >> 16) & 0x8000u;
            int exp = (int)((x >> 23) & 0xFF) - 127 + 15;
            uint mant = x & 0x7FFFFFu;
            if (exp <= 0)
            {
                if (exp < -10)
                    return (ushort)sign;
                mant |= 0x800000u;
                int shift = 14 - exp;
                uint half = mant >> shift;
                if (((mant >> (shift - 1)) & 1u) != 0u)
                    half++;
                return (ushort)(sign | half);
            }

            if (exp >= 31)
                return (ushort)(sign | 0x7BFFu);
            uint h = sign | ((uint)exp << 10) | (mant >> 13);
            if ((mant & 0x1000u) != 0u)
                h++;
            return (ushort)h;
        }

        /// <summary>A float's bits without an allocation.</summary>
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
        private struct FloatBits
        {
            [System.Runtime.InteropServices.FieldOffset(0)] public float Float;
            [System.Runtime.InteropServices.FieldOffset(0)] public uint Bits;
        }
    }
}
