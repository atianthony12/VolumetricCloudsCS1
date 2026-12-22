using UnityEngine;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// Sets the uniforms declared in CloudCommon.cginc. The visible clouds and the shadow
    /// map both take their density parameters from here and nowhere else, which is what
    /// keeps a cloud and its shadow describing the same thing.
    /// </summary>
    public static class CloudShaderParams
    {
        public const float NoiseTile = 2600f;
        public const float Absorption = 0.03f;

        private static readonly int IdWeatherTex = Shader.PropertyToID("_WeatherTex");
        private static readonly int IdNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int IdCloudBottom = Shader.PropertyToID("_CloudBottom");
        private static readonly int IdCloudTop = Shader.PropertyToID("_CloudTop");
        private static readonly int IdThreshold = Shader.PropertyToID("_Threshold");
        private static readonly int IdSoftness = Shader.PropertyToID("_Softness");
        private static readonly int IdWeatherTile = Shader.PropertyToID("_WeatherTile");
        private static readonly int IdNoiseTile = Shader.PropertyToID("_NoiseTile");
        private static readonly int IdDensityScale = Shader.PropertyToID("_DensityScale");
        private static readonly int IdAbsorption = Shader.PropertyToID("_Absorption");
        private static readonly int IdDetailStrength = Shader.PropertyToID("_DetailStrength");
        private static readonly int IdDetailScale = Shader.PropertyToID("_DetailScale");
        private static readonly int IdWeatherPhase = Shader.PropertyToID("_WeatherPhase");
        private static readonly int IdNoisePhase = Shader.PropertyToID("_NoisePhase");
        private static readonly int IdDetailPhase = Shader.PropertyToID("_DetailPhase");
        private static readonly int IdRainAmount = Shader.PropertyToID("_RainAmount");
        private static readonly int IdRainThreshold = Shader.PropertyToID("_RainThreshold");
        private static readonly int IdRainSlant = Shader.PropertyToID("_RainSlant");
        private static readonly int IdFragAmount = Shader.PropertyToID("_FragAmount");
        private static readonly int IdFragThreshold = Shader.PropertyToID("_FragThreshold");
        private static readonly int IdFragPhase = Shader.PropertyToID("_FragPhase");
        private static readonly int IdFragParams = Shader.PropertyToID("_FragParams");
        private static readonly int IdFragEdge = Shader.PropertyToID("_FragEdge");
        private static readonly int IdFragArea = Shader.PropertyToID("_FragArea");
        private static readonly int IdDetailTex = Shader.PropertyToID("_DetailTex");
        private static readonly int IdDetailAmount = Shader.PropertyToID("_DetailAmount");
        private static readonly int IdDetailParams = Shader.PropertyToID("_DetailParams");
        private static readonly int IdDetailLookup = Shader.PropertyToID("_DetailLookup");
        private static readonly int IdDetailTexPhase = Shader.PropertyToID("_DetailTexPhase");
        private static readonly int IdCloudStyle = Shader.PropertyToID("_CloudStyle");
        private static readonly int IdCumulusTex = Shader.PropertyToID("_CumulusTex");
        private static readonly int IdWeatherScoreTex = Shader.PropertyToID("_WeatherScoreTex");
        private static readonly int IdCumulusShape = Shader.PropertyToID("_CumulusShape");
        private static readonly int IdCumulusNoise = Shader.PropertyToID("_CumulusNoise");
        private static readonly int IdCumulusPhase = Shader.PropertyToID("_CumulusPhase");
        private static readonly int IdCumulusCurve0 = Shader.PropertyToID("_CumulusCurve0");
        private static readonly int IdCumulusCurve1 = Shader.PropertyToID("_CumulusCurve1");
        private static readonly int IdCumulusCurveKeys = Shader.PropertyToID("_CumulusCurveKeys");
        private static readonly int IdLayerShape = Shader.PropertyToID("_LayerShape");
        private static readonly int IdLayerShapeMax = Shader.PropertyToID("_LayerShapeMax");
        private static readonly int IdDetailLodShift = Shader.PropertyToID("_DetailLodShift");
        private static readonly int IdMixMap = Shader.PropertyToID("_MixMap");
        private static readonly int IdMixThreshold = Shader.PropertyToID("_MixThreshold");
        private static readonly int IdMixHeaps = Shader.PropertyToID("_MixHeaps");
        private static readonly int IdCurve =Shader.PropertyToID("_Curve");
        private static readonly int IdCurveFade = Shader.PropertyToID("_CurveFade");
        private static readonly int IdCurvePatch = Shader.PropertyToID("_CurvePatch");
        private static readonly int IdCurveFront = Shader.PropertyToID("_CurveFront");
        private static readonly int IdCurveStats = Shader.PropertyToID("_CurveStats");

        /// <summary>
        /// Curved clouds' strength (Sky.CurvedClouds): 1 = the real Earth, 0 = off. Always 0 under Simpler
        /// clouds (CloudShaders.Lite: flat clouds, the old reach).
        /// </summary>
        public static float CurvedStrength
        {
            get { return Settings.CurvedClouds != null && !CloudShaders.Lite ? CurvedClouds.Strength(Settings.CurvedCloudsNow) : 0f; }
        }

        /// <summary>Metres the Cumulus slab reaches above the tallest cloud: the march must not clip its tops.</summary>
        private const float CumulusTopMargin = 25f;

        /// <summary>
        /// The top of what is marched, in metres above the base: the layer's thickness for
        /// Classic; for Cumulus the tallest heap the curve allows or the thickest the layer gets,
        /// whichever is higher; for Soft its puffs' tallest or the thickest layer; under the type (Mixed,
        /// Auto) the highest of those, the heaps as tall as they are now (CloudStyle.TypedHeapTop).
        /// </summary>
        public static float LayerHeight
        {
            get
            {
                float thickness = Mathf.Max(50f, Settings.CloudThickness != null ? Settings.CloudThickness.value : Settings.Defaults.Thickness);
                if (CloudStyle.PuffsDrawn && CloudStyle.HeapsDrawn)
                    return Mathf.Max(Mathf.Max(CloudStyle.SoftTallestNow, CloudStyle.TypedHeapTop + CumulusTopMargin), thickness * CloudStyle.LayerThickest);
                if (CloudStyle.PuffsDrawn)
                    return Mathf.Max(CloudStyle.SoftTallestNow, thickness * CloudStyle.LayerThickest);
                if (CloudStyle.HeapsDrawn)
                    return Mathf.Max(CloudStyle.VarietyTop(CloudStyle.TallestNow) + CumulusTopMargin, thickness * CloudStyle.LayerThickest);

                return thickness;
            }
        }

        /// <summary>
        /// The cover in effect: the weather's, or the slider's when it overrides. Never read
        /// Settings.Coverage for rendering -- that is only what the override would ask for.
        /// </summary>
        public static float Coverage
        {
            get { return CloudWeather.Coverage; }
        }

        /// <summary>
        /// The cover the Classic LAYER is cut at (`_Threshold`): the cover in effect, times the
        /// "Classic layer" share while Cumulus is drawn (1.3.0: 100% = as in 1.2, 0% = the heaps
        /// alone). The heaps, the rain and lightning's cloud test keep the full cover. Under Mixed the
        /// layer's own cover for the intensity (CloudMix.LayerCover; the type tips it per stretch of sky),
        /// times the same "Classic layer" share (CloudStyle.MixedLayer). Under Soft its layer's cover
        /// (CloudSoft.LayerCover: none below its threshold), times the same share. Under Auto its own
        /// (CloudAuto.LayerCover), where the type leans neither way.
        /// </summary>
        public static float LayerCoverage
        {
            get
            {
                if (CloudStyle.AutoDrawn)
                    return CloudAuto.LayerCover(CloudStyle.SoftLook, Coverage, CloudStyle.LayerAmount, 1);
                if (CloudStyle.SoftDrawn)
                    return CloudSoft.LayerCover(CloudStyle.SoftLook, Coverage, CloudStyle.LayerAmount);
                if (CloudStyle.MixedDrawn)
                    return CloudStyle.MixedLayer(Coverage);
                return CloudStyle.HeapsDrawn ? Coverage * CloudStyle.LayerAmount : Coverage;
            }
        }

        /// <summary>
        /// The cover the PUFFS are cut at (Soft and Mixed, `_SoftThreshold`): Soft's one
        /// (CloudSoft.PuffCoverage), or Mixed's where its type leans to layer (<paramref name="area"/> 0),
        /// neither way (1) or to puffs (2): Soft's at CloudMix.PuffIntensity. Under Auto Soft's at
        /// CloudAuto.PuffIntensity, by the same areas.
        /// </summary>
        public static float PuffCoverage(int area)
        {
            float intensity = CloudStyle.AutoDrawn ? CloudAuto.PuffIntensity(Coverage, area)
                            : CloudStyle.MixedDrawn ? CloudMix.PuffIntensity(Coverage, area) : Coverage;
            return CloudSoft.PuffCoverage(CloudStyle.SoftLook, intensity);
        }

        /// <summary>The cover the layer is cut at under the type, where it leans to layer (<paramref name="area"/> 0), neither way (1) or to puffs (2).</summary>
        private static float TypedLayerCoverage(int area)
        {
            if (CloudStyle.AutoDrawn)
                return CloudAuto.LayerCover(CloudStyle.SoftLook, Coverage, CloudStyle.LayerAmount, area);
            return area == 0 ? CloudStyle.MixedLayerInLayerArea(Coverage)
                 : area == 1 ? CloudStyle.MixedLayer(Coverage) : CloudStyle.MixedLayerInCumulusArea(Coverage);
        }

        /// <summary>
        /// The same, in 2% steps, for the CPU-built flat cookie, which rebuilds when the cover
        /// changes: it now drifts continuously with the weather.
        /// </summary>
        public static float CoverageStepped
        {
            get { return Mathf.Round(CloudWeather.Coverage * 50f) / 50f; }
        }

        /// <summary>The visible clouds: their density as the time of day has it now (Settings.CloudDensityNow).</summary>
        public static void Apply(Material material, CloudDensityField field, Texture3D noise)
        {
            Apply(material, field, noise, Settings.CloudDensityNow);
        }

        /// <summary>
        /// The same at <paramref name="density"/>: the shadow map passes the DAY's (1.5.0), so the
        /// density's clock changes the clouds you see and not their shadows, which darken by their own.
        /// Every density uniform below is made from this one number.
        /// </summary>
        public static void Apply(Material material, CloudDensityField field, Texture3D noise, float density)
        {
            float bottom = Settings.CloudAltitude != null ? Settings.CloudAltitude.value : Settings.Defaults.Altitude;
            float thickness = Settings.CloudThickness != null ? Settings.CloudThickness.value : Settings.Defaults.Thickness;
            float tile = Settings.WeatherTileSize != null ? Settings.WeatherTileSize.value : Settings.Defaults.WeatherTileSize;
            // The map's repeat (Larger weather pattern: 4x the slider's, the map 4x the texels).
            float weatherTile = field.TileFor(tile);
            float detailScale = Settings.CloudBreakupScale != null ? Settings.CloudBreakupScale.value : Settings.Defaults.BreakupScale;

            material.SetTexture(IdWeatherTex, field.DensityTexture);
            material.SetTexture(IdNoiseTex, noise);
            material.SetFloat(IdCloudBottom, bottom);
            material.SetFloat(IdCloudTop, bottom + LayerHeight);
            material.SetFloat(IdThreshold, field.GetThreshold(LayerCoverage));
            material.SetFloat(IdSoftness, CloudDensityField.EdgeSoftness);
            material.SetFloat(IdWeatherTile, weatherTile);
            material.SetFloat(IdNoiseTile, NoiseTile);
            material.SetFloat(IdDensityScale, density);
            material.SetFloat(IdAbsorption, Absorption);
            material.SetFloat(IdDetailStrength, Settings.CloudBreakup != null ? Settings.CloudBreakup.value : Settings.Defaults.Breakup);
            material.SetFloat(IdDetailScale, detailScale);

            // The wind as each lookup sees it: how far through ITS repeat the drift has gone,
            // worked out in doubles. The tiles here must be the ones set above -- a phase for
            // one tile read against another is a jump every repeat.
            material.SetVector(IdWeatherPhase, CloudWind.WeatherPhase(weatherTile));
            material.SetVector(IdNoisePhase, CloudWind.NoisePhase(NoiseTile, 1f));
            material.SetVector(IdDetailPhase, CloudWind.NoisePhase(NoiseTile, detailScale));
            ApplyLifecycle(material, field);

            // Where it rains (SampleRain): the same field, thresholded for the smaller
            // coverage it rains under, so rain is always beneath cloud.
            material.SetFloat(IdRainAmount, CloudRain.Amount);
            material.SetFloat(IdRainThreshold, field.GetThreshold(CloudRain.RainCoverage));
            material.SetVector(IdRainSlant, CloudRain.Slant);

            // Curved clouds (trial, 2026-10-23): the layer over the curved Earth, the far sky's patches and
            // fronts past the city (2026-10-30), the haze far clouds fade into and the mip level held. All 0
            // off: nothing of it runs. `share`: how much of the far sky there is (CurvedClouds.ComeIn), 1
            // from 25% up; it hands the flat clouds over as the row's value moves with the hour and the cover.
            float curve = CurvedStrength;
            float share = CurvedClouds.Share(curve);
            material.SetVector(IdCurve, curve > 0f
                ? new Vector4(CurvedClouds.InverseTwoRadius(curve), CurvedClouds.PatchFrom, 1f / CurvedClouds.PatchBlend, share)
                : Vector4.zero);
            material.SetVector(IdCurveFade, curve > 0f
                ? new Vector4(share, 1f / CurvedClouds.HazeLength, CurvedClouds.LodHold,
                              SceneAmbient.SkyBelowHorizon ? CurvedClouds.MapEdge : 0f)
                : Vector4.zero);
            if (curve > 0f)
            {
                // The patch lattice rides with the wind, its drift a phase like every other lookup's,
                // over the lattice's own repeat; the spacing from the same tile as _WeatherTile.
                float spacing = CurvedClouds.PatchSpacing * weatherTile;
                Vector2 lattice = CloudWind.LatticePhase(spacing);
                float mean, spread;
                field.ReadStats(out mean, out spread);
                material.SetVector(IdCurvePatch, new Vector4(lattice.x, lattice.y, CurvedClouds.LatticeRepeat, 1f / spacing));
                material.SetVector(IdCurveFront, new Vector4(CurvedClouds.FrontStrength * share, 1f / CurvedClouds.FrontBlend, CurvedClouds.NoiseCells(spacing), 0f));
                material.SetVector(IdCurveStats, new Vector4(mean, spread, 0.5f, CloudDensityField.ScoreSpread));
            }

            // The map's mean and spread, always (2026-11-25): the lifecycle's blend centres on them, with the curve off too.
            float statMean, statSpread;
            field.ReadStats(out statMean, out statSpread);
            material.SetVector(IdCurveStats, new Vector4(statMean, statSpread, 0.5f, CloudDensityField.ScoreSpread));

            // The layer is drawn in every style, with all of Classic's settings: its fragments and
            // its detail too. Under Cumulus the heaps come on top, under Soft and Mixed the puffs (ApplyStyle).
            ApplyStyle(material, field, thickness, detailScale, density);
            ApplyFragments(material, field, weatherTile, thickness);
            // Not the rain's and the ground's materials: they only read the weather map.
            bool hazed = noise != null && !CloudShaders.Lite;
            material.SetFloat(IdLateFade, hazed ? HorizonHaze.LateShare(Coverage) : 0f);
            if (hazed)
            {
                ApplyClassic(material);
                ApplyHorizonHaze(material, share);
            }

            ApplyClassicShape(material);
            ApplyDetail(material, detailScale);
            ApplyEmptySky(material, field);
        }

        private static readonly int IdEmptySkyTex = Shader.PropertyToID("_EmptySkyTex");
        private static readonly int IdEmptySky = Shader.PropertyToID("_EmptySky");

        /// <summary>
        /// Below this share of empty cells the skip is not asked for: at a full overcast a ray would
        /// only pay for asking (one look per cell it crosses) and never jump.
        /// </summary>
        private const float EmptySkyMinShare = 0.02f;

        private static string _emptySkyLogged;
        private static float _emptyShareThreshold = float.NaN;
        private static float _emptyShareLineA, _emptyShareLineB;
        private static bool _emptyShareCumulus;
        private static int _emptyShareVersion = -1;
        private static float _emptyShare;

        /// <summary>
        /// SKIP THE EMPTY SKY (1.5.0, Sky.EmptySky): the cloud march jumps over cells of the weather map
        /// that hold no cloud at this cover. Nothing on screen changes. Off with cloud fragments (they
        /// read the map turned and finer, which a cell's bound says nothing about), off while hardly any
        /// cell is empty. Only the cloud march reads it. Under Soft and Mixed a cell is empty when its
        /// most weather is at or under the lowest threshold any of their clouds starts at (the puffs' or
        /// the layer's, in any of Mixed's type areas): `_EmptySky.w`.
        /// </summary>
        // ---- the cloud lifecycle's uniforms (2026-11-25, VC_PLUS only: CloudCommon.cginc's LifeLookAt reads them) -----------

        private static readonly int IdLifeClock = Shader.PropertyToID("_LifeClock");
        private static readonly int IdLifeGrid = Shader.PropertyToID("_LifeGrid");
        private static readonly int IdLifeWindow = Shader.PropertyToID("_LifeWindow");
        private static readonly int IdLifeEqual = Shader.PropertyToID("_LifeEqual");

        /// <summary>The equaliser table as nine float4s (36 entries, the first 33 are CloudLifecycle.EqualiserTable).</summary>
        private static readonly Vector4[] LifeEqualiser = BuildLifeEqualiser();

        private static Vector4[] BuildLifeEqualiser()
        {
            Vector4[] q = new Vector4[9];
            for (int i = 0; i < 36; i++)
            {
                float v = i < CloudLifecycle.EqualiserTable.Length ? CloudLifecycle.EqualiserTable[i] : 0f;
                q[i >> 2][i & 3] = v;
            }
            return q;
        }

        /// <summary>
        /// The lifecycle's numbers for the shader, and the Cumulus line's eased edge (CloudStyle.LifeEdgeNow, which the slab's
        /// top reads). Off (the drawn row 0): the clock flag is 0 and the shader reads the plain map.
        /// </summary>
        private static void ApplyLifecycle(Material material, CloudDensityField field)
        {
            Vector4 clock, grid, window;
            LifeVectors(field, out clock, out grid, out window);
            material.SetVector(IdLifeClock, clock);
            material.SetVector(IdLifeGrid, grid);
            material.SetVector(IdLifeWindow, window);
            material.SetVectorArray(IdLifeEqual, LifeEqualiser);
        }

        /// <summary>The lifecycle's three vectors as the shader gets them now (_LifeClock, _LifeGrid, _LifeWindow): ApplyLifecycle's, and LifeBake's key.</summary>
        public static void LifeVectors(CloudDensityField field, out Vector4 clock, out Vector4 grid, out Vector4 window)
        {
            bool on = CloudLifecycle.Active(CloudLifecycle.Row);
            int saltX, saltY;
            CloudLifecycle.SaltsFor(field.Seed, out saltX, out saltY);
            int cells = CloudLifecycle.CellsFor(CloudLifecycle.CellsPer13km, field.Scale);
            double t = CloudLifecycle.Clock;

            clock = new Vector4(CloudLifecycle.ClockFraction(t), CloudLifecycle.ClockCycle(t), on ? 1f : 0f, CloudLifecycle.SnapFor(field.Resolution));
            grid = new Vector4(cells, saltX, saltY, CloudLifecycle.Span);
            window = new Vector4(CloudLifecycle.LayerWindow, CloudLifecycle.LayerGap, 0f, 0f);
        }

        /// <summary>
        /// What LifeBake's pass reads (Sky/LifeBake.cs): the map's two textures, its means (the blend centres on them) and
        /// the lifecycle's numbers, as Apply gives them to every cloud material. Returns the means, for the bake's key.
        /// </summary>
        public static Vector4 ApplyLifeBakeInputs(Material material, CloudDensityField field)
        {
            float mean, spread;
            field.ReadStats(out mean, out spread);
            Vector4 stats = new Vector4(mean, spread, 0.5f, CloudDensityField.ScoreSpread);
            material.SetTexture(IdWeatherTex, field.DensityTexture);
            material.SetTexture(IdWeatherScoreTex, field.ScoreTexture);
            material.SetVector(IdCurveStats, stats);
            ApplyLifecycle(material, field);
            return stats;
        }

        /// <summary>
        /// The lifecycle worked out once (LifeBake): its map in place of the weather and score textures, the shader's own
        /// blend off. After Apply, which binds the plain textures and turns the blend on.
        /// </summary>
        public static void UseLifeBake(Material material, Texture baked)
        {
            material.SetTexture(IdWeatherTex, baked);
            material.SetTexture(IdWeatherScoreTex, baked);
            Vector4 clock = material.GetVector(IdLifeClock);
            clock.z = 0f;
            material.SetVector(IdLifeClock, clock);
        }

        private static void ApplyEmptySky(Material material, CloudDensityField field)
        {
            bool fragments = FragmentShare > 0f;
            bool puffs = CloudStyle.PuffsDrawn;
            bool forming = CloudLifecycle.Active(CloudLifecycle.Row);

            float share = 0f;
            float threshold = field.GetThreshold(LayerCoverage);
            if (puffs)
            {
                // Each of these is a cut of the same map; the lowest of them bounds them all (the type
                // lerps between its three). The heaps have their own line, below: their highest.
                threshold = Mathf.Min(threshold, field.GetThreshold(PuffCoverage(1)));
                if (CloudStyle.TypeDrawn)
                {
                    threshold = Mathf.Min(threshold, Mathf.Min(field.GetThreshold(TypedLayerCoverage(0)), field.GetThreshold(TypedLayerCoverage(2))));
                    threshold = Mathf.Min(threshold, Mathf.Min(field.GetThreshold(PuffCoverage(0)), field.GetThreshold(PuffCoverage(2))));
                }
            }

            // No share while the clouds form and fade (2026-12-14): the skip is off then whatever it is (below), and
            // the eased threshold moves every frame, so it was a walk over every cell of the skip map each frame for
            // nothing (147,456 cells with Larger weather pattern). The cache below is left as it was: the first frame
            // after the lifecycle stops compares against it and works the share out again if anything it holds moved.
            if (!fragments && !forming)
            {
                bool cumulus = CloudStyle.HeapsDrawn;
                float lineA = 0f, lineB = 0f;
                if (cumulus)
                    CloudStyle.Line(CloudStyle.HeapEdge(CloudStyle.HeapCoverage(Coverage)), out lineA, out lineB);

                // Worked out again only when what it depends on moves: three materials ask every frame.
                if (threshold != _emptyShareThreshold || cumulus != _emptyShareCumulus || lineA != _emptyShareLineA ||
                    lineB != _emptyShareLineB || field.Version != _emptyShareVersion)
                {
                    _emptyShare = field.EmptyShare(threshold, cumulus, lineA, lineB);
                    _emptyShareThreshold = threshold;
                    _emptyShareCumulus = cumulus;
                    _emptyShareLineA = lineA;
                    _emptyShareLineB = lineB;
                    _emptyShareVersion = field.Version;
                }

                share = _emptyShare;
            }

            // Half the share to switch off as to switch on: a cover hovering round it does not flicker
            // the state (and the log).
            // The lifecycle switches the skip off (2026-11-25): a layer's offset jumps inside a skip cell, where the cell's
            // bound no longer holds for every place in it. Its cost is measured later (the round's notes).
            bool on = !fragments && !forming
                && share >= (_emptySkyLogged == "on" ? EmptySkyMinShare * 0.5f : EmptySkyMinShare);
            int cells = field.Resolution / EmptySky.CellTexels;
            material.SetVector(IdEmptySky, new Vector4(on ? 1f : 0f, cells, EmptySky.CoarseCells, puffs ? threshold : 0f));
            if (on)
                material.SetTexture(IdEmptySkyTex, field.EmptySkyTexture);

            // Always on the log, once per state: it is the one thing in the march that decides what is
            // NOT looked at, so a hole in the sky after this would start here.
            string state = on ? "on" : fragments ? "fragments" : forming ? "forming" : "full";
            if (state != _emptySkyLogged)
            {
                _emptySkyLogged = state;
                Log.Msg(state == "on"
                    ? "empty-sky skip: on -- map " + cells + "x" + cells + " (cells of " + EmptySky.CellTexels + " and " +
                      EmptySky.CellTexels * EmptySky.CoarseCells + " weather texels), built in " + field.EmptySkyBuildMs.ToString("F1") +
                      " ms; " + (share * 100f).ToString("F0") + "% of the cells are empty now"
                    : state == "fragments"
                        ? "empty-sky skip: off while cloud fragments are on"
                        : state == "forming"
                            ? "empty-sky skip: off while the clouds form and fade"
                            : "empty-sky skip: off, almost no cell is empty at this cover");
            }
        }

        /// <summary>The share of the weather map's cells the cloud march can skip now, 0..1 (0 while it skips none).</summary>
        public static float EmptyShareNow
        {
            get { return _emptySkyLogged == "on" ? _emptyShare : 0f; }
        }

        /// <summary>
        /// The cloud style (CloudStyle). Classic -- or Cumulus, Mixed or Soft before their noise exists --
        /// writes 0 and nothing else: every use of the Cumulus uniforms sits behind that branch, every
        /// use of the puffs' behind _CloudStyle 2 and 3, of the type's behind 2. Mixed writes 2, the one
        /// value that reads the puffs, the heaps and the type. Auto writes 2 too, and 1 once it is Cumulus.
        /// </summary>
        private static void ApplyStyle(Material material, CloudDensityField field, float thickness, float breakupScale, float density)
        {
            // Mixed and Auto: the type map is baked off the main thread once per seed and map size.
            if (CloudStyle.MixedWanted || CloudStyle.VarietyWantsMap)
                CloudMixMap.Update(field, SkyPattern.FieldSeed);

            bool soft = CloudStyle.SoftDrawn;
            bool heaps = CloudStyle.HeapsDrawn;
            bool mixed = CloudStyle.TypeDrawn;
            string name = CloudStyle.Name(CloudStyle.Current);

            // Always on the log: it changes what is drawn. Once per state. Chosen but not there
            // yet is the few seconds its noise takes to make (CloudVolume), or a failure, said once.
            bool failed = CloudStyle.Failed || ((CloudStyle.IsMixed || CloudStyle.IsAuto) && CloudMixMap.Failed);
            string state = CloudStyle.AutoDrawn ? "auto" : soft ? "soft" : mixed ? "mixed" : heaps ? "cumulus" : !CloudStyle.UsesNoise ? "classic"
                         : CloudShaders.Lite && !CloudStyle.IsCumulus ? "classic (simpler clouds)" : failed ? "failed" : "waiting";
            if (state != _styleLogged)
            {
                _styleLogged = state;
                Log.Msg(state == "auto"
                    ? "cloud style: Auto -- " + CloudAuto.Describe()
                    : state == "soft"
                    ? "cloud style: Soft -- " + CloudSoft.Describe(CloudStyle.SoftLook, thickness)
                    : state == "mixed"
                    ? "cloud style: Mixed -- " + CloudMix.DescribeShape(thickness, field.Scale)
                    : state == "cumulus"
                        ? "cloud style: Cumulus -- " + CloudStyle.DescribeShape()
                        : state == "classic"
                            ? "cloud style: Classic (the layer as it has always been drawn)"
                            : state == "classic (simpler clouds)"
                            ? "cloud style: " + name + " chosen, drawn Classic: Simpler clouds has no puffs for Soft, Mixed or Auto (CloudShaders)"
                            : state == "failed"
                                ? "cloud style: " + name + " chosen but its noise or map failed: drawn Classic"
                                : "cloud style: " + name + " chosen; its noise or map is being made, drawn Classic until it is there");
            }

            // Auto's stretch of the road, always on the log: which one it is drawing now.
            if (CloudStyle.AutoDrawn)
            {
                string road = mixed ? "mixing" : "Cumulus";
                if (road != _autoLogged)
                {
                    _autoLogged = road;
                    Log.Msg("cloud style: Auto is " + road + " at " + (Coverage * 100f).ToString("F0") + "% cover, " + CloudAuto.DescribeAt(Coverage));
                }
            }

            material.SetFloat(IdCloudStyle, mixed ? 2f : soft ? 3f : heaps ? 1f : 0f);
            if (!soft && !mixed && !heaps)
                return;

            // The layer beside the heaps or the puffs: Classic's, its thickness following the map. `lod`
            // is the Cumulus noise's (at the heaps' repeat now, Cumulus size, or the puffs'); the layer's
            // detail is finer by the ratio of their texels.
            float noiseTile = CloudStyle.NoiseLodTile;
            float[] layerLine = CloudStyle.LayerLineCached;
            material.SetVector(IdLayerShape, new Vector4(Mathf.Max(50f, thickness), layerLine[0], layerLine[1], CloudStyle.LayerThinnest));
            material.SetFloat(IdLayerShapeMax, CloudStyle.LayerThickest);
            material.SetFloat(IdDetailLodShift, Mathf.Log(noiseTile / CloudDetail.Tile(breakupScale), 2f));
            material.SetTexture(IdCumulusTex, CloudStyle.Texture);
            material.SetTexture(IdWeatherScoreTex, field.ScoreTexture);

            // Both under the type.
            if (soft || mixed)
            {
                ApplySoft(material, field, density);
                if (mixed)
                    ApplyMix(material, field);
            }

            if (!heaps)
                return;

            // The heaps' own repeat (Cumulus size), whatever `lod` was worked out for.
            float heapTile = CloudStyle.NoiseTileNow;
            // The coverage curve (Rounded cumulus bases: its own; at 0 EVE's, the very numbers it always was).
            CloudStyle.Shape curve = CloudStyle.ShapeNow;
            float[] c0 = curve.Cubics[0];
            float[] c1 = curve.Cubics[1];

            // The heaps' coverage: a line in the map's normal scores (its own ranks, so every city
            // gets the same amount at the same slider), no more heaps above HeapCap. Cumulus amount
            // (1.5.0) scales the intensity they are cut at.
            float lineA, lineB;
            float designEdge = CloudStyle.HeapEdge(CloudStyle.HeapCoverage(Coverage));
            // The lifecycle moves the line with the blended scores (CloudDensityField.HeapEdgeEased); off, the design edge.
            float edge = field.HeapEdgeEased(designEdge);
            CloudStyle.LifeEdgeNow = CloudLifecycle.Active(CloudLifecycle.Row) ? edge : float.NaN;
            CloudStyle.Line(edge, out lineA, out lineB);
            // Rounded cumulus bases and Softer cumulus keep the sky's amount (0 with the rows off: the line as it was).
            // The empty-sky skip above keeps the untrimmed line: it can only find more cloud than there is, never less.
            lineA -= CloudStyle.LineTrimNow;

            // Cumulus size and height (1.5.0): the noise's repeat and the coverage curve's span.
            material.SetVector(IdCumulusShape, new Vector4(lineA, lineB, CloudStyle.CoverageMax, 1f / CloudStyle.SpanNow));

            // Density in the units the march multiplies by _Absorption: the default Density slider
            // is BaseExtinction per metre, and the slider scales it as it scales Classic's.
            material.SetVector(IdCumulusNoise, new Vector4(
                1f / heapTile, CloudStyle.ErosionDepth, 1f / (1f - CloudStyle.Hardness),
                CloudStyle.BaseExtinction / Absorption * density / Settings.Defaults.Density));

            // It drifts with the 3D noise (1.25x the weather): its own phase over its own repeat.
            material.SetVector(IdCumulusPhase, CloudWind.NoisePhase(heapTile, 1f));

            material.SetVector(IdCumulusCurve0, new Vector4(c0[0], c0[1], c0[2], c0[3]));
            material.SetVector(IdCumulusCurve1, new Vector4(c1[0], c1[1], c1[2], c1[3]));
            material.SetVector(IdCumulusCurveKeys, new Vector4(curve.Time[0], curve.Time[1], curve.Time[2], curve.End));

            // Rounded cumulus bases on the log when it goes on or off (a slider: not on every tick of a drag).
            int basesOn = curve.Bases > 0f ? 1 : 0;
            if (basesOn != _basesLogged)
            {
                _basesLogged = basesOn;
                Log.Msg("cumulus bases: " + CloudStyle.DescribeBases());
            }

            ApplySofterHeaps(material);
            ApplyVariety(material);
        }

        private static readonly int IdVarietyKind = Shader.PropertyToID("_VarietyKind");
        private static readonly int IdVarietyShape = Shader.PropertyToID("_VarietyShape");
        private static readonly int IdVarietyLine = Shader.PropertyToID("_VarietyLine");
        private static readonly int IdVarietyGrow = Shader.PropertyToID("_VarietyGrow");
        private static int _varietyLogged = -1;

        /// <summary>
        /// Cloud variety (Sky.CloudVariety, CloudStyle.Variety*): the pattern's plateaus, the stretch and the line's move for
        /// CumulusDensity's variety branch, which only the extras' variant has (VC_PLUS, on the cloud, air and shadow-map
        /// materials while CloudShaders.PlusOn). _VarietyShape.w is the row as drawn: 0 (the default, or the variant or the
        /// map not drawn) = the heaps as they always were, nothing else of it read. The pattern is the mix map's green: under
        /// plain Cumulus the map is bound here (Mixed and Auto bind it in ApplyMix).
        /// </summary>
        private static void ApplyVariety(Material material)
        {
            float row = CloudStyle.VarietyNow;
            if (row <= 0f)
            {
                material.SetVector(IdVarietyShape, Vector4.zero);
                material.SetVector(IdVarietyLine, Vector4.zero);
            }
            else
            {
                float tower = CloudStyle.VarietyTowerStretch;
                material.SetTexture(IdMixMap, CloudMixMap.Map);
                material.SetVector(IdVarietyKind, new Vector4(CloudVariety.CalmTo, 1f / (CloudVariety.MiddleFrom - CloudVariety.CalmTo),
                    CloudVariety.MiddleTo, 1f / (CloudVariety.TowerFrom - CloudVariety.MiddleTo)));
                material.SetVector(IdVarietyShape, new Vector4(row * (1f - CloudVariety.CalmStretch), row * (tower - 1f),
                    CloudStyle.ShapeNow.Time[1] * Mathf.Clamp01(CloudVariety.BaseHold), row));
                material.SetVector(IdVarietyLine, new Vector4(row * CloudVariety.CalmLine, row * CloudVariety.TowerLine,
                    CloudVariety.MostLineMove(row), row * CloudVariety.LineTrim));
                material.SetVector(IdVarietyGrow, new Vector4(CloudVariety.GrowFrom, 1f / (CloudVariety.GrowTo - CloudVariety.GrowFrom), 0f, 0f));
            }

            // On the log when it goes on or off (a slider: not on every tick of a drag).
            int on = row > 0f ? 1 : 0;
            if (on != _varietyLogged)
            {
                _varietyLogged = on;
                Log.Msg("cloud variety: " + CloudStyle.DescribeVariety());
            }
        }

        private static readonly int IdHeapSoft = Shader.PropertyToID("_HeapSoft");
        private static readonly int IdHeapFray = Shader.PropertyToID("_HeapFray");
        private static readonly int IdHeapFringe = Shader.PropertyToID("_HeapFringe");
        private static readonly int IdHeapWarp = Shader.PropertyToID("_HeapWarp");
        private static readonly int IdHeapThinHold = Shader.PropertyToID("_HeapThinHold");
        private static int _softLogged = -1;

        /// <summary>
        /// Softer cumulus (CloudStyle.Softness*): the heaps' soft edge, push, fray and fringe for CumulusDensity's branch,
        /// which only the extras' variant has (VC_PLUS, on the cloud, air and shadow-map materials while
        /// CloudShaders.PlusOn). _HeapSoft.x is the row as drawn: 0 (the default, or the variant not drawn) = the heaps
        /// as they always were, and nothing else of it is read.
        /// </summary>
        private static void ApplySofterHeaps(Material material)
        {
            float soft = CloudStyle.SoftnessNow;
            if (soft <= 0f)
            {
                material.SetVector(IdHeapSoft, Vector4.zero);
            }
            else
            {
                float multiple = Mathf.Max(1f, Mathf.Round(CloudStyle.SoftFrayMultiple));
                material.SetVector(IdHeapSoft, new Vector4(soft, CloudStyle.SoftHardnessAt(soft), CloudStyle.SoftStartAt(soft), CloudStyle.SoftWarp * soft));
                material.SetVector(IdHeapFray, new Vector4(CloudStyle.SoftFray * soft, multiple, Mathf.Log(multiple, 2f),
                    1f / Mathf.Max(CloudStyle.SoftFrayHeight * CloudStyle.TallestNow, 1f)));
                material.SetVector(IdHeapFringe, new Vector4(CloudStyle.SoftFringe * soft, 1f / Mathf.Max(CloudStyle.SoftFringeReach, 1e-4f),
                    CloudSoft.NoiseMiddle, CloudSoft.NoiseContrast));
                material.SetVector(IdHeapWarp, new Vector4(CloudSoft.WarpMiddleR, CloudSoft.WarpMiddleG, 1f / Mathf.Max(CloudStyle.SoftSkinFade, 1e-4f), CloudStyle.SoftFrayBias));
                material.SetFloat(IdHeapThinHold, CloudStyle.SoftThinHold);
            }

            // On the log when it goes on or off (a slider: not on every tick of a drag).
            int on = soft > 0f ? 1 : 0;
            if (on != _softLogged)
            {
                _softLogged = on;
                Log.Msg("softer cumulus: " + CloudStyle.DescribeSoftness());
            }
        }

        private static readonly int IdClassicShape = Shader.PropertyToID("_ClassicShape");
        private static readonly int IdClassicCover = Shader.PropertyToID("_ClassicCover");
        private static readonly int IdHorizonHaze = Shader.PropertyToID("_HorizonHaze");
        private static readonly int IdLateFade = Shader.PropertyToID("_LateFade");

        /// <summary>
        /// The Classic style's own program (1.7.0, VC_CLASSIC, on every quality): its cloud shape (Sky.ClassicShape.Body)
        /// with the other styles' code left out. On every material that marches the clouds, so the shadows and the column
        /// map follow (invariant 1).
        /// </summary>
        private static void ApplyClassic(Material material)
        {
            bool classic = CloudShaders.ClassicOn;
            if (classic != material.IsKeywordEnabled(CloudShaders.ClassicKeyword))
            {
                if (classic)
                    material.EnableKeyword(CloudShaders.ClassicKeyword);
                else
                    material.DisableKeyword(CloudShaders.ClassicKeyword);
            }

            if (classic)
                material.SetFloat(IdClassicCover, Coverage);
        }

        /// <summary>The horizon haze (Sky.HorizonHaze), every style; <paramref name="curvedShare"/>: how far Curved clouds are in.</summary>
        private static void ApplyHorizonHaze(Material material, float curvedShare)
        {
            float cover = Coverage;
            material.SetVector(IdHorizonHaze, new Vector4(HorizonHaze.Strength(cover, curvedShare), HorizonHaze.Deck(cover), HorizonHaze.Gone(cover),
                HorizonHaze.Air(cover, CloudBrightness(), CloudStyle.CloudLightScale, AboveDeck) * HorizonHaze.NightAir(TimeOfDay.Night, Aloft, NightAirLeft)));
        }

        /// <summary>How far the camera is out of the deck's shade, 0..1 (HorizonHaze.AboveDeck): CloudVolume, every frame.</summary>
        public static float AboveDeck;

        /// <summary>How much of the view is that from the clouds' height and over them, 0..1 (HorizonHaze.Aloft): CloudVolume, every frame.</summary>
        public static float Aloft;

        /// <summary>HorizonHaze.NightAir's share at full night.</summary>
        public static float NightAirLeft = 0.2f;

        /// <summary>How much of the way to the Clear sky brightness the clouds go over a deck (1 = all: their own shade washes out).</summary>
        public static float AboveDeckLight = 0.65f;

        /// <summary>
        /// Cloud brightness as the clouds are lit with it: the row's (Settings.EffectiveBrightness), and coming up through the
        /// clouds and over them its Clear sky value, where that is the brighter one (1.7.0). Overcast is how a deck looks from
        /// under it; from over it the same clouds stood in the sun at a third of their light, darker than the air behind them.
        /// </summary>
        public static float CloudBrightness()
        {
            float brightness = Settings.EffectiveBrightness();
            if (AboveDeck <= 0f)
                return brightness;
            float clear = Settings.Now(Settings.CloudLight, Settings.CloudLightSunset, Settings.CloudLightNight, Settings.Defaults.Light);
            return clear > brightness ? brightness + (clear - brightness) * AboveDeck * AboveDeckLight : brightness;
        }

        private static readonly int IdClassicRim = Shader.PropertyToID("_ClassicRim");
        private static int _classicLogged = -1;

        /// <summary>
        /// The Classic layer's natural shape (Sky.ClassicShape) for LayerDensity's branch, which only the extras'
        /// variant has (VC_PLUS). x = its share as drawn (0: the layer's slab as it always was, nothing else of it read),
        /// y = 1 / the span over which a cloud reaches its full height (in the map's units), z = the gain, w = the widest level.
        /// Every material that marches the clouds (cloud, air, shadow map) gets it here, so the shadows follow (invariant 1).
        /// </summary>
        private static void ApplyClassicShape(Material material)
        {
            float row = CloudStyle.ClassicShapeNow;
            material.SetVector(IdClassicShape, row > 0f
                ? new Vector4(row, 1f / (CloudDensityField.EdgeSoftness * ClassicShape.Span), ClassicShape.Gain, ClassicShape.Middle)
                : Vector4.zero);
            // The soft rim, gone as the sky closes into a deck (ClassicShape.RimAt).
            material.SetFloat(IdClassicRim, row > 0f ? ClassicShape.RimAt(row, Coverage) : 0f);

            // On the log when it goes on or off (with the extras' variant).
            int on = row > 0f ? 1 : 0;
            if (on != _classicLogged)
            {
                _classicLogged = on;
                Log.Msg("natural classic clouds: " + CloudStyle.DescribeClassicShape());
            }
        }

        /// <summary>
        /// The type (CloudMix, Mixed and Auto): its map (CloudMixMap), the layer's three thresholds (in a
        /// stretch of sky the type tips towards layer, between, towards puffs) with the type's strength, and
        /// the heaps' stretches: where they start on the pattern, the line where there are none, the light
        /// they are lifted by. The puffs' three are ApplySoft's. Only while it is drawn: the shader reads
        /// none of it otherwise.
        /// </summary>
        private static void ApplyMix(Material material, CloudDensityField field)
        {
            float cover = Coverage;
            material.SetTexture(IdMixMap, CloudMixMap.Map);

            // The layer: Classic's own table (the gamma-decoded reading it was tuned on), so at 100%
            // all three are Classic's 100% (times the "Classic layer" share). x/z = a layer area / a
            // puff area; w = the type's strength.
            material.SetVector(IdMixThreshold, new Vector4(
                field.GetThreshold(TypedLayerCoverage(0)),
                field.GetThreshold(TypedLayerCoverage(1)),
                field.GetThreshold(TypedLayerCoverage(2)),
                CloudStyle.TypeStrengthNow));

            float noneA, noneB;
            CloudStyle.Line(field.HeapEdgeEased(CloudMix.NoHeapEdge), out noneA, out noneB);
            noneA -= CloudStyle.LineTrimNow;
            material.SetVector(IdMixHeaps, new Vector4(noneA, CloudMix.LeanStart(CloudStyle.HeapSkyNow), 1f / CloudMix.LeanWidth, CloudStyle.HeapLightBoost));

            // The mix on the detailed log when it moves by a percent of intensity or more.
            int percent = Mathf.RoundToInt(cover * 100f);
            if (Log.Detailed && percent != _mixLogged)
            {
                _mixLogged = percent;
                Log.Detail((CloudStyle.AutoDrawn ? "auto style at " + percent + "%: " + CloudAuto.DescribeAt(cover) : "mixed style at " + percent + "%: " + CloudMix.DescribeMix(cover)) +
                           ", heaps' light x" + (1f + CloudStyle.HeapLightBoost).ToString("F2"));
            }
        }

        private static int _mixLogged = -1;

        private static readonly int IdSoftThreshold = Shader.PropertyToID("_SoftThreshold");
        private static readonly int IdSoftShape = Shader.PropertyToID("_SoftShape");
        private static readonly int IdSoftNoise = Shader.PropertyToID("_SoftNoise");
        private static readonly int IdSoftCarve = Shader.PropertyToID("_SoftCarve");
        private static readonly int IdSoftWisp = Shader.PropertyToID("_SoftWisp");
        private static readonly int IdSoftFringe = Shader.PropertyToID("_SoftFringe");
        private static readonly int IdSoftWarpMiddle = Shader.PropertyToID("_SoftWarpMiddle");
        private static readonly int IdSoftPhase = Shader.PropertyToID("_SoftPhase");

        /// <summary>
        /// The puffs (CloudSoft), under Soft and Mixed: their look as uniforms for SoftDensity
        /// (CloudCommon.cginc), which cuts the map at _SoftThreshold (PuffCoverage: Soft's one, or Mixed's
        /// three for its type), carves with the Cumulus noise at its own repeat and phase (the fine read
        /// at a whole multiple of them, so it shares the phase) and pushes both lookups about by the 64^3
        /// noise at the Classic layer's lookup (_NoiseTile, _NoisePhase). Only while they are drawn: the
        /// shader reads none of it otherwise.
        /// </summary>
        private static void ApplySoft(Material material, CloudDensityField field, float density)
        {
            CloudSoft.Look look = CloudStyle.SoftLook;
            float tallest = CloudStyle.SoftTallestNow;
            float multiple = Mathf.Max(1f, Mathf.Round(look.WispMultiple));

            float middle = field.GetThreshold(PuffCoverage(1));
            bool mixed = CloudStyle.TypeDrawn;
            material.SetVector(IdSoftThreshold, new Vector4(mixed ? field.GetThreshold(PuffCoverage(0)) : middle, middle,
                mixed ? field.GetThreshold(PuffCoverage(2)) : middle, 0f));

            // The density at full in the units the march multiplies by _Absorption: the default Density
            // slider is look.Extinction per metre, and the slider scales it as it scales the others.
            material.SetVector(IdSoftShape, new Vector4(1f / look.Span, tallest, look.Middle,
                look.Extinction / Absorption * density / Settings.Defaults.Density));
            material.SetVector(IdSoftNoise, new Vector4(1f / look.NoiseTile, look.NoiseMiddle, look.NoiseContrast, look.Erosion));
            material.SetVector(IdSoftCarve, new Vector4(1f / look.Softness, look.Fill, 1f / look.FillSpan, 0f));
            material.SetVector(IdSoftWisp, new Vector4(look.Wisp, multiple, Mathf.Log(multiple, 2f),
                1f / Mathf.Max(look.WispHeight * tallest, 1f)));
            material.SetVector(IdSoftFringe, new Vector4(look.Fringe, 1f / look.FringeReach, Mathf.Clamp01(look.EdgeFade), look.Warp));
            material.SetVector(IdSoftWarpMiddle, new Vector4(look.WarpMiddleR, look.WarpMiddleG, 0f, 0f));

            // It drifts with the 3D noise (1.25x the weather), as Cumulus's heaps: its own phase over its own repeat.
            material.SetVector(IdSoftPhase, CloudWind.NoisePhase(look.NoiseTile, 1f));
        }

        /// <summary>
        /// Cloud detail (CloudDetail), on the layer in both styles. Off -- or no texture yet -- the
        /// amount is written as 0 and nothing else is looked at: every use of it sits behind that
        /// uniform branch.
        /// </summary>
        private static void ApplyDetail(Material material, float breakupScale)
        {
            Texture3D texture = CloudDetail.Texture;
            float amount = texture != null ? CloudDetail.Amount : 0f;

            // Always on the log: it changes what is drawn. Once per state, not per material and
            // not per tick of the slider. (Before the city's texture exists -- the rain can ask
            // first -- there is nothing to say yet; a texture that FAILED is said once.)
            string state = amount > 0f ? "on" : !CloudDetail.On ? "off" : CloudDetail.Failed ? "failed" : null;
            if (state != null && state != _detailLogged)
            {
                _detailLogged = state;
                Log.Msg(state == "on"
                    ? "cloud detail: ON, " + CloudDetail.Describe() + " -- billows every " +
                      CloudDetail.Tile(breakupScale).ToString("F0") + " m, erosion " +
                      (CloudDetail.ErosionPerBreakup * BreakupValue * amount).ToString("F2") + ", edges " +
                      (CloudDetail.Hardness * amount * 100f).ToString("F0") + "% hard"
                    : state == "off"
                        ? "cloud detail: off (the soft look from before)"
                        : "cloud detail: set to " + CloudDetail.Describe() + " but its texture failed: drawn without it");
            }

            material.SetFloat(IdDetailAmount, amount);
            if (amount <= 0f)
                return;

            float tile = CloudDetail.Tile(breakupScale);
            CloudFragments.Style style = CloudFragments.Current;

            material.SetTexture(IdDetailTex, texture);
            material.SetVector(IdDetailParams, new Vector4(
                CloudDetail.ErosionPerBreakup * BreakupValue * amount,
                1f - CloudDetail.Hardness * amount,
                CloudDetail.DensityGradient * amount,
                CloudDetail.TopErosion));

            // A fragment style with its own break-up gets it in the detail's units too.
            material.SetVector(IdDetailLookup, new Vector4(
                1f / tile,
                CloudDetail.Warp,
                style.Erosion >= 0f ? style.Erosion * CloudDetail.ErosionPerBreakup * amount : -1f,
                CloudDetail.TextureIsAlpha ? 1f : 0f));

            // It drifts with the 3D noise (1.25x the weather): its own phase over its own repeat.
            material.SetVector(IdDetailTexPhase, CloudWind.NoisePhase(tile, 1f));
        }

        private static float BreakupValue
        {
            get { return Settings.CloudBreakup != null ? Mathf.Clamp01(Settings.CloudBreakup.value) : Settings.Defaults.Breakup; }
        }

        /// <summary>
        /// Metres per texel of the noise the style in use carves with: cloud detail's texture for
        /// Classic, the Cumulus noise (at its repeat now: Cumulus size) for Cumulus, the Cumulus noise at
        /// the puffs' own repeat for Soft and Mixed (their fine read is log2 of the multiple finer).
        /// </summary>
        public static float NoiseTexel
        {
            get
            {
                if (CloudStyle.PuffsDrawn || CloudStyle.HeapsDrawn)
                    return CloudStyle.NoiseLodTile / CumulusNoise3D.Size;

                float scale =Settings.CloudBreakupScale != null ? Settings.CloudBreakupScale.value : Settings.Defaults.BreakupScale;
                return CloudDetail.Tile(scale) / CloudDetail3D.Size;
            }
        }

        /// <summary>
        /// The style's noise mip level for something that covers <paramref name="metres"/>: a
        /// pixel far away, or a texel of the shadow map. 0 while it is finer than a texel.
        /// </summary>
        public static float DetailLod(float metres)
        {
            // Under Cumulus unclamped: the layer's detail, finer than the Cumulus noise, clamps its
            // own level in the shader (SampleDensityLod). Under Soft and Mixed too: their fine read fades out above 0.
            float lod = Mathf.Log(Mathf.Max(metres, 1e-3f) / NoiseTexel, 2f);
            return CloudStyle.LobesLight ? lod : Mathf.Max(0f, lod);
        }

        /// <summary>
        /// The share of the sky cloud fragments cover now, 0 = none: the slider's (CloudFragments.Share),
        /// under Soft times its layer's share -- they shape the layer, which Soft draws only at high
        /// intensity, so below it Soft's sky stays as it is with fragments on.
        /// </summary>
        public static float FragmentShare
        {
            get
            {
                if (CloudStyle.AutoDrawn)
                    return CloudFragments.Share * CloudAuto.FragmentFactor(CloudStyle.SoftLook, Coverage, CloudStyle.LayerAmount);
                return CloudStyle.SoftDrawn
                    ? CloudFragments.Share * CloudSoft.LayerShare(CloudStyle.SoftLook, Coverage) * CloudStyle.LayerAmount
                    : CloudFragments.Share;
            }
        }

        /// <summary>
        /// Cloud fragments (CloudFragments), round the layer's clouds in every style. Off, the
        /// amount is written as 0 and nothing else is looked at: every use of them sits behind that
        /// uniform branch.
        /// </summary>
        private static void ApplyFragments(Material material, CloudDensityField field, float weatherTile, float thickness)
        {
            float share = FragmentShare;
            bool on = share > 0f;
            CloudFragments.Style style = CloudFragments.Current;
            bool waiting = !on && CloudFragments.On;
            string logged = on ? style.Name : waiting ? "waiting" : null;
            if (logged != _fragmentsLogged)
            {
                // Always on the log: it changes what is drawn. Once per switch or style, not per
                // material and not per tick of the amount slider.
                _fragmentsLogged = logged;
                Log.Msg("cloud fragments: " + (on ? "ON, " : "") + CloudFragments.Describe() +
                        (waiting ? " -- none drawn until Soft's Classic layer comes in" : ""));
            }

            if (!on)
            {
                material.SetFloat(IdFragAmount, 0f);
                return;
            }

            double a = CloudFragments.Angle * System.Math.PI / 180.0;
            double b = CloudFragments.AreaAngle * System.Math.PI / 180.0;
            Vector2 phase = CloudWind.TurnedPhase(weatherTile, CloudFragments.Multiple, CloudFragments.Angle);
            Vector2 areaPhase = CloudWind.TurnedPhase(weatherTile, CloudFragments.AreaMultiple, CloudFragments.AreaAngle);

            // Shares of the sky, solved against what the GPU reads. Fragments are only let into
            // AreaShare of the sky, so their own share is raised to match: the total is about
            // what the slider says. A style let in everywhere gets an area threshold no weather
            // value is under.
            float softness = CloudDensityField.EdgeSoftness;
            bool everywhere = style.AreaShare >= 1f;
            material.SetFloat(IdFragAmount, share);
            material.SetFloat(IdFragThreshold, field.GetThresholdAsDrawn(Mathf.Min(1f, share / style.AreaShare), softness));

            // The fixed shifts are folded into the phases (the shader reads ... - phase).
            material.SetVector(IdFragPhase, new Vector4(
                Wrap(phase.x - CloudFragments.Offset.x), Wrap(phase.y - CloudFragments.Offset.y),
                Wrap(areaPhase.x - CloudFragments.AreaOffset.x), Wrap(areaPhase.y - CloudFragments.AreaOffset.y)));
            material.SetVector(IdFragParams, new Vector4(CloudFragments.Multiple, (float)System.Math.Cos(a), (float)System.Math.Sin(a),
                Mathf.Min(style.Thickness, Mathf.Max(50f, thickness))));
            material.SetVector(IdFragArea, new Vector4(CloudFragments.AreaMultiple, (float)System.Math.Cos(b), (float)System.Math.Sin(b),
                everywhere ? -1f : field.GetThresholdAsDrawn(style.AreaShare, softness)));
            // w: the fragments' own break-up strength, or -1 for the clouds' own.
            material.SetVector(IdFragEdge, new Vector4(style.EdgeBoost, CloudFragments.EdgeReach, style.Density, style.Erosion));
        }

        private static float Wrap(float phase)
        {
            return phase - Mathf.Floor(phase);
        }

        // Starts "off" (null), so a session that starts with fragments says so once.
        private static string _fragmentsLogged;

        // The same for the detail: its first state is always logged.
        private static string _detailLogged;

        // And the style's.
        private static string _styleLogged;
        private static string _autoLogged;

        // Rounded cumulus bases: its first state while heaps are drawn is always logged, then each on / off.
        private static int _basesLogged = -1;
    }
}
