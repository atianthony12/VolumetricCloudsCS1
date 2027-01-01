using System.Diagnostics;
using System.Threading;

namespace VolumetricClouds.Bench
{
    /// <summary>
    /// The mod's own main-thread time, by part: every per-frame entry point of the mod is wrapped in
    /// <see cref="Begin"/> / <see cref="End"/>, the ones that run per light or per vehicle in
    /// <see cref="BeginSampled"/> / <see cref="EndSampled"/> (every call counted, one in <see cref="SampleEvery"/> timed). With no bench
    /// running a call site costs one test of <see cref="On"/>.
    /// </summary>
    /// <remarks>
    /// Turned on and off by the bench's own tick, which runs outside every timed part, so a part is never begun and
    /// not ended. Everything is main thread only except the "Game" pair: the game's simulation thread runs that patch.
    /// </remarks>
    internal static class Perf
    {
        /// <summary>
        /// One call in this many is timed for the parts that run per light or vehicle. Odd on purpose: a patch's prefix
        /// and finalizer take turns, and an even number would time only one of the two.
        /// </summary>
        public const int SampleEvery = 31;

        public static volatile bool On;

        // ---- the parts: one per component or patch ---------------------------------------------------------------------

        public const int Controller = 0;
        public const int SettingsSaver = 1;
        public const int CloudLighting = 2;
        public const int CloudVolume = 3;
        public const int CloudTemporal = 4;
        public const int CloudLightning = 5;
        public const int RainDrops = 6;
        public const int GameRain = 7;
        public const int GameSnow = 8;
        public const int GameCloudDome = 9;
        public const int GameFog = 10;
        public const int GameHorizon = 11;
        public const int GameStars = 12;
        public const int TerrainHeightMap = 13;
        public const int FogLampMap = 14;
        public const int WetGround = 15;
        public const int WheelSpray = 16;
        public const int WindDebris = 17;
        public const int TreeShaders = 18;
        public const int HaloController = 19;
        public const int HaloOverride = 20;
        public const int CloudsPanel = 21;
        public const int ModButton = 22;

        // Sampled from here on.
        public const int PatchDrawLight = 23;
        public const int PatchDrawLightData = 24;
        public const int PatchLampEffect = 25;
        public const int PatchVehicle = 26;

        public const int Sections = 27;
        public const int FirstSampled = PatchDrawLight;

        public static readonly string[] Names =
        {
            "Controller", "SettingsSaver", "CloudLighting", "CloudVolume", "CloudTemporal", "CloudLightning", "RainDrops",
            "GameRain", "GameSnow", "GameCloudDome", "GameFog", "GameHorizon", "GameStars", "TerrainHeightMap", "FogLampMap",
            "WetGround", "WheelSpray", "WindDebris", "TreeShaders", "HaloController", "HaloOverride", "CloudsPanel", "ModButton",
            "PatchDrawLight", "PatchDrawLightData", "PatchLampEffect", "PatchVehicle",
        };

        private static readonly long[] _ticks = new long[Sections];
        private static readonly int[] _calls = new int[Sections];
        private static readonly int[] _timed = new int[Sections];

        // The outermost timed parts only, so a part running inside another is not counted twice in the total.
        private static int _depth;
        private static long _outer;

        // The rain patch, on the simulation thread mostly.
        private static int _gameCalls, _gameTimed;
        private static long _gameTicks;

        // What reading the clock twice costs: taken off every sampled call, whose own work is of that size.
        private static double _clockTicks;

        public static long Begin()
        {
            _depth++;
            return Stopwatch.GetTimestamp();
        }

        public static void End(int section, long started)
        {
            long took = Stopwatch.GetTimestamp() - started;
            _ticks[section] += took;
            _calls[section]++;
            _timed[section]++;
            if (--_depth == 0)
                _outer += took;
        }

        /// <summary>0: this call is only counted; else hand it to <see cref="EndSampled"/>.</summary>
        public static long BeginSampled(int section)
        {
            return ++_calls[section] % SampleEvery == 0 ? Stopwatch.GetTimestamp() : 0L;
        }

        public static void EndSampled(int section, long started)
        {
            _ticks[section] += Stopwatch.GetTimestamp() - started;
            _timed[section]++;
        }

        /// <summary>As <see cref="BeginSampled"/>, from any thread.</summary>
        public static long BeginGame()
        {
            return Interlocked.Increment(ref _gameCalls) % SampleEvery == 0 ? Stopwatch.GetTimestamp() : 0L;
        }

        public static void EndGame(long started)
        {
            Interlocked.Add(ref _gameTicks, Stopwatch.GetTimestamp() - started);
            Interlocked.Increment(ref _gameTimed);
        }

        /// <summary>A case's measuring begins: everything from zero.</summary>
        public static void Clear()
        {
            for (int i = 0; i < Sections; i++)
            {
                _ticks[i] = 0;
                _calls[i] = 0;
                _timed[i] = 0;
            }

            _depth = 0;
            _outer = 0;
            Interlocked.Exchange(ref _gameCalls, 0);
            Interlocked.Exchange(ref _gameTimed, 0);
            Interlocked.Exchange(ref _gameTicks, 0);
        }

        /// <summary>Once a run: the clock's own cost, the mean of many empty pairs.</summary>
        public static void Calibrate()
        {
            const int pairs = 20000;
            long sum = 0;
            for (int i = 0; i < pairs; i++)
            {
                long t = Stopwatch.GetTimestamp();
                sum += Stopwatch.GetTimestamp() - t;
            }

            _clockTicks = (double)sum / pairs;
        }

        public static double ClockNanoseconds
        {
            get { return _clockTicks * 1e9 / Stopwatch.Frequency; }
        }

        private static double Ms(double ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        /// <summary>A part's whole time since <see cref="Clear"/>, ms; a sampled one scaled up to all its calls.</summary>
        public static double SectionMs(int section)
        {
            if (section < FirstSampled)
                return Ms(_ticks[section]);

            return Scaled(_ticks[section], _timed[section], _calls[section]);
        }

        public static int Calls(int section)
        {
            return _calls[section];
        }

        private static double Scaled(long ticks, int timed, int calls)
        {
            if (timed <= 0)
                return 0.0;

            double each = ticks / (double)timed - _clockTicks;
            return each > 0.0 ? Ms(each * calls) : 0.0;
        }

        /// <summary>The mod's whole main-thread time since <see cref="Clear"/>, ms.</summary>
        public static double TotalMs
        {
            get
            {
                double ms = Ms(_outer);
                for (int i = FirstSampled; i < Sections; i++)
                    ms += SectionMs(i);
                return ms;
            }
        }

        public static int GameCalls
        {
            get { return Interlocked.CompareExchange(ref _gameCalls, 0, 0); }
        }

        /// <summary>The rain patch's time, ms, mostly the simulation thread's: never part of <see cref="TotalMs"/>.</summary>
        public static double GameMs
        {
            get
            {
                return Scaled(Interlocked.Read(ref _gameTicks), Interlocked.CompareExchange(ref _gameTimed, 0, 0), GameCalls);
            }
        }
    }
}
