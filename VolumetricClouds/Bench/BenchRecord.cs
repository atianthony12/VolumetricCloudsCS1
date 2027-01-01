namespace VolumetricClouds.Bench
{
    /// <summary>What one case measured.</summary>
    internal sealed class BenchRecord
    {
        public BenchCase Case;

        /// <summary>Not measured, and why; the rest is empty then.</summary>
        public string Skipped;

        /// <summary>Wall clock of the measuring's first and last moment, and its middle in seconds since the run began.</summary>
        public System.DateTime Start, End;
        public double Middle;

        public double SettleSeconds;
        public bool Settled;

        /// <summary>What was still not ready when the measuring began ("" when all was).</summary>
        public string WaitedFor = "";

        public int Frames;
        public double Seconds, Mean, P50, P95, P99, Max;
        public int Over50, Gen0;
        public int ColumnReads, ShadowDraws;
        public double ColumnMs;

        public int CameraWidth, CameraHeight;
        public double RendersPerFrame;
        public float SunElevation, Hour, Cover, RainbowShown;

        // What drew.
        public bool Air, Wet, Drops, Spray, Trees, Temporal, Extras;

        /// <summary>The mod's own main thread, ms a frame: all of it, then by part (Perf's numbering), with calls a frame.</summary>
        public double ModMs;
        public readonly double[] SectionMs = new double[Perf.Sections];
        public readonly double[] SectionCalls = new double[Perf.Sections];

        /// <summary>The rain patch, mostly the simulation thread's: ms and calls per drawn frame.</summary>
        public double GameMs, GameCalls;

        // Worked out once the run is over; NaN: nothing to compare with.
        public double VsBaseline = double.NaN, VsHidden = double.NaN;

        public string Drew
        {
            get
            {
                string s = (Air ? "+air" : "") + (Wet ? "+wet" : "") + (Drops ? "+drops" : "") + (Spray ? "+spray" : "") +
                           (Trees ? "+trees" : "") + (Temporal ? "+smoother" : "") + (Extras ? "+extras" : "") +
                           (RainbowShown > 0f ? "+rainbow" : "");
                return s.Length > 0 ? s.Substring(1) : "-";
            }
        }
    }
}
