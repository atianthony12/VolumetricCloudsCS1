using System;
using System.Collections.Generic;
using System.Threading;
using ColossalFramework;
using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// The fallen leaves' map round the point the camera looks at (FallenLeaves.cginc's _VLMap): 512 x 512
    /// texels of 2 m (1024 m), r = how much the crowns above drop there (every tree, its crown from its
    /// asset's size, shifted downwind: LeafStorm.Crowns), g = the ground's height as the GPU draws the
    /// terrain (the very maps the terrain shader lifts its mesh by: TerrainPatch.m_heightMap, which can
    /// differ from the simulation's heights by more than the leaves' reach on curved slopes) over
    /// <see cref="Base"/>. RGBAHalf, uploaded raw.
    /// </summary>
    /// <remarks>
    /// Built while the leaves show: when the view goes more than <see cref="Recentre"/> m from its middle,
    /// and every <see cref="RefreshSeconds"/> s (trees planted or cut, the wind turned). The game's data is
    /// read on the main thread (the trees in the square, a block of each terrain patch's height map); the
    /// raster runs on a worker; the main thread uploads it (2 MB) when it is done. The old map is drawn
    /// until then. Nothing here writes anything of the game's.
    /// </remarks>
    public sealed class LeafMap
    {
        public const int Side = 512;
        public const float Texel = 2f;
        public const float Size = Side * Texel;

        /// <summary>
        /// The view this far from the middle (m): built again round it. With the 64 m snap the middle stays
        /// within ~160 m of where it should be: the 512 m half still holds the leaves' 400 m reach to ~350 m
        /// on the far side, where the distance fade has them half gone.
        /// </summary>
        public const float Recentre = 128f;

        /// <summary>Seconds between builds while the leaves show.</summary>
        public const float RefreshSeconds = 20f;

        private const int PatchCount = 9;
        private const float PatchSize = 1920f;
        private const float MapHalf = 8640f;
        private const int TreeGrid = TreeManager.TREEGRID_RESOLUTION;
        private const float TreeCell = TreeManager.TREEGRID_CELL_SIZE;

        public Texture2D Texture { get; private set; }

        /// <summary>The map's corner (world x, z).</summary>
        public Vector2 Corner { get; private set; }

        /// <summary>The height its g is over (m).</summary>
        public float Base { get; private set; }

        /// <summary>The lowest and highest ground in it (m), for the drawn box.</summary>
        public float Lowest { get; private set; }
        public float Highest { get; private set; }

        /// <summary>Trees in the last map built.</summary>
        public int Trees { get; private set; }

        public bool Ready
        {
            get { return Texture != null && _uploaded; }
        }

        private bool _uploaded;
        private Job _job;
        private float _nextBuild;
        private Vector2 _centre = new Vector2(float.MaxValue, float.MaxValue);
        private readonly Dictionary<TreeInfo, float> _radii = new Dictionary<TreeInfo, float>();
        private int _builds;
        private float _buildMs;

        /// <summary>One build's input, gathered on the main thread, and its output from the worker.</summary>
        private sealed class Job
        {
            public float Ox, Oz, Base, ShiftX, ShiftZ;
            public List<float> Trees = new List<float>();
            public List<Block> Blocks = new List<Block>();
            public byte[] Raw;
            public float Lowest, Highest;
            public volatile bool Done;
            public Exception Error;
            public float Started;

            /// <summary>The main thread's share: reading the trees and the terrain blocks (ms).</summary>
            public float GatherMs;
        }

        /// <summary>A block of a terrain patch's drawn height map: R its height's high byte, G the low, in 1/64 m.</summary>
        private sealed class Block
        {
            public float MinX, MinZ, Cell, Apron;
            public int Bx, Bz, Bw, Bh;
            public Color[] Texels;
        }

        /// <summary>
        /// A frame while the leaves show: build round <paramref name="focus"/> when due (blowing toward
        /// <paramref name="windTo"/>, level), upload a finished build. True once a map can be drawn.
        /// </summary>
        public bool Update(Vector3 focus, Vector3 windTo)
        {
            if (_job != null && _job.Done)
            {
                Job done = _job;
                _job = null;
                if (done.Error != null)
                {
                    Log.Error("fallen leaves: building the leaf map threw; tried again in " + RefreshSeconds + " s", done.Error);
                }
                else
                {
                    Upload(done);
                }
            }

            var at = new Vector2(focus.x, focus.z);
            bool far = Mathf.Abs(at.x - _centre.x) > Recentre || Mathf.Abs(at.y - _centre.y) > Recentre;
            if (_job == null && (far || Time.realtimeSinceStartup >= _nextBuild))
                Start(at, windTo);

            return Ready;
        }

        private void Start(Vector2 at, Vector3 windTo)
        {
            _nextBuild = Time.realtimeSinceStartup + RefreshSeconds;
            // The middle on a 64 m grid, so a view swinging about a line does not build again and again.
            _centre = new Vector2(Mathf.Round(at.x / 64f) * 64f, Mathf.Round(at.y / 64f) * 64f);
            var job = new Job
            {
                Ox = _centre.x - Size * 0.5f,
                Oz = _centre.y - Size * 0.5f,
                Started = Time.realtimeSinceStartup,
            };
            Vector2 wind = new Vector2(windTo.x, windTo.z);
            if (wind.sqrMagnitude > 1e-6f)
                wind = wind.normalized * LeafStorm.WindShift;
            else
                wind = Vector2.zero;
            job.ShiftX = wind.x;
            job.ShiftZ = wind.y;

            TerrainManager terrain = Singleton<TerrainManager>.exists ? Singleton<TerrainManager>.instance : null;
            job.Base = terrain != null ? terrain.SampleRawHeightSmooth(new Vector3(_centre.x, 0f, _centre.y)) : 0f;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            GatherTrees(job);
            GatherHeights(job, terrain);
            job.GatherMs = (float)watch.Elapsed.TotalMilliseconds;

            _job = job;
            ThreadPool.QueueUserWorkItem(Work, job);
        }

        /// <summary>Every living tree whose crown reaches the square: x, z, radius.</summary>
        private void GatherTrees(Job job)
        {
            TreeManager manager = Singleton<TreeManager>.exists ? Singleton<TreeManager>.instance : null;
            if (manager == null || manager.m_treeGrid == null || manager.m_trees == null)
                return;
            const float wide = 18f;
            float x0 = job.Ox, z0 = job.Oz, x1 = job.Ox + Size, z1 = job.Oz + Size;
            int gx0 = Mathf.Clamp((int)((x0 - wide) / TreeCell + TreeGrid / 2), 0, TreeGrid - 1);
            int gx1 = Mathf.Clamp((int)((x1 + wide) / TreeCell + TreeGrid / 2), 0, TreeGrid - 1);
            int gz0 = Mathf.Clamp((int)((z0 - wide) / TreeCell + TreeGrid / 2), 0, TreeGrid - 1);
            int gz1 = Mathf.Clamp((int)((z1 + wide) / TreeCell + TreeGrid / 2), 0, TreeGrid - 1);
            TreeInstance[] trees = manager.m_trees.m_buffer;
            uint[] grid = manager.m_treeGrid;
            const ushort mask = (ushort)(TreeInstance.Flags.Created | TreeInstance.Flags.Deleted | TreeInstance.Flags.Hidden);
            for (int gz = gz0; gz <= gz1; gz++)
            {
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    uint id = grid[gz * TreeGrid + gx];
                    int guard = 0;
                    while (id != 0u && id < trees.Length && guard++ < 65536)
                    {
                        if ((trees[id].m_flags & mask) == (ushort)TreeInstance.Flags.Created)
                        {
                            TreeInfo info = trees[id].Info;
                            if (info != null)
                            {
                                Vector3 p = trees[id].Position;
                                job.Trees.Add(p.x);
                                job.Trees.Add(p.z);
                                job.Trees.Add(RadiusOf(info));
                            }
                        }

                        id = trees[id].m_nextGridTree;
                    }
                }
            }
        }

        private float RadiusOf(TreeInfo info)
        {
            float r;
            if (_radii.TryGetValue(info, out r))
                return r;
            float width = 0f;
            try
            {
                if (info.m_generatedInfo != null)
                    width = Mathf.Max(info.m_generatedInfo.m_size.x, info.m_generatedInfo.m_size.z);
            }
            catch (Exception)
            {
                // A broken asset: the fallback size.
            }

            r = LeafStorm.CrownRadius(width, info.m_minScale, info.m_maxScale);
            _radii[info] = r;
            return r;
        }

        /// <summary>A block of each terrain patch under the square, from its drawn height map (main thread: a texture read).</summary>
        private static void GatherHeights(Job job, TerrainManager terrain)
        {
            if (terrain == null || terrain.m_patches == null)
                return;
            float x0 = job.Ox, z0 = job.Oz, x1 = job.Ox + Size, z1 = job.Oz + Size;
            int px0 = Mathf.Clamp(Mathf.FloorToInt((x0 + MapHalf) / PatchSize), 0, PatchCount - 1);
            int px1 = Mathf.Clamp(Mathf.FloorToInt((x1 + MapHalf) / PatchSize), 0, PatchCount - 1);
            int pz0 = Mathf.Clamp(Mathf.FloorToInt((z0 + MapHalf) / PatchSize), 0, PatchCount - 1);
            int pz1 = Mathf.Clamp(Mathf.FloorToInt((z1 + MapHalf) / PatchSize), 0, PatchCount - 1);
            for (int pz = pz0; pz <= pz1; pz++)
            {
                for (int px = px0; px <= px1; px++)
                {
                    int index = pz * PatchCount + px;
                    if (index >= terrain.m_patches.Length)
                        continue;
                    TerrainPatch patch = terrain.m_patches[index];
                    if (patch == null || patch.m_heightMap == null)
                        continue;
                    try
                    {
                        bool detail = patch.m_rndDetailIndex != 0;
                        var b = new Block
                        {
                            MinX = px * PatchSize - MapHalf,
                            MinZ = pz * PatchSize - MapHalf,
                            Cell = detail ? 4f : 16f,
                            Apron = detail ? 16f : 4f,
                        };
                        Texture2D map = patch.m_heightMap;
                        int size = map.width;
                        float ax = Mathf.Max(x0, b.MinX), az = Mathf.Max(z0, b.MinZ);
                        float bx = Mathf.Min(x1, b.MinX + PatchSize), bz = Mathf.Min(z1, b.MinZ + PatchSize);
                        b.Bx = Mathf.Clamp(Mathf.FloorToInt((ax - b.MinX) / b.Cell + b.Apron) - 1, 0, size - 2);
                        b.Bz = Mathf.Clamp(Mathf.FloorToInt((az - b.MinZ) / b.Cell + b.Apron) - 1, 0, size - 2);
                        int ex = Mathf.Clamp(Mathf.FloorToInt((bx - b.MinX) / b.Cell + b.Apron) + 2, b.Bx + 1, size - 1);
                        int ez = Mathf.Clamp(Mathf.FloorToInt((bz - b.MinZ) / b.Cell + b.Apron) + 2, b.Bz + 1, size - 1);
                        b.Bw = ex - b.Bx + 1;
                        b.Bh = ez - b.Bz + 1;
                        b.Texels = map.GetPixels(b.Bx, b.Bz, b.Bw, b.Bh);
                        job.Blocks.Add(b);
                    }
                    catch (Exception e)
                    {
                        // Not readable: the simulation's heights there (the worker's fallback).
                        Log.Msg("fallen leaves: a terrain patch's drawn heights could not be read (" + e.Message + "); the simulation's used there");
                    }
                }
            }
        }

        /// <summary>The worker: crowns and heights into the raw map.</summary>
        private static void Work(object state)
        {
            var job = (Job)state;
            try
            {
                var crowns = new float[Side * Side];
                LeafStorm.Crowns(job.Trees, job.Ox, job.Oz, Texel, Side, job.ShiftX, job.ShiftZ, crowns);

                var heights = new float[Side * Side];
                var done = new bool[Side * Side];
                foreach (Block b in job.Blocks)
                    Fill(job, b, heights, done);

                TerrainManager terrain = Singleton<TerrainManager>.exists ? Singleton<TerrainManager>.instance : null;
                float lowest = float.MaxValue, highest = float.MinValue;
                var raw = new byte[Side * Side * 8];
                ushort one = LeafStorm.Half(1f);
                for (int k = 0; k < heights.Length; k++)
                {
                    float h = heights[k];
                    if (!done[k])
                    {
                        float x = job.Ox + (k % Side + 0.5f) * Texel, z = job.Oz + (k / Side + 0.5f) * Texel;
                        h = terrain != null ? terrain.SampleRawHeightSmooth(new Vector3(x, 0f, z)) : job.Base;
                    }

                    lowest = Mathf.Min(lowest, h);
                    highest = Mathf.Max(highest, h);
                    Put(raw, k * 8, LeafStorm.Half(crowns[k]));
                    Put(raw, k * 8 + 2, LeafStorm.Half(h - job.Base));
                    Put(raw, k * 8 + 4, 0);
                    Put(raw, k * 8 + 6, one);
                }

                job.Raw = raw;
                job.Lowest = lowest;
                job.Highest = highest;
            }
            catch (Exception e)
            {
                job.Error = e;
            }

            job.Done = true;
        }

        private static void Put(byte[] raw, int at, ushort v)
        {
            raw[at] = (byte)v;
            raw[at + 1] = (byte)(v >> 8);
        }

        /// <summary>The texels over one patch block, bilinear between its grid points (as the terrain shader lifts its mesh).</summary>
        private static void Fill(Job job, Block b, float[] heights, bool[] done)
        {
            for (int iz = 0; iz < Side; iz++)
            {
                float z = job.Oz + (iz + 0.5f) * Texel;
                if (z < b.MinZ || z >= b.MinZ + PatchSize)
                    continue;
                float tz = (z - b.MinZ) / b.Cell + b.Apron - b.Bz;
                int jz = Mathf.Clamp(Mathf.FloorToInt(tz), 0, b.Bh - 2);
                float fz = Mathf.Clamp01(tz - jz);
                for (int ix = 0; ix < Side; ix++)
                {
                    float x = job.Ox + (ix + 0.5f) * Texel;
                    if (x < b.MinX || x >= b.MinX + PatchSize)
                        continue;
                    float tx = (x - b.MinX) / b.Cell + b.Apron - b.Bx;
                    int jx = Mathf.Clamp(Mathf.FloorToInt(tx), 0, b.Bw - 2);
                    float fx = Mathf.Clamp01(tx - jx);
                    int r = jz * b.Bw + jx;
                    float a = Decode(b.Texels[r]), c1 = Decode(b.Texels[r + 1]), c2 = Decode(b.Texels[r + b.Bw]), c3 = Decode(b.Texels[r + b.Bw + 1]);
                    int k = iz * Side + ix;
                    heights[k] = Mathf.Lerp(Mathf.Lerp(a, c1, fx), Mathf.Lerp(c2, c3, fx), fz);
                    done[k] = true;
                }
            }
        }

        /// <summary>A height map texel: R the high byte, G the low, in 1/64 m.</summary>
        private static float Decode(Color c)
        {
            int hi = Mathf.RoundToInt(c.r * 255f), lo = Mathf.RoundToInt(c.g * 255f);
            return (hi * 256 + lo) / 64f;
        }

        private void Upload(Job job)
        {
            if (Texture == null)
            {
                Texture = new Texture2D(Side, Side, TextureFormat.RGBAHalf, false, true)
                {
                    name = "VolumetricCloudsLeafMap",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            Texture.LoadRawTextureData(job.Raw);
            Texture.Apply(false, false);
            float uploadMs = (float)watch.Elapsed.TotalMilliseconds;
            Corner = new Vector2(job.Ox, job.Oz);
            Base = job.Base;
            Lowest = job.Lowest;
            Highest = job.Highest;
            Trees = job.Trees.Count / 3;
            _uploaded = true;
            _builds++;
            _buildMs = (Time.realtimeSinceStartup - job.Started) * 1000f;
            // The first few builds always (a storm's start, the first moves), then only with Detailed logging.
            if (_builds <= 3 || Log.Detailed)
                Log.Msg("fallen leaves: leaf map #" + _builds + " round (" + (job.Ox + Size * 0.5f).ToString("F0") + ", " + (job.Oz + Size * 0.5f).ToString("F0") +
                        "): " + Trees + " trees, " + job.Blocks.Count + " terrain blocks, ground " + Lowest.ToString("F1") + ".." + Highest.ToString("F1") +
                        " m, ready in " + _buildMs.ToString("F0") + " ms (main thread: gather " + job.GatherMs.ToString("F1") + " ms, upload " +
                        uploadMs.ToString("F1") + " ms)");
        }

        /// <summary>The map gone (the leaves thinned out, switched off, or the city closes); a build in flight is dropped.</summary>
        public void Release()
        {
            _job = null;
            _uploaded = false;
            _centre = new Vector2(float.MaxValue, float.MaxValue);
            _nextBuild = 0f;
            _radii.Clear();
            if (Texture != null)
                UnityEngine.Object.Destroy(Texture);
            Texture = null;
        }
    }
}
