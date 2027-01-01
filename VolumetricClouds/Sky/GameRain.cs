using System;
using System.Reflection;
using ColossalFramework;
using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// Silences the game's own rain drawing while ours replaces it, and puts it back after. On a
    /// winter map the game's SNOWFLAKES stay, shown only where it snows (1.3.0).
    /// </summary>
    /// <remarks>
    /// The game has two rain renderers, both attached to the camera (read from the IL):
    ///
    ///   RainParticleProperties  a grid of particle quads in a box just in front of the camera
    ///                           (8 m + the near plane ahead, on a 2 m grid), drawn from
    ///                           LateUpdate and doing nothing else. On a rain map disabling the
    ///                           component is an exact off-switch.
    ///
    ///   RainProperties          a "spindle" shell around the camera with a scrolling rain
    ///                           texture. In a normal game this component is DISABLED (the
    ///                           log says so: the particle renderer is the live one). Where
    ///                           it is enabled, its Update also runs a legacy lightning and
    ///                           thunder scheduler and draws the shell unconditionally at the
    ///                           end of the same method -- so its enabled state is never
    ///                           touched here. Its material is a public field read at draw
    ///                           time: swapping in one that draws nothing stops the shell and
    ///                           leaves whatever else that Update does alone.
    ///
    /// SNOW. On a winter map the particle renderer draws snow (its SNOWPARTICLE keyword, set in
    /// its OnEnable from the map's environment), and the author liked it better than the flakes
    /// the first 1.3.0 build drew in its place ("I like the vanilla game's snow better"). So it
    /// stays on, and follows the clouds: every frame its LateUpdate sets `_RainIntensity` =
    /// Lerp(0, m_MaxRainIntensity, m_RainControl) on its three material copies and submits them
    /// with Graphics.DrawMesh, which reads a material's values when the camera renders -- so
    /// just before each camera culls (Camera.onPreCull) the same value is set again, times how
    /// much snow falls where the camera is (<see cref="CloudRain.OnScreen"/>, and none above the
    /// cloud base). Its particles are all within a few metres of the camera, so that one number
    /// is exact for everything it draws. onPreCull, not a Harmony patch on its LateUpdate:
    /// FPS Booster runs the game's LateUpdates through copies of its own, which a patch on the
    /// original would miss. The copies are private fields, read by reflection every time (the
    /// component makes new ones whenever it is enabled again).
    ///
    /// THE FLAKES' DRAW ORDER (2026-12-08, a player: snow showed only over the buildings and the
    /// sky). The flakes' materials (RainParticleX/Y/Z, shader 'Custom/RainParticle') carry the
    /// queue 2504 (Geometry+504, read out of the game's asset file): drawn with the sky, before
    /// our clouds' early draw (CloudVolume.EarlyQueue, 2520) and the air (AirQueue: fog, snow
    /// curtains). Both are laid over the screen by the depth of what is BEHIND the flakes, so
    /// flakes a few metres from the camera were covered by all the fog and snowfall down to the
    /// ground -- gone over the ground, showing only where that path is short (nearby buildings,
    /// the sky between the clouds). On a winter map, while our weather draws, their copies are drawn at <see cref="SnowQueue"/>
    /// instead, with our rain streaks: after the clouds and the air. Rain never had this: its
    /// streaks are ours (RainDrops, Transparent+110). The same rules as the rest: only a copy
    /// still at the queue we set is put back, and a copy given another queue since is left.
    ///
    /// NEVER FIGHT ANOTHER MOD (1.3.0, the author: "I just want to make sure that the user's game
    /// doesn't crash with both mods"). Only what this class changed is ever changed back, and
    /// only while it is still as we left it. In normal play the game itself never switches these
    /// renderers on or off or swaps the shell's material (IL: only the developer UI does), so a
    /// renderer switched back on, or a shell given another material, is another mod's wish: that
    /// one is left exactly as it is for the rest of the city -- not switched off again, not
    /// scaled, not restored -- and the log says so once, naming no mod. Re-applying every frame
    /// against a mod that did the same would switch a renderer on and off every frame, and each
    /// switch rebuilds and destroys its mesh and materials (its OnEnable / OnDisable): a stutter
    /// that never ends. Any error hands the renderers back to the game for the city.
    ///
    /// THE RAIN IN THE LIGHTS' GLOW (2026-11-19, the author: "around streetlights/lights, the game's
    /// vanilla rain particles still show, not ours"). That is neither renderer above: the light halo
    /// shaders (the game's Custom/Lights/GroupVolume and FloatingGroupVolume, and our replacements, which
    /// keep the game's inputs) scroll a streak texture through every glow, 2 x streak x rain added to the
    /// halo's own scatter. The texture is a GLOBAL, `_LightRainTexture`, set once when the city loads
    /// (RenderProperties.InitializeShaderProperties, IL: from Awake and the loading coroutine, nowhere
    /// else). While our rain replaces the game's, a flat texture at the original's MEAN stands in its
    /// place: the glow still swells in the rain as much as it did on average, with no streaks in it --
    /// the streaks at a lamp are then our own drops, lit by the lamp (Sky/RainDrops.cs). Put back with
    /// the renderers, and on a winter map (the game's flakes stay there, so the lights keep theirs).
    /// The same rule: if the global holds anything but our texture, something else set it; it is left.
    /// </remarks>
    public class GameRain : MonoBehaviour
    {
        private const float SearchInterval = 2f;
        private const float LogInterval = 5f;

        /// <summary>Seconds the game's snow takes to come or go as the camera moves under, or out from under, a snowfall.</summary>
        private const float SnowFade = 1f;

        /// <summary>Metres above the cloud base over which the snow near the camera fades out: none is made up there.</summary>
        private const float AboveBase = 200f;

        /// <summary>
        /// The game's snowflakes' queue on a winter map: with our rain streaks (RainDrops.shader's
        /// Transparent+110), after the clouds and the air (the remarks say why).
        /// </summary>
        internal const int SnowQueue = CloudVolume.LateQueue + 10;

        private static readonly int IdRainIntensity = Shader.PropertyToID("_RainIntensity");

        private static readonly string[] CopyNames = { "m_RainMaterialCopyX", "m_RainMaterialCopyY", "m_RainMaterialCopyZ" };
        private static FieldInfo[] _copies;
        private static bool _copiesLooked;

        private RainProperties[] _shells;
        private RainParticleProperties[] _particles;

        /// <summary>We swapped our material into this shell, and <see cref="_shellOriginals"/> holds what was there.</summary>
        private bool[] _shellHeld;
        private Material[] _shellOriginals;

        /// <summary>We switched this particle renderer off, and it is still off as far as we know.</summary>
        private bool[] _heldOff;

        /// <summary>Something else has taken this one over: never touched again in this city.</summary>
        private bool[] _shellLeft;
        private bool[] _particlesLeft;

        private static readonly int IdLightRainTexture = Shader.PropertyToID("_LightRainTexture");

        /// <summary>The flat level when the game's texture cannot be read back: about a sparse streak texture's mean.</summary>
        private const float LightRainFallback = 0.1f;

        private Texture2D _lightRainFlat;
        private Texture _lightRainOriginal;
        private bool _lightRainHeld;
        private bool _lightRainLeft;

        private Material _invisible;
        private bool _loggedSilence;
        private bool _searched;
        private float _nextSearch;
        private bool _failed;

        private Camera _camera;
        private bool _scalingSnow;
        private float _snowShown = 1f;
        private float _snowUnder;
        private float _snowBelowBase;
        private bool _loggedSnow;
        private float _nextLogTime;
        private bool _hooked;

        // The flakes' copies drawn at SnowQueue: per renderer x copy, the instance moved and its old queue.
        private Material[] _lifted;
        private int[] _liftedFrom;
        private bool[] _liftLeft;
        private bool _loggedLift;

        private void Start()
        {
            Camera.onPreCull += ScaleSnow;
            _hooked = true;
        }

        private void LateUpdate() // BENCH
        { // BENCH
            if (!Bench.Perf.On) { LateUpdateTimed(); return; } // BENCH
            long bench = Bench.Perf.Begin(); // BENCH
            try { LateUpdateTimed(); } finally { Bench.Perf.End(Bench.Perf.GameRain, bench); } // BENCH
        } // BENCH

        private void LateUpdateTimed() // BENCH
        {
            if (_failed)
                return;

            try
            {
                if (!_searched && !TryFind())
                    return;

                if (CloudRain.Active)
                    Silence();
                else
                    Restore();

                UpdateSnow();
                LiftSnow();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private bool TryFind()
        {
            if (Time.time < _nextSearch)
                return false;

            _nextSearch = Time.time + SearchInterval;

            _shells = FindObjectsOfType<RainProperties>();
            _particles = FindObjectsOfType<RainParticleProperties>();
            if (_shells.Length == 0 && _particles.Length == 0)
                return false;

            _searched = true;
            _shellHeld = new bool[_shells.Length];
            _shellOriginals = new Material[_shells.Length];
            _shellLeft = new bool[_shells.Length];
            _heldOff = new bool[_particles.Length];
            _particlesLeft = new bool[_particles.Length];

            foreach (RainProperties shell in _shells)
            {
                Material material = shell.m_RainMaterial;
                Log.Msg("game rain shell: on '" + shell.gameObject.name + "' enabled=" + shell.enabled +
                        " material=" + Describe(material) +
                        " lightningAboveRain=" + shell.m_LightningTreshold.ToString("F2") +
                        " strikeEvery=" + shell.m_LightningMinMaxIntervals.x.ToString("F0") + ".." +
                        shell.m_LightningMinMaxIntervals.y.ToString("F0") + "s");
            }

            foreach (RainParticleProperties particles in _particles)
            {
                Log.Msg("game rain particles: on '" + particles.gameObject.name + "' enabled=" + particles.enabled +
                        " material=" + Describe(particles.m_RainMaterialX));
            }

            return true;
        }

        private void Silence()
        {
            if (_invisible == null)
            {
                Shader shader = ShaderBundle.Get(ShaderBundle.Invisible);
                if (shader == null)
                    return;

                _invisible = new Material(shader) { name = "VolumetricCloudsInvisible" };
            }

            if (!_loggedSilence)
            {
                _loggedSilence = true;
                Log.Msg(CloudRain.IsSnow
                    ? "game snow: its snowflakes kept, shown only where it snows; its rain shell silenced (" + _shells.Length + ")"
                    : "game rain: silenced (" + _shells.Length + " shell, " + _particles.Length +
                      " particle renderer); lightning and thunder left running");
            }

            for (int i = 0; i < _shells.Length; i++)
            {
                RainProperties shell = _shells[i];
                if (shell == null || _shellLeft[i])
                    continue;

                if (!_shellHeld[i])
                {
                    // Ours goes in, and what was there is kept to put back.
                    _shellOriginals[i] = shell.m_RainMaterial;
                    shell.m_RainMaterial = _invisible;
                    _shellHeld[i] = true;
                }
                else if (shell.m_RainMaterial != _invisible)
                {
                    // Someone else put a material in since: theirs stays, and so does the slot.
                    _shellLeft[i] = true;
                    _shellHeld[i] = false;
                    _shellOriginals[i] = null;
                    Log.Msg("game rain: the rain shell on '" + shell.gameObject.name + "' was given another material by " +
                            "something else; it is left as it is for this city");
                }
            }

            for (int i = 0; i < _particles.Length; i++)
            {
                RainParticleProperties particles = _particles[i];
                if (particles == null || _particlesLeft[i])
                    continue;

                if (CloudRain.IsSnow)
                {
                    // Snow: the game's flakes stay (scaled in ScaleSnow). One WE switched off while
                    // it rained comes back; one switched off by anything else stays off.
                    if (_heldOff[i])
                    {
                        _heldOff[i] = false;
                        if (!particles.enabled)
                            particles.enabled = true;
                    }
                }
                else if (_heldOff[i])
                {
                    if (particles.enabled)
                    {
                        // Switched back on by something else: it wants the game's rain renderer.
                        _heldOff[i] = false;
                        _particlesLeft[i] = true;
                        Log.Msg("game rain: the game's rain renderer on '" + particles.gameObject.name + "' was switched " +
                                "back on by something else; it is left as it is for this city (our rain still falls " +
                                "under the clouds)");
                    }
                }
                else if (particles.enabled)
                {
                    particles.enabled = false;
                    _heldOff[i] = true;
                }
            }

            if (CloudRain.IsSnow)
                RestoreLightRain();
            else
                HoldLightRain();
        }

        /// <summary>The lights' glow loses the game's rain streaks while our rain falls (the remarks say why and how).</summary>
        private void HoldLightRain()
        {
            if (_lightRainLeft)
                return;

            Texture now = Shader.GetGlobalTexture(IdLightRainTexture);
            if (_lightRainHeld)
            {
                if (now != _lightRainFlat)
                {
                    // Set again by something else since: theirs stays.
                    _lightRainLeft = true;
                    _lightRainHeld = false;
                    _lightRainOriginal = null;
                    Log.Msg("game rain: the lights' rain texture was set again by something else; it is left as it is for this city");
                }

                return;
            }

            if (now == null)
            {
                _lightRainLeft = true;
                Log.Msg("game rain: the lights have no rain texture here (_LightRainTexture is not set); nothing to take out of their glow");
                return;
            }

            float mean = MeanRed(now);
            bool read = mean >= 0f;
            if (!read)
                mean = LightRainFallback;

            if (_lightRainFlat == null)
                _lightRainFlat = Flat(mean);

            _lightRainOriginal = now;
            Shader.SetGlobalTexture(IdLightRainTexture, _lightRainFlat);
            _lightRainHeld = true;
            Log.Msg("game rain: the rain streaks in the lights' glow are the game's ('" + now.name + "', " + now.width + "x" + now.height +
                    "); while our rain falls the glow gets their " + (read ? "mean, " : "mean as guessed (the texture could not be read), ") +
                    mean.ToString("F3") + ", with no streaks -- the rain at a lamp is ours, lit by it" + HaloReads());
        }

        /// <summary>
        /// For the log: whether the lights' halo material reads the global at all. A material whose shader
        /// lists the texture among its properties uses its own, and the global cannot replace that one.
        /// </summary>
        private static string HaloReads()
        {
            if (!Singleton<RenderManager>.exists || Singleton<RenderManager>.instance.lightSystem == null)
                return "";

            Material halo = Singleton<RenderManager>.instance.lightSystem.m_lightMaterialVolumeGroup;
            if (halo == null)
                return "";

            string what = "'" + halo.name + "' (shader '" + (halo.shader != null ? halo.shader.name : "null") + "')";
            return halo.HasProperty(IdLightRainTexture) && halo.GetTexture(IdLightRainTexture) != null
                ? ". BUT the halos' material " + what + " carries a rain texture of its own, which this cannot replace: its streaks stay"
                : ". The halos' material " + what + " has none of its own: it reads this one";
        }

        /// <summary>The game's texture back in the lights' glow, if ours is still the one there.</summary>
        private bool RestoreLightRain()
        {
            if (!_lightRainHeld)
                return false;

            _lightRainHeld = false;
            if (Shader.GetGlobalTexture(IdLightRainTexture) == _lightRainFlat)
            {
                Texture original = _lightRainOriginal;
                if (original == null && Singleton<RenderManager>.exists && Singleton<RenderManager>.instance.m_properties != null)
                    original = Singleton<RenderManager>.instance.m_properties.m_lightRainTexture;
                if (original != null)
                    Shader.SetGlobalTexture(IdLightRainTexture, original);
            }

            _lightRainOriginal = null;
            return true;
        }

        /// <summary>
        /// The mean of a texture's red channel as a shader reads it (the halo shaders read .x), or -1 if it
        /// could not be read. Drawn into a small target and read back: the game's texture is not readable.
        /// </summary>
        internal static float MeanRed(Texture texture)
        {
            const int size = 32;
            RenderTexture small = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture was = RenderTexture.active;
            Texture2D pixels = new Texture2D(size, size, TextureFormat.ARGB32, false, true);
            try
            {
                Graphics.Blit(texture, small);
                RenderTexture.active = small;
                pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
                Color32[] read = pixels.GetPixels32();
                long sum = 0;
                for (int i = 0; i < read.Length; i++)
                    sum += read[i].r;
                return read.Length > 0 ? sum / (255f * read.Length) : -1f;
            }
            catch (Exception e)
            {
                Log.Error("game rain: could not read the lights' rain texture back", e);
                return -1f;
            }
            finally
            {
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(small);
                Destroy(pixels);
            }
        }

        /// <summary>A 4x4 texture of one level, linear (a data texture: read as stored).</summary>
        internal static Texture2D Flat(float level)
        {
            byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(level) * 255f);
            Texture2D flat = new Texture2D(4, 4, TextureFormat.ARGB32, false, true) { name = "VolumetricCloudsLightRainFlat" };
            Color32[] fill = new Color32[16];
            for (int i = 0; i < fill.Length; i++)
                fill[i] = new Color32(v, v, v, 255);
            flat.SetPixels32(fill);
            flat.Apply(false, true);
            return flat;
        }

        /// <summary>Puts back what we changed, where it is still as we left it.</summary>
        private void Restore()
        {
            bool restored = false;

            if (_shells != null)
            {
                for (int i = 0; i < _shells.Length; i++)
                {
                    if (!_shellHeld[i])
                        continue;

                    RainProperties shell = _shells[i];
                    if (shell != null && shell.m_RainMaterial == _invisible)
                        shell.m_RainMaterial = _shellOriginals[i];

                    _shellHeld[i] = false;
                    _shellOriginals[i] = null;
                    restored = true;
                }
            }

            if (_particles != null)
            {
                for (int i = 0; i < _particles.Length; i++)
                {
                    if (!_heldOff[i])
                        continue;

                    RainParticleProperties particles = _particles[i];
                    if (particles != null && !particles.enabled)
                        particles.enabled = true;

                    _heldOff[i] = false;
                    restored = true;
                }
            }

            if (RestoreLightRain())
                restored = true;

            if (restored)
            {
                _loggedSilence = false;
                Log.Msg("game rain: restored");
            }
        }

        /// <summary>
        /// Anything unexpected: the game's renderers are handed back for the rest of the city, and
        /// our own rain keeps falling under the clouds. Once.
        /// </summary>
        private void Fail(Exception e)
        {
            _failed = true;
            _scalingSnow = false;
            Log.Error("game rain: an error while handling the game's rain renderers; they are handed back to the game " +
                      "for this city", e);

            try
            {
                PutBackSnow();
            }
            catch (Exception again)
            {
                Log.Error("game snow: putting the snowflakes' draw order back failed", again);
            }

            try
            {
                Restore();
            }
            catch (Exception again)
            {
                Log.Error("game rain: handing the game's rain renderers back failed too", again);
            }
        }

        /// <summary>How much of the game's snow shows: how much falls where the camera is, eased.</summary>
        private void UpdateSnow()
        {
            bool wasScaling = _scalingSnow;
            bool wanted = CloudRain.Active && CloudRain.IsSnow && _particles != null && _particles.Length > 0 && Copies() != null;

            if (wanted && _camera == null)
                _camera = GameCamera.Get();

            _scalingSnow = wanted && _camera != null;
            if (!_scalingSnow)
                return;

            // Snow at the camera: under a snowing cloud (the curtains' own mask, slanted by the
            // wind), and below the base the clouds make it at.
            Vector3 position = _camera.transform.position;
            _snowUnder = CloudRain.OnScreen(position);
            _snowBelowBase = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CloudRain.CloudBottom, CloudRain.CloudBottom + AboveBase, position.y));

            // Eased as the camera moves, in real time (it moves while the game is paused too);
            // set at once when it starts, or it would fade out of a clearing it was never in.
            float target = _snowUnder * _snowBelowBase;
            _snowShown = wasScaling ? Mathf.MoveTowards(_snowShown, target, Time.unscaledDeltaTime / SnowFade) : target;

            if (!_loggedSnow)
            {
                _loggedSnow = true;
                Log.Msg("game snow: shown where it snows -- " + Share(_snowUnder) + " under snow at the camera now, " +
                        Share(_snowBelowBase) + " below the cloud base (" + CloudRain.CloudBottom.ToString("F0") + " m; the camera is at " +
                        position.y.ToString("F0") + " m)");
            }

            if (Log.Detailed && Time.time >= _nextLogTime)
            {
                _nextLogTime = Time.time + LogInterval;
                Log.Detail("game snow: shown " + Share(_snowShown) + " (under snow " + Share(_snowUnder) + ", below the base " +
                           Share(_snowBelowBase) + ") x the game's " + GameIntensity() + "; snow amount " + Share(CloudRain.Amount));
            }
        }

        /// <summary>
        /// Camera.onPreCull, for every camera: the game's snow intensity, times how much of it shows.
        /// Set again for each camera, since one rendered from inside a LateUpdate would come before
        /// the game's own value is written. Never a renderer something else has taken over.
        /// </summary>
        private void ScaleSnow(Camera camera) // BENCH
        { // BENCH
            if (!Bench.Perf.On) { ScaleSnowTimed(camera); return; } // BENCH
            long bench = Bench.Perf.Begin(); // BENCH
            try { ScaleSnowTimed(camera); } finally { Bench.Perf.End(Bench.Perf.GameSnow, bench); } // BENCH
        } // BENCH

        private void ScaleSnowTimed(Camera camera) // BENCH
        {
            if (!_scalingSnow)
                return;

            try
            {
                FieldInfo[] copies = Copies();
                for (int i = 0; i < _particles.Length; i++)
                {
                    RainParticleProperties particles = _particles[i];
                    if (particles == null || !particles.enabled || _particlesLeft[i])
                        continue;

                    float intensity = Mathf.Lerp(0f, particles.m_MaxRainIntensity, particles.m_RainControl) * _snowShown;
                    foreach (FieldInfo copy in copies)
                    {
                        Material material = copy.GetValue(particles) as Material;
                        if (material != null)
                            material.SetFloat(IdRainIntensity, intensity);
                    }
                }
            }
            catch (Exception e)
            {
                // Once, and the game's snow is left as the game draws it.
                _scalingSnow = false;
                _copies = new FieldInfo[0];
                Log.Error("game snow: could not scale the game's snowflakes; they fall everywhere, as without the mod", e);
            }
        }

        /// <summary>
        /// On a winter map, while our clouds and air draw, the flakes' copies go to <see cref="SnowQueue"/> (the
        /// remarks say why), whether or not our snow is on: the clouds and the fog cover them all the same.
        /// Otherwise (weather hidden, not a winter map) put back. A copy the game made anew (its OnEnable) is
        /// moved again; one given another queue since is left.
        /// </summary>
        private void LiftSnow()
        {
            FieldInfo[] copies = CloudRain.IsSnow && CloudVolume.IsActive && _particles != null && _particles.Length > 0 ? Copies() : null;
            if (copies == null)
            {
                PutBackSnow();
                return;
            }

            int slots = _particles.Length * copies.Length;
            if (_lifted == null || _lifted.Length != slots)
            {
                PutBackSnow();
                _lifted = new Material[slots];
                _liftedFrom = new int[slots];
                _liftLeft = new bool[slots];
            }

            for (int i = 0; i < _particles.Length; i++)
            {
                RainParticleProperties particles = _particles[i];
                if (particles == null || _particlesLeft[i])
                    continue;

                for (int c = 0; c < copies.Length; c++)
                {
                    int k = i * copies.Length + c;
                    if (_liftLeft[k])
                        continue;

                    Material material = copies[c].GetValue(particles) as Material;
                    if (material == null)
                        continue;

                    if ((object)_lifted[k] == material)
                    {
                        if (material.renderQueue != SnowQueue)
                        {
                            // Set again by something else since: theirs stays.
                            _liftLeft[k] = true;
                            _lifted[k] = null;
                            Log.Msg("game snow: the snowflakes' material '" + material.name + "' was given queue " + material.renderQueue +
                                    " by something else; it is left as it is for this city");
                        }

                        continue;
                    }

                    // A copy we have not seen: the first, or one the game made anew.
                    int was = material.renderQueue;
                    if (was >= SnowQueue)
                        continue;

                    _lifted[k] = material;
                    _liftedFrom[k] = was;
                    material.renderQueue = SnowQueue;
                    if (!_loggedLift)
                    {
                        _loggedLift = true;
                        Log.Msg("game snow: the snowflakes ('" + material.name + "', shader '" + (material.shader != null ? material.shader.name : "null") +
                                "') were drawn at queue " + was + ", under our clouds (" + CloudVolume.EarlyQueue + ") and the fog and snowfall (" +
                                CloudVolume.AirQueue + "), which hid them over the ground; now drawn at " + SnowQueue + ", after both");
                    }
                }
            }
        }

        /// <summary>The flakes' copies back at their own queue, where still at ours.</summary>
        private void PutBackSnow()
        {
            if (_lifted == null)
                return;

            bool any = false;
            for (int k = 0; k < _lifted.Length; k++)
            {
                Material material = _lifted[k];
                _lifted[k] = null;
                if (material == null)
                    continue;

                if (material.renderQueue == SnowQueue)
                    material.renderQueue = _liftedFrom[k];
                any = true;
            }

            if (any && _loggedLift)
            {
                _loggedLift = false;
                Log.Msg("game snow: the snowflakes are back at the game's own draw order");
            }
        }

        /// <summary>The particle renderer's three material copies, or null (logged once) if the game has no such fields.</summary>
        private static FieldInfo[] Copies()
        {
            if (!_copiesLooked)
            {
                _copiesLooked = true;
                var found = new FieldInfo[CopyNames.Length];
                for (int i = 0; i < CopyNames.Length; i++)
                {
                    found[i] = typeof(RainParticleProperties).GetField(CopyNames[i], BindingFlags.NonPublic | BindingFlags.Instance);
                    if (found[i] == null || found[i].FieldType != typeof(Material))
                    {
                        Log.Warn("game snow: RainParticleProperties has no Material field '" + CopyNames[i] +
                                 "', so its snowflakes cannot follow the clouds: they fall everywhere, as without the mod");
                        return _copies = null;
                    }
                }

                _copies = found;
            }

            return _copies != null && _copies.Length > 0 ? _copies : null;
        }

        private string GameIntensity()
        {
            foreach (RainParticleProperties particles in _particles)
            {
                if (particles != null)
                    return "intensity " + Mathf.Lerp(0f, particles.m_MaxRainIntensity, particles.m_RainControl).ToString("F2") +
                           " (max " + particles.m_MaxRainIntensity.ToString("F2") + ")";
            }

            return "intensity (none)";
        }

        private static string Share(float value)
        {
            return (value * 100f).ToString("F0") + "%";
        }

        private static string Describe(Material material)
        {
            if (material == null)
                return "none";

            return "'" + material.name + "' shader '" + (material.shader == null ? "null" : material.shader.name) + "'";
        }

        private void OnDestroy()
        {
            if (_hooked)
                Camera.onPreCull -= ScaleSnow;

            _scalingSnow = false;

            try
            {
                PutBackSnow();
            }
            catch (Exception e)
            {
                Log.Error("game snow: could not put the snowflakes' draw order back on unload", e);
            }

            try
            {
                Restore();
            }
            catch (Exception e)
            {
                Log.Error("game rain: could not hand the game's rain renderers back on unload", e);
            }

            if (_invisible != null)
                Destroy(_invisible);
            if (_lightRainFlat != null)
                Destroy(_lightRainFlat);
        }
    }
}
