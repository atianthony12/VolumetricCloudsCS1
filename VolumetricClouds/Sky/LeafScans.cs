using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// One set of photo-scanned leaves (Resources/Leaves/leaves.txt, ambientCG's CC0 Leaf Sets: see
    /// THIRD-PARTY-NOTICES.md): 16 leaves in a 4 x 4 grid of its texture, each its box. Pure.
    /// </summary>
    public sealed class LeafScanSet
    {
        public const int Leaves = 16;

        public string Key, Title, Source;
        public int Width, Height;

        /// <summary>The longest side of any leaf's box, pixels: the set's leaf size.</summary>
        public int Longest;

        /// <summary>The leaves' mean colour, linear, and its luminance.</summary>
        public Vector3 Mean;
        public float MeanLuminance;

        /// <summary>A leaf's mean opaque area over Longest squared.</summary>
        public float Area;

        /// <summary>Each leaf: its box's centre and half size in the texture's uv (v UP, as Unity samples it).</summary>
        public readonly Vector4[] Rects = new Vector4[Leaves];

        /// <summary>One unit of a leaf's own frame (its longest side 1) in uv: (u, v).</summary>
        public Vector2 Unit
        {
            get { return new Vector2(Longest / (float)Width, Longest / (float)Height); }
        }

        /// <summary>
        /// The sets in a manifest, in its order: key|title|source|width|height|longest|mean r g b|mean luminance|area|
        /// 16 boxes "cx,cy,hx,hy" (v down) joined by ';'. Lines that do not read are left out and said in <paramref name="problems"/>.
        /// </summary>
        public static List<LeafScanSet> Parse(string manifest, out string problems)
        {
            var sets = new List<LeafScanSet>();
            problems = null;
            if (string.IsNullOrEmpty(manifest))
                return sets;

            CultureInfo inv = CultureInfo.InvariantCulture;
            foreach (string raw in manifest.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                string[] f = line.Split('|');
                try
                {
                    if (f.Length != 10)
                        throw new FormatException(f.Length + " fields, not 10");
                    var s = new LeafScanSet
                    {
                        Key = f[0].Trim(),
                        Title = f[1].Trim(),
                        Source = f[2].Trim(),
                        Width = int.Parse(f[3], inv),
                        Height = int.Parse(f[4], inv),
                        Longest = int.Parse(f[5], inv),
                    };
                    string[] mean = f[6].Trim().Split(' ');
                    s.Mean = new Vector3(float.Parse(mean[0], inv), float.Parse(mean[1], inv), float.Parse(mean[2], inv));
                    s.MeanLuminance = float.Parse(f[7], inv);
                    s.Area = float.Parse(f[8], inv);
                    string[] rects = f[9].Split(';');
                    if (rects.Length != Leaves)
                        throw new FormatException(rects.Length + " leaves, not " + Leaves);
                    for (int i = 0; i < Leaves; i++)
                    {
                        string[] r = rects[i].Split(',');
                        float cx = float.Parse(r[0], inv), cy = float.Parse(r[1], inv), hx = float.Parse(r[2], inv), hy = float.Parse(r[3], inv);
                        s.Rects[i] = new Vector4(cx, 1f - cy, hx, hy);
                    }

                    if (s.Width < 16 || s.Height < 16 || s.Longest < 4 || s.Key.Length == 0)
                        throw new FormatException("a size out of range");
                    sets.Add(s);
                }
                catch (Exception e)
                {
                    problems = (problems != null ? problems + "; " : "") + "'" + (f.Length > 0 ? f[0] : line) + "': " + e.Message;
                }
            }

            return sets;
        }

        /// <summary>The grid's cell, in leaf sizes (FallenLeaves.cginc's VLLeafCell).</summary>
        public const float Cell = 0.8f;

        /// <summary>A leaf's size is the set's times 0.75..1.25: the mean of its square.</summary>
        public const float MeanScaleSquared = 1.0208333f;

        /// <summary>
        /// The leaves' colour far off, where each is under a pixel (rgb, linear): the sets' mean, recoloured
        /// toward the palette and dried as the shader does on average; a: one grid's share of the ground under
        /// a leaf where every cell has one (the shader stacks five).
        /// </summary>
        public static Vector4 Far(LeafScanSet first, LeafScanSet second, uint[] palette, float recolour, float dried)
        {
            Vector3 pal = Vector3.zero;
            int n = palette != null && palette.Length > 0 ? palette.Length : 0;
            for (int i = 0; i < n; i++)
            {
                Vector4 c = LeafStorm.Linear(palette[i]);
                pal += new Vector3(c.x, c.y, c.z) / n;
            }

            Vector3 mean = Vector3.zero;
            float area = 0f;
            foreach (LeafScanSet set in new[] { first, second })
            {
                Vector3 m = n > 0 ? Vector3.Lerp(set.Mean, pal, recolour) : set.Mean;
                float lum = 0.2126f * m.x + 0.7152f * m.y + 0.0722f * m.z;
                Vector3 dry = new Vector3(1.15f, 0.78f, 0.5f) * (lum * 0.8f);
                m = Vector3.Lerp(m, Vector3.Lerp(m, dry, 0.7f), dried) * 0.95f;
                mean += m * 0.5f;
                area += set.Area * 0.5f;
            }

            float cover = Mathf.Min(area * MeanScaleSquared / (Cell * Cell), 0.9f);
            return new Vector4(mean.x, mean.y, mean.z, cover);
        }
    }

    /// <summary>
    /// The scans as textures (Resources/Leaves: [key]_leaf.png colour + opacity, [key]_leafn.png an
    /// OpenGL-convention normal map), embedded in the DLL once -- never in the three shader bundles,
    /// which would hold them three times. Decoded and compressed on the main thread the first time the
    /// leaves may be wanted (the row on and the wind getting up), freed when the row goes to 0 or the
    /// city closes.
    /// </summary>
    public static class LeafScans
    {
        private const string Prefix = "VolumetricClouds.Leaves.";

        private static List<LeafScanSet> _sets;
        private static readonly Dictionary<string, Texture2D> Colours = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> Normals = new Dictionary<string, Texture2D>();
        private static bool _failed;

        /// <summary>Every set in the manifest (empty if it could not be read).</summary>
        public static IList<LeafScanSet> Sets
        {
            get
            {
                if (_sets != null)
                    return _sets;
                string problems;
                _sets = LeafScanSet.Parse(Text("leaves.txt"), out problems);
                var names = new List<string>();
                foreach (LeafScanSet s in _sets)
                    names.Add(s.Key + " (" + s.Title + ", ambientCG " + s.Source + ")");
                Log.Msg("fallen leaves: " + _sets.Count + " scanned leaf sets -- " + string.Join(", ", names.ToArray()) +
                        (problems != null ? "; NOT READ: " + problems : ""));
                return _sets;
            }
        }

        public static LeafScanSet Find(string key)
        {
            foreach (LeafScanSet s in Sets)
            {
                if (s.Key == key)
                    return s;
            }

            return null;
        }

        public static bool Loaded(LeafScanSet set)
        {
            return set != null && Colours.ContainsKey(set.Key) && Normals.ContainsKey(set.Key);
        }

        /// <summary>The set's two textures, decoded now if they are not yet (main thread). False if they cannot be.</summary>
        public static bool Load(LeafScanSet set)
        {
            if (set == null || _failed)
                return false;
            if (Loaded(set))
                return true;

            float started = Time.realtimeSinceStartup;
            try
            {
                Texture2D colour = Decode(set.Key + "_leaf.png", false, "VolumetricCloudsLeaves_" + set.Key);
                Texture2D normal = Decode(set.Key + "_leafn.png", true, "VolumetricCloudsLeavesRelief_" + set.Key);
                if (colour == null || normal == null)
                {
                    if (colour != null) UnityEngine.Object.Destroy(colour);
                    if (normal != null) UnityEngine.Object.Destroy(normal);
                    _failed = true;
                    Log.Warn("fallen leaves: the scans of '" + set.Key + "' are not in the DLL; no fallen leaves this session");
                    return false;
                }

                Colours[set.Key] = colour;
                Normals[set.Key] = normal;
                Log.Msg("fallen leaves: scans of '" + set.Key + "' ready (" + colour.width + "x" + colour.height + ", " + colour.format + " + " + normal.format +
                        ", " + ((Time.realtimeSinceStartup - started) * 1000f).ToString("F0", CultureInfo.InvariantCulture) + " ms)");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("fallen leaves: decoding the scans of '" + set.Key + "' threw; no fallen leaves this session", e);
                return false;
            }
        }

        public static Texture2D Colour(LeafScanSet set)
        {
            Texture2D t;
            return set != null && Colours.TryGetValue(set.Key, out t) ? t : null;
        }

        public static Texture2D Normal(LeafScanSet set)
        {
            Texture2D t;
            return set != null && Normals.TryGetValue(set.Key, out t) ? t : null;
        }

        /// <summary>A PNG from the DLL as a mipmapped, compressed, clamped texture no longer kept readable.</summary>
        private static Texture2D Decode(string name, bool linear, string textureName)
        {
            byte[] bytes = Bytes(name);
            if (bytes == null)
                return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = textureName };
            if (!t.LoadImage(bytes))
            {
                UnityEngine.Object.Destroy(t);
                return null;
            }

            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            // The mip chain from the decoded image (LoadImage keeps the texture's mipmap flag), then DXT.
            t.Apply(true, false);
            t.Compress(false);
            t.Apply(false, true);
            return t;
        }

        private static byte[] Bytes(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + name))
            {
                if (stream == null)
                    return null;
                var bytes = new byte[stream.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0)
                        break;
                    read += n;
                }

                return bytes;
            }
        }

        private static string Text(string name)
        {
            byte[] bytes = Bytes(name);
            return bytes != null ? System.Text.Encoding.UTF8.GetString(bytes) : null;
        }

        /// <summary>Every texture gone (the row went to 0, or the city closes); the manifest is kept.</summary>
        public static void Free(string why)
        {
            if (Colours.Count == 0 && Normals.Count == 0)
                return;
            foreach (Texture2D t in Colours.Values)
                UnityEngine.Object.Destroy(t);
            foreach (Texture2D t in Normals.Values)
                UnityEngine.Object.Destroy(t);
            Colours.Clear();
            Normals.Clear();
            Log.Msg("fallen leaves: scans freed (" + why + ")");
        }
    }
}
