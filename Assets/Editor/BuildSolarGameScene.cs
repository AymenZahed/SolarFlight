using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using SolarFlight;

namespace SolarFlight.Editor
{
    [InitializeOnLoad]
    public static class BuildSolarGameScene
    {
        private const string ScenePath = "Assets/Scenes/SolarFlight.unity";

        private const int BuildVersion = 12;

        static BuildSolarGameScene()
        {
            if (Application.isBatchMode) return;
            if (!File.Exists(ScenePath) || EditorPrefs.GetInt("SolarFlight_BuildVer", 0) < BuildVersion)
            {
                EditorApplication.delayCall += () =>
                {
                    if (( !File.Exists(ScenePath) || EditorPrefs.GetInt("SolarFlight_BuildVer", 0) < BuildVersion )
                        && !EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        EditorPrefs.SetInt("SolarFlight_BuildVer", BuildVersion);
                        BuildAll();
                        EditorSceneManager.OpenScene(ScenePath);
                    }
                };
            }
        }

        [MenuItem("SolarFlight/Build Complete Scene & Prefabs")]
        public static void BuildAll()
        {
            EnsureDir("Assets/Materials");
            EnsureDir("Assets/Prefabs");
            EnsureDir("Assets/Prefabs/Obstacles");
            EnsureDir("Assets/Prefabs/Environment");
            EnsureDir("Assets/Prefabs/Pickups");
            EnsureDir("Assets/Audio");
            EnsureDir("Assets/Scenes");

            ConfigureTagAndLayer("Obstacle");
            ConfigureTextures();
            ConfigureUrpShadows();

            // Create Materials
            var matGround = CreateLitMaterial("Assets/Materials/Mat_DesertGround.mat", new Color(0.56f, 0.49f, 0.44f), 0.06f, 0f);
            var matStreak = CreateUnlitColorMaterial("Assets/Materials/Mat_TrackStreak.mat", new Color(0.95f, 0.88f, 0.78f, 0.24f), true);
            var matObelisk = CreateLitMaterial("Assets/Materials/Mat_ObeliskStone.mat", new Color(0.45f, 0.41f, 0.39f), 0.14f, 0.05f);
            var matDarkMonolith = CreateLitMaterial("Assets/Materials/Mat_DarkMonolith.mat", new Color(0.34f, 0.32f, 0.33f), 0.16f, 0.05f);
            var matRock = CreateLitMaterial("Assets/Materials/Mat_RockBeige.mat", new Color(0.52f, 0.45f, 0.39f), 0.08f, 0f);
            var matMountain = CreateLitMaterial("Assets/Materials/Mat_MountainSilhouette.mat", new Color(0.46f, 0.39f, 0.38f), 0.04f, 0f);

            var matCrystal = CreateCrystalMaterial("Assets/Materials/Mat_CrystalCyan.mat");
            var matBoostPad = CreateBoostPadMaterial("Assets/Materials/Mat_BoostPad.mat");
            var matBoostTop = CreateBoostTopMaterial("Assets/Materials/Mat_BoostTop.mat");

            var matFloorScan = CreateTexturedLitMaterial("Assets/Materials/Mat_ForestFloor.mat", "Assets/Models/Floor/ForestFloor_Albedo.jpg", Color.white, 0.08f, false);
            var matBark = CreateTexturedLitMaterial("Assets/Materials/Mat_TreeBark.mat", "Assets/Models/Trees/Bark_Albedo.jpg", Color.white, 0.08f, false);
            var matLeaves = CreateTexturedLitMaterial("Assets/Materials/Mat_TreeLeaves.mat", "Assets/Models/Trees/Leaves_Albedo.png", new Color(0.76f, 0.80f, 0.62f), 0.06f, true);
            var matGrass = CreateTexturedLitMaterial("Assets/Materials/Mat_TreeGrass.mat", "Assets/Models/Trees/Grass_Albedo.png", new Color(0.78f, 0.76f, 0.56f), 0.05f, true);
            var matPlaneBody = CreateTexturedLitMaterial("Assets/Materials/Mat_PlaneBody.mat", "Assets/Models/Plane/Plane_RGB.jpeg", Color.white, 0.35f, false);
            var matPlaneBlur = CreateTransparentTexMaterial("Assets/Materials/Mat_PlanePropBlur.mat", "Assets/Models/Plane/Plane_PropBlur.png", Color.white);

            var matVfxGlow = CreateAdditiveTexMaterial("Assets/Materials/Mat_VFX_Glow.mat", "Assets/Textures/SoftGlow.png", new Color(0.35f, 0.90f, 1.0f, 0.9f));
            var matVfxStreak = CreateAdditiveTexMaterial("Assets/Materials/Mat_VFX_Streak.mat", "Assets/Textures/SpeedStreak.png", new Color(1.0f, 0.96f, 0.90f, 0.55f));
            var matTrailWhite = CreateAdditiveTexMaterial("Assets/Materials/Mat_TrailWhite.mat", "Assets/Textures/SpeedStreak.png", new Color(0.95f, 0.97f, 1.0f, 0.72f));

            var matSkybox = CreateSkyboxMaterial("Assets/Materials/Mat_SolarSkybox.mat");

            // Build Prefabs
            var prefFloor = BuildModelPrefab("Assets/Prefabs/Environment/ForestFloorPatch.prefab", "Assets/Models/Floor/ForestFloor.obj", new[] { matFloorScan }, false, false);
            var prefTreeA = BuildTreePrefab("Assets/Prefabs/Environment/Tree_A.prefab", "Assets/Models/Trees/Tree_A.obj", matBark, matLeaves, true);
            var prefTreeB = BuildTreePrefab("Assets/Prefabs/Environment/Tree_B.prefab", "Assets/Models/Trees/Tree_B.obj", matBark, matLeaves, true);
            var prefGrassS = BuildModelPrefab("Assets/Prefabs/Environment/Grass_Small.prefab", "Assets/Models/Trees/Grass_Small.obj", new[] { matGrass }, false, false);
            var prefGrassD = BuildModelPrefab("Assets/Prefabs/Environment/Grass_Dense.prefab", "Assets/Models/Trees/Grass_Dense.obj", new[] { matGrass }, false, false);
            var prefRockA = BuildModelPrefab("Assets/Prefabs/Environment/LowPolyRock_A.prefab", "Assets/Models/Environment/LowPolyRock_A.obj", new[] { matRock }, true, false);
            var prefRockB = BuildModelPrefab("Assets/Prefabs/Environment/LowPolyRock_B.prefab", "Assets/Models/Environment/LowPolyRock_B.obj", new[] { matRock }, true, false);

            var prefObelisk = BuildModelPrefab("Assets/Prefabs/Obstacles/Obelisk.prefab", "Assets/Models/Obstacles/Obelisk.obj", new[] { matObelisk }, true, true);
            var prefPillar = BuildModelPrefab("Assets/Prefabs/Obstacles/TiltedPillar.prefab", "Assets/Models/Obstacles/TiltedPillar.obj", new[] { matObelisk }, true, true);
            var prefPyramid = BuildModelPrefab("Assets/Prefabs/Obstacles/PyramidBlock.prefab", "Assets/Models/Obstacles/PyramidBlock.obj", new[] { matDarkMonolith }, true, true);
            var prefHollowDiamond = BuildModelPrefab("Assets/Prefabs/Obstacles/HollowDiamond.prefab", "Assets/Models/Obstacles/HollowDiamond.obj", new[] { matDarkMonolith }, true, true);
            var prefSteppedPrism = BuildModelPrefab("Assets/Prefabs/Obstacles/SteppedPrism.prefab", "Assets/Models/Obstacles/SteppedPrism.obj", new[] { matObelisk }, true, true);

            var prefCrystal = BuildCrystalPrefab("Assets/Prefabs/Pickups/CrystalDiamond.prefab", matCrystal, matVfxGlow);
            var prefBoostPad = BuildBoostPadPrefab("Assets/Prefabs/Pickups/BoostPad.prefab", matBoostPad, matBoostTop, matVfxGlow);

            // Build Scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = matSkybox;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.44f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.50f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.22f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.84f, 0.68f, 0.52f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 420f;

            // Sun Light
            var sunGo = new GameObject("SunLight");
            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.0f, 0.86f, 0.62f);
            sunLight.intensity = 2.1f;
            sunLight.shadows = LightShadows.Soft;
            sunLight.shadowStrength = 0.88f;
            sunLight.shadowBias = 0.06f;
            sunLight.shadowNormalBias = 0.4f;
            sunGo.transform.rotation = Quaternion.Euler(9.5f, 180f, 0f);
            RenderSettings.sun = sunLight;

