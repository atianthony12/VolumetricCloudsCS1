using System;
using System.Collections.Generic;
using System.Diagnostics;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;
using VolumetricClouds.Sky;

namespace VolumetricClouds.Bench
{
    /// <summary>
    /// The in-game performance bench: Ctrl+Shift+F9 the full plan, Ctrl+Shift+F10 the quick one, either again stops it.
    /// Driven by one call a frame from ModController.Update (<see cref="Tick"/>).
    /// </summary>
    /// <remarks>
    /// A frame's time is the time between two of those calls. While a case is measured the tick only stores that number and
    /// looks whether the run must stop: no text, no search, no allocation, so the numbers are not the bench's own.
    /// Everything that is not cheap (the next case's settings, sorting, the label) happens between two cases.
    /// </remarks>
    internal static class BenchRun
    {
        private enum Step
        {
            Settle,
            Measure,
        }

        /// <summary>Marches of Smoother clouds before its history is taken as there.</summary>
        private const int HistoryMarches = 12;

        /// <summary>Frames without a read falling back on the plain cover before the forming clouds' tables are taken as there.</summary>
        private const int QuietFrames = 5;

        /// <summary>Cases in a row that ran out of time on one thing before it is no longer waited for.</summary>
        private const int GiveUpAfter = 2;

        private static readonly double[] _times = new double[60000];

        private static string _planName;
        private static List<BenchCase> _plan;
        private static List<BenchRecord> _records;
        private static BenchHeader _header;
        private static int _index;
        private static Step _step;
        private static BenchCase _case;
        private static BenchState _weather;
        private static Stopwatch _clock;
        private static double _stepStart;

        // The case being measured.
        private static int _frames;
        private static long _last;
        private static int _gen0, _columnReads, _shadowDraws, _renders;
        private static double _columnMs, _settleTook;
        private static DateTime _measureStart;

        // Its settling.
        private static string _unmet;
        private static int _marchesAtApply, _shadowsAtApply, _quietFrames;
        private static long _fallbacks;
        private static readonly HashSet<string> _givenUp = new HashSet<string>();
        private static string _lastTimeout;
        private static int _timeoutsInRow;

        // What must not change over a run.
        private static Camera _camera;
        private static Vector3 _eye, _forward;
        private static float _fov;
        private static int _screenWidth, _screenHeight, _speed, _revision;
        private static bool _paused;
        private static int _frameHash, _frameRenders, _hash, _hashBad, _width, _height;
        private static Camera.CameraCallback _onPreCull;

        // Handed back at the end.
        private static bool _hiddenByKey;
        private static float _lightOffDelay;

        private static UILabel _label;
        private static float _labelUntil;
        private static int _snapFrames;
        private static bool _stopping;

        // ---- every frame -----------------------------------------------------------------------------------------------

        public static void Tick(bool panelOpen)
        {
            long now = Stopwatch.GetTimestamp();
            if (!BenchCuts.Running)
            {
                Idle(panelOpen);
                return;
            }

            try
            {
                string why = WhyStop(panelOpen);
                if (why != null)
                    Stop(why, false);
                else if (_step == Step.Measure)
                    Measure(now);
                else
                    Settle();
            }
            catch (Exception e)
            {
                Log.Error("bench: it failed; everything is put back", e);
                Stop("an error", false);
            }
        }

        private static void Idle(bool panelOpen)
        {
            // The eased values (cover, wind, fog) reach the player's own at once after a run, then ease as ever.
            if (_snapFrames > 0 && --_snapFrames == 0)
                BenchCuts.Snap = false;

            if (_label != null && Time.realtimeSinceStartup >= _labelUntil)
                DropLabel();

            bool full = Pressed(KeyCode.F9);
            if (!full && !Pressed(KeyCode.F10))
                return;
            if (UIView.HasModalInput() || UIView.HasInputFocus())
                return;

            if (panelOpen)
            {
                Say("Bench: close the Volumetric Weather panel first", 5f);
                return;
            }

            try
            {
                Start(full);
            }
            catch (Exception e)
            {
                Log.Error("bench: it could not start; everything is put back", e);
                Stop("an error at the start", false);
            }
        }

