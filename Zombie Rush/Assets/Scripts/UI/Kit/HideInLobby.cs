using UnityEngine;
using ZombieRush.Core;

namespace ZombieRush.UI.Kit
{
    /// Hides this canvas (the gameplay UI) while the lobby screen is up, so only the briefing shows, and behind the results.
    /// It shows while the HUD editor is open (CUSTOMIZE HUD from the main menu), so the controls can be moved.
    [RequireComponent(typeof(Canvas))]
    public class HideInLobby : MonoBehaviour
    {
        [Tooltip("Also hide it behind the results screen, so the HP bars, score and buttons don't clutter it.")]
        public bool hideOnGameOver = true;

        Canvas canvas;
        GameState state = GameState.Playing;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            GameEvents.OnGameStateChanged += Apply;
            TouchControlsUI.EditingChanged += Refresh;
        }

        void OnDestroy()
        {
            GameEvents.OnGameStateChanged -= Apply;
            TouchControlsUI.EditingChanged -= Refresh;
        }

        void Start() => Apply(GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing);

        void Apply(GameState s) { state = s; Refresh(); }

        void Refresh() => canvas.enabled = (state != GameState.Lobby && !(hideOnGameOver && state == GameState.GameOver)) || TouchControlsUI.Editing;
    }
}
