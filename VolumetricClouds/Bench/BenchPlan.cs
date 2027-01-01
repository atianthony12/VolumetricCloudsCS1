using System;
using System.Collections.Generic;

namespace VolumetricClouds.Bench
{
    /// <summary>One measurement: what is changed from its group's baseline, and nothing else.</summary>
    public sealed class BenchCase
    {
        /// <summary>Unique in its plan.</summary>
        public string Name;

        /// <summary>The cases measured one after the other round one baseline.</summary>
        public string Group;

        /// <summary>The baseline it is compared with: the <see cref="Baseline"/> of its group's baseline cases. Empty: none.</summary>
        public string Baseline;

        /// <summary>This case IS a measurement of <see cref="Baseline"/>.</summary>
        public bool IsBaseline;

        /// <summary>"Low", "Medium", "High": that preset with its mod defaults; "Player": the player's own settings.</summary>
        public string Preset;

        /// <summary>A key of <see cref="BenchPlan.WeatherOf"/>.</summary>
        public string Weather;

        /// <summary>Settings changed from the preset's, name then value, both in the settings file's words.</summary>
        public string[] Changes = new string[0];

        /// <summary>One of <see cref="BenchPlan.Cuts"/>, or empty.</summary>
        public string Cut = "";

        /// <summary>What must be there for the case to mean anything (<see cref="BenchPlan.NeedNames"/>), or empty.</summary>
        public string Needs = "";

        /// <summary>Measured for <see cref="BenchPlan.LongSeconds"/>: strikes come seconds apart.</summary>
        public bool Long;
    }

    /// <summary>The weather a case is given in place of the game's, and the settings that go with it.</summary>
    public sealed class BenchState
    {
        public string Name;

        /// <summary>False: the game's own weather (the Player case).</summary>
        public bool Fed;

        public float Rain, Wetness, Fog, Cloud;
        public string[] Changes = new string[0];
        public bool Lightning;
    }

    /// <summary>
    /// What the bench measures, as data, and its arithmetic. Pure (no Unity, no game, nothing of the mod): tools/test-bench.ps1
    /// compiles this file alone, with PowerShell's old compiler, so nothing newer than C# 5 here.
    /// </summary>
    public static class BenchPlan
    {
        // ---- the times -----------------------------------------------------------------------------------------------

        public const double SettleSeconds = 1.0;
        public const double SettleTimeout = 20.0;
        public const double MeasureSeconds = 3.0;
        public const int MeasureFrames = 60;
        public const double MeasureMost = 8.0;
        public const double LongSeconds = 12.0;

        /// <summary>What a case takes beyond its shortest settling and measuring, for the estimate: its first frames, the terrain map, the noise.</summary>
        public const double OverheadSeconds = 0.2;

        /// <summary>Cases in a row between two measurements of the baseline, at most.</summary>
        public const int BetweenBaselines = 12;

        public const double FullAimSeconds = 720.0;
        public const double QuickAimSeconds = 120.0;

        // ---- the words -----------------------------------------------------------------------------------------------

        /// <summary>AllOff: hidden, and the light halos given back to the game too (the weather key leaves them on).</summary>
        public static readonly string[] Cuts = { "Hidden", "AllOff", "NoSky", "NoAir", "NoShadows", "NoWet", "NoDrops" };

        public static readonly string[] NeedNames =
        {
            "air", "wet", "drops", "spray", "temporal", "trees", "shadows", "whole", "extras", "running",
        };

        private static readonly BenchState[] States =
        {
            new BenchState { Name = "game" },
            new BenchState { Name = "dry", Fed = true },
            new BenchState { Name = "rain 50%", Fed = true, Rain = 0.5f, Wetness = 0.5f },
            new BenchState { Name = "rain 100% wet", Fed = true, Rain = 1f, Wetness = 1f },
            new BenchState
            {
                Name = "storm", Fed = true, Rain = 1f, Wetness = 1f, Lightning = true,
                Changes = new[] { "LightningOverride", "true", "LightningActivity", "100" },
            },
            new BenchState { Name = "fog", Fed = true, Changes = Fog() },
            new BenchState { Name = "rain + fog", Fed = true, Rain = 1f, Wetness = 1f, Changes = Fog() },
        };

        private static string[] Fog()
        {
            return new[] { "FogEnabled", "true", "FogOverride", "true", "FogAmount", "100" };
        }

        public static BenchState WeatherOf(string name)
        {
            foreach (BenchState state in States)
                if (state.Name == name)
                    return state;
            return null;
        }

