namespace VolumetricClouds.Bench
{
    /// <summary>
    /// The one place the mod reads the game's four weather numbers on this branch: the bench's while it feeds some, the
    /// game's own otherwise. The game's weather is never written, by the bench either.
    /// </summary>
    internal static class BenchWeather
    {
        /// <summary>The four values below are read in place of the game's.</summary>
        public static bool Feeding;

        public static float FedRain, FedCloud, FedFog, FedWetness;

        public static float Rain(WeatherManager weather)
        {
            return Feeding ? FedRain : weather.m_currentRain;
        }

        public static float Cloud(WeatherManager weather)
        {
            return Feeding ? FedCloud : weather.m_currentCloud;
        }

        public static float Fog(WeatherManager weather)
        {
            return Feeding ? FedFog : weather.m_currentFog;
        }

        public static float Wetness(WeatherManager weather)
        {
            return Feeding ? FedWetness : weather.m_groundWetness;
        }

        public static void Feed(float rain, float wetness, float fog, float cloud)
        {
            FedRain = rain;
            FedWetness = wetness;
            FedFog = fog;
            FedCloud = cloud;
            Feeding = true;
        }

        public static void Stop()
        {
            Feeding = false;
        }
    }
}
