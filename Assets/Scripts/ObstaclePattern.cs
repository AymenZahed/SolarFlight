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

    /// <summary>
    /// Which environmental zones a pattern is allowed to appear in. Zones are a
    /// soft filter: if no pattern matches the current zone the library falls back
    /// to stage-only selection so the world is never left without content.
    /// </summary>
    [System.Flags]
    public enum ZoneMask
    {
        None = 0,
        OpenDesert = 1 << 0,
        RockyDesert = 1 << 1,
        AncientMonoliths = 1 << 2,
        Canyon = 1 << 3,
        SolarRuins = 1 << 4,
        All = OpenDesert | RockyDesert | AncientMonoliths | Canyon | SolarRuins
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
        public int id;
        public string displayName;
        public int minStage;
        public int maxStage;
        public float difficulty;
        public ZoneMask zones = ZoneMask.All;
        [Tooltip("Metres of clear forward view the player needs to read and execute this pattern.")]
        public float minReactionDistance = 30f;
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

        public ObstaclePattern WithZones(ZoneMask mask)
        {
            zones = mask;
            return this;
        }

        public ObstaclePattern WithReaction(float metres)
        {
            minReactionDistance = metres;
            return this;
        }

        public bool Supports(DesertZone zone)
        {
            return (zones & ObstaclePatternLibrary.MaskFor(zone)) != 0;
        }

        public bool IsEligible(int stage)
        {
            return stage >= minStage && stage <= maxStage;
        }

        public bool IsValid(float laneLimit, float minZ, float maxZ, float requiredGap, out string reason)
        {
            return IsValid(laneLimit, minZ, maxZ, requiredGap,
                ObstaclePatternLibrary.ObstacleHalfWidth,
                ObstaclePatternLibrary.AircraftHalfWidth,
                ObstaclePatternLibrary.ReferenceSpeed,
                ObstaclePatternLibrary.ReferenceLateralSpeed,
                out reason);
        }

        /// <summary>
        /// Fairness check. It rejects anything that is not navigable in principle:
        /// every obstacle must stay inside the playable band and z window, closely
        /// grouped obstacles must leave a flyable gap, and at least one continuous
        /// corridor must connect every row of the formation, taking the aircraft's
        /// lateral speed and the row spacing (reaction time) into account.
        /// </summary>
        public bool IsValid(float laneLimit, float minZ, float maxZ, float requiredGap,
            float obstacleHalfWidth, float aircraftHalfWidth, float referenceSpeed,
            float lateralSpeed, out string reason)
        {
            reason = null;
            if (obstacles.Length == 0)
            {
                // Pickup-only "breather" patterns are allowed; they still have to be
                // placed inside the playable band and z window.
                if (pickups.Length == 0)
                {
                    reason = displayName + ": has no obstacles or pickups";
                    return false;
                }
                for (int i = 0; i < pickups.Length; i++)
                {
                    if (Mathf.Abs(pickups[i].lane) > laneLimit || pickups[i].z < minZ || pickups[i].z > maxZ)
                    {
                        reason = $"{displayName}: pickup {i} outside the playable band";
                        return false;
                    }
                }
                return true;
            }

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

            if (minReactionDistance <= 0f)
            {
                reason = displayName + ": minReactionDistance must be positive";
                return false;
            }

            // Group obstacles into rows (same local Z within a small tolerance).
            const float rowTolerance = 6f;
            var rows = new List<PatternRow>(obstacles.Length);
            var used = new bool[obstacles.Length];
            for (int i = 0; i < obstacles.Length; i++)
            {
                if (used[i]) continue;
                float zSum = 0f;
                int count = 0;
                var row = new PatternRow();
                for (int j = 0; j < obstacles.Length; j++)
                {
                    if (used[j]) continue;
                    if (Mathf.Abs(obstacles[j].z - obstacles[i].z) > rowTolerance) continue;
                    used[j] = true;
                    row.lanes.Add(obstacles[j].lane);
                    zSum += obstacles[j].z;
                    count++;
                }
                row.z = zSum / Mathf.Max(1, count);
                row.lanes.Sort();
                rows.Add(row);
            }
            rows.Sort((a, b) => a.z.CompareTo(b.z));

            float minimumCorridor = aircraftHalfWidth * 2f + 1.6f;
            var rowCorridors = new List<List<Corridor>>(rows.Count);
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                for (int k = 1; k < row.lanes.Count; k++)
                {
                    float gap = row.lanes[k] - row.lanes[k - 1];
                    if (gap < requiredGap)
                    {
                        reason = $"{displayName}: row near z={row.z:F0} has a {gap:F1}m gap (< {requiredGap}m)";
                        return false;
                    }
                }

                var corridors = BuildCorridors(row.lanes, laneLimit, obstacleHalfWidth, minimumCorridor);
                if (corridors.Count == 0)
                {
                    reason = $"{displayName}: row near z={row.z:F0} has no flyable corridor";
                    return false;
                }
                rowCorridors.Add(corridors);
            }

            // The first row must be reachable from the flight centreline within the
            // pattern's declared reaction distance.
            float approachTime = minReactionDistance / Mathf.Max(1f, referenceSpeed);
            float approachShift = lateralSpeed * approachTime * 0.85f;
            var centre = new Corridor { min = 0f, max = 0f };
            bool firstRowReachable = false;
            var firstRow = rowCorridors[0];
            for (int c = 0; c < firstRow.Count; c++)
            {
                if (IntervalGap(centre, firstRow[c]) <= approachShift + 0.01f)
                {
                    firstRowReachable = true;
                    break;
                }
            }
            if (!firstRowReachable)
            {
                reason = $"{displayName}: first row needs more than {approachShift:F1}m within its reaction distance";
                return false;
            }

            // Cross-row reachability: the player must be able to move from at least
            // one corridor in a row to a corridor in the next row within the time
            // the row spacing allows at reference speed.
            var reachable = rowCorridors[0];
            for (int r = 1; r < rows.Count; r++)
            {
                float dz = Mathf.Max(0.01f, rows[r].z - rows[r - 1].z);
                float time = dz / Mathf.Max(1f, referenceSpeed);
                float maxShift = lateralSpeed * time * 0.85f;
                var next = new List<Corridor>(rowCorridors[r].Count);
                var nextRow = rowCorridors[r];
                for (int c = 0; c < nextRow.Count; c++)
                {
                    for (int p = 0; p < reachable.Count; p++)
                    {
                        if (IntervalGap(reachable[p], nextRow[c]) <= maxShift + 0.01f)
                        {
                            next.Add(nextRow[c]);
                            break;
                        }
                    }
                }

                if (next.Count == 0)
                {
                    reason = $"{displayName}: row near z={rows[r].z:F0} is unreachable (needs >{maxShift:F1}m lateral shift)";
                    return false;
                }
                reachable = next;
            }

            return true;
        }

        private sealed class PatternRow
        {
            public float z;
            public readonly List<float> lanes = new List<float>(4);
        }

        private struct Corridor
        {
            public float min;
            public float max;
        }

        private static List<Corridor> BuildCorridors(List<float> lanes, float laneLimit,
            float obstacleHalfWidth, float minWidth)
        {
            var corridors = new List<Corridor>(lanes.Count + 1);
            float cursor = -laneLimit;
            for (int i = 0; i < lanes.Count; i++)
            {
                float left = lanes[i] - obstacleHalfWidth;
                float right = lanes[i] + obstacleHalfWidth;
                if (left - cursor >= minWidth)
                {
                    corridors.Add(new Corridor
                    {
                        min = cursor,
                        max = Mathf.Min(left, laneLimit)
                    });
                }
                cursor = Mathf.Max(cursor, right);
            }
            if (laneLimit - cursor >= minWidth)
            {
                corridors.Add(new Corridor { min = cursor, max = laneLimit });
            }
            return corridors;
        }

        private static float IntervalGap(Corridor a, Corridor b)
        {
            if (a.max < b.min) return b.min - a.max;
            if (b.max < a.min) return a.min - b.max;
            return 0f;
        }
    }

    public static class ObstaclePatternLibrary
    {
        public const float LaneLimit = 25f;
        public const float MinZ = 10f;
        public const float MaxZ = 68f;
        public const float RequiredGap = 8f;

        // Fairness reference values, kept in sync with PlayerAircraftController.
        public const float AircraftHalfWidth = 1.3f;
        public const float ObstacleHalfWidth = 1.7f;
        public const float ReferenceSpeed = 86f;
        public const float ReferenceLateralSpeed = 40f;

        private static List<ObstaclePattern> _patterns;
        private static readonly List<int> _candidates = new List<int>(32);

        public static IReadOnlyList<ObstaclePattern> Patterns
        {
            get
            {
                if (_patterns == null) Build();
                return _patterns;
            }
        }

        public static ZoneMask MaskFor(DesertZone zone)
        {
            switch (zone)
            {
                case DesertZone.OpenDesert: return ZoneMask.OpenDesert;
                case DesertZone.RockyDesert: return ZoneMask.RockyDesert;
                case DesertZone.AncientMonoliths: return ZoneMask.AncientMonoliths;
                case DesertZone.Canyon: return ZoneMask.Canyon;
                case DesertZone.SolarRuins: return ZoneMask.SolarRuins;
                default: return ZoneMask.All;
            }
        }

        /// <summary>
        /// Deterministic, zone-aware pattern choice with light repetition control
        /// (the two previously used patterns are avoided when alternatives exist).
        /// </summary>
        public static ObstaclePattern Pick(int stage, DesertZone zone, int previousId, int secondPreviousId,
            ref DeterministicRandom rng)
        {
            var patterns = Patterns;
            _candidates.Clear();

            for (int pass = 0; pass < 2; pass++)
            {
                _candidates.Clear();
                bool useZone = pass == 0;
                for (int i = 0; i < patterns.Count; i++)
                {
                    var p = patterns[i];
                    if (!p.IsEligible(stage)) continue;
                    if (useZone && !p.Supports(zone)) continue;
                    _candidates.Add(i);
                }
                if (_candidates.Count > 0) break;
            }

            if (_candidates.Count == 0)
            {
                // Final safety net: any pattern at all.
                return patterns[rng.Range(0, patterns.Count)];
            }

            bool canAvoidRepeat = _candidates.Count > 2;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var choice = patterns[_candidates[rng.Range(0, _candidates.Count)]];
                if (!canAvoidRepeat || (choice.id != previousId && choice.id != secondPreviousId))
                {
                    return choice;
                }
            }

            return patterns[_candidates[rng.Range(0, _candidates.Count)]];
        }

        private static void Build()
        {
            _patterns = new List<ObstaclePattern>();

            // ---------- Stage 1: beginner, wide corridors ----------
            Add(new ObstaclePattern("Open Slalom", 1, 2, 0.15f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert)
                .WithReaction(36f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -18f, 30f),
                    new PatternObstacle(ObstacleKind.Obelisk, 18f, 62f))
                .WithPickups(
                    new PatternPickup(false, -18f, 46f),
                    new PatternPickup(false, 18f, 46f)));

            Add(new ObstaclePattern("Pillar Gate", 1, 2, 0.20f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.Canyon)
                .WithReaction(34f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -14f, 40f, -12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 14f, 40f, 12f))
                .WithPickups(new PatternPickup(false, 0f, 40f)));

            Add(new ObstaclePattern("Pyramid Drift", 1, 2, 0.18f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.SolarRuins)
                .WithReaction(34f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Pyramid, -12f, 36f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 16f, 64f))
                .WithPickups(new PatternPickup(false, 0f, 50f)));

            Add(new ObstaclePattern("Crystal Run", 1, 2, 0.10f)
                .WithZones(ZoneMask.All)
                .WithReaction(30f)
                .WithPickups(
                    new PatternPickup(false, -6f, 30f),
                    new PatternPickup(false, 6f, 52f),
                    new PatternPickup(true, 0f, 68f)));

            Add(new ObstaclePattern("Lone Sentinel", 1, 2, 0.12f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.Canyon)
                .WithReaction(38f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, 8f, 42f))
                .WithPickups(new PatternPickup(false, -8f, 42f)));

            // ---------- Stage 2: intermediate ----------
            Add(new ObstaclePattern("Twin Diamonds", 2, 3, 0.35f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.SolarRuins)
                .WithReaction(32f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -16f, 32f, 20f, 1.05f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 16f, 32f, -20f, 1.05f))
                .WithPickups(
                    new PatternPickup(false, 0f, 32f),
                    new PatternPickup(true, 0f, 64f)));

            Add(new ObstaclePattern("Staggered Monoliths", 2, 3, 0.40f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.AncientMonoliths)
                .WithReaction(32f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -20f, 28f, 0f, 1.05f),
                    new PatternObstacle(ObstacleKind.Obelisk, 20f, 56f, 0f, 1.05f))
                .WithPickups(
                    new PatternPickup(false, 0f, 42f),
                    new PatternPickup(false, 0f, 64f)));

            Add(new ObstaclePattern("Pyramid Cluster", 2, 3, 0.45f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.SolarRuins)
                .WithReaction(30f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Pyramid, -22f, 34f),
                    new PatternObstacle(ObstacleKind.Pyramid, 0f, 30f),
                    new PatternObstacle(ObstacleKind.Pyramid, 22f, 38f))
                .WithPickups(new PatternPickup(false, 11f, 60f)));

            Add(new ObstaclePattern("Pillar Alley", 2, 3, 0.42f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.Canyon)
                .WithReaction(28f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -18f, 30f, -10f),
                    new PatternObstacle(ObstacleKind.Obelisk, 0f, 52f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 18f, 66f, 10f))
                .WithPickups(
                    new PatternPickup(true, 0f, 40f),
                    new PatternPickup(false, -12f, 58f)));

            Add(new ObstaclePattern("Alternating Steps", 2, 3, 0.44f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.SolarRuins)
                .WithReaction(28f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.SteppedPrism, -18f, 24f),
                    new PatternObstacle(ObstacleKind.Pyramid, 18f, 44f),
                    new PatternObstacle(ObstacleKind.Obelisk, -18f, 64f))
                .WithPickups(
                    new PatternPickup(false, 0f, 34f),
                    new PatternPickup(false, 0f, 54f)));

            Add(new ObstaclePattern("High-Low Sentinels", 2, 3, 0.38f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.Canyon | ZoneMask.SolarRuins)
                .WithReaction(30f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -16f, 30f, 0f, 1.25f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 16f, 54f, 20f, 0.9f))
                .WithPickups(new PatternPickup(false, 0f, 42f)));

            // ---------- Stage 3: advanced ----------
            Add(new ObstaclePattern("Narrow Gate", 3, 4, 0.60f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.Canyon | ZoneMask.SolarRuins)
                .WithReaction(28f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -11f, 34f),
                    new PatternObstacle(ObstacleKind.Obelisk, 11f, 34f))
                .WithPickups(
                    new PatternPickup(false, 0f, 34f),
                    new PatternPickup(true, 0f, 66f)));

            Add(new ObstaclePattern("Diamond Weave", 3, 4, 0.65f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.SolarRuins)
                .WithReaction(26f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -20f, 26f, 15f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 0f, 48f, -15f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 20f, 66f, 15f))
                .WithPickups(
                    new PatternPickup(false, 10f, 37f),
                    new PatternPickup(false, -10f, 59f)));

            Add(new ObstaclePattern("Prism Wall", 3, 4, 0.70f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.Canyon | ZoneMask.SolarRuins)
                .WithReaction(26f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.SteppedPrism, -24f, 40f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, -8f, 40f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 8f, 40f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 24f, 40f))
                .WithPickups(new PatternPickup(false, 0f, 62f)));

            Add(new ObstaclePattern("Gauntlet", 3, 4, 0.68f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.Canyon | ZoneMask.SolarRuins)
                .WithReaction(24f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -18f, 24f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 14f, 40f, -12f),
                    new PatternObstacle(ObstacleKind.Pyramid, -6f, 58f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 20f, 64f))
                .WithPickups(new PatternPickup(false, 0f, 56f)));

            Add(new ObstaclePattern("Twin Walls", 3, 4, 0.66f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.Canyon | ZoneMask.SolarRuins)
                .WithReaction(26f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.SteppedPrism, -18f, 28f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 10f, 28f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, -8f, 58f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 20f, 58f))
                .WithPickups(new PatternPickup(false, 0f, 43f)));

            Add(new ObstaclePattern("Corridor Shift", 3, 4, 0.62f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.Canyon)
                .WithReaction(26f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -20f, 22f, -10f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, -4f, 38f, 10f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 12f, 54f, -10f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 22f, 68f, 10f))
                .WithPickups(new PatternPickup(false, -12f, 30f)));

            // ---------- Stage 4: expert ----------
            Add(new ObstaclePattern("Tight Slalom", 4, 4, 0.85f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.Canyon)
                .WithReaction(22f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.TiltedPillar, -22f, 20f, -12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, -6f, 38f, 12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 10f, 56f, -12f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 22f, 68f, 12f))
                .WithPickups(new PatternPickup(false, 0f, 47f)));

            Add(new ObstaclePattern("Diamond Arch", 4, 4, 0.80f)
                .WithZones(ZoneMask.RockyDesert | ZoneMask.AncientMonoliths | ZoneMask.SolarRuins)
                .WithReaction(26f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -24f, 30f, 20f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 24f, 30f, -20f),
                    new PatternObstacle(ObstacleKind.Pyramid, 0f, 64f))
                .WithPickups(
                    new PatternPickup(false, 0f, 30f),
                    new PatternPickup(true, 0f, 50f)));

            Add(new ObstaclePattern("Monolith Maze", 4, 4, 0.90f)
                .WithZones(ZoneMask.OpenDesert | ZoneMask.AncientMonoliths | ZoneMask.SolarRuins)
                .WithReaction(20f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -20f, 22f),
                    new PatternObstacle(ObstacleKind.Obelisk, 0f, 34f),
                    new PatternObstacle(ObstacleKind.Obelisk, 20f, 46f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, -12f, 60f, 10f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 12f, 66f, -10f))
                .WithPickups(
                    new PatternPickup(false, -6f, 52f),
                    new PatternPickup(false, 6f, 52f)));

            Add(new ObstaclePattern("Final Gauntlet", 4, 4, 0.92f)
                .WithZones(ZoneMask.All)
                .WithReaction(20f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.Obelisk, -20f, 18f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, 16f, 32f, -12f),
                    new PatternObstacle(ObstacleKind.Pyramid, -4f, 46f),
                    new PatternObstacle(ObstacleKind.SteppedPrism, 20f, 58f),
                    new PatternObstacle(ObstacleKind.TiltedPillar, -14f, 66f, 10f))
                .WithPickups(new PatternPickup(false, 0f, 40f)));

            Add(new ObstaclePattern("Ruin Arc", 4, 4, 0.78f)
                .WithZones(ZoneMask.AncientMonoliths | ZoneMask.SolarRuins)
                .WithReaction(28f)
                .WithObstacles(
                    new PatternObstacle(ObstacleKind.HollowDiamond, -22f, 28f, 20f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 0f, 44f, -20f),
                    new PatternObstacle(ObstacleKind.HollowDiamond, 22f, 60f, 20f))
                .WithPickups(
                    new PatternPickup(false, -11f, 36f),
                    new PatternPickup(false, 11f, 52f)));
        }

        private static void Add(ObstaclePattern pattern)
        {
            if (!pattern.IsValid(LaneLimit, MinZ, MaxZ, RequiredGap, out string reason))
            {
                Debug.LogWarning("[SolarFlight] Rejected obstacle pattern: " + reason);
                return;
            }
            pattern.id = _patterns.Count;
            _patterns.Add(pattern);
        }
    }
}