        /// <summary>
        /// What every preset's baseline is given beside its look and its quality rows: the rows no profile carries that
        /// reach the picture, at the mod's defaults, so two players' baselines are the same.
        /// </summary>
        public static readonly string[] Fixed =
        {
            "CloudsVisible", "true", "CoverageOverride", "false", "FogOverride", "false", "LightningOverride", "false",
            "WindOverride", "false", "WindSpeed", "3", "StormMovement", "1", "RainbowChance", "100",
            "SmootherClouds", "true", "CloudDepthOcclusion", "true",
        };

        // ---- the switches ---------------------------------------------------------------------------------------------

        private static readonly string[] Curved =
        {
            "CurvedClouds", "100", "CurvedCloudsSunset", "100", "CurvedCloudsNight", "100",
            "CurvedCloudsOvercast", "100", "CurvedCloudsSunsetOvercast", "100", "CurvedCloudsNightOvercast", "100",
        };

        private static readonly string[] PlainGlow =
        {
            "LightInsideClouds", "100", "LightInsideCloudsSunset", "100", "LightInsideCloudsNight", "100",
            "LightInsideCloudsOvercast", "100", "LightInsideCloudsSunsetOvercast", "100", "LightInsideCloudsNightOvercast", "100",
        };

        private static readonly string[] StyleNames = { "Classic", "Cumulus", "Mixed", "Soft", "Auto" };

        /// <summary>The style a preset's defaults draw: measured by its baseline, so left out of the sweep.</summary>
        public static int StyleOf(string preset)
        {
            return preset == "High" ? 4 : 0;
        }

        // ---- the plans ------------------------------------------------------------------------------------------------

        public static List<BenchCase> Full()
        {
            var plan = new List<BenchCase>();
            plan.Add(Player());
            foreach (string preset in new[] { "Low", "Medium", "High" })
                AddGroup(plan, preset, "dry", FullDry(preset), false);

            foreach (string preset in new[] { "Low", "High" })
            {
                AddGroup(plan, preset, "dry", WeatherSweep(), false, preset + " weather sweep");
                AddGroup(plan, preset, "rain 100% wet", FullRain(preset, false), false);
                AddGroup(plan, preset, "storm", FullRain(preset, true), true);
            }

            return plan;
        }

        public static List<BenchCase> Quick()
        {
            var plan = new List<BenchCase>();
            plan.Add(Player());
            foreach (string preset in new[] { "Low", "High" })
            {
                AddGroup(plan, preset, "dry", new List<BenchCase>
                {
                    Cut("Hidden", ""),
                    Cut("NoSky", ""),
                    Cut("NoShadows", "shadows"),
                    Switch("Smoother clouds off", "temporal", "SmootherClouds", "false"),
                    Switch("distant clouds off", "", "DynamicDistantClouds", "false"),
                    Switch("light halos off", "", "HaloEnabled", "false"),
                    Switch("tree wind off", "trees", "TreeWind", "false"),
                }, false);
            }

            AddGroup(plan, "Low", "rain 100% wet", new List<BenchCase>
            {
                Cut("Hidden", ""),
                Cut("NoAir", "air"),
                Cut("NoWet", "wet"),
                Cut("NoDrops", "drops"),
                Switch("wet ground off", "wet", "WetGroundOn", "false"),
            }, false);
            return plan;
        }

        private static BenchCase Player()
        {
            return new BenchCase { Name = "Player", Group = "Player", Baseline = "", Preset = "Player", Weather = "game" };
        }

