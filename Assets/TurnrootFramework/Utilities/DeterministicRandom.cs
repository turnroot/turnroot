namespace Turnroot.Utilities
{
    public static class DeterministicRandom
    {
        private static System.Random _rng;
        public static bool IsInitialized => _rng != null;

        private static void EnsureInitialized()
        {
            if (IsInitialized)
            {
                return;
            }
        }

        public static void Initialize(int seed) => _rng = new System.Random(seed);
        public static void Reset() => _rng = null;
        public static float Value
        {
            get
            {
                EnsureInitialized();
                return IsInitialized ? (float)_rng.NextDouble() : UnityEngine.Random.value;
            }
        }

        public static float Range(float min, float max)
        {
            EnsureInitialized();
            return IsInitialized ? (float)((_rng.NextDouble() * (max - min)) + min) : UnityEngine.Random.Range(min, max);
        }

        public static int Range(int min, int max)
        {
            EnsureInitialized();
            return IsInitialized ? _rng.Next(min, max) : UnityEngine.Random.Range(min, max);
        }
    }
}
