using System;

namespace ArknightsPlinko.Core
{
    public sealed class DeterministicRng
    {
        private readonly Random _random;

        public DeterministicRng(int seed)
        {
            _random = new Random(seed);
        }

        public float NextFloat(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }

        public int NextRange(int minInclusive, int maxExclusive)
        {
            return _random.Next(minInclusive, maxExclusive);
        }
    }
}
