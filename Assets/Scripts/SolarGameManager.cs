using UnityEngine;

namespace SolarFlight
{
    public enum GamePhase
    {
        MainMenu,
        AircraftLobby,
        Playing,
        Paused,
        Results
    }

    public class SolarGameManager : MonoBehaviour
    {
        public static SolarGameManager Instance { get; private set; }

        [Header("Scene References")]
        public PlayerAircraftController player;
        public EndlessWorldGenerator worldGenerator;
        public FollowCameraRig cameraRig;
        public SolarHudController hud;
        public Light sunLight;
        public Material skyboxMaterial;

        [Header("Start Audio")]
        [Tooltip("Played once when the first run starts. Leave empty for no start audio.")]
        public AudioClip startAudio;
        [Range(0f, 1f)] public float startAudioVolume = 0.9f;
        public AudioSource startAudioSource;

        [Header("Solar Charge Settings")]
        [Range(0f, 100f)] public float maxSolarCharge = 100f;
        public float startSolarCharge = 72f;
        public float sunlightRechargeRate = 5.5f;
        public float shadowDrainRate = 11.5f;
        public float baseDuskDecayRate = 2.1f;
        public float shadowCheckMaxDistance = 250f;
        public LayerMask shadowOccluderMask = ~0;

        [Header("Sun & Dusk Visuals")]
        public float minSunPitchDeg = 3.5f;
        public float maxSunPitchDeg = 13.5f;
        public Color dayFogColor = new Color(0.84f, 0.68f, 0.52f, 1f);
        public Color duskFogColor = new Color(0.38f, 0.26f, 0.25f, 1f);
        public Color daySunColor = new Color(1.0f, 0.86f, 0.62f, 1f);
        public Color duskSunColor = new Color(0.95f, 0.45f, 0.24f, 1f);

        public GamePhase Phase { get; private set; } = GamePhase.MainMenu;
        public float Score { get; private set; }
        public int Multiplier { get; private set; } = 1;
        public float SolarCharge { get; private set; }
        public float Distance { get; private set; }
        public bool IsInShadow { get; private set; }
        public int BestScore { get; private set; }
        public int MaxMultiplierThisRun { get; private set; } = 1;
        public int CrystalsCollected { get; private set; }
        public float ComboTimeRemaining { get; private set; }
        public int LastRunScore { get; private set; }
        public int LastRunDistance { get; private set; }
        public int LastRunCrystals { get; private set; }
        public int LastRunMaxMultiplier { get; private set; } = 1;
        public bool LastRunWasRecord { get; private set; }
        public bool IsRunActive => Phase == GamePhase.Playing;
        /// <summary>Raised once when a flight ends. Argument is the reason shown on results.</summary>
        public event System.Action<string> RunEnded;
        /// <summary>0..1 progress of the crystal combo window (1 = just collected).</summary>
        public float ComboNormalized => Mathf.Clamp01(ComboTimeRemaining / CrystalComboDuration);
        public float SolarNormalized => Mathf.Clamp01(SolarCharge / Mathf.Max(1f, maxSolarCharge));
        /// <summary>0..1 decaying pulse used by the HUD for pickup feedback.</summary>
        public float CrystalFeedback { get; private set; }
        public float BoostFeedback { get; private set; }

        private const string BestScoreKey = "SolarFlight_BestScore";
        private const float CrystalComboDuration = 5f;
        private const float ShadowCheckInterval = 0.1f;
        private float _shadowExposureTimer;
        private float _sunPitchCurrent;
        private float _shadowCheckTimer;
        private bool _shadowCheckCached;
        private bool _hasPlayedStartAudio;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureStartAudioSource();
            BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
            GameSettings.Load();

#if UNITY_ANDROID || UNITY_IOS
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
#else
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
#endif

