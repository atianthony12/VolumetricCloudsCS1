using System;
using System.Globalization;
using ColossalFramework;
using UnityEngine;
using UnityEngine.Rendering;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// "Fallen leaves in storms" (2026-12-04; the author: "when the wind is too high, leaves appear
    /// immediately under trees for a while", and "we're centralizing anything weather-related" here):
    /// once the wind passes the row's threshold, photo-scanned leaves lie under every tree within
    /// ~500 m of the view, carried a little downwind, on roads, pavements and terrain alike; when it
    /// drops they thin out over the row's minutes of unpaused play. LeafStorm has the rule, LeafMap the
    /// crowns and ground round the view, FallenLeaves.cginc the look.
    /// </summary>
    /// <remarks>
    /// DRAWING: one box over the leaf map's square, twice -- its colour by Graphics.DrawMesh in the
    /// game's own final pass (lit by the light buffer: tree shadows, the sun, street lamps at night;
    /// held to the terrain and roads by the game's decal stencil), in a queue after the terrain, roads
    /// and decals; its relief from a CommandBuffer at BeforeLighting into the normals buffer. Nothing
    /// written to the game's objects or materials.
    ///
    /// COST, kept down: past 480 m from the camera nothing is drawn at all, and from 320 m they fade; a
    /// pixel with no crown above it returns after one depth and one map read; each leaf drawn as a leaf
    /// only where it is over ~1.5 px, the mean colour beyond; nothing at all over 800 m up, in an info
    /// view, with the weather hidden, on a winter map, or once they have thinned out (the map and
    /// buffers let go). Off (the row at 0) means nothing runs and the scans are freed.
    ///
    /// Dynamic resolution: the map is world-sized, not screen-sized; the relief buffer holds no size and
    /// runs at every render of the camera.
    /// </remarks>
    public class FallenLeaves : MonoBehaviour
    {
        /// <summary>
        /// The render distance (2026-12-04, the author: "Ensure performance doesn't drop as a result of having
        /// leaves on the floor. Do the necessary things like render distance"): from the eye, whole to
        /// FadeFrom, gone at FadeTo. Each leaf is drawn only within ~100-200 m (by the screen's size; past
        /// that a leaf is under a pixel and the shader lays the leaves' mean colour, cheaply); beyond FadeTo
        /// nothing runs at all. A camera higher than FadeTo over the ground draws nothing.
        /// </summary>
        private const float FadeFrom = 300f, FadeTo = 400f, EdgeFade = 64f;
        private const float HighestCamera = FadeTo;

        /// <summary>The leaf map's middle stands this far ahead of the eye (toward what it orbits): the map's 512 m half then holds the 400 m round the eye in front of it.</summary>
        private const float MapAhead = 200f;
        private const float Dried = 0.1f;
        private const string BufferName = "VolumetricClouds fallen leaves relief";

        /// <summary>The colour pass's ground test is loose (the stencil holds it to terrain and roads); the relief's is strict.</summary>
        private static readonly Vector4 Reach = new Vector4(1.5f, 0.4f, 0.25f, 3f);
        private static readonly Vector4 ReachLoose = new Vector4(4f, 2f, 0.5f, 6f);

        private static readonly int IdMap = Shader.PropertyToID("_VLMap");
        private static readonly int IdMapRect = Shader.PropertyToID("_VLMapRect");
        private static readonly int IdMapStep = Shader.PropertyToID("_VLMapStep");
        private static readonly int IdBox = Shader.PropertyToID("_VLBox");
        private static readonly int IdFade = Shader.PropertyToID("_VLFade");
        private static readonly int IdReach = Shader.PropertyToID("_VLReach");
        private static readonly int IdReachLoose = Shader.PropertyToID("_VLReachLoose");
        private static readonly int IdSize = Shader.PropertyToID("_VLLeafSize");
        private static readonly int IdLook = Shader.PropertyToID("_VLLeafLook");
        private static readonly int IdPalN = Shader.PropertyToID("_VLPalN");
        private static readonly int IdMean = Shader.PropertyToID("_VLMean");
        private static readonly int IdUnits = Shader.PropertyToID("_VLUnits");
        private static readonly int IdLum = Shader.PropertyToID("_VLLum");
        private static readonly int IdRect = Shader.PropertyToID("_VLRect");
        private static readonly int IdAtlas0 = Shader.PropertyToID("_VLAtlas0");
        private static readonly int IdAtlas1 = Shader.PropertyToID("_VLAtlas1");
        private static readonly int IdNormal0 = Shader.PropertyToID("_VLNormal0");
        private static readonly int IdNormal1 = Shader.PropertyToID("_VLNormal1");
        private static readonly int[] IdPal =
        {
            Shader.PropertyToID("_VLPal0"), Shader.PropertyToID("_VLPal1"), Shader.PropertyToID("_VLPal2"), Shader.PropertyToID("_VLPal3"),
        };

        private readonly LeafStorm _storm = new LeafStorm();
        private readonly LeafMap _map = new LeafMap();
        private Material _colour, _relief;
        private Mesh _cube;
        private CommandBuffer _buffer;
        private Camera _attachedTo;
        private bool _unavailable;
        private int _queue = -1;
        private int _look = int.MinValue;
        private Vector4 _sizeLook;
        private bool _blowing;
        private float _since, _peak;
        private string _hidden;
        private bool _drawnOnce;
        private float _nextLog;

        /// <summary>The row asks for them at all (WeatherWind keeps the city's wind for it).</summary>
        internal static bool WantsWind
        {
            get { return Row > 0f; }
        }

        /// <summary>The leaves' amount now, 0..1 (for the log and the system report).</summary>
        public static float Amount { get; private set; }

        private static float Row
        {
            get { return Settings.FallenLeaves != null ? Mathf.Clamp(Settings.FallenLeaves.value, 0f, 2f) : Settings.Defaults.FallenLeaves; }
        }

        private static float From
        {
            get { return Settings.FallenLeavesWind != null ? Mathf.Clamp(Settings.FallenLeavesWind.value, 0.5f, 5f) : Settings.Defaults.FallenLeavesWind; }
        }

        private static float StaySeconds
        {
            get { return 60f * (Settings.FallenLeavesStay != null ? Mathf.Clamp(Settings.FallenLeavesStay.value, 0.25f, 30f) : Settings.Defaults.FallenLeavesStay); }
        }

        private static int Kind
        {
            get { return Settings.FallenLeavesKind != null ? Settings.FallenLeavesKind.value : Settings.Defaults.FallenLeavesKind; }
        }

        private static int Colours
        {
            get { return Settings.FallenLeavesColors != null ? Settings.FallenLeavesColors.value : Settings.Defaults.FallenLeavesColors; }
        }

        /// <summary>The leaf size, metres (the row is in cm).</summary>
        private static float SizeMetres
        {
            get { return 0.01f * (Settings.FallenLeavesSize != null ? Mathf.Clamp(Settings.FallenLeavesSize.value, 5f, 60f) : Settings.Defaults.FallenLeavesSize); }
        }

        private static float Variety
        {
            get { return Settings.FallenLeavesVariety != null ? Mathf.Clamp01(Settings.FallenLeavesVariety.value) : Settings.Defaults.FallenLeavesVariety; }
        }

        private void LateUpdate()
        {
            if (_unavailable)
                return;
            try
            {
                Frame();
            }
            catch (Exception e)
            {
                _unavailable = true;
                Log.Error("fallen leaves: a frame threw; no fallen leaves for the rest of this city", e);
                try
                {
                    Hide(null);
                }
                catch (Exception)
                {
                    // Nothing more: the rest goes with the city.
                }
            }
        }

        private void Frame()
        {
            float row = Row;
            if (row <= 0f || GroundUnder.Winter)
            {
                _storm.Amount = 0f;
                Amount = 0f;
                _blowing = false;
                Hide(row <= 0f ? "the row is at 0%" : "a winter map");
                if (row <= 0f)
                    LeafScans.Free("the row is at 0%");
                return;
            }

            // The wind: the trees' (the flying leaves go on it too), else the city's.
            float speed;
            Vector3 toward;
            if (TreeShaders.Active)
            {
                speed = TreeShaders.Current.Speed;
                toward = TreeShaders.Blowing;
            }
            else if (WeatherWind.Advanced)
            {
                speed = WeatherWind.Current.Speed;
                toward = WeatherWind.Direction;
            }
            else
            {
                speed = 0f;
                toward = Vector3.zero;
            }

            float from = From;
            float target = LeafStorm.Target(speed, from);
            SimulationManager simulation = Singleton<SimulationManager>.exists ? Singleton<SimulationManager>.instance : null;
            bool paused = simulation == null || simulation.SimulationPaused || simulation.ForcedSimulationPaused;
            _storm.Step(paused ? 0f : Mathf.Min(Time.deltaTime, 0.25f), target, StaySeconds);
            Amount = _storm.Amount;
            Said(target > 0f, speed, from);

            // The scans decoded a little before they are needed (the wind within half a breeze of the threshold).
            if (!_storm.Showing && speed < from - 0.5f)
            {
                Hide("thinned out");
                return;
            }

            LeafScanSet first, second;
            if (!Scans(out first, out second))
            {
                Hide("no scans");
                return;
            }

            if (!_storm.Showing)
            {
                Hide("thinned out");
                return;
            }

            if (_peak < speed)
                _peak = speed;

            Camera camera = GameCamera.Get();
            string why = null;
            if (camera == null) why = "no camera";
            else if (!Settings.WeatherShown) why = "the weather is hidden";
            else if (InfoView()) why = "an info view is open";
            else if (HeightAboveGround(camera) > HighestCamera) why = "the camera is high over the city";
            else if (!EnsureMaterials()) why = "their shaders are not in this bundle";
            if (why != null)
            {
                NotNow(why);
                return;
            }

            // The leaves fade out FadeTo from the EYE, which at mid zoom stands hundreds of metres back from the
            // point it orbits: the map goes round a point a little ahead of the eye, toward that point, so the
            // square within FadeTo of the eye (what can show) stays on it.
            CameraController controller = GameCamera.Controller;
            Vector3 eye = camera.transform.position;
            Vector3 focus = eye;
            if (controller != null)
            {
                Vector3 ahead = controller.m_currentPosition - eye;
                ahead.y = 0f;
                float d = ahead.magnitude;
                if (d > 1f)
                    focus = eye + ahead * (Mathf.Min(d, MapAhead) / d);
            }

            if (!_map.Update(focus, toward))
            {
                NotNow("the leaf map is being built");
                return;
            }

            SetLook(first, second);
            Draw(camera, row);
        }

        /// <summary>The kind row's sets, their scans decoded (main thread, once). False if they cannot be.</summary>
        private static bool Scans(out LeafScanSet first, out LeafScanSet second)
        {
            string[] keys = LeafStorm.SetsOf(Kind);
            first = LeafScans.Find(keys[0]);
            second = keys.Length > 1 ? LeafScans.Find(keys[1]) : first;
            if (first == null || second == null)
                return false;
            return LeafScans.Load(first) && LeafScans.Load(second);
        }

        /// <summary>The look's values onto both materials when a row changed (textures, palette, size, the scans' boxes).</summary>
        private void SetLook(LeafScanSet first, LeafScanSet second)
        {
            int kind = Kind, colours = Colours;
            float size = SizeMetres, variety = Variety;
            int look;
            unchecked
            {
                look = ((kind * 31 + colours) * 31 + size.GetHashCode()) * 31 + variety.GetHashCode();
            }

            if (look == _look)
                return;
            _look = look;

            float recolour;
            uint[] palette = LeafStorm.PaletteOf(colours, out recolour);
            var rects = new Vector4[2 * LeafScanSet.Leaves];
            Array.Copy(first.Rects, 0, rects, 0, LeafScanSet.Leaves);
            Array.Copy(second.Rects, 0, rects, LeafScanSet.Leaves, LeafScanSet.Leaves);
            Vector2 a = first.Unit, b = second.Unit;
            bool two = first != second;
            float seedOffset = 61.7f;
            _sizeLook = new Vector4(size, 0f, recolour, variety);

            foreach (Material m in new[] { _colour, _relief })
            {
                m.SetTexture(IdAtlas0, LeafScans.Colour(first));
                m.SetTexture(IdNormal0, LeafScans.Normal(first));
                m.SetTexture(IdAtlas1, LeafScans.Colour(second));
                m.SetTexture(IdNormal1, LeafScans.Normal(second));
                m.SetVector(IdLook, new Vector4(Dried, 0f, two ? 2f : 0f, seedOffset));
                for (int i = 0; i < IdPal.Length; i++)
                    m.SetVector(IdPal[i], LeafStorm.Linear(palette[Mathf.Min(i, palette.Length - 1)]));
                m.SetFloat(IdPalN, palette.Length);
                m.SetVector(IdMean, LeafScanSet.Far(first, second, palette, recolour, Dried));
                m.SetVector(IdUnits, new Vector4(a.x, a.y, b.x, b.y));
                m.SetVector(IdLum, new Vector4(first.MeanLuminance, second.MeanLuminance, 0f, 0f));
                m.SetVectorArray(IdRect, rects);
                m.SetVector(IdReach, Reach);
                m.SetVector(IdReachLoose, ReachLoose);
                m.SetVector(IdMapStep, new Vector4(1f / LeafMap.Side, LeafMap.Texel, 0f, 0f));
                m.SetVector(IdFade, new Vector4(FadeFrom, FadeTo, EdgeFade, 0f));
            }

            Log.Msg("fallen leaves: the look -- " + first.Key + (two ? " + " + second.Key : "") + ", " + (size * 100f).ToString("F0", CultureInfo.InvariantCulture) +
                    " cm, colours choice " + colours + " (" + palette.Length + " colours, recoloured " + (recolour * 100f).ToString("F0", CultureInfo.InvariantCulture) +
                    "%), variety " + (variety * 100f).ToString("F0", CultureInfo.InvariantCulture) + "%");
        }

        private void Draw(Camera camera, float row)
        {
            float density = LeafStorm.DensityOf(row, _storm.Amount);
            _sizeLook.y = density;
            Vector2 corner = _map.Corner;
            var rect = new Vector4(corner.x, corner.y, 1f / LeafMap.Size, _map.Base);
            var box = new Vector4(corner.x, corner.y, corner.x + LeafMap.Size, corner.y + LeafMap.Size);
            SetDrawn(_colour, rect, box);
            SetDrawn(_relief, rect, box);

            // The box drawn is only the map's part within FadeTo of the camera (nothing is laid past it): every
            // pixel it covers runs both passes' first tests, so the less screen it takes the better. The
            // shader's own square (_VLBox, the edge fade) stays the map's.
            Vector3 eye = camera.transform.position;
            float x0 = Mathf.Max(box.x, eye.x - FadeTo), x1 = Mathf.Min(box.z, eye.x + FadeTo);
            float z0 = Mathf.Max(box.y, eye.z - FadeTo), z1 = Mathf.Min(box.w, eye.z + FadeTo);
            if (x1 - x0 < 1f || z1 - z0 < 1f)
            {
                NotNow("the leaf map is out of reach of the camera");
                return;
            }

            float y0 = _map.Lowest - 8f, y1 = _map.Highest + 8f;
            Matrix4x4 matrix = Matrix4x4.TRS(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                                             Quaternion.identity, new Vector3(x1 - x0, Mathf.Max(y1 - y0, 1f), z1 - z0));

            if (_colour.renderQueue != _queue)
                _colour.renderQueue = _queue;
            Graphics.DrawMesh(_cube, matrix, _colour, 0, camera, 0, null, false, false);

            Attach(camera);
            _buffer.Clear();
            _buffer.SetRenderTarget(BuiltinRenderTextureType.PrepassNormalsSpec);
            _buffer.DrawMesh(_cube, matrix, _relief, 0, 0);
            _hidden = null;

            if (!_drawnOnce)
            {
                _drawnOnce = true;
                Log.Msg("fallen leaves: drawn -- queue " + _queue + " on '" + camera.name + "' (" + camera.actualRenderingPath + "), " + _map.Trees +
                        " trees in the map, density " + (density * 100f).ToString("F0", CultureInfo.InvariantCulture) + "%");
            }
            else if (Log.Detailed && Time.time >= _nextLog)
            {
                _nextLog = Time.time + 5f;
                Log.Detail("fallen leaves: amount " + (_storm.Amount * 100f).ToString("F0") + "%, density " + (density * 100f).ToString("F0") + "%, " + _map.Trees + " trees in the map");
            }
        }

        private void SetDrawn(Material m, Vector4 rect, Vector4 box)
        {
            m.SetTexture(IdMap, _map.Texture);
            m.SetVector(IdMapRect, rect);
            m.SetVector(IdBox, box);
            m.SetVector(IdSize, _sizeLook);
        }

        private void Said(bool blowing, float speed, float from)
        {
            if (blowing == _blowing)
                return;
            _blowing = blowing;
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (blowing)
            {
                _since = Time.realtimeSinceStartup;
                _peak = speed;
                Log.Msg("fallen leaves: the wind is " + speed.ToString("F2", inv) + " breezes (" + TreeWind.Describe(speed) + "), over the row's " +
                        from.ToString("F1", inv) + ": leaves come down under the trees round the view (thickest at " + (from + LeafStorm.FullAbove).ToString("F1", inv) + ")");
            }
            else
            {
                Log.Msg("fallen leaves: the wind dropped to " + speed.ToString("F2", inv) + " breezes; they thin out over " +
                        (StaySeconds / 60f).ToString("F1", inv) + " min of unpaused play (the storm's peak " + _peak.ToString("F2", inv) + ")");
            }
        }

        /// <summary>Not drawn this frame (high camera, info view...): the relief buffer emptied, the map kept.</summary>
        private void NotNow(string why)
        {
            if (_buffer != null)
                _buffer.Clear();
            if (why != _hidden)
            {
                _hidden = why;
                Log.Msg("fallen leaves: not drawn -- " + why);
            }
        }

        /// <summary>Everything a storm made let go (thinned out, switched off): the map, the buffer, the materials; the scans unless the row is 0.</summary>
        private void Hide(string why)
        {
            bool had = _map.Texture != null || _buffer != null;
            Detach();
            _map.Release();
            _drawnOnce = false;
            if (had && why != null)
            {
                Log.Msg("fallen leaves: gone (" + why + ")" + (_since > 0f ? " " + (Time.realtimeSinceStartup - _since).ToString("F0") + " s after the storm began" : ""));
                _since = 0f;
            }
        }

        private bool EnsureMaterials()
        {
            if (_colour != null)
                return true;
            Shader colour = ShaderBundle.Get(ShaderBundle.FallenLeaves);
            Shader relief = ShaderBundle.Get(ShaderBundle.FallenLeavesNormals);
            if (colour == null || relief == null || !colour.isSupported || !relief.isSupported)
            {
                _unavailable = true;
                Log.Msg("fallen leaves: NOT AVAILABLE here (their shaders are not in this platform's bundle or not supported)");
                return false;
            }

            _colour = new Material(colour) { name = "VolumetricCloudsFallenLeaves" };
            _relief = new Material(relief) { name = "VolumetricCloudsFallenLeavesRelief" };
            _cube = UnitCube();
            _queue = PickQueue();
            _look = int.MinValue;
            return true;
        }

        private void Attach(Camera camera)
        {
            if (_attachedTo == camera && _buffer != null)
                return;
            Detach();
            _buffer = new CommandBuffer { name = BufferName };
            camera.AddCommandBuffer(CameraEvent.BeforeLighting, _buffer);
            _attachedTo = camera;
        }

        private void Detach()
        {
            if (_buffer == null)
                return;
            try
            {
                if (_attachedTo != null)
                    _attachedTo.RemoveCommandBuffer(CameraEvent.BeforeLighting, _buffer);
            }
            catch (Exception)
            {
                // The camera went with the city.
            }

            _buffer.Release();
            _buffer = null;
            _attachedTo = null;
        }

        /// <summary>
        /// The leaves' queue: after the game's terrain and roads (read from their materials) and its
        /// decals (the decal props' highest), before the deferred queues end -- as a ground decal is drawn.
        /// </summary>
        private static int PickQueue()
        {
            const int fallbackBottom = 2451, lastDeferred = 2499;
            int terrain = -1, roads = -1, decals = -1;
            try
            {
                if (Singleton<TerrainManager>.exists && Singleton<TerrainManager>.instance.m_terrainMaterial != null)
                    terrain = Singleton<TerrainManager>.instance.m_terrainMaterial.renderQueue;

                int props = PrefabCollection<PropInfo>.LoadedCount();
                for (int i = 0; i < props; i++)
                {
                    PropInfo info = PrefabCollection<PropInfo>.GetLoaded((uint)i);
                    if (info != null && info.m_isDecal && info.m_material != null && info.m_material.renderQueue > decals)
                        decals = info.m_material.renderQueue;
                }

                if (decals < 0)
                    decals = fallbackBottom + 9;

                int nets = PrefabCollection<NetInfo>.LoadedCount();
                for (int i = 0; i < nets; i++)
                {
                    NetInfo info = PrefabCollection<NetInfo>.GetLoaded((uint)i);
                    if (info == null || info.m_segments == null)
                        continue;
                    foreach (NetInfo.Segment s in info.m_segments)
                    {
                        if (s == null)
                            continue;
                        if (s.m_material != null && s.m_material.renderQueue < decals && s.m_material.renderQueue > roads)
                            roads = s.m_material.renderQueue;
                        if (s.m_segmentMaterial != null && s.m_segmentMaterial.renderQueue < decals && s.m_segmentMaterial.renderQueue > roads)
                            roads = s.m_segmentMaterial.renderQueue;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Msg("fallen leaves: the game's render queues could not be read (" + e.Message + "); using " + (fallbackBottom + 10));
                return fallbackBottom + 10;
            }

            if (decals < 0)
                decals = fallbackBottom + 9;
            int bottom = Mathf.Clamp(Mathf.Max(fallbackBottom, Mathf.Max(terrain, roads) + 1), fallbackBottom, Mathf.Min(decals - 1, lastDeferred));
            int queue = Mathf.Clamp(Mathf.Max(bottom + 10, decals + 1), bottom + 3, 2469);
            Log.Msg("fallen leaves: the game's queues -- terrain " + terrain + ", roads up to " + roads + ", decals " + decals + "; leaves drawn in " + queue);
            return queue;
        }

        private static Mesh UnitCube()
        {
            var mesh = new Mesh { name = "VolumetricCloudsLeafBox" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, // -z
                4, 5, 6, 4, 6, 7, // +z
                0, 1, 5, 0, 5, 4, // -y
                3, 7, 6, 3, 6, 2, // +y
                0, 4, 7, 0, 7, 3, // -x
                1, 2, 6, 1, 6, 5, // +x
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static bool InfoView()
        {
            return Singleton<InfoManager>.exists && Singleton<InfoManager>.instance.CurrentMode != InfoManager.InfoMode.None;
        }

        private static float HeightAboveGround(Camera camera)
        {
            Vector3 p = camera.transform.position;
            float ground = Singleton<TerrainManager>.exists ? Singleton<TerrainManager>.instance.SampleRawHeightSmooth(p) : 0f;
            return p.y - ground;
        }

        private void OnDestroy()
        {
            Hide("the city closes");
            LeafScans.Free("the city closes");
            if (_colour != null) Destroy(_colour);
            if (_relief != null) Destroy(_relief);
            if (_cube != null) Destroy(_cube);
            Amount = 0f;
        }
    }
}
