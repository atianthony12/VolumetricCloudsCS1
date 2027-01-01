using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VolumetricClouds.Bench
{
    /// <summary>The table of a run, twice: a .csv with every number and a .txt to read. In VolumetricCloudsBench beside the log.</summary>
    internal static class BenchReport
    {
        private const double PartShown = 0.02;

        /// <summary>The .csv's columns before the parts'.</summary>
        private const int Columns = 39;

        private static readonly string[] Legend =
        {
            "Times are milliseconds. A frame is the time between two Update calls of the mod; p50 is the middle frame.",
            "vsBaseline: the case's p50 less its baseline's, on the line between the baseline measurements before and after it.",
            "  Negative = faster than the baseline. A difference smaller than the group's drift, or than the spread of its baselines, says nothing.",
            "vsHidden (baselines): p50 less the p50 with our weather hidden by the weather key's path. The light halos stay on there; AllOff switches them off too.",
            "Low and Medium are the preset with the lighter mod defaults, High with the newer ones; Player is the player's own settings and the game's own weather.",
            "Cuts: Hidden = the weather key; NoSky = the cloud pass not drawn; NoAir = the full-size rain, fog and rainbow pass not drawn;",
            "  NoShadows = no sun cookie; NoWet = the wet ground's pass not drawn; NoDrops = the rain streaks not drawn.",
            "mod = the mod's own main-thread time a frame. The parts name its components. The Patch... parts run per light or vehicle:",
            "  every call is counted, one in " + Perf.SampleEvery + " is timed and scaled up, less the clock's own cost; they are rough where a call takes under 0.1 us.",
            "rainPatch = the game asking us for the rain at a place, mostly on its simulation thread: not part of mod.",
            "Not in mod: the graphics driver's work for our draws, and the updates the shared panel controls make of their own.",
            "colMs = the lightning column map's reads; most of it is the main thread waiting for the graphics card.",
            "settled=no: something the case draws was not ready after " + BenchPlan.SettleTimeout + " s (waitedFor says what); the numbers are of what drew. drew = what really did.",
            "Fed weather reaches this mod only: the game's own rain particles, its sound and its wetness are not in these numbers.",
            "Not measured: Simpler clouds (it needs the city loaded again).",
        };

        public static string Write(BenchHeader header, List<BenchRecord> records, string stopped)
        {
            Compare(records);
            string warning = CapWarning(records);
            if (warning != null)
                Log.Warn("bench: " + warning);

            string folder = Path.Combine(Path.GetDirectoryName(Log.Path), "VolumetricCloudsBench");
            Directory.CreateDirectory(folder);
            string name = Path.Combine(folder, "bench-" + header.Started.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            File.WriteAllText(name + ".csv", Csv(header, records, stopped, warning), new UTF8Encoding(false));
            File.WriteAllText(name + ".txt", Table(header, records, stopped, warning), new UTF8Encoding(false));
            return name + ".txt";
        }

        // ---- the comparisons -------------------------------------------------------------------------------------------

        private static void Compare(List<BenchRecord> records)
        {
            foreach (BenchRecord r in records)
            {
                if (r.Skipped != null || r.Case.Baseline.Length == 0)
                    continue;

                double[] times, values;
                if (r.Case.IsBaseline)
                {
                    Take(records, r.Case.Group, false, out times, out values);
                    if (times.Length > 0)
                        r.VsHidden = r.P50 - BenchPlan.BaselineAt(times, values, r.Middle);
                    continue;
                }

                Take(records, r.Case.Group, true, out times, out values);
                if (times.Length > 0)
                    r.VsBaseline = r.P50 - BenchPlan.BaselineAt(times, values, r.Middle);
            }
        }

        /// <summary>A group's baseline measurements, or its Hidden ones, in the order they were made.</summary>
        private static void Take(List<BenchRecord> records, string group, bool baselines, out double[] times, out double[] values)
        {
            var t = new List<double>();
            var v = new List<double>();
            foreach (BenchRecord r in records)
            {
                if (r.Skipped != null || r.Case.Group != group || !(baselines ? r.Case.IsBaseline : r.Case.Cut == "Hidden"))
                    continue;
                t.Add(r.Middle);
                v.Add(r.P50);
            }

            times = t.ToArray();
            values = v.ToArray();
        }

        private static string CapWarning(List<BenchRecord> records)
        {
            var medians = new List<double>();
            var hidden = new List<bool>();
            foreach (BenchRecord r in records)
            {
                if (r.Skipped != null)
                    continue;
                medians.Add(r.P50);
                hidden.Add(r.Case.Cut == "Hidden" || r.Case.Cut == "AllOff");
            }

            double at;
            if (!BenchPlan.LooksCapped(medians.ToArray(), hidden.ToArray(), out at))
                return null;
            return "WARNING: THE FRAME RATE LOOKS CAPPED -- most cases, the hidden ones too, sit within 1.5% of " + F(at, 2) + " ms (" +
                   F(at > 0.0 ? 1000.0 / at : 0.0, 1) + " fps). Vertical sync, a frame limiter, or the game's own CPU work holds it there, " +
                   "and what the graphics card has to do for the mod does not show in these numbers";
        }

        // ---- the .csv --------------------------------------------------------------------------------------------------

        private static string Csv(BenchHeader header, List<BenchRecord> records, string stopped, string warning)
        {
            var s = new StringBuilder(records.Count * 600);
            foreach (KeyValuePair<string, string> line in header.Lines)
                s.Append("# ").Append(line.Key).Append(": ").Append(Line(line.Value)).Append("\r\n");
            if (stopped != null)
                s.Append("# STOPPED: ").Append(Line(stopped)).Append("\r\n");
            if (warning != null)
                s.Append("# ").Append(warning).Append("\r\n");

            s.Append("index,name,group,isBaseline,preset,weather,cut,changes,skipped,start,end,settleSeconds,settled,waitedFor,drew,frames,seconds," +
                     "meanMs,p50Ms,p95Ms,p99Ms,maxMs,over50,gc0,vsBaseline,vsHidden,columnReads,columnMs,shadowRedraws,cameraWidth,cameraHeight," +
                     "rendersPerFrame,sunElevation,hour,cover,rainbow,modMs,rainPatchMs,rainPatchCalls");
            for (int i = 0; i < Perf.Sections; i++)
                s.Append(',').Append(Perf.Names[i]).Append("Ms,").Append(Perf.Names[i]).Append("Calls");
            s.Append("\r\n");

            for (int n = 0; n < records.Count; n++)
            {
                BenchRecord r = records[n];
                BenchCase c = r.Case;
                var cells = new List<string>
                {
                    (n + 1).ToString(CultureInfo.InvariantCulture), Quoted(c.Name), Quoted(c.Group), c.IsBaseline ? "1" : "0", c.Preset, Quoted(c.Weather), c.Cut,
                    Quoted(Changes(c)), Quoted(r.Skipped ?? ""),
                };

                if (r.Skipped == null)
                {
                    cells.Add(Clock(r.Start));
                    cells.Add(Clock(r.End));
                    cells.Add(F(r.SettleSeconds, 2));
                    cells.Add(r.Settled ? "yes" : "no");
                    cells.Add(Quoted(r.WaitedFor));
                    cells.Add(r.Drew);
                    cells.Add(r.Frames.ToString(CultureInfo.InvariantCulture));
                    foreach (double d in new[] { r.Seconds, r.Mean, r.P50, r.P95, r.P99, r.Max })
                        cells.Add(F(d, 4));
                    cells.Add(r.Over50.ToString(CultureInfo.InvariantCulture));
                    cells.Add(r.Gen0.ToString(CultureInfo.InvariantCulture));
                    cells.Add(F(r.VsBaseline, 4));
                    cells.Add(F(r.VsHidden, 4));
                    cells.Add(r.ColumnReads.ToString(CultureInfo.InvariantCulture));
                    cells.Add(F(r.ColumnMs, 2));
                    foreach (int i in new[] { r.ShadowDraws, r.CameraWidth, r.CameraHeight })
                        cells.Add(i.ToString(CultureInfo.InvariantCulture));
                    foreach (double d in new[] { r.RendersPerFrame, r.SunElevation, r.Hour, r.Cover, r.RainbowShown })
                        cells.Add(F(d, 3));
                    foreach (double d in new[] { r.ModMs, r.GameMs, r.GameCalls })
                        cells.Add(F(d, 5));
                    for (int i = 0; i < Perf.Sections; i++)
                    {
                        cells.Add(F(r.SectionMs[i], 5));
                        cells.Add(F(r.SectionCalls[i], 2));
                    }
                }

                // A skipped case has its columns too, empty.
                while (cells.Count < Columns + Perf.Sections * 2)
                    cells.Add("");
                s.Append(string.Join(",", cells.ToArray())).Append("\r\n");
            }

            return s.ToString();
        }

        // ---- the .txt --------------------------------------------------------------------------------------------------

        private static string Table(BenchHeader header, List<BenchRecord> records, string stopped, string warning)
        {
            var s = new StringBuilder(records.Count * 300);
            foreach (KeyValuePair<string, string> line in header.Lines)
                s.Append((line.Key + ":").PadRight(32)).Append(Line(line.Value)).Append("\r\n");

            foreach (BenchRecord r in records)
            {
                if (r.Skipped != null)
                    continue;
                s.Append("the camera renders at:".PadRight(32)).Append(r.CameraWidth).Append('x').Append(r.CameraHeight).Append(", ")
                 .Append(F(r.RendersPerFrame, 2)).Append(" times a frame (the last one's size, in the first case)\r\n");
                break;
            }

            s.Append("the clock's own cost:".PadRight(32)).Append(F(Perf.ClockNanoseconds, 0)).Append(" ns a timed part\r\n");
            if (stopped != null)
                s.Append("\r\nSTOPPED: ").Append(Line(stopped)).Append(" -- the cases below are the ones measured before it\r\n");
            if (warning != null)
                s.Append("\r\n").Append(warning).Append("\r\n");

            string group = null;
            for (int n = 0; n < records.Count; n++)
            {
                BenchRecord r = records[n];
                if (r.Case.Group != group)
                {
                    group = r.Case.Group;
                    GroupHead(s, records, group);
                }

                if (r.Skipped == null)
                    Row(s, n + 1, r);
            }

            bool any = false;
            for (int n = 0; n < records.Count; n++)
            {
                if (records[n].Skipped == null)
                    continue;
                if (!any)
                    s.Append("\r\n==== skipped\r\n");
                any = true;
                s.Append((n + 1).ToString().PadLeft(4)).Append("  ").Append(records[n].Case.Name).Append(": ").Append(records[n].Skipped).Append("\r\n");
            }

            s.Append("\r\n==== how to read this\r\n");
            foreach (string line in Legend)
                s.Append(line).Append("\r\n");
            return s.ToString();
        }

        private static void GroupHead(StringBuilder s, List<BenchRecord> records, string group)
        {
            s.Append("\r\n==== ").Append(group);
            double[] times, values;
            Take(records, group, true, out times, out values);
            double drift = BenchPlan.Drift(values);
            if (!double.IsNaN(drift))
            {
                double low = double.MaxValue, high = double.MinValue;
                foreach (double v in values)
                {
                    low = Math.Min(low, v);
                    high = Math.Max(high, v);
                }

                s.Append("   (").Append(values.Length).Append(" baselines, drift last - first ").Append(Signed(drift)).Append(" ms, spread ").Append(F(high - low, 2)).Append(" ms)");
            }

            s.Append("\r\n   #  ").Append("case".PadRight(28)).Append(" vsBase  vsHidden     p50    mean     p95     p99     max  >50  gc     n    mod  settled  start         drew, parts of mod\r\n");
        }

        private static void Row(StringBuilder s, int number, BenchRecord r)
        {
            string prefix = r.Case.Group + ": ";
            string name = r.Case.Name.StartsWith(prefix, StringComparison.Ordinal) ? r.Case.Name.Substring(prefix.Length) : r.Case.Name;
            s.Append(number.ToString().PadLeft(4)).Append("  ").Append(name.PadRight(28));
            s.Append(Signed(r.VsBaseline).PadLeft(7)).Append(Signed(r.VsHidden).PadLeft(10));
            foreach (double d in new[] { r.P50, r.Mean, r.P95, r.P99, r.Max })
                s.Append(F(d, 2).PadLeft(8));
            s.Append(r.Over50.ToString().PadLeft(5)).Append(r.Gen0.ToString().PadLeft(4)).Append(r.Frames.ToString().PadLeft(6)).Append(F(r.ModMs, 2).PadLeft(7));
            s.Append("  ").Append((r.Settled ? "yes" : "NO").PadRight(9)).Append(Clock(r.Start)).Append("  ").Append(r.Drew);

            if (r.ColumnReads > 0)
                s.Append("  colReads=").Append(r.ColumnReads).Append(" colMs=").Append(F(r.ColumnMs, 0));
            if (r.ShadowDraws > 0)
                s.Append("  shadowRedraws=").Append(r.ShadowDraws);
            for (int i = 0; i < Perf.Sections; i++)
            {
                if (r.SectionMs[i] < PartShown)
                    continue;
                s.Append("  ").Append(Perf.Names[i]).Append('=').Append(F(r.SectionMs[i], 2));
                if (i >= Perf.FirstSampled)
                    s.Append("(x").Append(F(r.SectionCalls[i], 0)).Append(')');
            }

            if (r.GameMs >= PartShown)
                s.Append("  rainPatch=").Append(F(r.GameMs, 2)).Append("(x").Append(F(r.GameCalls, 0)).Append(')');
            if (!r.Settled)
                s.Append("  WAITED FOR ").Append(r.WaitedFor);
            s.Append("\r\n");
        }

        // ---- words -----------------------------------------------------------------------------------------------------

        private static string Changes(BenchCase c)
        {
            var parts = new List<string>();
            for (int i = 0; i + 1 < c.Changes.Length; i += 2)
                parts.Add(c.Changes[i] + "=" + c.Changes[i + 1]);
            return string.Join(" ", parts.ToArray());
        }

        private static string Clock(DateTime time)
        {
            return time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        }

        private static string F(double value, int digits)
        {
            return double.IsNaN(value) ? "" : value.ToString("F" + digits, CultureInfo.InvariantCulture);
        }

        private static string Signed(double value)
        {
            return double.IsNaN(value) ? "" : (value >= 0.0 ? "+" : "") + F(value, 2);
        }

        private static string Line(string text)
        {
            return text == null ? "" : text.Replace('\r', ' ').Replace('\n', ' ');
        }

        private static string Quoted(string text)
        {
            return "\"" + Line(text).Replace("\"", "\"\"") + "\"";
        }
    }
}