            maxSolarCharge = Mathf.Max(1f, maxSolarCharge);
            startSolarCharge = Mathf.Clamp(startSolarCharge, 0f, maxSolarCharge);
            SolarCharge = startSolarCharge;
            _sunPitchCurrent = Mathf.Lerp(minSunPitchDeg, maxSunPitchDeg, SolarCharge / maxSolarCharge);
            if (skyboxMaterial != null)
            {
                RenderSettings.skybox = skyboxMaterial;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 420f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            float feedbackDt = Time.deltaTime;
            CrystalFeedback = Mathf.MoveTowards(CrystalFeedback, 0f, feedbackDt * 2.5f);
            BoostFeedback = Mathf.MoveTowards(BoostFeedback, 0f, feedbackDt * 2f);

            if (Phase == GamePhase.Playing && player != null)
            {
                float dt = Time.deltaTime;
                float stepDistance = player.CurrentForwardSpeed * dt;
                Distance += stepDistance;
                Score += stepDistance * 2.5f * Multiplier;

                UpdateShadowAndSolarCharge(dt);
                UpdateCrystalCombo(dt);
                UpdateAtmosphere(dt);

                if (SolarCharge <= 0f)
                {
                    SolarCharge = 0f;
                    TriggerGameOver("OUT OF SOLAR POWER");
                }
            }
            else if (Phase == GamePhase.MainMenu || Phase == GamePhase.AircraftLobby)
            {
                UpdateAtmosphere(Time.deltaTime);
            }

            if (hud != null)
            {
                hud.Refresh(this);
            }
        }

        /// <summary>Resets run statistics without touching scene objects.</summary>
        private void ResetRunStats()
        {
            Score = 0f;
            Multiplier = 1;
            SolarCharge = startSolarCharge;
            Distance = 0f;
            IsInShadow = false;
            _shadowExposureTimer = 0f;
            ComboTimeRemaining = 0f;
            MaxMultiplierThisRun = 1;
            CrystalsCollected = 0;
            CrystalFeedback = 0f;
            BoostFeedback = 0f;
        }

        /// <summary>Menu/lobby state. Gameplay objects are managed by GameFlowManager.</summary>
        public void EnterMenuState(GamePhase menuPhase)
        {
            if (menuPhase != GamePhase.MainMenu && menuPhase != GamePhase.AircraftLobby) return;
            Phase = menuPhase;
            Time.timeScale = 1f;
            ResetRunStats();
            LastRunWasRecord = false;
        }

        private void EnsureStartAudioSource()
        {
            if (startAudioSource != null) return;
            startAudioSource = GetComponent<AudioSource>();
            if (startAudioSource == null) startAudioSource = gameObject.AddComponent<AudioSource>();
            startAudioSource.playOnAwake = false;
            startAudioSource.loop = false;
            startAudioSource.spatialBlend = 0f; // 2D, follows the camera listener
            startAudioSource.volume = Mathf.Clamp01(startAudioVolume);
        }

        /// <summary>Plays the start clip one time only (first run start of the session).</summary>
        public void PlayStartAudioOnce()
        {
            if (_hasPlayedStartAudio || startAudio == null) return;
            EnsureStartAudioSource();
            float volume = Mathf.Clamp01(startAudioVolume * GameSettings.SfxVolume);
            startAudioSource.PlayOneShot(startAudio, volume);
            _hasPlayedStartAudio = true;
        }

        public void StartRun()
        {
            Time.timeScale = 1f;
            PlayStartAudioOnce();
            Phase = GamePhase.Playing;
            LastRunWasRecord = false;
            ResetRunStats();

            if (player != null)
            {
                player.gameObject.SetActive(true);
                player.SetControlEnabled(true);
                player.ResetForRun(true);
            }
            if (worldGenerator != null)
            {
                worldGenerator.gameObject.SetActive(true);
                worldGenerator.ResetWorld(0f);
            }
            if (cameraRig != null)
            {
                cameraRig.gameObject.SetActive(true);
                cameraRig.SnapToTarget();
            }
        }

        public void PauseRun()
        {
            if (Phase != GamePhase.Playing) return;
            Phase = GamePhase.Paused;
            if (player != null) player.SetControlEnabled(false);
            Time.timeScale = 0f;
        }

        public void ResumeRun()
        {
            if (Phase != GamePhase.Paused) return;
            Time.timeScale = 1f;
            Phase = GamePhase.Playing;
            if (player != null) player.SetControlEnabled(true);
        }

        public void AddCrystalPickup()
        {
            if (Phase != GamePhase.Playing) return;
            CrystalsCollected++;
            Multiplier = Mathf.Min(25, Multiplier + 1);
            MaxMultiplierThisRun = Mathf.Max(MaxMultiplierThisRun, Multiplier);
            ComboTimeRemaining = CrystalComboDuration;
            Score += 250f * Multiplier;
            SolarCharge = Mathf.Min(maxSolarCharge, SolarCharge + 10f);
            CrystalFeedback = 1f;
        }

        public void AddBoostPadPickup()
        {
            if (Phase != GamePhase.Playing) return;
            Score += 400f * Multiplier;
            SolarCharge = Mathf.Min(maxSolarCharge, SolarCharge + 20f);
            BoostFeedback = 1f;
            if (player != null) player.ApplySpeedBoost();
        }

