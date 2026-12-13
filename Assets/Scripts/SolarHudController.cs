using UnityEngine;
using UnityEngine.UI;

namespace SolarFlight
{
    public class SolarHudController : MonoBehaviour
    {
        [Header("HUD Elements")]
        public Text scoreValueText;
        public Text multiplierValueText;
        public Image solarFillBar;
        public Text shadowWarningText;
        public Image comboFillBar;
        public Text boostLabel;

        [Header("Overlays")]
        public GameObject titlePanel;
        public GameObject gameOverPanel;
        public Text gameOverReasonText;
        public Text gameOverStatsText;

        [Header("Colors")]
        public Color normalBarColor = new Color(0.95f, 0.96f, 0.98f, 0.92f);
        public Color boostBarColor = new Color(0.32f, 0.90f, 1.0f, 1.0f);
        public Color shadowBarColor = new Color(1.0f, 0.56f, 0.25f, 0.95f);
        public Color crystalPulseColor = new Color(0.55f, 1.0f, 1.0f, 1f);

        private const float RefreshInterval = 0.08f;

        private string _gameOverReason = "RUN ENDED";
        private float _refreshTimer;
        private int _lastScore = int.MinValue;
        private int _lastMultiplier = int.MinValue;
        private float _lastFill = -1f;
        private bool _lastShadowVisible;
        private bool _lastLowOrShadow;
        private bool _lastBoosting;
        private bool _lastBoostLabelVisible;
        private GamePhase _lastPhase = (GamePhase)(-1);
        private int _lastGameOverScore = int.MinValue;
        private float _lastCombo = -1f;
        private float _lastCrystalFeedback = -1f;

        public void SetGameOverReason(string reason)
        {
            _gameOverReason = reason;
        }

        public void Refresh(SolarGameManager gm)
        {
            if (gm == null) return;

            // Rebuilding UGUI meshes every frame (Text + Image fill) is one of the
            // most expensive things on mobile. Only push changes at ~12 Hz and when
            // the value actually changed.
            _refreshTimer += Time.unscaledDeltaTime;
            bool tick = _refreshTimer >= RefreshInterval;
            if (tick) _refreshTimer = 0f;

            int score = Mathf.RoundToInt(gm.Score);
            if (scoreValueText != null && tick && score != _lastScore)
            {
                _lastScore = score;
                scoreValueText.text = score.ToString("N0");
            }

            if (multiplierValueText != null && gm.Multiplier != _lastMultiplier)
            {
                _lastMultiplier = gm.Multiplier;
                multiplierValueText.text = $"x{gm.Multiplier}";
            }

            // Crystal pickup pulse on the score readout.
            if (scoreValueText != null && tick)
            {
                float feedback = gm.CrystalFeedback;
                if (Mathf.Abs(feedback - _lastCrystalFeedback) > 0.03f)
                {
                    _lastCrystalFeedback = feedback;
                    scoreValueText.color = Color.Lerp(Color.white, crystalPulseColor, feedback);
                }
            }

            // Combo window bar (shrinks as the crystal combo expires).
            if (comboFillBar != null && tick)
            {
                bool showCombo = gm.Phase == GamePhase.Playing && gm.ComboTimeRemaining > 0f;
                float combo = gm.ComboNormalized;
                if (comboFillBar.enabled != showCombo) comboFillBar.enabled = showCombo;
                if (Mathf.Abs(combo - _lastCombo) > 0.002f)
                {
                    _lastCombo = combo;
                    comboFillBar.fillAmount = combo;
                }
            }

            if (boostLabel != null)
            {
                bool showBoost = gm.Phase == GamePhase.Playing && gm.player != null && gm.player.IsBoosting;
                if (showBoost != _lastBoostLabelVisible)
                {
                    _lastBoostLabelVisible = showBoost;
                    boostLabel.enabled = showBoost;
                    if (showBoost) boostLabel.text = "BOOST";
                }
            }

            if (solarFillBar != null)
            {
                float norm = Mathf.Clamp01(gm.SolarCharge / Mathf.Max(1f, gm.maxSolarCharge));
                if (tick && Mathf.Abs(norm - _lastFill) > 0.002f)
                {
                    _lastFill = norm;
                    solarFillBar.fillAmount = norm;
                }

                bool boosting = gm.player != null && gm.player.IsBoosting;
                bool lowOrShadow = gm.IsInShadow || norm < 0.25f;
                if (tick || boosting != _lastBoosting || lowOrShadow != _lastLowOrShadow)
                {
                    _lastBoosting = boosting;
                    _lastLowOrShadow = lowOrShadow;
                    Color targetColor = boosting
                        ? boostBarColor
                        : (lowOrShadow ? shadowBarColor : normalBarColor);
                    if (solarFillBar.color != targetColor) solarFillBar.color = targetColor;
                }
            }

            if (shadowWarningText != null)
            {
                bool showShadow = gm.Phase == GamePhase.Playing && gm.IsInShadow;
                if (showShadow != _lastShadowVisible)
                {
                    _lastShadowVisible = showShadow;
                    shadowWarningText.enabled = showShadow;
                }
            }

            if (gm.Phase != _lastPhase)
            {
                _lastPhase = gm.Phase;
                if (titlePanel != null) titlePanel.SetActive(gm.Phase == GamePhase.Title);
                if (gameOverPanel != null) gameOverPanel.SetActive(gm.Phase == GamePhase.GameOver);
            }

            if (gm.Phase == GamePhase.GameOver)
            {
                if (gameOverReasonText != null && gameOverReasonText.text != _gameOverReason)
                {
                    gameOverReasonText.text = _gameOverReason;
                }
                if (gameOverStatsText != null && score != _lastGameOverScore)
                {
                    _lastGameOverScore = score;
                    gameOverStatsText.text =
                        $"SCORE: {score:N0}    |    BEST: {gm.BestScore:N0}\n" +
                        $"DISTANCE: {Mathf.RoundToInt(gm.Distance):N0} m    |    MAX MULT: x{gm.MaxMultiplierThisRun}";
                }
            }
        }
    }
}