        private static bool Pressed(KeyCode key)
        {
            return Input.GetKeyDown(key) &&
                   (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
                   (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }

        // ---- the start -------------------------------------------------------------------------------------------------

        private static void Start(bool full)
        {
            if (BenchCuts.HoldsSettings)
            {
                Say("Bench: the last run could not put the settings back; restart the game first (see the log)", 8f);
                Log.Warn("bench: not started: the last run could not put every setting back, and the settings stay unwritten until the game restarts");
                return;
            }

            _camera = GameCamera.Get();
            if (_camera == null || SettingsXml.ReadOnly || !CloudVolume.IsActive && Settings.WeatherShown)
            {
                Say("Bench: the mod is not up yet, try again in a moment", 5f);
                return;
            }

            _planName = full ? "FULL" : "QUICK";
            _plan = full ? BenchPlan.Full() : BenchPlan.Quick();
            _records = new List<BenchRecord>(_plan.Count);
            _givenUp.Clear();
            _lastTimeout = null;
            _timeoutsInRow = 0;

            Transform t = _camera.transform;
            _eye = t.position;
            _forward = t.forward;
            _fov = _camera.fieldOfView;
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            _paused = Paused;
            _speed = Speed;
            _hash = _hashBad = _frameHash = _frameRenders = 0;
            _width = _camera.pixelWidth;
            _height = _camera.pixelHeight;

            // Read before anything is touched: the game's own weather, the player's settings.
            _header = BenchHeader.Read(_planName, _plan, _camera, _paused, _speed);

            _hiddenByKey = Settings.HiddenByKey;
            _lightOffDelay = CloudShaders.LightOffDelay;
            BenchSky.Hold();

            // From here nothing is saved, and Stop puts everything back.
            _snapFrames = 0;
            BenchCuts.HoldsSettings = true;
            BenchCuts.Running = true;
            Log.Msg("bench: " + _planName + " plan started -- " + _plan.Count + " cases, about " + Minutes(BenchPlan.EstimateSeconds(_plan)) +
                    "; the settings are not saved while it runs; Ctrl+Shift+F9 stops it");

            BenchSettings.Take();
            Settings.HiddenByKey = false;
            // The glow in the clouds lets go of the heavier shader at once, not after 5 s: the next case is not drawn with it.
            CloudShaders.LightOffDelay = 0f;

            Perf.Calibrate();
            _onPreCull = OnPreCull;
            Camera.onPreCull += _onPreCull;
            _clock = Stopwatch.StartNew();
            _index = -1;
            NextCase();
        }

        private static string Minutes(double seconds)
        {
            int whole = (int)Math.Round(seconds);
            return whole / 60 + " min " + whole % 60 + " s";
        }

        // ---- a case ----------------------------------------------------------------------------------------------------

        private static void NextCase()
        {
            while (true)
            {
                _index++;
                if (_index >= _plan.Count)
                {
                    Stop(null, false);
                    return;
                }

                _case = _plan[_index];
                string skip = WhySkip(_case);
                if (skip == null)
                    break;
                _records.Add(new BenchRecord { Case = _case, Skipped = skip });
            }

            _weather = BenchPlan.WeatherOf(_case.Weather);
            BenchCuts.ClearCuts();
            BenchSettings.Apply(_case, _weather);
            bool allOff = _case.Cut == "AllOff";
            BenchCuts.Hide = allOff || _case.Cut == "Hidden";
            BenchCuts.NoSky = _case.Cut == "NoSky";
            BenchCuts.NoAir = _case.Cut == "NoAir";
            BenchCuts.NoShadows = _case.Cut == "NoShadows";
            BenchCuts.NoWet = _case.Cut == "NoWet";
            BenchCuts.NoDrops = _case.Cut == "NoDrops";
            if (allOff)
                Settings.HaloEnabled.value = false;

            if (_weather.Fed)
                BenchWeather.Feed(_weather.Rain, _weather.Wetness, _weather.Fog, _weather.Cloud);
            else
                BenchWeather.Stop();
            BenchSky.Rewind(_weather.Fed);

            BenchCuts.ClearDrawn();
            BenchCuts.Snap = true;
            _marchesAtApply = BenchCuts.TemporalMarches;
            _shadowsAtApply = ShadowDraws;
            _fallbacks = CloudDensityField.LifeFallbacks;
            _quietFrames = 0;
            _revision = Setting.Revision;

            // The words last, so a slow font never falls in a measurement.
            Label("Bench " + (_index + 1) + "/" + _plan.Count + ": " + _case.Name + " -- Ctrl+Shift+F9 cancels");
            _step = Step.Settle;
            _stepStart = Now;
        }

        private static double Now
        {
            get { return _clock.Elapsed.TotalSeconds; }
        }

        private static void Settle()
        {
            _unmet = Unmet();
            double waited = Now - _stepStart;
            if (waited < BenchPlan.SettleSeconds || (_unmet != null && waited < BenchPlan.SettleTimeout))
                return;

            if (_unmet != null)
                TimedOut(_unmet);
            else
                _timeoutsInRow = 0;

            // Measuring: from now nothing here but the numbers.
            BenchCuts.Snap = false;
            _settleTook = waited;
            _step = Step.Measure;
            _measureStart = DateTime.Now;
            _frames = 0;
            _renders = 0;
            _columnReads = BenchCuts.ColumnReads;
            _columnMs = BenchCuts.ColumnMs;
            _shadowDraws = ShadowDraws;
            _gen0 = GC.CollectionCount(0);
            Perf.Clear();
            Perf.On = true;
            _stepStart = Now;
            _last = Stopwatch.GetTimestamp();
        }

        private static void TimedOut(string what)
        {
            _timeoutsInRow = what == _lastTimeout ? _timeoutsInRow + 1 : 1;
            _lastTimeout = what;
            Log.Warn("bench: '" + _case.Name + "' is measured though " + what + " was not ready after " + BenchPlan.SettleTimeout + " s");
            if (_timeoutsInRow < GiveUpAfter)
                return;

            _givenUp.Add(what);
            Log.Warn("bench: " + what + " was not ready in " + GiveUpAfter + " cases in a row; it is NOT WAITED FOR any more in this run " +
                     "(the cases that need it still say settled=no)");
        }

        private static void Measure(long now)
        {
            if (_frames < _times.Length)
                _times[_frames++] = (now - _last) * 1000.0 / Stopwatch.Frequency;
            _last = now;

            double took = Now - _stepStart;
            bool done = _case.Long ? took >= BenchPlan.LongSeconds
                                   : took >= BenchPlan.MeasureMost || (took >= BenchPlan.MeasureSeconds && _frames >= BenchPlan.MeasureFrames);
            if (!done && _frames < _times.Length)
                return;

            Perf.On = false;
            _records.Add(Read(took));
            NextCase();
        }

        private static BenchRecord Read(double took)
        {
            var r = new BenchRecord
            {
                Case = _case,
                Start = _measureStart,
                End = DateTime.Now,
                Middle = _stepStart + took * 0.5,
                SettleSeconds = _settleTook,
                // Given up on counts as not settled too: the case still lacks it.
                Settled = _unmet == null && _ignored == null,
                WaitedFor = _unmet ?? _ignored ?? "",
                Frames = _frames,
                Gen0 = GC.CollectionCount(0) - _gen0,
                ColumnReads = BenchCuts.ColumnReads - _columnReads,
                ColumnMs = BenchCuts.ColumnMs - _columnMs,
                ShadowDraws = ShadowDraws - _shadowDraws,
                CameraWidth = _width,
                CameraHeight = _height,
                SunElevation = SunElevation,
                Hour = Hour,
                Cover = CloudWeather.Coverage,
                RainbowShown = Settings.WeatherShown ? Rainbow.ArchShown : 0f,
                Air = BenchCuts.AirDrew && !BenchCuts.NoAir && Settings.WeatherShown,
                Wet = WetGround.Drawn > 0f,
                Drops = BenchCuts.DropsDrew,
                Spray = BenchCuts.SprayDrew,
                Trees = TreeShaders.Active,
                Temporal = BenchCuts.TemporalMarches - _marchesAtApply > HistoryMarches,
                Extras = CloudShaders.PlusOn,
            };

            double sum = 0.0;
            for (int i = 0; i < _frames; i++)
            {
                sum += _times[i];
                if (_times[i] > 50.0)
                    r.Over50++;
            }

            Array.Sort(_times, 0, _frames);
            double frames = Math.Max(1, _frames);
            r.Seconds = sum / 1000.0;
            r.Mean = sum / frames;
            r.P50 = BenchPlan.Median(_times, _frames);
            r.P95 = BenchPlan.Percentile(_times, _frames, 95);
            r.P99 = BenchPlan.Percentile(_times, _frames, 99);
            r.Max = _frames > 0 ? _times[_frames - 1] : 0.0;
            r.RendersPerFrame = _renders / frames;

            r.ModMs = Perf.TotalMs / frames;
            for (int i = 0; i < Perf.Sections; i++)
            {
                r.SectionMs[i] = Perf.SectionMs(i) / frames;
                r.SectionCalls[i] = Perf.Calls(i) / frames;
            }

            r.GameMs = Perf.GameMs / frames;
            r.GameCalls = Perf.GameCalls / frames;
            return r;
        }

        // ---- ready? ----------------------------------------------------------------------------------------------------

        private static string _ignored;

        /// <summary>True: this is not there and is still waited for.</summary>
        private static bool Wait(string what)
        {
            if (!_givenUp.Contains(what))
                return true;
            _ignored = what;
            return false;
        }

        /// <summary>The first thing the case still waits for, or null: everything it draws is there.</summary>
        private static string Unmet()
        {
            _ignored = null;
            bool shown = Settings.WeatherShown;

            if (SkyPattern.Working && Wait("the cloud pattern"))
                return "the cloud pattern";
            if (CloudVolume.IsActive != shown && Wait("the clouds' pass"))
                return "the clouds' pass";
            if (Mathf.Abs(CloudWeather.Coverage - CloudWeather.Target()) > 0.002f && Wait("the cloud cover"))
                return "the cloud cover";
            if (!shown)
                return null;

            if (CloudStyle.UsesNoise && !CloudStyle.Failed && CloudStyle.Texture == null && Wait("the cumulus noise"))
                return "the cumulus noise";
            if ((CloudStyle.MixedWanted || CloudStyle.VarietyWantsMap) && !CloudMixMap.Ready && Wait("the style map"))
                return "the style map";

            long fallbacks = CloudDensityField.LifeFallbacks;
            _quietFrames = fallbacks == _fallbacks ? _quietFrames + 1 : 0;
            _fallbacks = fallbacks;
            if (CloudShaders.PlusOn && _quietFrames < QuietFrames && Wait("the forming clouds' tables"))
                return "the forming clouds' tables";

            if (Settings.ShadowsCast && CloudShadowMap.Current != null && ShadowDraws <= _shadowsAtApply && Wait("the shadow map"))
                return "the shadow map";
            if (Settings.CloudTemporal.value && !CloudShaders.Lite && !BenchCuts.NoSky &&
                BenchCuts.TemporalMarches - _marchesAtApply < HistoryMarches && Wait("Smoother clouds' history"))
                return "Smoother clouds' history";
            if (Settings.TreeWind.value && !TreeShaders.Active && Wait("the trees' shaders"))
                return "the trees' shaders";

            bool wet = _weather.Fed && _weather.Wetness > 0f && Settings.WetGroundOn.value && !BenchCuts.NoWet && !CloudRain.IsSnow;
            if (wet && WetGround.Drawn <= 0f && Wait("the wet ground"))
                return "the wet ground";
            if ((wet || Settings.FogEnabled.value) && !TerrainHeightMap.Ready && Wait("the terrain map"))
                return "the terrain map";
            if (_weather.Fed && _weather.Rain > 0f && Settings.RainEnabled.value && Settings.RainCurtains.value > 0f && !BenchCuts.AirDrew &&
                Wait("the rain curtains"))
                return "the rain curtains";
            if (Settings.FogEnabled.value && (!CloudFog.Active || (Settings.FogOverride.value && CloudFog.Amount < Settings.FogAmount.value - 0.01f)) &&
                Wait("the fog"))
                return "the fog";
            return null;
        }

        /// <summary>Why a case would measure nothing here, or null: judged by what its group's baseline drew.</summary>
        private static string WhySkip(BenchCase c)
        {
            if (c.Needs.Length == 0)
                return null;

            BenchRecord baseline = null;
            foreach (BenchRecord r in _records)
            {
                if (r.Case.Group == c.Group && r.Case.IsBaseline && r.Skipped == null)
                {
                    baseline = r;
                    break;
                }
            }

            foreach (string need in c.Needs.Split(' '))
            {
                if (need == "running" && _paused)
                    return "the simulation is paused: no strikes, no spray";
                if (need == "whole" && CloudShaders.Lite)
                    return "Simpler clouds draws the Classic clouds alone";
                if (need == "shadows" && CloudShadowMap.Current == null)
                    return "no cloud shadows on this machine";
                if (baseline == null)
                    continue;
                if (need == "air" && !baseline.Air)
                    return "the rain and fog pass did not draw in the baseline";
                if (need == "wet" && !baseline.Wet)
                    return "the wet ground did not draw in the baseline (camera over 1500 m, a winter map, or no shader)";
                if (need == "drops" && !baseline.Drops)
                    return "no rain streaks in the baseline (camera too high, or a winter map)";
                if (need == "spray" && (!baseline.Spray || _paused))
                    return "no wheel spray in the baseline (camera over 400 m, a winter map, or paused)";
                if (need == "temporal" && !baseline.Temporal)
                    return "Smoother clouds did not run in the baseline";
                if (need == "trees" && !baseline.Trees)
                    return "the trees' shaders did not run in the baseline";
                if (need == "extras" && !baseline.Extras)
                    return "the cloud extras did not run in the baseline";
            }

            return null;
        }

        // ---- stop? -----------------------------------------------------------------------------------------------------

        private static string WhyStop(bool panelOpen)
        {
            if (Pressed(KeyCode.F9) || Pressed(KeyCode.F10))
                return "cancelled by its key";
            if (panelOpen)
                return "the mod's panel was opened";
            if (UIView.HasModalInput() || UIView.HasInputFocus())
                return "a window or a text field took the keyboard";
            if (!Application.isFocused)
                return "the game lost the focus";
            if (Settings.HiddenByKey)
                return "the weather key was pressed";
            if (Setting.Revision != _revision)
                return "a setting was changed from outside the bench (it is put back to its value from before the run)";
            if (_camera == null)
                return "the camera is gone";

            Transform t = _camera.transform;
            if (Mathf.Abs(_camera.fieldOfView - _fov) > 0.1f || (t.position - _eye).sqrMagnitude > 4f || Vector3.Dot(t.forward, _forward) < 0.99999f)
                return "the camera moved";
            if (Screen.width != _screenWidth || Screen.height != _screenHeight)
                return "the screen size changed";
            if (Paused != _paused || Speed != _speed)
                return "the simulation was paused, resumed or changed speed (an autosave pauses it)";

            // The camera's size over the whole of the last frame: a mod that renders it at another size may do so more than
            // once a frame, at more than one size. One odd frame (a screenshot) is let pass.
            if (_frameRenders > 0)
            {
                _renders += _frameRenders;
                if (_hash == 0)
                    _hash = _frameHash;
                _hashBad = _frameHash == _hash ? 0 : _hashBad + 1;
                _frameRenders = 0;
                _frameHash = 0;
                if (_hashBad >= 2)
                    return "the size the camera renders at changed (now " + _width + "x" + _height + ")";
            }

            return null;
        }

        private static void OnPreCull(Camera camera)
        {
            if (!ReferenceEquals(camera, _camera))
                return;
            _width = camera.pixelWidth;
            _height = camera.pixelHeight;
            _frameHash = unchecked(_frameHash * 31 + _width * 73856093 + _height * 19349663 + 1);
            _frameRenders++;
        }

        // ---- the end, whichever way ------------------------------------------------------------------------------------

        /// <summary>
        /// Puts everything back and writes the table. Every end comes here: the plan done (<paramref name="why"/> null), a
        /// stop, an error, the city closing, the game or the mod closing (<paramref name="closing"/>: the scene is on its
        /// way out, so only what outlives it is put back). Nothing with no bench running.
        /// </summary>
        public static void Stop(string why, bool closing)
        {
            if (!BenchCuts.Running)
            {
                // The city goes in the few frames after a run.
                if (closing && _snapFrames > 0)
                {
                    _snapFrames = 0;
                    BenchCuts.Snap = false;
                }

                return;
            }

            if (_stopping)
                return;
            _stopping = true;
            try
            {
                End(why, closing);
            }
            finally
            {
                _stopping = false;
            }
        }

        private static void End(string why, bool closing)
        {
            // Each part on its own: one that throws never keeps the others from being put back. The settings first.
            Perf.On = false;
            BenchCuts.ClearCuts();
            BenchWeather.Stop();
            Settings.HiddenByKey = _hiddenByKey;
            CloudShaders.LightOffDelay = _lightOffDelay;

            bool back = false;
            try
            {
                string differs;
                back = BenchSettings.GiveBack(out differs);
                if (back && !closing)
                {
                    // The panels show the player's values again; compared once more after it, with nothing saved yet,
                    // should a control have written one back.
                    Try("the panels", UI.SettingsCatalog.RefreshAllUIs);
                    back = BenchSettings.GiveBack(out differs);
                }

                if (back)
                {
                    BenchSettings.Forget();
                    Log.Msg("bench: settings restored, identical to before");
                }
                else
                    Log.Warn("bench: SETTINGS NOT RESTORED -- these differ from before the run: " + differs +
                             ". Nothing is written to the settings file or a profile until the game restarts, so the file still holds yours: restart the game");
            }
            catch (Exception e)
            {
                Log.Error("bench: SETTINGS NOT RESTORED; nothing is written to the settings file or a profile until the game restarts", e);
            }

            Try("the sky", delegate
            {
                if (_onPreCull != null)
                    Camera.onPreCull -= _onPreCull;
                _onPreCull = null;
                if (!closing)
                    BenchSky.GiveBack();
            });

            BenchCuts.Snap = !closing;
            _snapFrames = closing ? 0 : 5;
            BenchCuts.Running = false;
            if (back)
                BenchCuts.HoldsSettings = false;

            if (back && !closing)
            {
                Try("the profile's check", delegate
                {
                    string now;
                    if (!BenchSettings.ProfileAsBefore(out now))
                        Log.Warn("bench: the picked profile reads otherwise than before the run: " + now + ", was " + BenchSettings.ProfileBefore);
                });
            }

            string path = null;
            Try("the report", delegate
            {
                if (_records != null && _records.Count > 0)
                    path = BenchReport.Write(_header, _records, why);
            });

            Log.Msg("bench: " + _planName + " plan " + (why == null ? "done" : "STOPPED: " + why) + " -- " + (_records != null ? _records.Count : 0) + " of " +
                    (_plan != null ? _plan.Count : 0) + " cases" + (path != null ? ", written to " + path : ", no table written"));

            if (closing)
                DropLabel();
            else
                Try("the label", delegate { Say("Bench " + (why == null ? "done" : "stopped: " + why) + (path != null ? "\n" + path : ""), 8f); });

            _plan = null;
            _records = null;
            _header = null;
            _case = null;
            _camera = null;
        }

        private static void Try(string what, Action part)
        {
            try
            {
                part();
            }
            catch (Exception e)
            {
                Log.Error("bench: putting back or writing " + what + " failed; the rest goes on", e);
            }
        }

        // ---- the label -------------------------------------------------------------------------------------------------

        private static void Say(string text, float seconds)
        {
            Label(text);
            _labelUntil = Time.realtimeSinceStartup + seconds;
        }

        private static void Label(string text)
        {
            UIView view = UIView.GetAView();
            if (view == null)
                return;

            if (_label == null)
            {
                _label = view.AddUIComponent(typeof(UILabel)) as UILabel;
                if (_label == null)
                    return;
                _label.name = "VolumetricCloudsBenchLabel";
                _label.isInteractive = false;
                _label.canFocus = false;
                _label.autoSize = true;
                _label.textScale = 1f;
                _label.useOutline = true;
                _label.textAlignment = UIHorizontalAlignment.Center;
            }

            _label.text = text;
            _label.relativePosition = new Vector3((view.GetScreenResolution().x - _label.width) * 0.5f, 12f);
        }

        private static void DropLabel()
        {
            if (_label != null)
                UnityEngine.Object.Destroy(_label.gameObject);
            _label = null;
        }

        // ---- the city's state ------------------------------------------------------------------------------------------

        private static bool Paused
        {
            get
            {
                SimulationManager simulation = Singleton<SimulationManager>.instance;
                return simulation.SimulationPaused || simulation.ForcedSimulationPaused;
            }
        }

        private static int Speed
        {
            get { return Singleton<SimulationManager>.instance.SelectedSimulationSpeed; }
        }

        private static int ShadowDraws
        {
            get { return CloudShadowMap.Current != null ? CloudShadowMap.Current.Drawn : 0; }
        }

        internal static float SunElevation
        {
            get
            {
                DayNightProperties sky = DayNightProperties.instance;
                if (sky == null || sky.m_SunLight == null)
                    return float.NaN;
                return -Mathf.Asin(Mathf.Clamp(sky.m_SunLight.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            }
        }

        internal static float Hour
        {
            get { return DayNightProperties.instance != null ? DayNightProperties.instance.m_TimeOfDay : float.NaN; }
        }
    }
}
