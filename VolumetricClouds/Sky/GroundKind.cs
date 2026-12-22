namespace VolumetricClouds.Sky
{
    /// <summary>
    /// What kind of ground a spot is: how dusty it is in a strong wind (<see cref="WindDebris"/>). The values
    /// are stored nowhere: append freely.
    /// </summary>
    public enum GroundKind
    {
        Dust = 0,
        Water = 1,
        Sand = 2,
        Forest = 3,
        Field = 4,
        City = 5,
        Snow = 6,
    }

    /// <summary>
    /// Tells the kind of ground from the game's numbers. Pure: the game's data is read by
    /// <see cref="GroundUnder"/>, which hands them to <see cref="Classify"/>.
    /// </summary>
    public static class GroundLook
    {
        /// <summary>A cell's byte (0..255) from this up counts as that kind of ground.</summary>
        public const int Enough = 48;

        /// <summary>Water this deep (metres) is water; shallower is shore.</summary>
        public const float WaterDepth = 1f;

        /// <summary>
        /// The kind of ground from what the game knows about a spot: the water's depth over it, a
        /// winter map, its natural resources (NaturalResourceManager: sand, shore, forest, trees,
        /// fertile land; 0..255) and the surface painted on the terrain (TerrainManager: pavement,
        /// gravel, fields; 0..255). The first that applies, in that order.
        /// </summary>
        public static GroundKind Classify(float waterDepth, bool winter, int sand, int shore, int forest, int trees,
                                          int fertility, int pavement, int gravel, int field)
        {
            if (waterDepth >= WaterDepth)
                return GroundKind.Water;
            if (winter)
                return GroundKind.Snow;
            if (pavement >= Enough || gravel >= Enough)
                return GroundKind.City;
            if (sand >= Enough || shore >= Enough)
                return GroundKind.Sand;
            if (forest >= Enough || trees >= Enough)
                return GroundKind.Forest;
            if (field >= Enough || fertility >= Enough)
                return GroundKind.Field;
            return GroundKind.Dust;
        }
    }
}
