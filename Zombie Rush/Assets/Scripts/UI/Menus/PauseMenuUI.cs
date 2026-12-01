using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// Pause screen: Resume, Restart (wave 1), Options, Quit to Menu.
    public class PauseMenuUI : MonoBehaviour
    {
        public UIPanel panel;
        public OptionsMenuUI options;
        public Button resumeButton;
        public Button restartButton;
        public Button optionsButton;
        public Button menuButton;

        [Tooltip("CUSTOMIZE HUD: shown only with touch controls.")]
        public Button hudButton;

        void Awake()
        {
            GameEvents.OnGameStateChanged += HandleState;
            if (resumeButton != null) resumeButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.Resume(); });
            if (restartButton != null) restartButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.RestartLevel(); });
            if (menuButton != null) menuButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.QuitToMenu(); });
            if (optionsButton != null) optionsButton.onClick.AddListener(OpenOptions);
            if (hudButton != null) { hudButton.onClick.AddListener(OpenHudEditor); hudButton.gameObject.SetActive(false); }
        }

        void OpenHudEditor()
        {
            if (panel != null) panel.Hide();
            HudEditor.Open(() =>
            {
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused && panel != null) panel.Show();
            });
        }

        void OnDestroy() => GameEvents.OnGameStateChanged -= HandleState;

        void HandleState(GameState state)
        {
            if (state == GameState.Paused)
            {
                if (hudButton != null) hudButton.gameObject.SetActive(GameSettings.UseTouchControls);
                if (panel != null) panel.Show();
                return;
            }

            if (options != null) options.CloseSilently();
            if (panel != null) panel.Hide();
        }

        /// Opens Options over the pause screen (the in-game gear button uses this).
        public void OpenOptions()
        {
            if (options == null) return;
            if (panel != null) panel.Hide();
            options.Open(() =>
            {
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused && panel != null) panel.Show();
            });
        }
    }
}