            // Global Post-Processing Volume (Bloom + Vignette)
            CreateGlobalVolume();

            // Player Aircraft
            var playerController = CreatePlayerAircraft(matPlaneBody, matPlaneBlur, matTrailWhite, matVfxGlow);

            // Main Camera + Speed Lines
            var cameraRig = CreateMainCamera(playerController, matVfxStreak);

            // Distant Horizon Silhouettes
            var horizonBackdrop = CreateHorizonBackdrop(matMountain, matObelisk);

            // World Generator
            var worldGo = new GameObject("EndlessWorldGenerator");
            var worldGen = worldGo.AddComponent<EndlessWorldGenerator>();
            worldGen.playerTransform = playerController.transform;
            worldGen.horizonBackdrop = horizonBackdrop.transform;
            worldGen.desertGroundMaterial = matGround;
            worldGen.trackStreakMaterial = matStreak;
            worldGen.forestFloorPatchPrefab = prefFloor;
            worldGen.treePrefabs = new[] { prefTreeA, prefTreeB };
            worldGen.grassPrefabs = new[] { prefGrassS, prefGrassD };
            worldGen.rockPrefabs = new[] { prefRockA, prefRockB };
            worldGen.obeliskPrefab = prefObelisk;
            worldGen.tiltedPillarPrefab = prefPillar;
            worldGen.pyramidPrefab = prefPyramid;
            worldGen.hollowDiamondPrefab = prefHollowDiamond;
            worldGen.steppedPrismPrefab = prefSteppedPrism;
            worldGen.crystalDiamondPrefab = prefCrystal;
            worldGen.boostPadPrefab = prefBoostPad;

