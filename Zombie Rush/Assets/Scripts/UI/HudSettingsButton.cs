using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// The gear button on the in-game HUD: pauses the game and opens Options.
    [RequireComponent(typeof(Button))]
    public class HudSettingsButton : MonoBehaviour
    {
        public PauseMenuUI pauseMenu;

        void Awake() => GetComponent<Button>().onClick.AddListener(Open);

        void Open()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Playing) gm.TogglePause();
            if (pauseMenu != null) pauseMenu.OpenOptions();
        }
    }
}
