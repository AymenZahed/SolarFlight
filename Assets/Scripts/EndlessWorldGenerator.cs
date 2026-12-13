using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SolarFlight
{
    public class EndlessWorldGenerator : MonoBehaviour
    {
        [Header("Player & Infinite 2D Grid")]
        public Transform playerTransform;
        public Transform horizonBackdrop;
        public float horizonLeadDistance = 460f;
        public float tileSize = 80f;
        public int tilesRadiusX = 2;
        public int tilesBehindZ = 1;
        public int tilesAheadZ = 5;

        // Spread the cost of creating/destroying tiles over several frames so
        // crossing a tile boundary never produces a single-frame hitch.
        private const int MaxTileCreatesPerFrame = 2;
        private const int MaxTileDestroysPerFrame = 4;

        [Header("Materials")]
        public Material desertGroundMaterial;
        public Material trackStreakMaterial;

        [Header("User Models (Floor & Trees)")]
        public GameObject forestFloorPatchPrefab;
        public GameObject[] treePrefabs;
        public GameObject[] grassPrefabs;

        [Header("Obstacles & Accents")]
        public GameObject obeliskPrefab;
        public GameObject tiltedPillarPrefab;
        public GameObject pyramidPrefab;
        public GameObject hollowDiamondPrefab;
        public GameObject steppedPrismPrefab;
        public GameObject[] rockPrefabs;

        [Header("Pickups")]
        public GameObject crystalDiamondPrefab;
        public GameObject boostPadPrefab;
        public float pickupFlightHeight = 2.1f;

        [Header("Difficulty Progression")]
        [Tooltip("Distance (metres) at which each difficulty stage begins.")]
        public float stage2Distance = 900f;
        public float stage3Distance = 2200f;
        public float stage4Distance = 4200f;
        [Tooltip("Chance that a normal tile spawns an obstacle pattern, per stage.")]
        [Range(0f, 1f)] public float stage1ObstacleChance = 0.55f;
        [Range(0f, 1f)] public float stage2ObstacleChance = 0.72f;
        [Range(0f, 1f)] public float stage3ObstacleChance = 0.86f;
        [Range(0f, 1f)] public float stage4ObstacleChance = 0.96f;

        [Header("Environment Zones")]
        public bool useZones = true;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _mpb;

        private readonly Dictionary<Vector2Int, GameObject> _activeTiles = new Dictionary<Vector2Int, GameObject>();
        private readonly List<Vector2Int> _removeKeys = new List<Vector2Int>();
        private Vector2Int _lastCenterTile = new Vector2Int(int.MinValue, int.MinValue);

        private struct PendingRemoval
        {
            public Vector2Int Key;
            public GameObject Go;
        }

        private readonly Queue<Vector2Int> _pendingSpawns = new Queue<Vector2Int>();
        private readonly HashSet<Vector2Int> _queuedSpawns = new HashSet<Vector2Int>();
        private readonly Queue<PendingRemoval> _pendingRemovals = new Queue<PendingRemoval>();
        private readonly HashSet<Vector2Int> _queuedRemovals = new HashSet<Vector2Int>();

        private static Mesh _cubeMesh;
        private static Mesh _quadMesh;

        private void Awake()
        {
            // Keep the generated world intentionally lean for smooth mobile framerates,
            // even if an older serialized scene still has the larger values.
            tilesRadiusX = Mathf.Clamp(tilesRadiusX, 1, 2);
            tilesBehindZ = Mathf.Clamp(tilesBehindZ, 0, 1);
            tilesAheadZ = Mathf.Clamp(tilesAheadZ, 3, 6);
        }

        public void BuildPreviewChunksInEditor()
        {
            ClearAllTilesImmediate();
            _lastCenterTile = Vector2Int.zero;
            for (int gx = -2; gx <= 2; gx++)
            {
                for (int gz = -1; gz <= 4; gz++)
                {
                    SpawnTile(new Vector2Int(gx, gz));
                }
            }
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void ClearAllTilesImmediate()
        {
            _pendingSpawns.Clear();
            _queuedSpawns.Clear();
            _pendingRemovals.Clear();
            _queuedRemovals.Clear();
            _activeTiles.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                SafeDestroy(transform.GetChild(i).gameObject);
            }
        }

        public void ResetWorld(float startZ)
        {
            ClearAllTilesImmediate();
            int startGz = Mathf.RoundToInt(startZ / tileSize);
            _lastCenterTile = new Vector2Int(0, startGz);
            // Build the initial ring synchronously so the world is never empty
            // when a run (re)starts; deferred work is only for in-flight travel.
            SyncTilesAround(_lastCenterTile, true);
        }

        private void Update()
        {
            if (playerTransform == null) return;

            if (horizonBackdrop != null)
            {
                horizonBackdrop.position = new Vector3(
                    playerTransform.position.x,
                    0f,
                    playerTransform.position.z + horizonLeadDistance
                );
            }

            Vector2Int currentTile = new Vector2Int(
                Mathf.RoundToInt(playerTransform.position.x / tileSize),
                Mathf.RoundToInt(playerTransform.position.z / tileSize)
            );

            if (currentTile != _lastCenterTile)
            {
                _lastCenterTile = currentTile;
                SyncTilesAround(currentTile, false);
            }

            ProcessPendingWork();
        }

        private bool IsWithinRange(Vector2Int coord, Vector2Int center)
        {
            return coord.x >= center.x - tilesRadiusX && coord.x <= center.x + tilesRadiusX
                && coord.y >= center.y - tilesBehindZ && coord.y <= center.y + tilesAheadZ;
        }

        private void SyncTilesAround(Vector2Int center, bool immediate)
        {
            int minX = center.x - tilesRadiusX;
            int maxX = center.x + tilesRadiusX;
            int minZ = center.y - tilesBehindZ;
            int maxZ = center.y + tilesAheadZ;

            _removeKeys.Clear();
            foreach (var kvp in _activeTiles)
            {
                var k = kvp.Key;
                if (k.x < minX || k.x > maxX || k.y < minZ || k.y > maxZ)
                {
                    if (immediate)
                    {
                        SafeDestroy(kvp.Value);
                        _removeKeys.Add(k);
                    }
                    else if (_queuedRemovals.Add(k))
                    {
                        _pendingRemovals.Enqueue(new PendingRemoval { Key = k, Go = kvp.Value });
                    }
                }
            }
            for (int i = 0; i < _removeKeys.Count; i++)
            {
                _activeTiles.Remove(_removeKeys[i]);
            }

            // Iterate near-to-far so the closest tiles are requested first.
            for (int gz = minZ; gz <= maxZ; gz++)
            {
                for (int gx = minX; gx <= maxX; gx++)
                {
                    var key = new Vector2Int(gx, gz);
                    if (_activeTiles.ContainsKey(key) || _queuedRemovals.Contains(key))
                    {
                        continue;
                    }

                    if (immediate)
                    {
                        SpawnTile(key);
                    }
                    else if (!_queuedSpawns.Contains(key))
                    {
                        _queuedSpawns.Add(key);
                        _pendingSpawns.Enqueue(key);
                    }
                }
            }
        }

        private void ProcessPendingWork()
        {
            int destroyed = 0;
            while (destroyed < MaxTileDestroysPerFrame && _pendingRemovals.Count > 0)
            {
                var removal = _pendingRemovals.Dequeue();
                _queuedRemovals.Remove(removal.Key);

                if (removal.Go == null) continue;
                if (!_activeTiles.TryGetValue(removal.Key, out var current) || current != removal.Go) continue;
                // The player may have turned back into this tile before we got to
                // it; cancel the destroy instead of making it pop away.
                if (IsWithinRange(removal.Key, _lastCenterTile)) continue;

                _activeTiles.Remove(removal.Key);
                SafeDestroy(removal.Go);
                destroyed++;
            }

            int created = 0;
            while (created < MaxTileCreatesPerFrame && _pendingSpawns.Count > 0)
            {
                var coord = _pendingSpawns.Dequeue();
                _queuedSpawns.Remove(coord);

                if (_activeTiles.ContainsKey(coord)) continue;
                if (!IsWithinRange(coord, _lastCenterTile)) continue;

                SpawnTile(coord);
                created++;
            }
        }

        private void SpawnTile(Vector2Int coord)
        {
            // Center tile (0,0) spans [-40..+40, -40..+40] around origin
            var tile = new GameObject($"Tile_{coord.x}_{coord.y}");
            tile.transform.SetParent(transform, false);
            tile.transform.position = new Vector3((coord.x - 0.5f) * tileSize, 0f, (coord.y - 0.5f) * tileSize);

            float worldCenterZ = (coord.y - 0.5f) * tileSize;
            float distance = Mathf.Max(0f, worldCenterZ);
            int stage = GetStage(distance);

            ZoneSample zone;
            if (useZones)
            {
                DesertZoneSystem.Evaluate(distance, out zone);
            }
            else
            {
                zone.zone = DesertZone.OpenDesert;
                zone.groundTint = new Color(0.56f, 0.49f, 0.44f);
                zone.treeDensity = 1f;
                zone.rockDensity = 1f;
                zone.grassDensity = 1f;
                zone.edgeRockBias = 0f;
            }

            // Deterministic per-tile RNG; never mutates UnityEngine.Random.
            int seed = unchecked(coord.x * 73856093 ^ coord.y * 19349663 ^ 1337);
            var rng = new DeterministicRandom(seed);

            BuildGroundSlab(tile.transform, coord, zone.groundTint);

            bool introCenter = coord.x == 0 && (coord.y == 0 || coord.y == -1);
            bool introAhead = coord.x == 0 && coord.y == 1;

            PopulateScenery(tile.transform, ref rng, zone, introCenter || introAhead);

            if (introAhead)
            {
                SpawnIntroSightline(tile.transform);
            }
            else if (!introCenter)
            {
                PopulatePattern(tile.transform, coord, stage, ref rng);
            }

            _activeTiles[coord] = tile;
        }

        private int GetStage(float distance)
        {
            if (distance >= stage4Distance) return 4;
            if (distance >= stage3Distance) return 3;
            if (distance >= stage2Distance) return 2;
            return 1;
        }

        private float GetObstacleChance(int stage)
        {
            switch (stage)
            {
                case 4: return stage4ObstacleChance;
                case 3: return stage3ObstacleChance;
                case 2: return stage2ObstacleChance;
                default: return stage1ObstacleChance;
            }
        }

        private static Mesh GetCachedPrimitiveMesh(PrimitiveType type, ref Mesh cache)
        {
            if (cache == null)
            {
                var temp = GameObject.CreatePrimitive(type);
                cache = temp.GetComponent<MeshFilter>().sharedMesh;
                SafeDestroy(temp);
            }
            return cache;
        }

        private static Mesh CubeMesh => GetCachedPrimitiveMesh(PrimitiveType.Cube, ref _cubeMesh);
        private static Mesh QuadMesh => GetCachedPrimitiveMesh(PrimitiveType.Quad, ref _quadMesh);

        private void BuildGroundSlab(Transform parent, Vector2Int coord, Color tint)
        {
            float half = tileSize * 0.5f;

            // Reuse a single cube mesh instead of CreatePrimitive() per tile.
            // No collider is needed: the ground is never part of collision checks.
            var ground = new GameObject("DesertGround");
            ground.transform.SetParent(parent, false);
            ground.transform.localPosition = new Vector3(half, -0.5f, half);
            ground.transform.localScale = new Vector3(tileSize, 1f, tileSize);
            var gmf = ground.AddComponent<MeshFilter>();
            gmf.sharedMesh = CubeMesh;
            var gmr = ground.AddComponent<MeshRenderer>();
            gmr.sharedMaterial = desertGroundMaterial;
            gmr.shadowCastingMode = ShadowCastingMode.Off;
            if (desertGroundMaterial != null)
            {
                // Per-tile tint blends the desert zones without creating material instances.
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, tint);
                gmr.SetPropertyBlock(_mpb);
            }

            // Subtle longitudinal guide streaks across every infinite tile
            if (trackStreakMaterial != null)
            {
                float[] lineXs = { 22f, 58f };
                foreach (float lx in lineXs)
                {
                    var line = new GameObject("LaneLine");
                    line.transform.SetParent(parent, false);
                    line.transform.localPosition = new Vector3(lx, 0.02f, half);
                    line.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    line.transform.localScale = new Vector3(0.16f, tileSize, 1f);
                    var lmf = line.AddComponent<MeshFilter>();
                    lmf.sharedMesh = QuadMesh;
                    var lmr = line.AddComponent<MeshRenderer>();
                    lmr.sharedMaterial = trackStreakMaterial;
                    lmr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // Blend user's ForestFloor scan patches flush into the ground
            if (forestFloorPatchPrefab != null && ((coord.x + coord.y) & 1) == 0)
            {
                var floorScan = Instantiate(forestFloorPatchPrefab, parent);
                floorScan.transform.localPosition = new Vector3(half, -0.35f, half);
                floorScan.transform.localRotation = Quaternion.Euler(0f, (Mathf.Abs(coord.x) % 4) * 90f, 0f);
                floorScan.transform.localScale = new Vector3(0.95f, 0.05f, 0.95f);
            }
        }

        private void PopulateScenery(Transform parent, ref DeterministicRandom rng, ZoneSample zone, bool keepCenterRunwayClear)
        {
            float half = tileSize * 0.5f;

            // Trees (User's Tree_A & Tree_B) - density driven by the desert zone.
            if (treePrefabs != null && treePrefabs.Length > 0)
            {
                int treeCount = Mathf.RoundToInt(rng.Range(1.5f, 3.2f) * Mathf.Max(0f, zone.treeDensity));
                if (keepCenterRunwayClear) treeCount = Mathf.Min(treeCount, 2);
                for (int i = 0; i < treeCount; i++)
                {
                    var prefab = treePrefabs[rng.Range(0, treePrefabs.Length)];
                    if (prefab == null) continue;
                    float x = rng.Range(5f, tileSize - 5f);
                    if (keepCenterRunwayClear && x > 18f && x < 62f)
                    {
                        x = (x < 40f) ? rng.Range(4f, 16f) : rng.Range(64f, 76f);
                    }
                    float z = rng.Range(5f, tileSize - 5f);
                    float s = rng.Range(0.75f, 1.3f);
                    var tree = Instantiate(prefab, parent);
                    tree.transform.localPosition = new Vector3(x, 0f, z);
                    tree.transform.localRotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
                    tree.transform.localScale = Vector3.one * s;
                }
            }

            // Grass tufts
            if (grassPrefabs != null && grassPrefabs.Length > 0)
            {
                int grassCount = Mathf.RoundToInt(rng.Range(2f, 4f) * Mathf.Max(0f, zone.grassDensity));
                for (int i = 0; i < grassCount; i++)
                {
                    var gPrefab = grassPrefabs[rng.Range(0, grassPrefabs.Length)];
                    if (gPrefab == null) continue;
                    float x = rng.Range(4f, tileSize - 4f);
                    if (keepCenterRunwayClear && x > 22f && x < 58f)
                    {
                        x = (x < 40f) ? rng.Range(4f, 20f) : rng.Range(60f, 76f);
                    }
                    float z = rng.Range(4f, tileSize - 4f);
                    var grass = Instantiate(gPrefab, parent);
                    grass.transform.localPosition = new Vector3(x, 0f, z);
                    grass.transform.localRotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
                    grass.transform.localScale = Vector3.one * rng.Range(0.9f, 1.5f);
                    foreach (var r in grass.GetComponentsInChildren<Renderer>())
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            // Low-poly rocks
            if (rockPrefabs != null && rockPrefabs.Length > 0)
            {
                int rockCount = keepCenterRunwayClear
                    ? 0
                    : Mathf.RoundToInt(rng.Range(1f, 3f) * Mathf.Max(0f, zone.rockDensity));
                for (int i = 0; i < rockCount; i++)
                {
                    var rPrefab = rockPrefabs[rng.Range(0, rockPrefabs.Length)];
                    if (rPrefab == null) continue;
                    float x = rng.Range(6f, tileSize - 6f);
                    float z = rng.Range(6f, tileSize - 6f);
                    var rock = Instantiate(rPrefab, parent);
                    rock.transform.localPosition = new Vector3(x, -0.1f, z);
                    rock.transform.localRotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
                    rock.transform.localScale = new Vector3(rng.Range(0.8f, 1.5f), rng.Range(0.7f, 1.3f), rng.Range(0.8f, 1.5f));
                }

                // Canyon zones get large flanking boulders that suggest rock walls
                // without ever blocking the flight corridor.
                if (!keepCenterRunwayClear && zone.edgeRockBias > 0.2f)
                {
                    int walls = Mathf.RoundToInt(zone.edgeRockBias * 3f);
                    for (int i = 0; i < walls; i++)
                    {
                        var rPrefab = rockPrefabs[rng.Range(0, rockPrefabs.Length)];
                        if (rPrefab == null) continue;
                        float side = (i % 2 == 0) ? -1f : 1f;
                        float lane = side * rng.Range(29f, 35f);
                        var wall = Instantiate(rPrefab, parent);
                        wall.transform.localPosition = new Vector3(half + lane, -0.2f, rng.Range(8f, tileSize - 8f));
                        wall.transform.localRotation = Quaternion.Euler(0f, rng.Range(0f, 360f), 0f);
                        float s = rng.Range(2.2f, 3.6f);
                        wall.transform.localScale = new Vector3(s, s * rng.Range(1.1f, 1.8f), s);
                    }
                }
            }
        }

        private void SpawnIntroSightline(Transform parent)
        {
            // Tile (0,1) center is local (40, 0, 40) -> world (0, 0, 80)
            SpawnObstacle(obeliskPrefab, parent, new Vector3(24f, 0f, 24f), Quaternion.identity, 1.1f);
            SpawnObstacle(tiltedPillarPrefab, parent, new Vector3(56f, 0f, 34f), Quaternion.Euler(0f, 0f, 12f), 1.0f);
            SpawnObstacle(pyramidPrefab, parent, new Vector3(18f, 0f, 12f), Quaternion.identity, 1.0f);
            SpawnObstacle(hollowDiamondPrefab, parent, new Vector3(49f, 0f, 54f), Quaternion.Euler(0f, 15f, 0f), 1.0f);

            SpawnBoostPad(parent, new Vector3(28f, 0.1f, 12f), true);
            SpawnCrystal(parent, new Vector3(40f, pickupFlightHeight, 28f));
            SpawnCrystal(parent, new Vector3(52f, pickupFlightHeight, 44f));
        }

        private void PopulatePattern(Transform parent, Vector2Int coord, int stage, ref DeterministicRandom rng)
        {
            if (rng.NextFloat() > GetObstacleChance(stage))
            {
                // Breathing-room tile: a lone crystal keeps the run rewarding
                // without adding obstacle density.
                if (crystalDiamondPrefab != null && rng.NextFloat() < 0.5f)
                {
                    SpawnCrystal(parent, new Vector3(tileSize * 0.5f + rng.Range(-8f, 8f), pickupFlightHeight, rng.Range(24f, 60f)));
                }
                return;
            }

            var pattern = ObstaclePatternLibrary.Pick(stage, ref rng);
            if (pattern == null) return;

            float half = tileSize * 0.5f;

            for (int i = 0; i < pattern.obstacles.Length; i++)
            {
                var o = pattern.obstacles[i];
                var prefab = GetObstaclePrefab(o.kind);
                if (prefab == null) continue;
                SpawnObstacle(prefab, parent, new Vector3(half + o.lane, o.lift, o.z), Quaternion.Euler(0f, o.yaw, 0f), o.scale);
            }

            for (int i = 0; i < pattern.pickups.Length; i++)
            {
                var p = pattern.pickups[i];
                if (p.isBoost)
                {
                    SpawnBoostPad(parent, new Vector3(half + p.lane, 0.1f, p.z), false);
                }
                else
                {
                    SpawnCrystal(parent, new Vector3(half + p.lane, pickupFlightHeight, p.z));
                }
            }
        }

        private GameObject GetObstaclePrefab(ObstacleKind kind)
        {
            switch (kind)
            {
                case ObstacleKind.Obelisk: return obeliskPrefab;
                case ObstacleKind.TiltedPillar: return tiltedPillarPrefab;
                case ObstacleKind.Pyramid: return pyramidPrefab;
                case ObstacleKind.HollowDiamond: return hollowDiamondPrefab;
                case ObstacleKind.SteppedPrism: return steppedPrismPrefab;
                default: return null;
            }
        }

        private GameObject SpawnObstacle(GameObject prefab, Transform parent, Vector3 localPos, Quaternion localRot, float scale)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private void SpawnCrystal(Transform parent, Vector3 localPos)
        {
            if (crystalDiamondPrefab == null) return;
            var go = Instantiate(crystalDiamondPrefab, parent);
            go.transform.localPosition = localPos;
        }

        private void SpawnBoostPad(Transform parent, Vector3 localPos, bool withCrystalAbove)
        {
            if (boostPadPrefab != null)
            {
                var pad = Instantiate(boostPadPrefab, parent);
                pad.transform.localPosition = localPos;
            }
            if (withCrystalAbove && crystalDiamondPrefab != null)
            {
                SpawnCrystal(parent, new Vector3(localPos.x, pickupFlightHeight, localPos.z));
            }
        }
    }
}
