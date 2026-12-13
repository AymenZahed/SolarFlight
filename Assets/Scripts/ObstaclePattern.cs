using System.Collections.Generic;
using UnityEngine;

namespace SolarFlight
{
    public enum ObstacleKind
    {
        Obelisk,
        TiltedPillar,
        Pyramid,
        HollowDiamond,
        SteppedPrism
    }

    [System.Serializable]
    public struct PatternObstacle
    {
        public ObstacleKind kind;
        public float lane;   // metres relative to the tile centre line
        public float z;      // local Z inside the tile
        public float yaw;
        public float scale;
        public float lift;   // vertical offset (0 = on the ground)

        public PatternObstacle(ObstacleKind kind, float lane, float z, float yaw = 0f, float scale = 1f, float lift = 0f)
        {
            this.kind = kind;
            this.lane = lane;
            this.z = z;
            this.yaw = yaw;
            this.scale = scale;
            this.lift = lift;
        }
    }

    [System.Serializable]
    public struct PatternPickup
    {
        public bool isBoost;
        public float lane;
        public float z;

        public PatternPickup(bool isBoost, float lane, float z)
        {
            this.isBoost = isBoost;
            this.lane = lane;
            this.z = z;
        }
    }

    /// <summary>
    /// A hand-authored, reusable obstacle formation. Each pattern guarantees a
    /// readable corridor and is validated before it is ever used in the world.
    /// </summary>
    public class ObstaclePattern
    {
        public string displayName;
        public int minStage;
        public int maxStage;
        public float difficulty;
        public PatternObstacle[] obstacles = System.Array.Empty<PatternObstacle>();
        public PatternPickup[] pickups = System.Array.Empty<PatternPickup>();

        public ObstaclePattern(string name, int minStage, int maxStage, float difficulty)
        {
            displayName = name;
            this.minStage = minStage;
            this.maxStage = maxStage;
            this.difficulty = difficulty;
        }

        public ObstaclePattern WithObstacles(params PatternObstacle[] obs)
        {
            obstacles = obs;
            return this;
        }

        public ObstaclePattern WithPickups(params PatternPickup[] p)
        {
            pickups = p;
            return this;
        }

        public bool IsEligible(int stage)
        {
            return stage >= minStage && stage <= maxStage;
        }

        /// <summary>
        /// Fairness check: every obstacle sits inside the playable band, and every
        /// closely-spaced row leaves at least <paramref name="requiredGap"/> metres
        /// between adjacent obstacles (a passable corridor).
        /// </summary>
        public bool IsValid(float laneLimit, float minZ, float maxZ, float requiredGap, out string reason)
        {
            reason = null;
            for (int i = 0; i < obstacles.Length; i++)
            {
                var o = obstacles[i];
                if (Mathf.Abs(o.lane) > laneLimit)
                {
                    reason = $"{displayName}: obstacle {i} lane {o.lane} exceeds +/-{laneLimit}";
                    return false;
                }
                if (o.z < minZ || o.z > maxZ)
                {
                    reason = $"{displayName}: obstacle {i} z {o.z} outside [{minZ},{maxZ}]";
                    return false;
                }
                if (o.scale <= 0f)
                {
                    reason = $"{displayName}: obstacle {i} has non-positive scale";
                    return false;
                }
            }

            const float rowTolerance = 6f;
            var rowLanes = new List<float>(obstacles.Length);
            for (int i = 0; i < obstacles.Length; i++)
            {
                rowLanes.Clear();
                for (int j = 0; j < obstacles.Length; j++)
                {
                    if (Mathf.Abs(obstacles[i].z - obstacles[j].z) <= rowTolerance)
                    {
                        rowLanes.Add(obstacles[j].lane);
                    }
                }

                if (rowLanes.Count < 2) continue;
                rowLanes.Sort();
                for (int k = 1; k < rowLanes.Count; k++)
                {
                    float gap = rowLanes[k] - rowLanes[k - 1];
                    if (gap < requiredGap)
                    {
                        reason = $"{displayName}: row near z={obstacles[i].z:F0} has a {gap:F1}m gap (< {requiredGap}m)";
                        return false;
                    }
                }
            }

            return true;
        }
    }

    public static class ObstaclePatternLibrary
    {
        public const float LaneLimit = 25f;
        public const float MinZ = 8f;
        public const float MaxZ = 72f;
        public const float RequiredGap = 8f;

        private static List<ObstaclePattern> _patterns;

        public static IReadOnlyList<ObstaclePattern> Patterns
        {
            get
            {
                if (_patterns == null) Build();
                return _patterns;
            }
        }

        public static ObstaclePattern Pick(int stage, ref DeterministicRandom rng)
        {
            var patterns = Patterns;
            int eligible = 0;
            for (int i = 0; i < patterns.Count; i++)
            {
                if (patterns[i].IsEligible(stage)) eligible++;
            }

            if (eligible == 0)
            {
                // Never leave the player with no content: fall back to any pattern.
                return patterns[rng.Range(0, patterns.Count)];
            }

            int target = rng.Range(0, eligible);
            for (int i = 0; i < patterns.Count; i++)
            {
                if (!patterns[i].IsEligible(stage)) continue;
                if (target-- == 0) return patterns[i];
            }
            return patterns[0];
        }

