using System;
using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// CLOUDS FORM AND FADE, WORKED OUT ONCE A FRAME (2026-12-12). The lifecycle's near read of the weather map
    /// (CloudCommon's LifeLookAt and LifeBlend: a per-place phase, two reads at two offsets, the variance-keeping blend)
    /// depends on nothing but the map's uv and the clock. So once a frame, when anything it depends on has moved, one
    /// pass (LifeBake.shader) works it out for every texel of the map into a target the map's size (r = the weather,
    /// a = the normal score), and the cloud, air and shadow materials read that target in place of the weather and score
    /// textures, with the shader's own blend off (_LifeClock.z = 0: the plain reads). Until now every density read along
    /// every ray did the blend: +0.4 ms a render in a street view, +1.3 ms in an overview, at 4K on a fast GPU.
    /// </summary>
    /// <remarks>
    /// <para>The same numbers: the pass calls the shader's own functions on texel centres (the offsets are whole texels,
    /// so each of its reads is one texel), and a read between texels is the bilinear of the blends, where the shader's own
    /// was the blend of bilinear reads -- the same where the weights are the same across a texel, which they are to a
    /// hundredth (the phase is smooth over kilometres). A half-float target: the blend leaves 0..1 (it keeps the
    /// variance), and an 8-bit one would cut the thickest cores and the tallest heaps.</para>
    /// <para>What reads the target also reads the lifecycle where the shader's own blend never ran: Curved clouds' far
    /// patches and the layer's fragments, which read the plain map before. The column map keeps the shader's own blend
    /// (it draws rarely, and may be aimed at its own clock). The rain streaks, splashes and wet ground's rings have no
    /// extras' variant to work the blend out themselves: since 2026-12-14 they read the target too, so the rain near the
    /// camera falls under the clouds that are drawn (before, it fell where the plain map had it, against the lifecycle's
    /// threshold). Without a bake this frame they read the plain map, as before.</para>
    /// <para>Safe by construction: a pass missing from the bundle, unsupported, drawing nothing in the startup check,
    /// a target that cannot be made, or a frame it was not drawn for leaves every material as it was (the shader's own
    /// blend). Rebaked at least once a second while it stands still (paused), so a target whose contents a driver lost
    /// comes back.</para>
    /// </remarks>
    public sealed class LifeBake
    {
        /// <summary>False: the shader's own blend everywhere, as before 2026-12-12 (a bench switch, never a setting).</summary>
        public static bool Enabled = true;

        /// <summary>Bench switch: a full-float target in place of the half-float one (twice the memory).</summary>
        public static bool FullFloat = false;

        private static RenderTextureFormat TargetFormat
        {
            get { return FullFloat ? RenderTextureFormat.ARGBFloat : RenderTextureFormat.ARGBHalf; }
        }

        /// <summary>Seconds (real time) a bake stands while nothing it depends on moves, before it is drawn again anyway.</summary>
        public static float RefreshSeconds = 1f;

        /// <summary>The bake the cloud volume runs (null: none, every material keeps the shader's own blend).</summary>
        public static LifeBake Current { get; private set; }

        /// <summary>True when the materials read the bake this frame (UseOn binds it).</summary>
        public static bool InUse
        {
            get { return Current != null && Current._ready; }
        }

        /// <summary>Bakes drawn since the city loaded (bench and log).</summary>
        public static long Bakes { get; private set; }

        private readonly Shader _shader;
        private Material _material;
        private RenderTexture _target;
        private bool _ready, _failed;
        private int _logged = -1;   // 0 the shader's own blend, 1 the bake

        // What the target holds: the key it was drawn for.
        private CloudDensityField _keyField;
        private int _keyVersion, _keyDensity, _keyScore;
        private Vector4 _keyClock, _keyGrid, _keyWindow, _keyStats;
        private float _bakedAt;

        private LifeBake(Shader shader)
        {
            _shader = shader;
        }

        /// <summary>From CloudVolume, with the column map. Null (and one log line) when this bundle or machine cannot run the pass.</summary>
        public static LifeBake TryCreate()
        {
            // Simpler clouds have no lifecycle (its code is the extras', which they stand down).
            if (CloudShaders.Lite)
                return null;

            string why = null;
            Shader shader = ShaderBundle.Get(ShaderBundle.LifeBake);
            if (shader == null)
                why = "its pass is not in this bundle or not supported here";
            else if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                why = "this machine has no half-float targets";
            else if (!CloudShaders.PassRuns(ShaderBundle.LifeBake))
                why = "its pass drew nothing in the driver check";
            if (why != null)
            {
                Log.Msg("clouds form and fade: " + why + "; each cloud read works it out itself, as before");
                return null;
            }

            LifeBake bake = new LifeBake(shader);
            Current = bake;
            Bakes = 0;
            return bake;
        }

        /// <summary>
        /// Once a frame, before any cloud material is set (CloudVolume.LateUpdate, ahead of the shadow map): the bake
        /// drawn again if anything it depends on moved, or let go while the lifecycle is off.
        /// </summary>
        public void Update(CloudDensityField field)
        {
            _ready = false;
            bool wanted = Enabled && !_failed && field != null && CloudShaders.PlusOn && !CloudShaders.Lite &&
                          CloudLifecycle.Active(CloudLifecycle.Row);
            if (!wanted)
            {
                ReleaseTarget();
                LogState(0);
                return;
            }

            try
            {
                if (_material == null)
                    _material = new Material(_shader) { name = "VolumetricCloudsLifeBake" };

                int side = field.Resolution;
                if (_target != null && (!_target.IsCreated() || _target.width != side || _target.format != TargetFormat))
                    ReleaseTarget();
                bool fresh = _target == null;
                if (fresh && !MakeTarget(side))
                    return;

                Vector4 clock, grid, window;
                CloudShaderParams.LifeVectors(field, out clock, out grid, out window);
                Texture2D density = field.DensityTexture, score = field.ScoreTexture;
                Vector4 stats = StatsOf(field);
                bool same = !fresh && ReferenceEquals(field, _keyField) && field.Version == _keyVersion &&
                            density.GetInstanceID() == _keyDensity && score.GetInstanceID() == _keyScore &&
                            Same(clock, _keyClock) && Same(grid, _keyGrid) && Same(window, _keyWindow) && Same(stats, _keyStats) &&
                            Time.realtimeSinceStartup - _bakedAt < RefreshSeconds;
                if (!same)
                {
                    CloudShaderParams.ApplyLifeBakeInputs(_material, field);
                    // The target set back to what it was (as the column map and the shadow map do): never left on ours.
                    RenderTexture previous = RenderTexture.active;
                    try
                    {
                        Graphics.Blit(null, _target, _material);
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                    }
                    Bakes++;
                    _keyField = field;
                    _keyVersion = field.Version;
                    _keyDensity = density.GetInstanceID();
                    _keyScore = score.GetInstanceID();
                    _keyClock = clock;
                    _keyGrid = grid;
                    _keyWindow = window;
                    _keyStats = stats;
                    _bakedAt = Time.realtimeSinceStartup;
                }

                _ready = true;
                LogState(1);
            }
            catch (Exception e)
            {
                // Once: from here on the shader's own blend, as before.
                _failed = true;
                _ready = false;
                ReleaseTarget();
                Log.Error("clouds form and fade: its bake failed; each cloud read works it out itself from here on", e);
            }
        }

        /// <summary>
        /// After CloudShaderParams.Apply on the cloud, air and shadow materials, and (2026-12-14) the rain streaks', the
        /// splashes' and the wet ground's: the bake in place of the map, when there is one this frame.
        /// </summary>
        /// <remarks>
        /// The rain's LateUpdates may run before CloudVolume's in a frame (no order is set between them): they then bind
        /// last frame's target, which this frame's Update draws again in place before anything renders. In a frame where
        /// Update lets the target go (the lifecycle off, a new map size, a lost target, a failure), that one frame's rain
        /// reads a released target; the next frame's Apply binds the plain map again, before this is asked.
        /// </remarks>
        public static void UseOn(Material material)
        {
            LifeBake bake = Current;
            if (bake == null || !bake._ready || material == null)
                return;
            CloudShaderParams.UseLifeBake(material, bake._target);
        }

        public void Dispose()
        {
            if (Current == this)
                Current = null;
            _ready = false;
            ReleaseTarget();
            if (_material != null)
            {
                UnityEngine.Object.Destroy(_material);
                _material = null;
            }
        }

        /// <summary>Exactly equal (Unity's == on vectors is approximate: a slow clock's step would pass as no step).</summary>
        private static bool Same(Vector4 a, Vector4 b)
        {
            return a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
        }

        private static Vector4 StatsOf(CloudDensityField field)
        {
            float mean, spread;
            field.ReadStats(out mean, out spread);
            return new Vector4(mean, spread, 0.5f, CloudDensityField.ScoreSpread);
        }

        private bool MakeTarget(int side)
        {
            _target = new RenderTexture(side, side, 0, TargetFormat, RenderTextureReadWrite.Linear)
            {
                name = "VolumetricCloudsLifeBake",
                // As the weather and score textures it stands in for: the map repeats, read bilinear, no mips.
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
                useMipMap = false,
            };
            if (_target.Create())
                return true;

            // Once, not a new target every frame (out of video memory, say).
            _failed = true;
            UnityEngine.Object.Destroy(_target);
            _target = null;
            Log.Msg("clouds form and fade: its " + side + "x" + side + " map could not be made; each cloud read works it out itself, as before");
            return false;
        }

        private void ReleaseTarget()
        {
            _keyField = null;
            if (_target == null)
                return;
            _target.Release();
            UnityEngine.Object.Destroy(_target);
            _target = null;
        }

        private void LogState(int state)
        {
            if (state == _logged)
                return;
            // The first "off" (the row at 0 from the start) says nothing: the lifecycle is not running.
            if (state == 1)
                Log.Msg("clouds form and fade: worked out once a frame into a " + _target.width + "x" + _target.height +
                        " map (" + (_target.width * _target.height * 8 / (1024 * 1024f)).ToString("0.0") +
                        " MB); the clouds, the air, the shadows, the rain near the camera and the wet ground's rings read it");
            else if (_logged == 1)
                Log.Msg("clouds form and fade: off; its map let go");
            _logged = state;
        }
    }
}
