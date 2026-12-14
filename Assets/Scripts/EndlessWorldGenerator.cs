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

        [Header("Pattern Flow")]
        [Tooltip("Only the centre flight corridor spawns obstacle patterns and pickups; side tiles stay pure scenery.")]
        public bool patternsCenterCorridorOnly = true;
        [Tooltip("Minimum world-space distance kept between the end of one pattern and the start of the next.")]
        public float patternMinGap = 38f;
        [Tooltip("Chance that a spawned pattern is mirrored left/right for variety.")]
        [Range(0f, 1f)] public float patternMirrorChance = 0.5f;

        [Header("Environment Zones")]
        public bool useZones = true;

        [Header("Zone Landmarks")]
        [Tooltip("Spawn large, non-colliding zone scenery (monoliths, canyon walls, ruins).")]
        public bool useZoneLandmarks = true;
        [Range(0f, 1f)] public float landmarkChance = 0.42f;
        [Tooltip("How strongly neighbouring-zone structures blend in near a zone boundary.")]
        public float landmarkTransitionBias = 1.3f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _mpb;

        private int _lastPatternId = -1;
        private int _secondLastPatternId = -1;
        private float _lastPatternEndWorldZ = float.NegativeInfinity;

        private MeshRenderer[] _backdropRenderers;
        private Color[] _backdropBaseColors;
        private MaterialPropertyBlock _backdropMpb;
        private float _backdropTintTimer;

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
            CacheBackdrop();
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
            _lastPatternId = -1;
            _secondLastPatternId = -1;
            _lastPatternEndWorldZ = float.NegativeInfinity;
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

            // Subtle horizon recolour as the player travels between zones. Throttled
            // so it costs almost nothing and never flickers frame to frame.
            _backdropTintTimer -= Time.deltaTime;
            if (_backdropTintTimer <= 0f)
            {
                _backdropTintTimer = 0.25f;
                UpdateBackdropTint(playerTransform.position.z);
            }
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

            ZoneSample zone = default;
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
                zone.neighbourZone = DesertZone.OpenDesert;
                zone.neighbourWeight = 0f;
            }

            // Deterministic per-tile RNG; never mutates UnityEngine.Random.
            int seed = unchecked(coord.x * 73856093 ^ coord.y * 19349663 ^ 1337);
            var rng = new DeterministicRandom(seed);

            BuildGroundSlab(tile.transform, coord, zone.groundTint);

            bool gameplayColumn = !patternsCenterCorridorOnly || coord.x == 0;
            bool introCenter = coord.x == 0 && (coord.y == 0 || coord.y == -1);
            bool introAhead = coord.x == 0 && coord.y == 1;

            PopulateScenery(tile.transform, ref rng, zone, introCenter || introAhead);
            PopulateZoneLandmarks(tile.transform, ref rng, zone, introCenter || introAhead);

            if (gameplayColumn && introAhead)
            {
                SpawnIntroSightline(tile.transform);
            }
            else if (gameplayColumn && !introCenter)
            {
                PopulatePattern(tile.transform, stage, zone, worldCenterZ - tileSize * 0.5f, ref rng);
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

        /// <summary>
        /// Builds large, readable zone landmarks from the existing obstacle meshes.
        /// They are purely decorative: colliders are disabled and they are pushed
        /// outside the flight band so they can never create an unfair obstacle.
        /// Near a boundary the neighbouring zone's structures blend in gradually.
        /// </summary>
        private void PopulateZoneLandmarks(Transform parent, ref DeterministicRandom rng, ZoneSample zone, bool keepClear)
        {
            if (!useZoneLandmarks || keepClear) return;
            if (rng.NextFloat() > landmarkChance) return;

            DesertZone style = zone.zone;
            if (zone.neighbourWeight > 0f && rng.NextFloat() < zone.neighbourWeight * landmarkTransitionBias)
            {
                style = zone.neighbourZone;
            }

            float half = tileSize * 0.5f;
            float side = rng.NextFloat() < 0.5f ? -1f : 1f;
            float x = half + side * rng.Range(33f, 39f);
            float z = rng.Range(12f, tileSize - 12f);

            switch (style)
            {
                case DesertZone.OpenDesert:
                    if (rng.NextFloat() < 0.55f)
                    {
                        if (obeliskPrefab == null) break;
                        float s = rng.Range(1.3f, 1.9f);
                        SpawnDecoration(obeliskPrefab, parent, new Vector3(x, 0f, z),
                            Quaternion.Euler(0f, rng.Range(0f, 360f), 0f),
                            new Vector3(s * 0.8f, s * 1.6f, s * 0.8f));
                    }
                    else
                    {
                        SpawnLandmarkRocks(parent, ref rng, x, z, rng.Range(1, 3), 1.6f, 2.6f);
                    }
                    break;

                case DesertZone.RockyDesert:
                    SpawnLandmarkRocks(parent, ref rng, x, z, rng.Range(2, 5), 2.0f, 3.4f);
                    break;

                case DesertZone.AncientMonoliths:
                {
                    int count = rng.Range(1, 4);
                    for (int i = 0; i < count; i++)
                    {
                        var prefab = (rng.NextFloat() < 0.6f || tiltedPillarPrefab == null) ? obeliskPrefab : tiltedPillarPrefab;
                        if (prefab == null) break;
                        float dx = i == 0 ? 0f : rng.Range(-3f, 3f);
                        float dz = i == 0 ? 0f : rng.Range(-16f, 16f);
                        float sxz = rng.Range(1.4f, 2.3f);
                        float sy = rng.Range(3.0f, 5.2f);
                        SpawnDecoration(prefab, parent,
                            new Vector3(Mathf.Clamp(x + dx, 3f, tileSize - 3f), 0f, Mathf.Clamp(z + dz, 8f, tileSize - 8f)),
                            Quaternion.Euler(0f, rng.Range(0f, 360f), 0f),
                            new Vector3(sxz, sy, sxz));
                    }
                    break;
                }

                case DesertZone.Canyon:
                {
                    // Solid-looking walls on both flanks sell the canyon depth.
                    for (int i = 0; i < 2; i++)
                    {
                        float sSide = i == 0 ? -1f : 1f;
                        float wallX = half + sSide * rng.Range(33f, 39f);
                        float wallZ = z + rng.Range(-10f, 10f);
                        SpawnLandmarkRocks(parent, ref rng, wallX, wallZ, 2, 3.0f, 5.0f);
                    }
                    break;
                }

                case DesertZone.SolarRuins:
                {
                    int count = rng.Range(2, 5);
                    for (int i = 0; i < count; i++)
                    {
                        var prefab = i % 3 == 0 ? obeliskPrefab
                            : (i % 3 == 1 ? hollowDiamondPrefab : steppedPrismPrefab);
                        if (prefab == null) continue;
                        float sSide = (i % 2 == 0) ? 1f : -1f;
                        float rx = half + sSide * rng.Range(32f, 40f);
                        float rz = Mathf.Clamp(z + rng.Range(-18f, 18f), 8f, tileSize - 8f);
                        float s = rng.Range(1.6f, 2.6f);
                        SpawnDecoration(prefab, parent, new Vector3(rx, 0f, rz),
                            Quaternion.Euler(0f, rng.Range(15f, 55f), 0f),
                            new Vector3(s, s * rng.Range(1.1f, 1.8f), s));
                    }
                    break;
                }
            }
        }

        private void SpawnLandmarkRocks(Transform parent, ref DeterministicRandom rng, float x, float z,
            int count, float minScale, float maxScale)
        {
            if (rockPrefabs == null || rockPrefabs.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var prefab = rockPrefabs[rng.Range(0, rockPrefabs.Length)];
                if (prefab == null) continue;
                float s = rng.Range(minScale, maxScale);
                SpawnDecoration(prefab, parent,
                    new Vector3(Mathf.Clamp(x + rng.Range(-5f, 5f), 2f, tileSize - 2f), -0.1f,
                        Mathf.Clamp(z + rng.Range(-7f, 7f), 6f, tileSize - 6f)),
                    Quaternion.Euler(0f, rng.Range(0f, 360f), 0f),
                    new Vector3(s, s * rng.Range(0.8f, 1.6f), s));
            }
        }

        private GameObject SpawnDecoration(GameObject prefab, Transform parent, Vector3 localPos,
            Quaternion localRot, Vector3 localScale)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.tag = "Untagged";
            SetLayerRecursive(go, 0);
            DisableCollidersRecursive(go);
            return go;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
            }
        }

        private static void DisableCollidersRecursive(GameObject go)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.enabled = false;
            var body = go.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                DisableCollidersRecursive(t.GetChild(i).gameObject);
            }
        }

        private void CacheBackdrop()
        {
            if (horizonBackdrop == null) return;
            _backdropRenderers = horizonBackdrop.GetComponentsInChildren<MeshRenderer>(true);
            if (_backdropRenderers == null || _backdropRenderers.Length == 0) return;

            _backdropBaseColors = new Color[_backdropRenderers.Length];
            for (int i = 0; i < _backdropRenderers.Length; i++)
            {
                var mat = _backdropRenderers[i].sharedMaterial;
                _backdropBaseColors[i] = mat != null && mat.HasProperty(BaseColorId)
                    ? mat.GetColor(BaseColorId)
                    : Color.white;
            }
            _backdropMpb = new MaterialPropertyBlock();
            _backdropTintTimer = 0f;
        }

        private void UpdateBackdropTint(float worldZ)
        {
            if (!useZones) return;
            if (_backdropRenderers == null)
            {
                CacheBackdrop();
                if (_backdropRenderers == null) return;
            }

            DesertZoneSystem.Evaluate(Mathf.Max(0f, worldZ), out ZoneSample zone);
            Color horizonTint = Color.Lerp(new Color(0.46f, 0.39f, 0.38f), zone.groundTint, 0.55f);
            for (int i = 0; i < _backdropRenderers.Length; i++)
            {
                var renderer = _backdropRenderers[i];
                if (renderer == null) continue;
                Color color = Color.Lerp(_backdropBaseColors[i], horizonTint, 0.6f);
                color.a = _backdropBaseColors[i].a;
                _backdropMpb.Clear();
                _backdropMpb.SetColor(BaseColorId, color);
                renderer.SetPropertyBlock(_backdropMpb);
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

        private void PopulatePattern(Transform parent, int stage, ZoneSample zone, float tileStartZ, ref DeterministicRandom rng)
        {
            if (rng.NextFloat() > GetObstacleChance(stage))
            {
                // Breathing-room tile: a lone pickup keeps the run rewarding
                // without adding obstacle density.
                SpawnBreather(parent, ref rng);
                return;
            }

            // Near a zone boundary, patterns from the neighbouring zone gradually
            // take over instead of switching instantly at the tile edge.
            DesertZone patternZone = zone.zone;
            if (zone.neighbourWeight > 0f && rng.NextFloat() < zone.neighbourWeight * landmarkTransitionBias)
            {
                patternZone = zone.neighbourZone;
            }

            var pattern = ObstaclePatternLibrary.Pick(stage, patternZone, _lastPatternId, _secondLastPatternId, ref rng);
            if (pattern == null) return;

            float firstZ = float.MaxValue;
            float lastZ = float.MinValue;
            for (int i = 0; i < pattern.obstacles.Length; i++)
            {
                firstZ = Mathf.Min(firstZ, pattern.obstacles[i].z);
                lastZ = Mathf.Max(lastZ, pattern.obstacles[i].z);
            }
            for (int i = 0; i < pattern.pickups.Length; i++)
            {
                firstZ = Mathf.Min(firstZ, pattern.pickups[i].z);
                lastZ = Mathf.Max(lastZ, pattern.pickups[i].z);
            }
            if (lastZ < firstZ) return;

            bool hasObstacles = pattern.obstacles.Length > 0;

            // Never stack a new formation directly on top of the previous one.
            // When there is not enough breathing room, promote the tile to a
            // pickup-only breather so the pacing stays readable. Pickup-only
            // patterns are always safe to add.
            if (hasObstacles && tileStartZ + firstZ - _lastPatternEndWorldZ < patternMinGap)
            {
                SpawnBreather(parent, ref rng);
                return;
            }

            _secondLastPatternId = _lastPatternId;
            _lastPatternId = pattern.id;
            if (hasObstacles)
            {
                _lastPatternEndWorldZ = tileStartZ + lastZ;
            }

            float half = tileSize * 0.5f;
            float dir = rng.NextFloat() < patternMirrorChance ? -1f : 1f;

            for (int i = 0; i < pattern.obstacles.Length; i++)
            {
                var o = pattern.obstacles[i];
                var prefab = GetObstaclePrefab(o.kind);
                if (prefab == null) continue;
                SpawnObstacle(prefab, parent, new Vector3(half + o.lane * dir, o.lift, o.z), Quaternion.Euler(0f, o.yaw * dir, 0f), o.scale);
            }

            for (int i = 0; i < pattern.pickups.Length; i++)
            {
                var p = pattern.pickups[i];
                if (p.isBoost)
                {
                    SpawnBoostPad(parent, new Vector3(half + p.lane * dir, 0.1f, p.z), false);
                }
                else
                {
                    SpawnCrystal(parent, new Vector3(half + p.lane * dir, pickupFlightHeight, p.z));
                }
            }
        }

        private void SpawnBreather(Transform parent, ref DeterministicRandom rng)
        {
            if (crystalDiamondPrefab != null && rng.NextFloat() < 0.65f)
            {
                SpawnCrystal(parent, new Vector3(tileSize * 0.5f + rng.Range(-8f, 8f), pickupFlightHeight, rng.Range(24f, 60f)));
            }
            if (boostPadPrefab != null && rng.NextFloat() < 0.12f)
            {
                SpawnBoostPad(parent, new Vector3(tileSize * 0.5f + rng.Range(-10f, 10f), 0.1f, rng.Range(30f, 56f)), false);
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