            // HUD
            var hud = CreateHudCanvas();

            // Game Manager
            var gmGo = new GameObject("SolarGameManager");
            var gm = gmGo.AddComponent<SolarGameManager>();
            gm.player = playerController;
            gm.worldGenerator = worldGen;
            gm.cameraRig = cameraRig;
            gm.hud = hud;
            gm.sunLight = sunLight;
            gm.skyboxMaterial = matSkybox;
            // One-shot start audio (plays once when the first run starts).
            AssetDatabase.ImportAsset("Assets/Audio/audio_game.mp3", ImportAssetOptions.ForceUpdate);
            var startAudio = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/audio_game.mp3");
            gm.startAudio = startAudio;
            gm.startAudioVolume = 0.9f;
            if (startAudio == null)
            {
                Debug.LogWarning("[SolarFlight] Start audio clip not found at Assets/Audio/audio_game.mp3");
            }
            var startAudioSource = gmGo.AddComponent<AudioSource>();
            startAudioSource.playOnAwake = false;
            startAudioSource.loop = false;
            startAudioSource.spatialBlend = 0f;
            startAudioSource.volume = gm.startAudioVolume;
            gm.startAudioSource = startAudioSource;
            // Only real occluders participate in the sunlight shadow test (scenery +
            // obstacles), never the aircraft itself or unrelated colliders.
            gm.shadowOccluderMask = (1 << 0) | (1 << LayerMask.NameToLayer("Obstacle"));

            // Wire Title / GameOver UI Buttons
            WireHudButtons(hud, gm);

