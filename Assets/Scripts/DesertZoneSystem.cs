using UnityEngine;

namespace SolarFlight
{
    /// <summary>
    /// Small, allocation-free deterministic PRNG. Used instead of UnityEngine.Random
    /// so per-tile generation never touches (or is affected by) the global RNG state.
    /// </summary>
    public struct DeterministicRandom
    {
        private uint _state;

        public DeterministicRandom(int seed)
        {
            _state = (uint)seed | 1u;
        }

        public uint NextUInt()
        {
            // xorshift32
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }

        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }
    }

    public enum DesertZone
    {
        OpenDesert = 0,
        RockyDesert = 1,
        AncientMonoliths = 2,
        Canyon = 3,
        SolarRuins = 4
    }

    /// <summary>
    /// Art + density description for one environmental zone. Values are blended
    /// across zone boundaries so the world never changes abruptly at a tile edge.
    /// </summary>
    public struct ZoneProfile
    {
        public DesertZone zone;
        public float length;
        public Color groundTint;
        public float treeDensity;
        public float rockDensity;
        public float grassDensity;
        public float edgeRockBias;

        public ZoneProfile(DesertZone zone, float length, Color groundTint,
            float treeDensity, float rockDensity, float grassDensity, float edgeRockBias)
        {
            this.zone = zone;
            this.length = length;
            this.groundTint = groundTint;
            this.treeDensity = treeDensity;
            this.rockDensity = rockDensity;
            this.grassDensity = grassDensity;
            this.edgeRockBias = edgeRockBias;
        }
    }

    public struct ZoneSample
    {
        public DesertZone zone;
        public Color groundTint;
        public float treeDensity;
        public float rockDensity;
        public float grassDensity;
        public float edgeRockBias;
        /// <summary>Zone we are blending toward (equals zone when not in a blend band).</summary>
        public DesertZone neighbourZone;
        /// <summary>0 outside a blend band, up to 0.5 at the exact boundary.</summary>
        public float neighbourWeight;
    }

    /// <summary>
    /// Deterministic, looping zone layout for the endless run. The same world Z
    /// always maps to the same zone, so tiles are reproducible.
    /// </summary>
    public static class DesertZoneSystem
    {
        public const float BlendBand = 260f;

        public static readonly ZoneProfile[] Profiles =
        {
            // Open desert: warm sand, a few trees, sparse rocks.
            new ZoneProfile(DesertZone.OpenDesert, 1600f, new Color(0.60f, 0.52f, 0.45f),
                1.10f, 0.70f, 1.10f, 0.00f),
            // Rocky desert: browner, many boulders.
            new ZoneProfile(DesertZone.RockyDesert, 1600f, new Color(0.54f, 0.45f, 0.38f),
                0.45f, 1.90f, 0.55f, 0.20f),
            // Ancient monoliths: cooler grey, almost no vegetation.
            new ZoneProfile(DesertZone.AncientMonoliths, 1600f, new Color(0.47f, 0.43f, 0.42f),
                0.18f, 1.25f, 0.20f, 0.10f),
            // Canyon: red rock, large flanking walls.
            new ZoneProfile(DesertZone.Canyon, 1600f, new Color(0.62f, 0.41f, 0.31f),
                0.10f, 1.40f, 0.25f, 1.00f),
            // Solar ruins: golden sand scattered with old geometry.
            new ZoneProfile(DesertZone.SolarRuins, 1600f, new Color(0.60f, 0.48f, 0.35f),
                0.22f, 1.05f, 0.45f, 0.30f)
        };

        private static readonly float[] CycleStarts = BuildCycleStarts();
        private static readonly float CycleLength = BuildCycleLength();

        private static float[] BuildCycleStarts()
        {
            var starts = new float[Profiles.Length];
            float acc = 0f;
            for (int i = 0; i < Profiles.Length; i++)
            {
                starts[i] = acc;
                acc += Profiles[i].length;
            }
            return starts;
        }

        private static float BuildCycleLength()
        {
            float acc = 0f;
            for (int i = 0; i < Profiles.Length; i++) acc += Profiles[i].length;
            return Mathf.Max(1f, acc);
        }

        private static int IndexAt(float phase)
        {
            for (int i = Profiles.Length - 1; i >= 0; i--)
            {
                if (phase >= CycleStarts[i]) return i;
            }
            return 0;
        }

        /// <summary>
        /// Samples the zone at a world-Z distance, smoothly blending the art and
        /// density values across the boundary band.
        /// </summary>
        public static void Evaluate(float worldZ, out ZoneSample sample)
        {
            float phase = Mathf.Repeat(worldZ, CycleLength);
            int cur = IndexAt(phase);
            int prev = (cur + Profiles.Length - 1) % Profiles.Length;
            int next = (cur + 1) % Profiles.Length;

            ZoneProfile a = Profiles[cur];
            ZoneProfile b = Profiles[cur];
            float k = 1f; // 0 = previous zone, 1 = current zone

            float into = phase - CycleStarts[cur];
            float remaining = a.length - into;
            float half = BlendBand * 0.5f;

            if (into < half)
            {
                b = Profiles[prev];
                k = 0.5f + 0.5f * Mathf.SmoothStep(0f, 1f, into / half);
            }
            else if (remaining < half)
            {
                b = Profiles[next];
                k = 0.5f + 0.5f * Mathf.SmoothStep(0f, 1f, remaining / half);
            }

            // Blend FROM b (neighbour) TO a (current) as k goes 0 -> 1.
            sample.zone = a.zone;
            sample.groundTint = Color.Lerp(b.groundTint, a.groundTint, k);
            sample.treeDensity = Mathf.Lerp(b.treeDensity, a.treeDensity, k);
            sample.rockDensity = Mathf.Lerp(b.rockDensity, a.rockDensity, k);
            sample.grassDensity = Mathf.Lerp(b.grassDensity, a.grassDensity, k);
            sample.edgeRockBias = Mathf.Lerp(b.edgeRockBias, a.edgeRockBias, k);
            sample.neighbourZone = b.zone;
            sample.neighbourWeight = Mathf.Clamp01(1f - k);
        }
    }
}