        public void TriggerCrash()
        {
            if (Phase != GamePhase.Playing) return;
            if (cameraRig != null) cameraRig.AddShake(0.65f);
            TriggerGameOver("AIRCRAFT DESTROYED");
        }

        private void TriggerGameOver(string reason)
        {
            if (Phase != GamePhase.Playing) return;

            Phase = GamePhase.Results;
            if (player != null) player.OnCrashed();

            LastRunScore = Mathf.RoundToInt(Score);
            LastRunDistance = Mathf.RoundToInt(Distance);
            LastRunCrystals = CrystalsCollected;
            LastRunMaxMultiplier = MaxMultiplierThisRun;
            LastRunWasRecord = LastRunScore > BestScore;

            if (LastRunWasRecord)
            {
                BestScore = LastRunScore;
                PlayerPrefs.SetInt(BestScoreKey, BestScore);
                PlayerPrefs.Save();
            }

            GameSettings.PulseHaptic();
            RunEnded?.Invoke(reason);
        }

        private void UpdateCrystalCombo(float dt)
        {
            if (ComboTimeRemaining <= 0f) return;

            ComboTimeRemaining = Mathf.Max(0f, ComboTimeRemaining - dt);
            if (ComboTimeRemaining <= 0f)
            {
                Multiplier = 1;
            }
        }

        private void UpdateShadowAndSolarCharge(float dt)
        {
            // The sun raycast is relatively expensive (mesh colliders across the
            // world), so sample it ~10 times/second instead of every frame.
            _shadowCheckTimer -= dt;
            if (_shadowCheckTimer <= 0f)
            {
                _shadowCheckTimer = ShadowCheckInterval;
                _shadowCheckCached = false;
                if (sunLight != null && player != null)
                {
                    Vector3 toSun = -sunLight.transform.forward;
                    Vector3 origin = player.transform.position + Vector3.up * 0.45f;
                    if (Physics.Raycast(origin, toSun, out RaycastHit hit, shadowCheckMaxDistance, shadowOccluderMask, QueryTriggerInteraction.Ignore))
                    {
                        if (!hit.transform.IsChildOf(player.transform))
                        {
                            _shadowCheckCached = true;
                        }
                    }
                }
            }

            bool inShadow = _shadowCheckCached;
            IsInShadow = inShadow;

            // Gradual difficulty ramp on dusk decay
            float distanceFactor = 1f + Mathf.Clamp01(Distance / 6000f) * 0.85f;
            float netRate = -baseDuskDecayRate * distanceFactor;
            if (inShadow)
            {
                netRate -= shadowDrainRate;
                _shadowExposureTimer += dt;
                if (_shadowExposureTimer > 4.5f && Multiplier > 1)
                {
                    Multiplier = Mathf.Max(1, Multiplier - 1);
                    _shadowExposureTimer = 2.0f;
                }
            }
            else
            {
                netRate += sunlightRechargeRate;
                _shadowExposureTimer = Mathf.Max(0f, _shadowExposureTimer - dt * 2f);
            }

            SolarCharge = Mathf.Clamp(SolarCharge + netRate * dt, 0f, maxSolarCharge);
        }

        private void UpdateAtmosphere(float dt)
        {
            float chargeNorm = Mathf.Clamp01(SolarCharge / maxSolarCharge);
            float duskFactor = 1f - chargeNorm;

            if (sunLight != null)
            {
                float targetPitch = Mathf.Lerp(minSunPitchDeg, maxSunPitchDeg, chargeNorm);
                _sunPitchCurrent = Mathf.Lerp(_sunPitchCurrent, targetPitch, dt * 2.5f);
                // Light shines FROM +Z (horizon ahead) TOWARD -Z (camera/player)
                sunLight.transform.rotation = Quaternion.Euler(_sunPitchCurrent, 180f, 0f);
                sunLight.color = Color.Lerp(duskSunColor, daySunColor, chargeNorm);
                sunLight.intensity = Mathf.Lerp(1.1f, 2.35f, chargeNorm);
            }

            if (skyboxMaterial != null && skyboxMaterial.HasProperty("_DuskFactor"))
            {
                skyboxMaterial.SetFloat("_DuskFactor", duskFactor * 0.85f);
            }

            RenderSettings.fogColor = Color.Lerp(duskFogColor, dayFogColor, chargeNorm);
        }
    }
}