            // Populate initial chunks in Edit Mode so the 3 models, obstacles, and pickups are immediately visible
            worldGen.BuildPreviewChunksInEditor();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SolarFlight] Successfully built scene and prefabs at " + ScenePath);
        }

        [MenuItem("SolarFlight/Build Android APK")]
        public static void BuildAndroidApk()
        {
            BuildAll();

            string identifier = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
            if (string.IsNullOrEmpty(identifier) ||
                identifier.IndexOf("template", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.solarstudio.solarhorizon");
            }

            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
            {
                throw new System.Exception("Failed to switch the active build target to Android.");
            }

            string outputPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "build", "SolarHorizon.apk"));
            string outputDir = Path.GetDirectoryName(outputPath);
            if (!Directory.Exists(outputDir)) Directory.CreateDirectory(outputDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                throw new System.Exception($"Android build failed: {summary.result} ({summary.totalErrors} error(s)). See the build log.");
            }

            Debug.Log($"[SolarFlight] Android APK built at {outputPath} ({summary.totalSize / (1024 * 1024)} MB)");
        }

        private static void EnsureDir(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace("\\", "/");
                string folder = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent)) EnsureDir(parent);
                AssetDatabase.CreateFolder(parent, folder);
            }
        }

        private static void ConfigureTagAndLayer(string name)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tagsProp = tagManager.FindProperty("tags");
            bool foundTag = false;
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue == name) { foundTag = true; break; }
            }
            if (!foundTag)
            {
                tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = name;
            }

            var layersProp = tagManager.FindProperty("layers");
            bool foundLayer = false;
            for (int i = 8; i < layersProp.arraySize; i++)
            {
                if (layersProp.GetArrayElementAtIndex(i).stringValue == name) { foundLayer = true; break; }
            }
            if (!foundLayer)
            {
                for (int i = 8; i < layersProp.arraySize; i++)
                {
                    if (string.IsNullOrEmpty(layersProp.GetArrayElementAtIndex(i).stringValue))
                    {
                        layersProp.GetArrayElementAtIndex(i).stringValue = name;
                        break;
                    }
                }
            }
            tagManager.ApplyModifiedProperties();
        }

        private static void ConfigureTextures()
        {
            var iconImporter = AssetImporter.GetAtPath("Assets/Textures/BatteryIcon.png") as TextureImporter;
            if (iconImporter != null && iconImporter.textureType != TextureImporterType.Sprite)
            {
                iconImporter.textureType = TextureImporterType.Sprite;
                iconImporter.SaveAndReimport();
            }
        }

        private static void ConfigureUrpShadows()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rp != null)
            {
                rp.shadowDistance = 260f;
                EditorUtility.SetDirty(rp);
            }
        }

        private static Material CreateLitMaterial(string path, Color color, float smoothness, float metallic)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateTexturedLitMaterial(string path, string texPath, Color tint, float smoothness, bool alphaClip)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            if (alphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.35f);
                mat.SetFloat("_Cull", 0f); // Double-sided leaves/grass
                mat.EnableKeyword("_ALPHATEST_ON");
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateTransparentTexMaterial(string path, string texPath, Color tint)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateUnlitColorMaterial(string path, Color color, bool transparent)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", color);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = 2900;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateAdditiveTexMaterial(string path, string texPath, Color tint)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            if (mat.shader == null) mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f); // Additive
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = 3100;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateCrystalMaterial(string path)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.32f, 0.90f, 1.0f));
            mat.SetFloat("_Smoothness", 0.92f);
            mat.SetFloat("_Metallic", 0.25f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.22f, 0.88f, 1.15f) * 2.2f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateBoostPadMaterial(string path)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.14f, 0.18f, 0.24f));
            mat.SetFloat("_Smoothness", 0.55f);
            mat.SetFloat("_Metallic", 0.6f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.08f, 0.45f, 0.65f) * 0.8f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateBoostTopMaterial(string path)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/BoostChevron.png");
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_EmissionMap", tex);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.7f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.35f, 0.92f, 1.1f) * 1.9f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateSkyboxMaterial(string path)
        {
            var shader = Shader.Find("SolarFlight/SolarHorizonSkybox");
            var mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static GameObject BuildModelPrefab(string prefabPath, string modelPath, Material[] mats, bool addCollider, bool isObstacle)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (asset == null)
            {
                Debug.LogWarning("Missing model at " + modelPath);
                return null;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            var colliderBounds = new Bounds();
            bool hasColliderBounds = false;
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>())
            {
                if (mats != null && mats.Length > 0)
                {
                    var arr = new Material[mr.sharedMaterials.Length];
                    for (int i = 0; i < arr.Length; i++) arr[i] = mats[Mathf.Min(i, mats.Length - 1)];
                    mr.sharedMaterials = arr;
                }
                if (addCollider)
                {
                    if (!hasColliderBounds)
                    {
                        colliderBounds = mr.bounds;
                        hasColliderBounds = true;
                    }
                    else
                    {
                        colliderBounds.Encapsulate(mr.bounds);
                    }
                }
            }
            // A single box collider is far cheaper and more predictable for the
            // trigger-based contact probe than per-mesh MeshColliders.
            if (addCollider && hasColliderBounds)
            {
                Vector3 lossy = inst.transform.lossyScale;
                var bc = inst.AddComponent<BoxCollider>();
                bc.center = inst.transform.InverseTransformPoint(colliderBounds.center);
                bc.size = new Vector3(
                    colliderBounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(lossy.x)),
                    colliderBounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(lossy.y)),
                    colliderBounds.size.z / Mathf.Max(0.0001f, Mathf.Abs(lossy.z)));
                bc.isTrigger = false;
            }
            if (isObstacle)
            {
                SetTagAndLayerRecursive(inst, "Obstacle");
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            Object.DestroyImmediate(inst);
            return prefab;
        }

        private static GameObject BuildTreePrefab(string prefabPath, string modelPath, Material matBark, Material matLeaves, bool addShadowCollider)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (asset == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>())
            {
                string low = mr.gameObject.name.ToLowerInvariant();
                if (low.Contains("leaves")) mr.sharedMaterial = matLeaves;
                else mr.sharedMaterial = matBark;
            }
            if (addShadowCollider)
            {
                // Trees are scenery and shadow casters only - they must NOT crash the plane.
                var bc = inst.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 4.5f, 0f);
                bc.size = new Vector3(1.4f, 9f, 1.4f);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            Object.DestroyImmediate(inst);
            return prefab;
        }

        private static GameObject BuildCrystalPrefab(string prefabPath, Material matCrystal, Material matGlow)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Pickups/CrystalDiamond.obj");
            var root = new GameObject("CrystalDiamond");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = Vector3.one * 1.15f;
            foreach (var mr in model.GetComponentsInChildren<MeshRenderer>())
            {
                mr.sharedMaterial = matCrystal;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Soft additive billboard halo
            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(halo.GetComponent<Collider>());
            halo.name = "GlowHalo";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localScale = Vector3.one * 2.6f;
            var hmr = halo.GetComponent<MeshRenderer>();
            hmr.sharedMaterial = matGlow;
            hmr.shadowCastingMode = ShadowCastingMode.Off;

            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, -1.4f, 0f);
            col.size = new Vector3(3.4f, 5.8f, 3.4f);

            var item = root.AddComponent<PickupItem>();
            item.pickupType = PickupType.CrystalDiamond;

            var bob = root.AddComponent<RotatorBobber>();
            bob.rotateDegreesPerSecond = new Vector3(0f, 110f, 0f);
            bob.bobAmplitude = 0.28f;
            bob.bobFrequency = 2.6f;
            bob.pulseAmount = 0.10f;
            bob.pulseFrequency = 2.1f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildBoostPadPrefab(string prefabPath, Material matPad, Material matTop, Material matGlow)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Pickups/BoostPad.obj");
            var root = new GameObject("BoostPad");
            var baseMesh = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            baseMesh.transform.SetParent(root.transform, false);
            foreach (var mr in baseMesh.GetComponentsInChildren<MeshRenderer>())
            {
                mr.sharedMaterial = matPad;
            }

            var topQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(topQuad.GetComponent<Collider>());
            topQuad.name = "ChevronTop";
            topQuad.transform.SetParent(root.transform, false);
            topQuad.transform.localPosition = new Vector3(0f, 0.37f, 0f);
            topQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            topQuad.transform.localScale = new Vector3(3.6f, 5.1f, 1f);
            topQuad.GetComponent<MeshRenderer>().sharedMaterial = matTop;
            var chevronSpin = topQuad.AddComponent<RotatorBobber>();
            chevronSpin.rotateDegreesPerSecond = new Vector3(0f, 0f, 42f);
            chevronSpin.bobAmplitude = 0f;
            chevronSpin.pulseAmount = 0.06f;
            chevronSpin.pulseFrequency = 3.2f;

            var aura = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(aura.GetComponent<Collider>());
            aura.name = "GroundGlow";
            aura.transform.SetParent(root.transform, false);
            aura.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            aura.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            aura.transform.localScale = new Vector3(6.5f, 8.2f, 1f);
            aura.GetComponent<MeshRenderer>().sharedMaterial = matGlow;

            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 2.0f, 0f);
            col.size = new Vector3(4.2f, 4.2f, 5.8f);

            var item = root.AddComponent<PickupItem>();
            item.pickupType = PickupType.BoostPad;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SetTagAndLayerRecursive(GameObject go, string tagAndLayer)
        {
            int layer = LayerMask.NameToLayer(tagAndLayer);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.tag = tagAndLayer;
                if (layer >= 0) t.gameObject.layer = layer;
            }
        }

        private static void CreateGlobalVolume()
        {
            var volGo = new GameObject("GlobalVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, "Assets/Settings/SolarVolumeProfile.asset");

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.65f);
            bloom.scatter.Override(0.7f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.45f);

            vol.sharedProfile = profile;
            EditorUtility.SetDirty(profile);
        }

        private static PlayerAircraftController CreatePlayerAircraft(Material matBody, Material matBlur, Material matTrail, Material matGlow)
        {
            var root = new GameObject("PlayerAircraft");
            root.transform.position = new Vector3(0f, 2.1f, 0f);

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.1f, 0f);
            col.size = new Vector3(2.6f, 0.8f, 2.4f);

            var visualPivot = new GameObject("VisualModel");
            visualPivot.transform.SetParent(root.transform, false);

            var planeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Plane/PlaneAnimated.fbx");
            if (planeAsset != null)
            {
                var planeInst = (GameObject)PrefabUtility.InstantiatePrefab(planeAsset);
                planeInst.transform.SetParent(visualPivot.transform, false);
                planeInst.transform.localPosition = Vector3.zero;
                planeInst.transform.localRotation = Quaternion.identity;
                planeInst.transform.localScale = Vector3.one;

                // Compute bounds in visualPivot LOCAL space so root.position.y is NOT included!
                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                bool hasBounds = false;
                Vector3? propLocalPos = null;
                foreach (var mr in planeInst.GetComponentsInChildren<Renderer>())
                {
                    Vector3 mrLocalCenter = visualPivot.transform.InverseTransformPoint(mr.bounds.center);
                    var localB = new Bounds(mrLocalCenter, mr.bounds.size);
                    if (!hasBounds) { bounds = localB; hasBounds = true; }
                    else bounds.Encapsulate(localB);

                    string low = mr.gameObject.name.ToLowerInvariant();
                    Debug.Log($"[SolarFlight] Plane part: {mr.gameObject.name}, localCenter={mrLocalCenter}, size={mr.bounds.size}");
                    if (low.Contains("blur") || low.Contains("prop") || low.Contains("helix"))
                    {
                        propLocalPos = mrLocalCenter;
                    }
                    if (low.Contains("blur")) mr.sharedMaterial = matBlur;
                    else mr.sharedMaterial = matBody;
                }

                // Orient nose/propeller toward +Z if detected
                float yawFix = 0f;
                if (propLocalPos.HasValue)
                {
                    Vector3 delta = propLocalPos.Value - bounds.center;
                    if (Mathf.Abs(delta.x) > Mathf.Abs(delta.z))
                    {
                        yawFix = delta.x > 0f ? -90f : 90f;
                    }
                    else if (delta.z < 0f)
                    {
                        yawFix = 180f;
                    }
                }
                planeInst.transform.localRotation = Quaternion.Euler(0f, yawFix, 0f);

                float maxDim = hasBounds ? Mathf.Max(bounds.size.x, bounds.size.z) : 1f;
                float normScale = 5.2f / Mathf.Max(0.01f, maxDim);
                planeInst.transform.localScale = Vector3.one * normScale;

                Vector3 rotatedCenter = Quaternion.Euler(0f, yawFix, 0f) * bounds.center;
                planeInst.transform.localPosition = new Vector3(0f, -rotatedCenter.y * normScale, -rotatedCenter.z * normScale);
                Debug.Log($"[SolarFlight] PlaneAnimated localBounds={bounds.size}, localCenter={bounds.center}, yawFix={yawFix}, scale={normScale:F4}, localPos={planeInst.transform.localPosition}");
            }

            // Wingtip Contrails aligned to wingspan
            var leftTrail = CreateWingTrail("LeftWingTrail", visualPivot.transform, new Vector3(-1.55f, 0.12f, -0.25f), matTrail);
            var rightTrail = CreateWingTrail("RightWingTrail", visualPivot.transform, new Vector3(1.55f, 0.12f, -0.25f), matTrail);

            // Pickup / Boost Burst Particles
            var burstGo = new GameObject("PickupBurst");
            burstGo.transform.SetParent(root.transform, false);
            var burstPs = burstGo.AddComponent<ParticleSystem>();
            var main = burstPs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.35f;
            main.startLifetime = 0.45f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startColor = new Color(0.35f, 0.92f, 1.0f, 1f);
            var em = burstPs.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            var shape = burstPs.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;
            var psr = burstGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = matGlow;

            var ctrl = root.AddComponent<PlayerAircraftController>();
            ctrl.visualModel = visualPivot.transform;
            ctrl.leftWingTrail = leftTrail;
            ctrl.rightWingTrail = rightTrail;
            ctrl.pickupBurstParticles = burstPs;
            // Keep the player inside the obstacle corridor so side scenery
            // columns never turn into accidental, unreadable gameplay.
            ctrl.clampLateralBounds = true;
            ctrl.trackHalfWidth = 28f;
            return ctrl;
        }

        private static TrailRenderer CreateWingTrail(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.45f;
            tr.startWidth = 0.16f;
            tr.endWidth = 0.0f;
            tr.minVertexDistance = 0.25f;
            tr.sharedMaterial = mat;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            return tr;
        }

        private static FollowCameraRig CreateMainCamera(PlayerAircraftController player, Material matStreak)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 800f;
            cam.fieldOfView = 62f;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();

            // Speed lines attached to camera
            var slGo = new GameObject("SpeedLines");
            slGo.transform.SetParent(camGo.transform, false);
            slGo.transform.localPosition = new Vector3(0f, 0f, 28f);
            var ps = slGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 0.45f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new Color(1f, 0.96f, 0.90f, 0.55f);
            var em = ps.emission;
            em.rateOverTime = 26f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.z = -95f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 20f, 4f);
            var psr = slGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 12f;
            psr.sharedMaterial = matStreak;

            player.speedLinesParticles = ps;

            var rig = camGo.AddComponent<FollowCameraRig>();
            rig.target = player;
            rig.followOffset = new Vector3(0f, 0.72f, -4.5f);
            rig.lookAheadOffset = new Vector3(0f, 0.18f, 36f);
            rig.followSmoothX = 22f;
            rig.followSmoothY = 14f;
            rig.baseFov = 64f;
            rig.collisionMask = (1 << 0) | (1 << LayerMask.NameToLayer("Obstacle"));
            rig.SnapToTarget();
            return rig;
        }

        private static GameObject CreateHorizonBackdrop(Material matMountain, Material matObelisk)
        {
            var root = new GameObject("HorizonBackdrop");
            root.transform.position = new Vector3(0f, 0f, 460f);

            var mtnAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/DistantMountain.obj");
            var obAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Obstacles/Obelisk.obj");

            // Mountain range spanning left & right horizon (leaving subtle gap for the sun in the center!)
            float[] xs = { -320f, -240f, -165f, -95f, 95f, 165f, 240f, 320f };
            float[] scales = { 1.4f, 1.15f, 1.0f, 0.72f, 0.76f, 1.05f, 1.25f, 1.45f };
            for (int i = 0; i < xs.Length; i++)
            {
                if (mtnAsset == null) break;
                var m = (GameObject)PrefabUtility.InstantiatePrefab(mtnAsset);
                m.transform.SetParent(root.transform, false);
                m.transform.localPosition = new Vector3(xs[i], -1f, (i % 2) * 28f);
                m.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
                m.transform.localScale = Vector3.one * scales[i];
                foreach (var mr in m.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterial = matMountain;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // Faint distant horizon obelisk silhouettes
            float[] obXs = { -135f, -55f, 62f, 145f };
            foreach (float ox in obXs)
            {
                if (obAsset == null) break;
                var ob = (GameObject)PrefabUtility.InstantiatePrefab(obAsset);
                ob.transform.SetParent(root.transform, false);
                ob.transform.localPosition = new Vector3(ox, 0f, -15f);
                ob.transform.localScale = Vector3.one * 2.2f;
                foreach (var mr in ob.GetComponentsInChildren<MeshRenderer>())
                {
                    mr.sharedMaterial = matObelisk;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            return root;
        }

        private static SolarHudController CreateHudCanvas()
        {
            var canvasGo = new GameObject("SolarHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Keep every HUD element inside the device safe area (notches, rounded corners)
            var safeArea = CreateUiRect("SafeArea", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safeArea.offsetMin = Vector2.zero;
            safeArea.offsetMax = Vector2.zero;
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            EnsureEventSystem();

            var hud = canvasGo.AddComponent<SolarHudController>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // Top-center container matching screenshot layout
            var topGroup = CreateUiRect("TopCenterHUD", safeArea, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(640f, 150f));

            // Left: SCORE
            CreateUiText("ScoreLabel", topGroup, font, "SCORE:", 18, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), new Vector2(-130f, 44f), new Vector2(200f, 28f));
            hud.scoreValueText = CreateUiText("ScoreValue", topGroup, font, "0", 42, TextAnchor.MiddleCenter, Color.white, new Vector2(-130f, 8f), new Vector2(240f, 52f), FontStyle.Bold);

            // Center vertical divider
            var vDiv = CreateUiImage("VertDivider", topGroup, new Color(1f, 1f, 1f, 0.45f), new Vector2(0f, 24f), new Vector2(2f, 58f));

            // Right: MULTIPLIER
            CreateUiText("MultLabel", topGroup, font, "MULTIPLIER:", 18, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), new Vector2(130f, 44f), new Vector2(200f, 28f));
            hud.multiplierValueText = CreateUiText("MultValue", topGroup, font, "x1", 42, TextAnchor.MiddleCenter, Color.white, new Vector2(130f, 8f), new Vector2(200f, 52f), FontStyle.Bold);

            // Combo window bar under the multiplier
            var comboBg = CreateUiImage("ComboBarBg", topGroup, new Color(0.08f, 0.10f, 0.14f, 0.55f), new Vector2(130f, -34f), new Vector2(150f, 6f));
            var comboFill = CreateUiImage("ComboBarFill", comboBg.rectTransform, new Color(0.32f, 0.90f, 1.0f, 0.95f), Vector2.zero, new Vector2(144f, 4f));
            comboFill.type = Image.Type.Filled;
            comboFill.fillMethod = Image.FillMethod.Horizontal;
            comboFill.fillAmount = 0f;
            comboFill.enabled = false;
            hud.comboFillBar = comboFill;

            // Thin horizontal sleek line under score/mult
            CreateUiImage("HorizRule", topGroup, new Color(1f, 1f, 1f, 0.42f), new Vector2(0f, -24f), new Vector2(520f, 1.5f));

            // Battery Icon
            var batGo = CreateUiImage("BatteryIcon", topGroup, new Color(1f, 1f, 1f, 0.9f), new Vector2(-156f, -48f), new Vector2(38f, 19f));
            var batSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/BatteryIcon.png");
            if (batSprite != null) batGo.sprite = batSprite;

            // Solar Charge Bar Frame + Fill
            var barBg = CreateUiImage("SolarBarBg", topGroup, new Color(0.08f, 0.10f, 0.14f, 0.55f), new Vector2(20f, -48f), new Vector2(280f, 16f));
            var barFill = CreateUiImage("SolarBarFill", barBg.rectTransform, new Color(0.95f, 0.96f, 0.98f, 0.94f), Vector2.zero, new Vector2(272f, 10f));
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = 0.72f;
            hud.solarFillBar = barFill;

            // SOLAR CHARGE subtitle
            CreateUiText("SolarLabel", topGroup, font, "SOLAR CHARGE", 15, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), new Vector2(0f, -72f), new Vector2(260f, 24f));

            // Shadow Warning Banner
            hud.shadowWarningText = CreateUiText("ShadowWarning", topGroup, font, "IN SHADOW — RECHARGE IN SUNLIGHT", 15, TextAnchor.MiddleCenter, new Color(1f, 0.62f, 0.28f, 0.95f), new Vector2(0f, -98f), new Vector2(420f, 24f), FontStyle.Bold);
            hud.shadowWarningText.enabled = false;

            // Boost indicator banner
            hud.boostLabel = CreateUiText("BoostLabel", topGroup, font, "BOOST", 18, TextAnchor.MiddleCenter, new Color(0.40f, 0.95f, 1f, 0.98f), new Vector2(0f, -124f), new Vector2(240f, 24f), FontStyle.Bold);
            hud.boostLabel.enabled = false;

            // Title Panel
            var titlePanel = CreateUiRect("TitlePanel", safeArea, new Vector2(0.5f, 0.24f), new Vector2(0.5f, 0.24f), Vector2.zero, new Vector2(760f, 180f));
            var titleBg = titlePanel.gameObject.AddComponent<Image>();
            titleBg.color = new Color(0.06f, 0.08f, 0.12f, 0.45f);
            CreateUiText("TitleHeading", titlePanel, font, "SOLAR HORIZON", 48, TextAnchor.MiddleCenter, Color.white, new Vector2(0f, 36f), new Vector2(700f, 64f), FontStyle.Bold);
            CreateUiText("TitlePrompt", titlePanel, font, "STEER: A/D • ARROWS • STICK • MOUSE • DRAG      LAUNCH: SPACE • CLICK • TAP", 18, TextAnchor.MiddleCenter, new Color(0.92f, 0.95f, 1f, 0.9f), new Vector2(0f, -26f), new Vector2(720f, 36f));
            hud.titlePanel = titlePanel.gameObject;

            // Game Over Panel
            var overPanel = CreateUiRect("GameOverPanel", safeArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 280f));
            var overBg = overPanel.gameObject.AddComponent<Image>();
            overBg.color = new Color(0.05f, 0.07f, 0.11f, 0.78f);
            hud.gameOverReasonText = CreateUiText("GameOverReason", overPanel, font, "AIRCRAFT DESTROYED", 34, TextAnchor.MiddleCenter, new Color(1f, 0.72f, 0.42f), new Vector2(0f, 76f), new Vector2(620f, 48f), FontStyle.Bold);
            hud.gameOverStatsText = CreateUiText("GameOverStats", overPanel, font, "SCORE: 0", 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0f, 8f), new Vector2(620f, 72f));

            var btnImg = CreateUiImage("RestartButton", overPanel, new Color(0.24f, 0.78f, 0.95f, 0.92f), new Vector2(0f, -78f), new Vector2(260f, 50f));
            btnImg.gameObject.AddComponent<Button>();
            CreateUiText("RestartLabel", btnImg.rectTransform, font, "FLY AGAIN (SPACE / R / TAP)", 17, TextAnchor.MiddleCenter, new Color(0.04f, 0.08f, 0.12f), Vector2.zero, new Vector2(250f, 44f), FontStyle.Bold);

            overPanel.gameObject.SetActive(false);
            hud.gameOverPanel = overPanel.gameObject;

            return hud;
        }

        private static void EnsureEventSystem()
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
        }

        private static void WireHudButtons(SolarHudController hud, SolarGameManager gm)
        {
            if (hud.gameOverPanel == null) return;
            var btn = hud.gameOverPanel.GetComponentInChildren<Button>(true);
            if (btn != null)
            {
                UnityEditor.Events.UnityEventTools.AddPersistentListener(btn.onClick, gm.StartRun);
            }
        }

        private static RectTransform CreateUiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreateUiImage(string name, Transform parent, Color color, Vector2 pos, Vector2 size)
        {
            var rt = CreateUiRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static Text CreateUiText(string name, Transform parent, Font font, string text, int size, TextAnchor align, Color color, Vector2 pos, Vector2 boxSize, FontStyle style = FontStyle.Normal)
        {
            var rt = CreateUiRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, boxSize);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = font;
            txt.text = text;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = color;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }
    }
}
