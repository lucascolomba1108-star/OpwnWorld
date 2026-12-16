using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Deterministic PRNG (splitmix64). Its state is part of the save, so a loaded game continues the same sequence.</summary>
    public class Rng
    {
        public long state = 0x1234567;

        public Rng() { }
        public Rng(long seed) { state = seed; }

        ulong NextU()
        {
            unchecked
            {
                ulong z = (ulong)(state += unchecked((long)0x9E3779B97F4A7C15UL));
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Uniform in [0,1).</summary>
        public float Value() => (NextU() >> 40) / (float)(1 << 24);
        public int Range(int minInclusive, int maxExclusive) =>
            maxExclusive <= minInclusive ? minInclusive : minInclusive + (int)(NextU() % (ulong)(maxExclusive - minInclusive));
        public float Range(float a, float b) => a + (b - a) * Value();
        public bool Chance(float p) => Value() < p;
        public T Pick<T>(IList<T> list) => list.Count == 0 ? default : list[Range(0, list.Count)];
        /// <summary>Symmetric noise in [-amp, amp], triangular distribution (cheap bell shape).</summary>
        public float Noise(float amp) => (Value() + Value() - 1f) * amp;

        /// <summary>Stateless hash to [0,1): stable per (a,b) pair; used for visual/abstract choices that must not consume RNG state.</summary>
        public static float Hash01(long a, long b)
        {
            unchecked
            {
                ulong z = (ulong)a * 0x9E3779B97F4A7C15UL + (ulong)b * 0xC2B2AE3D27D4EB4FUL + 0x165667B19E3779F9UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z >> 40) / (float)(1 << 24);
            }
        }

        public static long StableHash(string s)
        {
            unchecked
            {
                long h = 1469598103934665603L;
                foreach (char c in s) { h ^= c; h *= 1099511628211L; }
                return h;
            }
        }
    }

    public static class MathUtil
    {
        /// <summary>
        /// Removes a key and leaves the dictionary as one that never had it. A plain Remove keeps a hole that the next
        /// key fills, so a game that went on and the same game loaded from its save would list their keys in different
        /// orders, and whatever walks the dictionary would then differ between the two.
        /// </summary>
        public static bool Drop<T>(ref System.Collections.Generic.Dictionary<string, T> dict, string key)
        {
            if (dict == null || key == null || !dict.Remove(key)) return false;
            var fresh = new System.Collections.Generic.Dictionary<string, T>(dict.Count);
            foreach (var kv in dict) fresh.Add(kv.Key, kv.Value);
            dict = fresh;
            return true;
        }

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Clamp100(float v) => Clamp(v, 0f, 100f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static double Round2(double v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    }
}
