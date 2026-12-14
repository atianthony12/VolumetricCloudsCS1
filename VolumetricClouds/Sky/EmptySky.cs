using System;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// SKIP THE EMPTY SKY (1.5.0): per cell of the weather map, the most cloud it can hold, so the
    /// cloud march can jump over sky where no sample could find any. Same picture by construction:
    /// only samples that would have returned exactly 0 are skipped, and the ones taken stay where
    /// they were (whole steps).
    /// </summary>
    /// <remarks>
    /// Pure, no Unity types: tools/test-emptysky.ps1 compiles this file on its own.
    ///
    /// The map is n / <see cref="CellTexels"/> square (96 for the 384 weather map), one texel a FINE
    /// cell of 4 x 4 weather texels (140 m at the default 13.5 km tile), holding four bytes:
    ///   r = the most weather in the fine cell, as the GPU reads it, rounded UP, plus one step;
    ///   g = the same over its COARSE cell (<see cref="CoarseCells"/> x that: 560 m), repeated in each;
    ///   b, a = the same two for the Cumulus style's normal score (linear: exact).
    /// Each fine cell takes the texels round it too: bilinear filtering reads the neighbours, so a
    /// point anywhere in the cell reads nothing above its maximum. Both wrap like the weather map.
    /// Whether the GPU gamma-decodes the weather texture is measured (CloudDensityField); decoding is
    /// monotonic, so the most decoded value is the decoded most -- the cell maxima are of the STORED
    /// bytes, decoded once at the end.
    /// </remarks>
    public static class EmptySky
    {
        /// <summary>Weather texels along one side of a fine cell.</summary>
        public const int CellTexels = 4;

        /// <summary>Fine cells along one side of a coarse cell.</summary>
        public const int CoarseCells = 4;

        /// <summary>
        /// The most of <paramref name="texels"/> (n x n, row by row, wrapping) in each cell of
        /// <paramref name="cell"/> x <paramref name="cell"/> texels and one texel round it.
        /// </summary>
        public static byte[] CellMax(byte[] texels, int n, int cell)
        {
            int m = n / cell;
            var max = new byte[m * m];

            for (int cy = 0; cy < m; cy++)
            {
                for (int cx = 0; cx < m; cx++)
                {
                    byte best = 0;
                    for (int y = cy * cell - 1; y <= (cy + 1) * cell; y++)
                    {
                        int row = Wrap(y, n) * n;
                        for (int x = cx * cell - 1; x <= (cx + 1) * cell; x++)
                        {
                            byte v = texels[row + Wrap(x, n)];
                            if (v > best)
                                best = v;
                        }
                    }

                    max[cy * m + cx] = best;
                }
            }

            return max;
        }

        /// <summary>
        /// Each fine cell's coarse cell's most: the largest of the <paramref name="factor"/> x
        /// <paramref name="factor"/> fine cells it is one of (whose maxima already take the texels round
        /// them). Same layout as <paramref name="fine"/>, m x m.
        /// </summary>
        public static byte[] Coarse(byte[] fine, int m, int factor)
        {
            var coarse = new byte[fine.Length];

            for (int by = 0; by < m; by += factor)
            {
                for (int bx = 0; bx < m; bx += factor)
                {
                    byte best = 0;
                    for (int y = by; y < Math.Min(by + factor, m); y++)
                        for (int x = bx; x < Math.Min(bx + factor, m); x++)
                            best = Math.Max(best, fine[y * m + x]);

                    for (int y = by; y < Math.Min(by + factor, m); y++)
                        for (int x = bx; x < Math.Min(bx + factor, m); x++)
                            coarse[y * m + x] = best;
                }
            }

            return coarse;
        }

        /// <summary>
        /// A stored weather byte as the shader reads it, rounded UP to a byte and one step more: the
        /// GPU's own decoding may differ from this formula in the last bit, and a bound must never be
        /// below the value it bounds. 255 stays 255 (nothing is above it).
        /// </summary>
        public static byte AsDrawnUp(byte stored, bool srgb)
        {
            if (stored >= 255)
                return 255;

            double v = stored / 255.0;
            if (srgb)
                v = v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

            int up = (int)Math.Ceiling(v * 255.0 - 1e-9) + 1;
            return (byte)Math.Min(255, up);
        }

        /// <summary>
        /// The map's texels, four bytes each (r, g, b, a as in the remarks), m x m, from the weather
        /// texture's stored bytes and the score texture's, both n x n.
        /// </summary>
        public static byte[] Build(byte[] weather, byte[] score, int n, bool srgb)
        {
            int m = n / CellTexels;
            byte[] weatherFine = CellMax(weather, n, CellTexels);
            byte[] scoreFine = CellMax(score, n, CellTexels);
            byte[] weatherCoarse = Coarse(weatherFine, m, CoarseCells);
            byte[] scoreCoarse = Coarse(scoreFine, m, CoarseCells);

            var rgba = new byte[m * m * 4];
            for (int i = 0; i < m * m; i++)
            {
                rgba[i * 4] = AsDrawnUp(weatherFine[i], srgb);
                rgba[i * 4 + 1] = AsDrawnUp(weatherCoarse[i], srgb);
                rgba[i * 4 + 2] = scoreFine[i];
                rgba[i * 4 + 3] = scoreCoarse[i];
            }

            return rgba;
        }

        /// <summary>
        /// The share of fine cells the Classic layer leaves empty at this threshold (the shader's test:
        /// most weather at or under it), 0..1. For the log and for whether the skip is worth asking. Under
        /// Soft and Mixed the threshold is the lowest any of their clouds starts at.
        /// </summary>
        public static float EmptyShare(byte[] rgba, float threshold)
        {
            return EmptyShare(rgba, threshold, false, 0f, 0f);
        }

        /// <summary>
        /// The same with the Cumulus style's heaps too (<paramref name="cumulus"/>): a cell is empty
        /// only if their coverage line, <paramref name="lineA"/> + <paramref name="lineB"/> x score, is
        /// at or under 0 at its highest score -- the shader's test, CloudMedia CellEmpty.
        /// </summary>
        public static float EmptyShare(byte[] rgba, float threshold, bool cumulus, float lineA, float lineB)
        {
            int cells = rgba.Length / 4;
            if (cells == 0)
                return 0f;

            int empty = 0;
            for (int i = 0; i < cells; i++)
            {
                if (rgba[i * 4] / 255f > threshold)
                    continue;

                if (cumulus && !(lineB >= 0f && lineA + lineB * (rgba[i * 4 + 2] / 255f) <= 0f))
                    continue;

                empty++;
            }

            return empty / (float)cells;
        }

        /// <summary>
        /// <see cref="EmptyShare(byte[], float, bool, float, float)"/> without walking the cells (2026-12-14): without the
        /// lifecycle the threshold still moves every frame while the game's cover eases, and the walk is over every cell
        /// of the skip map (147,456 with Larger weather pattern, ~1 ms). Built once per map from its bytes: how many
        /// cells hold each (fine weather byte, fine score byte) pair, as prefix sums.
        /// </summary>
        /// <remarks>
        /// The same answer to the last bit: the shader's two tests are asked of each of the 256 byte values with the
        /// very expressions the per-cell walk uses, and the cells whose bytes pass are counted from the table. That
        /// needs the passing bytes to be the lowest ones (a prefix of 0..255), true of these monotone tests but checked
        /// on every call anyway: when it does not hold, the per-cell walk answers. Immutable; 257 x 257 ints (~260 KB).
        /// </remarks>
        public sealed class ShareTable
        {
            private const int Side = 257;

            private readonly byte[] _rgba;
            private readonly int _cells;

            // _below[w * Side + s]: the cells whose weather byte is under w and whose score byte is under s (0..256 each).
            private readonly int[] _below;

            public ShareTable(byte[] rgba)
            {
                _rgba = rgba;
                _cells = rgba.Length / 4;
                _below = new int[Side * Side];

                for (int i = 0; i < _cells; i++)
                    _below[(rgba[i * 4] + 1) * Side + rgba[i * 4 + 2] + 1]++;

                for (int w = 1; w < Side; w++)
                    for (int s = 1; s < Side; s++)
                        _below[w * Side + s] += _below[w * Side + s - 1];

                for (int w = 1; w < Side; w++)
                    for (int s = 1; s < Side; s++)
                        _below[w * Side + s] += _below[(w - 1) * Side + s];
            }

            /// <summary>Exactly <see cref="EmptySky.EmptyShare(byte[], float, bool, float, float)"/> of the bytes this was built from.</summary>
            public float EmptyShare(float threshold, bool cumulus, float lineA, float lineB)
            {
                if (_cells == 0)
                    return 0f;

                // The weather bytes that pass, the walk's own test; a byte passing after one failed is no prefix.
                int passW = 0;
                bool failed = false;
                for (int b = 0; b < 256; b++)
                {
                    if (b / 255f > threshold)
                    {
                        failed = true;
                        continue;
                    }

                    if (failed)
                        return EmptySky.EmptyShare(_rgba, threshold, cumulus, lineA, lineB);
                    passW++;
                }

                int passS = 256;
                if (cumulus)
                {
                    passS = 0;
                    failed = false;
                    for (int s = 0; s < 256; s++)
                    {
                        if (!(lineB >= 0f && lineA + lineB * (s / 255f) <= 0f))
                        {
                            failed = true;
                            continue;
                        }

                        if (failed)
                            return EmptySky.EmptyShare(_rgba, threshold, cumulus, lineA, lineB);
                        passS++;
                    }
                }

                int empty = _below[passW * Side + passS];
                return empty / (float)_cells;
            }
        }

        private static int Wrap(int v, int n)
        {
            int r = v % n;
            return r < 0 ? r + n : r;
        }
    }
}
