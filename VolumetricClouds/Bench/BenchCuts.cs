namespace VolumetricClouds.Bench
{
    /// <summary>
    /// What the hooks in the mod's own files read and write (every such line ends in "// BENCH"). With no bench
    /// running every flag here is false and the mod does exactly what it does without them.
    /// </summary>
    /// <remarks>
    /// Written on the main thread only. <see cref="Running"/> and <see cref="HoldsSettings"/> are also read by the
    /// simulation thread's rain patch and whatever thread logs, so they are volatile.
    /// </remarks>
    internal static class BenchCuts
    {
        /// <summary>A bench runs: Detailed logging reads as off, the sky in the save stays the one before the run.</summary>
        public static volatile bool Running;

        /// <summary>
        /// The settings in memory are (or may be) the bench's: nothing is written to the settings file or a profile and
        /// no change is marked for saving. Let go only after the player's values are back AND compared.
        /// </summary>
        public static volatile bool HoldsSettings;

        /// <summary>The values that ease over seconds (cover, wind, fog, the trees' wind) take their target at once.</summary>
        public static bool Snap;

        // ---- drawing cuts: a part is not drawn, every setting as it is -------------------------------------------------

        /// <summary>The whole weather hidden, as by its key.</summary>
        public static bool Hide;

        /// <summary>The clouds' box is not drawn, nor marched by Smoother clouds (which runs as the box is drawn).</summary>
        public static bool NoSky;

        /// <summary>The full-size pass with the rain curtains, the fog and the rainbow is not drawn.</summary>
        public static bool NoAir;

        /// <summary>No cloud shadows: no shadow map, no cookie on the sun.</summary>
        public static bool NoShadows;

        /// <summary>The wet ground pass is not drawn.</summary>
        public static bool NoWet;

        /// <summary>The rain streaks near the camera, their splashes and their lamp light are not drawn.</summary>
        public static bool NoDrops;

        // ---- what really drew: reset by the bench as it applies a case ------------------------------------------------

        /// <summary>The air pass has something to draw (before <see cref="NoAir"/>).</summary>
        public static bool AirDrew;

        /// <summary>The rain streaks draw.</summary>
        public static bool DropsDrew;

        /// <summary>Wheel spray draws.</summary>
        public static bool SprayDrew;

        /// <summary>Smoother clouds' marches, counted from the start of the session.</summary>
        public static int TemporalMarches;

        /// <summary>The column map's reads and the main thread's ms in them, counted from the start of the session.</summary>
        public static int ColumnReads;
        public static double ColumnMs;

        public static void ClearCuts()
        {
            Hide = NoSky = NoAir = NoShadows = NoWet = NoDrops = false;
        }

        public static void ClearDrawn()
        {
            AirDrew = DropsDrew = SprayDrew = false;
        }
    }
}