        private static List<BenchCase> FullDry(string preset)
        {
            bool low = preset == "Low", high = preset == "High", medium = preset == "Medium";
            var cases = new List<BenchCase>();
            cases.Add(Cut("Hidden", ""));
            if (!medium)
                cases.Add(Cut("AllOff", ""));
            // (No NoAir here: with no rain, no fog and so no rainbow that pass never draws.)
            cases.Add(Cut("NoSky", ""));
            cases.Add(Cut("NoShadows", "shadows"));

            cases.Add(Switch("Smoother clouds off", "temporal", "SmootherClouds", "false"));
            if (!medium)
            {
                // Low draws at a quarter of the screen, High at half: each at the other's.
                cases.Add(low ? Switch("drawing size half", "temporal", "SmootherCloudsSize", "0")
                              : Switch("drawing size quarter", "temporal", "SmootherCloudsSize", "3"));
                cases.Add(low ? Switch("96 steps", "", "CloudQuality", "96") : Switch("32 steps", "", "CloudQuality", "32"));
                cases.Add(low ? Switch("shadow map 2048", "shadows", "ShadowMapResolution", "2048")
                              : Switch("shadow map 512", "shadows", "ShadowMapResolution", "512"));
            }

            if (high)
                cases.Add(Switch("clouds over buildings", "", "CloudDepthOcclusion", "false"));

            // The same path as the NoShadows cut, so the two together say how well a case repeats.
            if (low)
                cases.Add(Switch("cloud shadows off", "shadows", "CloudShadows", "false"));
            cases.Add(Switch("distant clouds off", "", "DynamicDistantClouds", "false"));
            cases.Add(Switch("light halos off", "", "HaloEnabled", "false"));
            cases.Add(Switch("lamp glare and flare 0", "", "HaloGlare", "0", "HaloFlareNear", "0", "HaloFlareFar", "0", "HaloFlareVehicles", "0"));
            cases.Add(Switch("tree wind off", "trees", "TreeWind", "false"));
            cases.Add(Switch("tree wind near only", "trees", "TreeWindEverywhere", "false"));
            cases.Add(Switch("wind debris 0", "trees", "TreeLeaves", "0", "TreeDust", "0"));
            cases.Add(Switch("cloud detail 0", "", "CloudDetail", "0"));
            cases.Add(Switch("curved clouds 100%", "whole", Curved));
            if (high)
            {
                cases.Add(Switch("glow in clouds 100%", "extras", PlainGlow));
                cases.Add(Switch("softer cumulus 0", "extras", "CumulusSoftness", "0"));
                cases.Add(Switch("cloud variety 0", "extras", "CloudVariety", "0"));
            }

            for (int style = 0; style < StyleNames.Length; style++)
                if (style != StyleOf(preset))
                    cases.Add(Switch("style " + StyleNames[style], "whole", "CloudStyle", style.ToString()));

            if (!medium)
                foreach (string cover in new[] { "20", "50", "80", "100" })
                    cases.Add(Switch("cover " + cover + "%", "", "CoverageOverride", "true", "Coverage", cover));

            cases.Add(Cut("Hidden", "", " again"));
            return cases;
        }

        private static List<BenchCase> WeatherSweep()
        {
            var cases = new List<BenchCase>();
            foreach (string weather in new[] { "rain 50%", "rain 100% wet", "storm", "fog", "rain + fog" })
                cases.Add(new BenchCase { Name = weather, Weather = weather, Long = weather == "storm", Needs = weather == "storm" ? "running" : "" });
            return cases;
        }

        private static List<BenchCase> FullRain(string preset, bool storm)
        {
            var cases = new List<BenchCase>();
            cases.Add(Cut("Hidden", ""));
            cases.Add(Cut("NoSky", ""));
            cases.Add(Cut("NoAir", "air"));
            cases.Add(Cut("NoShadows", "shadows"));
            cases.Add(Cut("NoWet", "wet"));
            cases.Add(Cut("NoDrops", "drops"));
            cases.Add(Switch("wet ground off", "wet", "WetGroundOn", "false"));
            cases.Add(Switch("our rain off", "", "RainEnabled", "false"));
            cases.Add(Switch("wheel spray 0", "spray", "WheelSpray", "0"));
            cases.Add(Switch("light halos off", "", "HaloEnabled", "false"));
            if (storm)
            {
                BenchCase off = Switch("lightning off", "", "LightningEnabled", "false");
                off.Long = true;
                cases.Add(off);
                foreach (BenchCase c in cases)
                    c.Needs = c.Needs.Length == 0 ? "running" : c.Needs + " running";
            }
            else if (preset == "Low")
            {
                cases.Add(Switch("finer rain off", "drops", "RainDetail", "false"));
                cases.Add(Switch("rainbows 0", "air", "Rainbows", "0"));
            }

            if (!storm)
                cases.Add(Cut("Hidden", "", " again"));
            return cases;
        }

        // ---- making them ----------------------------------------------------------------------------------------------

        private static BenchCase Cut(string cut, string needs, string suffix = "")
        {
            return new BenchCase { Name = cut + suffix, Cut = cut, Needs = needs };
        }

        private static BenchCase Switch(string name, string needs, params string[] changes)
        {
            return new BenchCase { Name = name, Needs = needs, Changes = changes };
        }

