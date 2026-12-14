using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SolarFlight
{
    /// <summary>
    /// Single owner of menu/gameplay presentation and the MainMenu -> Lobby ->
    /// Playing -> Paused/Results flow. SolarGameManager remains the gameplay
    /// simulation and score authority; this component only switches screens,
    /// cameras and scene-object visibility.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        [Header("Core")]
        public SolarGameManager game;
        public PlayerAircraftController player;
        public EndlessWorldGenerator world;
        public FollowCameraRig gameplayCameraRig;
        public Camera gameplayCamera;
        public SolarHudController hud;

        [Header("Menu Presentation")]
        public GameObject menuStage;
        public Camera menuCamera;
        public MenuCameraPresenter menuCameraPresenter;

        [Header("Panels")]
        public MenuPanelAnimator mainMenuPanel;
        public MenuPanelAnimator lobbyPanel;
        public MenuPanelAnimator settingsPanel;
        public MenuPanelAnimator pausePanel;
        public MenuPanelAnimator resultsPanel;

        [Header("Main Menu")]
        public Text bestScoreText;
        public Button quitButton;

        [Header("Results")]
        public Text resultsReasonText;
        public Text resultsScoreText;
        public Text resultsDistanceText;
        public Text resultsCrystalsText;
        public Text resultsBestText;
        public GameObject newRecordBadge;
        public float resultsDelay = 0.65f;

        [Header("Settings")]
        public SettingsMenuController settings;

        private bool _resultsShown;
        private GamePhase _settingsReturnPhase = GamePhase.MainMenu;

        private void Start()
        {
            if (game != null) game.RunEnded += OnRunEnded;
            GameSettings.Load();
            ConfigurePlatformUi();
            GoToMainMenu(true);
        }

        private void OnDestroy()
        {
            if (game != null) game.RunEnded -= OnRunEnded;
        }

        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (game == null) return;

            if (game.Phase == GamePhase.Playing) PauseFlight();
            else if (game.Phase == GamePhase.Paused) ResumeFlight();
        }

        public void GoToMainMenu()
        {
            GoToMainMenu(false);
        }

        private void GoToMainMenu(bool instant)
        {
            Time.timeScale = 1f;
            _resultsShown = false;
            if (game != null) game.EnterMenuState(GamePhase.MainMenu);
            SetMenuPresentation(true);
            SetGameplayPresentation(false);
            if (menuCameraPresenter != null) menuCameraPresenter.SetLobby(false);
            UpdateBestScoreText();
            ShowPanel(mainMenuPanel, instant);
        }

        public void ShowLobby()
        {
            Time.timeScale = 1f;
            if (game != null) game.EnterMenuState(GamePhase.AircraftLobby);
            SetMenuPresentation(true);
            SetGameplayPresentation(false);
            if (menuCameraPresenter != null) menuCameraPresenter.SetLobby(true);
            ShowPanel(lobbyPanel);
        }

        public void OpenSettings()
        {
            _settingsReturnPhase = game != null ? game.Phase : GamePhase.MainMenu;
            ShowPanel(settingsPanel);
        }

        public void CloseSettings()
        {
            if (_settingsReturnPhase == GamePhase.AircraftLobby) ShowPanel(lobbyPanel);
            else ShowPanel(mainMenuPanel);
        }

        public void StartFlight()
        {
            if (game == null) return;
            Time.timeScale = 1f;
            _resultsShown = false;
            HideAllPanels();
            SetMenuPresentation(false);
            SetGameplayPresentation(true);
            if (hud != null) hud.SetVisible(true);
            game.StartRun();
        }

        public void RestartFlight()
        {
            StartFlight();
        }

        public void PauseFlight()
        {
            if (game == null || game.Phase != GamePhase.Playing) return;
            game.PauseRun();
            if (hud != null) hud.SetVisible(false);
            ShowPanel(pausePanel);
        }

        public void ResumeFlight()
        {
            if (game == null || game.Phase != GamePhase.Paused) return;
            game.ResumeRun();
            HideAllPanels();
            if (hud != null) hud.SetVisible(true);
        }

        public void QuitGame()
        {
            if (Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnRunEnded(string reason)
        {
            if (_resultsShown) return;
            _resultsShown = true;
            if (hud != null) hud.SetVisible(false);
            StartCoroutine(ShowResultsAfterDelay(reason));
        }

        private IEnumerator ShowResultsAfterDelay(string reason)
        {
            if (resultsDelay > 0f) yield return new WaitForSecondsRealtime(resultsDelay);
            if (game == null || game.Phase != GamePhase.Results) yield break;
            FillResults(reason);
            ShowPanel(resultsPanel);
        }

        private void FillResults(string reason)
        {
            if (resultsReasonText != null) resultsReasonText.text = string.IsNullOrEmpty(reason) ? "FLIGHT ENDED" : reason;
            if (resultsScoreText != null) resultsScoreText.text = game.LastRunScore.ToString("N0");
            if (resultsDistanceText != null) resultsDistanceText.text = $"{game.LastRunDistance:N0} m";
            if (resultsCrystalsText != null) resultsCrystalsText.text = game.LastRunCrystals.ToString("N0");
            if (resultsBestText != null) resultsBestText.text = game.BestScore.ToString("N0");
            if (newRecordBadge != null) newRecordBadge.SetActive(game.LastRunWasRecord);
        }

        private void UpdateBestScoreText()
        {
            if (bestScoreText != null && game != null) bestScoreText.text = $"BEST SCORE   {game.BestScore:N0}";
        }

        private void ConfigurePlatformUi()
        {
            if (quitButton == null) return;
            bool supportsQuit = !Application.isMobilePlatform &&
                                Application.platform != RuntimePlatform.WebGLPlayer;
            quitButton.gameObject.SetActive(supportsQuit);
        }

        private void SetMenuPresentation(bool enabled)
        {
            if (menuStage != null) menuStage.SetActive(enabled);
            if (menuCamera != null) menuCamera.gameObject.SetActive(enabled);
        }

        private void SetGameplayPresentation(bool enabled)
        {
            if (player != null) player.gameObject.SetActive(enabled);
            if (world != null) world.gameObject.SetActive(enabled);
            if (gameplayCamera != null) gameplayCamera.gameObject.SetActive(enabled);
            if (hud != null) hud.SetVisible(enabled);
        }

        private void ShowPanel(MenuPanelAnimator target, bool instant = false)
        {
            ShowOrHide(mainMenuPanel, target, instant);
            ShowOrHide(lobbyPanel, target, instant);
            ShowOrHide(settingsPanel, target, instant);
            ShowOrHide(pausePanel, target, instant);
            ShowOrHide(resultsPanel, target, instant);
        }

        private static void ShowOrHide(MenuPanelAnimator panel, MenuPanelAnimator target, bool instant)
        {
            if (panel == null) return;
            if (panel == target) panel.Show(instant);
            else panel.Hide(instant);
        }

        private void HideAllPanels()
        {
            if (mainMenuPanel != null) mainMenuPanel.Hide();
            if (lobbyPanel != null) lobbyPanel.Hide();
            if (settingsPanel != null) settingsPanel.Hide();
            if (pausePanel != null) pausePanel.Hide();
            if (resultsPanel != null) resultsPanel.Hide();
        }
    }
}
