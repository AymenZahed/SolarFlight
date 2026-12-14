using UnityEngine;

namespace SolarFlight
{
    /// <summary>
    /// Persistent user settings. Only settings backed by real systems are exposed:
    /// master/SFX volume (the project has a one-shot start sting, no music), quality
    /// levels from QualitySettings and optional mobile vibration.
    /// </summary>
    public static class GameSettings
    {
        private const string MasterVolumeKey = "SolarFlight_MasterVolume";
        private const string SfxVolumeKey = "SolarFlight_SfxVolume";
        private const string QualityKey = "SolarFlight_Quality";
        private const string VibrationKey = "SolarFlight_Vibration";

        public static bool HasMusic => false;

        public static float MasterVolume { get; private set; } = 1f;
        public static float SfxVolume { get; private set; } = 1f;
        public static int QualityLevel { get; private set; }
        public static bool VibrationEnabled { get; private set; } = true;

        public static bool VibrationSupported =>
            Application.isMobilePlatform || Application.platform == RuntimePlatform.Android ||
            Application.platform == RuntimePlatform.IPhonePlayer;

        public static int QualityCount =>
            QualitySettings.names != null && QualitySettings.names.Length > 0
                ? QualitySettings.names.Length
                : 1;

        public static string QualityName
        {
            get
            {
                var names = QualitySettings.names;
                if (names == null || names.Length == 0) return "Default";
                int index = Mathf.Clamp(QualityLevel, 0, names.Length - 1);
                return names[index];
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RuntimeBootstrap()
        {
            Load();
        }

        public static void Load()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));
            QualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, QualityCount - 1);
            VibrationEnabled = PlayerPrefs.GetInt(VibrationKey, 1) != 0;

            ApplyVolume();
            QualitySettings.SetQualityLevel(QualityLevel, true);
        }

        public static void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterVolumeKey, MasterVolume);
            PlayerPrefs.Save();
            ApplyVolume();
        }

        public static void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxVolumeKey, SfxVolume);
            PlayerPrefs.Save();
        }

        public static void SetQualityLevel(int index)
        {
            QualityLevel = Mathf.Clamp(index, 0, QualityCount - 1);
            PlayerPrefs.SetInt(QualityKey, QualityLevel);
            PlayerPrefs.Save();
            QualitySettings.SetQualityLevel(QualityLevel, true);
        }

        public static void SetVibrationEnabled(bool enabled)
        {
            VibrationEnabled = enabled;
            PlayerPrefs.SetInt(VibrationKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void PulseHaptic()
        {
            if (!VibrationEnabled || !VibrationSupported) return;
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        private static void ApplyVolume()
        {
            AudioListener.volume = MasterVolume;
        }
    }
}
