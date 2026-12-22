using System;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// The ragged line along which a pack tears. Pure maths (no Unity types), so it can be tested:
    /// the body and the torn-off strip both ask the same function, which is why their edges fit like puzzle pieces.
    /// </summary>
    public static class TearEdge
    {
        /// <summary>Teeth of the main profile across the pack width.</summary>
        public const float CoarseTeeth = 34f;

        /// <summary>Teeth of the fine profile mixed in on top.</summary>
        public const float FineTeeth = 91f;

        /// <summary>
        /// Offset of the cut at position <paramref name="u"/> (0 = left edge, 1 = right edge), from -1 to 1.
        /// The same seed always gives the same edge; another seed gives another tear.
        /// </summary>
        public static float Jag(float u, int seed)
        {
            float value = 0.65f * Noise(u * CoarseTeeth, seed) + 0.35f * Noise(u * FineTeeth, seed + 17);
            return Math.Max(-1f, Math.Min(1f, value));
        }

        // Straight lines between random points: sharp teeth, not rolling hills (foil tears in points).
        private static float Noise(float x, int seed)
        {
            int i = (int)Math.Floor(x);
            float f = x - i;
            float a = Hash(i, seed), b = Hash(i + 1, seed);
            return a + (b - a) * f;
        }

        // A small integer hash, mapped to -1..1.
        private static float Hash(int i, int seed)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + seed * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 32767.5f - 1f;
            }
        }
    }
}
