using UnityEngine;
using VolumetricClouds.Sky;

namespace VolumetricClouds.Bench
{
    /// <summary>
    /// Where the clouds, the fog and the rain have drifted to: held before a run, put back as each case begins (so every
    /// case draws the same clouds) and at the end (so the player's sky is where it was).
    /// </summary>
    internal static class BenchSky
    {
        private static double _windX, _windZ, _shiftX, _shiftZ, _clock, _fogX, _fogZ;
        private static float _boil, _fogAmount;
        private static Vector3 _fall;
        private static bool _held;

        public static void Hold()
        {
            _windX = CloudWind.X;
            _windZ = CloudWind.Z;
            _shiftX = CloudWind.ShiftX;
            _shiftZ = CloudWind.ShiftZ;
            _clock = CloudLifecycle.Clock;
            _fogX = CloudFog.OffsetX;
            _fogZ = CloudFog.OffsetZ;
            _boil = CloudFog.Boil;
            _fogAmount = CloudFog.Amount;
            _fall = CloudRain.FallOffset;
            WetMap.BenchHold();
            _held = true;
        }

        /// <summary>A case begins: the drifts back, no fog left over, and the wet map to start from the wetness it is fed.</summary>
        public static void Rewind(bool fed)
        {
            Drifts(0f);
            if (fed)
                WetMap.BenchReseed();
        }

        public static void GiveBack()
        {
            if (!_held)
                return;
            _held = false;
            Drifts(_fogAmount);
            CloudRain.BenchGiveBack();
            WetMap.BenchGiveBack();
        }

        private static void Drifts(float fogAmount)
        {
            CloudWind.Restore(_windX, _windZ);
            CloudWind.SetShift(_shiftX, _shiftZ);
            CloudLifecycle.Restore(_clock);
            CloudFog.Restore(_fogX, _fogZ, _boil, fogAmount);
            CloudRain.RestoreFall(_fall);
        }
    }
}