        private static void AddGroup(List<BenchCase> plan, string preset, string weather, List<BenchCase> cases, bool longBaselines, string group = null)
        {
            if (group == null)
                group = preset + ", " + weather;

            // The baseline first, last, and after every so many cases in between, as evenly as they divide.
            int runs = Math.Max(1, (cases.Count + BetweenBaselines - 1) / BetweenBaselines);
            int measured = 0, next = 0;
            for (int run = 0; run < runs; run++)
            {
                plan.Add(BaselineCase(group, preset, weather, ++measured, longBaselines));
                int until = (int)Math.Round(cases.Count * (run + 1) / (double)runs);
                for (; next < until; next++)
                {
                    BenchCase c = cases[next];
                    c.Name = group + ": " + c.Name;
                    c.Group = group;
                    c.Baseline = group + " baseline";
                    c.Preset = preset;
                    if (c.Weather == null)
                        c.Weather = weather;
                    plan.Add(c);
                }
            }

            plan.Add(BaselineCase(group, preset, weather, ++measured, longBaselines));
        }

        private static BenchCase BaselineCase(string group, string preset, string weather, int number, bool isLong)
        {
            return new BenchCase
            {
                Name = group + ": baseline " + number,
                Group = group,
                Baseline = group + " baseline",
                IsBaseline = true,
                Preset = preset,
                Weather = weather,
                Long = isLong,
                Needs = WeatherOf(weather).Lightning ? "running" : "",
            };
        }

        /// <summary>What the plan takes when every case settles at once, seconds.</summary>
        public static double EstimateSeconds(List<BenchCase> plan)
        {
            double seconds = 0.0;
            foreach (BenchCase c in plan)
                seconds += SettleSeconds + OverheadSeconds + (c.Long ? LongSeconds : MeasureSeconds);
            return seconds;
        }

        // ---- arithmetic -----------------------------------------------------------------------------------------------

        /// <summary>The nearest-rank percentile of the first <paramref name="count"/> of an array sorted upwards.</summary>
        public static double Percentile(double[] sorted, int count, int percent)
        {
            if (count <= 0)
                return 0.0;
            int rank = (int)(((long)count * percent + 99) / 100);
            return sorted[Math.Min(count, Math.Max(1, rank)) - 1];
        }

        /// <summary>The middle one, or the mean of the middle two.</summary>
        public static double Median(double[] sorted, int count)
        {
            if (count <= 0)
                return 0.0;
            return count % 2 == 1 ? sorted[count / 2] : (sorted[count / 2 - 1] + sorted[count / 2]) * 0.5;
        }

        /// <summary>
        /// The baseline at a time, on the straight line between its two measurements round it (<paramref name="times"/>
        /// upwards); before the first or after the last, that one. NaN with none.
        /// </summary>
        public static double BaselineAt(double[] times, double[] values, double time)
        {
            if (times.Length == 0)
                return double.NaN;
            if (time <= times[0])
                return values[0];

            for (int i = 1; i < times.Length; i++)
            {
                if (time > times[i])
                    continue;
                double span = times[i] - times[i - 1];
                return span <= 0.0 ? values[i] : values[i - 1] + (values[i] - values[i - 1]) * (time - times[i - 1]) / span;
            }

            return values[values.Length - 1];
        }

        /// <summary>The last baseline less the first: what moved in the city, not in the case. NaN with fewer than two.</summary>
        public static double Drift(double[] values)
        {
            return values.Length < 2 ? double.NaN : values[values.Length - 1] - values[0];
        }

        /// <summary>
        /// The frame rate looks held by something other than the work (vertical sync, a frame limiter, or a CPU that
        /// takes longer than any case): seven in ten of the medians, the hidden cases' included, lie within 1.5% of one
        /// value. <paramref name="at"/> is that value.
        /// </summary>
        public static bool LooksCapped(double[] medians, bool[] hidden, out double at)
        {
            at = 0.0;
            int most = 0, count = medians.Length;
            if (count < 5)
                return false;

            for (int i = 0; i < count; i++)
            {
                int near = 0;
                bool hiddenNear = false;
                for (int k = 0; k < count; k++)
                {
                    if (Math.Abs(medians[k] - medians[i]) > medians[i] * 0.015)
                        continue;
                    near++;
                    hiddenNear |= hidden[k];
                }

                if (hiddenNear && near > most)
                {
                    most = near;
                    at = medians[i];
                }
            }

            return most * 10 >= count * 7;
        }
    }
}