        private static void Build()
        {
            _patterns = new List<ObstaclePattern>();

            // ---------- Stage 1: beginner, wide corridors ----------
            Add(new ObstaclePattern("Open Slalom", 1, 2, 0.15f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -18f, 30f),
                    new PatternObstacle(ObstacleKind.Obelisk, 18f, 62f))
                .WithPickups(
                    new PatternPickup(false, -18f, 46f),
                    new PatternPickup(false, 18f, 46f)));

            Add(new ObstaclePattern("Pillar Gate", 1, 2, 0.20f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -14f, 40f, -12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 14f, 40f, 12f))
                .WithPickups(new PatternPickup(false, 0f, 40f)));

            Add(new ObstaclePattern("Pyramid Drift", 1, 2, 0.18f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Pyramid, -12f, 36f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 16f, 64f))
                .WithPickups(new PatternPickup(false, 0f, 50f)));

            Add(new ObstaclePattern("Crystal Run", 1, 2, 0.10f)
                .WithPickups(
                    new PatternPickup(false, -6f, 30f),
                    new PatternPickup(false, 6f, 52f),
                    new PatternPickup(true, 0f, 68f)));

            // ---------- Stage 2: intermediate ----------
            Add(new ObstaclePattern("Twin Diamonds", 2, 3, 0.35f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -16f, 32f, 20f, 1.05f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 16f, 32f, -20f, 1.05f))
                .WithPickups(
                    new PatternPickup(false, 0f, 32f),
                    new PatternPickup(true, 0f, 64f)));

            Add(new ObstaclePattern("Staggered Monoliths", 2, 3, 0.40f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -20f, 28f, 0f, 1.05f),
                    new PatternObstacle(ObstacleKind.Obelisk, 20f, 56f, 0f, 1.05f))
                .WithPickups(
                    new PatternPickup(false, 0f, 42f),
                    new PatternPickup(false, 0f, 70f)));

            Add(new ObstaclePattern("Pyramid Cluster", 2, 3, 0.45f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Pyramid, -22f, 34f),
                    new PatternObstacle(ObstacleKind.Pyramid, 0f, 30f),
                    new PatternObstacle(ObstacleKind.Pyramid, 22f, 38f))
                .WithPickups(new PatternPickup(false, 11f, 60f)));

            Add(new ObstaclePattern("Pillar Alley", 2, 3, 0.42f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -18f, 30f, -10f),
                    new PatternObstacle(ObstacleKind.Obelisk, 0f, 52f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 18f, 70f, 10f))
                .WithPickups(
                    new PatternPickup(true, 0f, 40f),
                    new PatternPickup(false, -12f, 58f)));

            // ---------- Stage 3: advanced ----------
            Add(new ObstaclePattern("Narrow Gate", 3, 4, 0.60f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -11f, 34f),
                    new PatternObstacle(ObstacleKind.Obelisk, 11f, 34f))
                .WithPickups(
                    new PatternPickup(false, 0f, 34f),
                    new PatternPickup(true, 0f, 66f)));

            Add(new ObstaclePattern("Diamond Weave", 3, 4, 0.65f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -20f, 26f, 15f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 0f, 48f, -15f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 20f, 70f, 15f))
                .WithPickups(
                    new PatternPickup(false, 10f, 37f),
                    new PatternPickup(false, -10f, 59f)));

            Add(new ObstaclePattern("Prism Wall", 3, 4, 0.70f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.SteppedPrism, -24f, 40f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, -8f, 40f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 8f, 40f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 24f, 40f))
                .WithPickups(new PatternPickup(false, 0f, 62f)));

            Add(new ObstaclePattern("Gauntlet", 3, 4, 0.68f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -18f, 24f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 14f, 40f, -12f),
                    new PatternObstacle(ObstacleKind.Pyramid, -6f, 58f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 20f, 72f))
                .WithPickups(new PatternPickup(false, 0f, 66f)));

            // ---------- Stage 4: expert ----------
            Add(new ObstaclePattern("Tight Slalom", 4, 4, 0.85f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -22f, 20f, -12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, -6f, 38f, 12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 10f, 56f, -12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 22f, 70f, 12f))
                .WithPickups(new PatternPickup(false, 0f, 47f)));

            Add(new ObstaclePattern("Diamond Arch", 4, 4, 0.80f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -24f, 30f, 20f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 24f, 30f, -20f),
                    new PatternObstacle(ObstacleKind.Pyramid, 0f, 64f))
                .WithPickups(
                    new PatternPickup(false, 0f, 30f),
                    new PatternPickup(true, 0f, 50f)));

            Add(new ObstaclePattern("Monolith Maze", 4, 4, 0.90f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -20f, 22f),
                    new PatternObstacle(ObstacleKind.Obelisk, 0f, 34f),
                    new PatternObstacle(ObstacleKind.Obelisk, 20f, 46f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, -12f, 60f, 10f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 12f, 72f, -10f))
                .WithPickups(
                    new PatternPickup(false, -6f, 52f),
                    new PatternPickup(false, 6f, 52f)));
        }

        private static void Add(ObstaclePattern pattern)
        {
            if (!pattern.IsValid(LaneLimit, MinZ, MaxZ, RequiredGap, out string reason))
            {
                Debug.LogWarning("[SolarFlight] Rejected obstacle pattern: " + reason);
                return;
            }
            _patterns.Add(pattern);
        }
    }
}
