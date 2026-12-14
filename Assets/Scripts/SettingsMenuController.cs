using UnityEngine;
using UnityEngine.UI;

namespace SolarFlight
{
    public class SettingsMenuController : MonoBehaviour
    {
        [Header("Audio")]
        public Slider masterSlider;
        public Text masterValueText;
        public Slider sfxSlider;
        public Text sfxValueText;

        [Header("Quality")]
        public Text qualityValueText;

        [Header("Vibration")]
        public GameObject vibrationRow;
        public Button vibrationButton;
        public Text vibrationValueText;

        private bool _wired;

        private void OnEnable()
        {
            WireListeners();
            GameSettings.Load();
            Refresh();
        }

        private void WireListeners()
        {
            if (_wired) return;
            _wired = true;
            if (masterSlider != null) masterSlider.onValueChanged.AddListener(SetMasterVolume);
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(SetSfxVolume);
        }

        public void Refresh()
        {
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            if (masterValueText != null) masterValueText.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
            if (sfxValueText != null) sfxValueText.text = $"{Mathf.RoundToInt(GameSettings.SfxVolume * 100f)}%";
            if (qualityValueText != null)
            {
                qualityValueText.text = $"{GameSettings.QualityName}  ({GameSettings.QualityLevel + 1}/{GameSettings.QualityCount})";
            }

            bool vibrationSupported = GameSettings.VibrationSupported;
            if (vibrationRow != null) vibrationRow.SetActive(vibrationSupported);
            if (vibrationValueText != null)
            {
                vibrationValueText.text = GameSettings.VibrationEnabled ? "ON" : "OFF";
                vibrationValueText.color = GameSettings.VibrationEnabled
                    ? new Color(0.40f, 0.95f, 1f, 1f)
                    : new Color(0.72f, 0.76f, 0.82f, 0.9f);
            }
        }

        public void SetMasterVolume(float value)
        {
            GameSettings.SetMasterVolume(value);
            if (masterValueText != null) masterValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        public void SetSfxVolume(float value)
        {
            GameSettings.SetSfxVolume(value);
            if (sfxValueText != null) sfxValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
        }

        public void CycleQualityUp()
        {
            int count = GameSettings.QualityCount;
            GameSettings.SetQualityLevel((GameSettings.QualityLevel + 1) % Mathf.Max(1, count));
            if (qualityValueText != null)
            {
                qualityValueText.text = $"{GameSettings.QualityName}  ({GameSettings.QualityLevel + 1}/{GameSettings.QualityCount})";
            }
        }

        public void CycleQualityDown()
        {
            int count = GameSettings.QualityCount;
            int next = (GameSettings.QualityLevel - 1 + Mathf.Max(1, count)) % Mathf.Max(1, count);
            GameSettings.SetQualityLevel(next);
            if (qualityValueText != null)
            {
                qualityValueText.text = $"{GameSettings.QualityName}  ({GameSettings.QualityLevel + 1}/{GameSettings.QualityCount})";
            }
        }

        public void ToggleVibration()
        {
            GameSettings.SetVibrationEnabled(!GameSettings.VibrationEnabled);
            GameSettings.PulseHaptic();
            if (vibrationValueText != null)
            {
                vibrationValueText.text = GameSettings.VibrationEnabled ? "ON" : "OFF";
                vibrationValueText.color = GameSettings.VibrationEnabled
                    ? new Color(0.40f, 0.95f, 1f, 1f)
                    : new Color(0.72f, 0.76f, 0.82f, 0.9f);
            }
        }
    }
}
