using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.World
{
    /// "Press and hold [E] to open the supply crate" under the crosshair while the player stands at a locked
    /// chest, with a thin line that fills as the key is held. On touch the prompt itself is the button: hold it.
    /// Hand-built on the HUD canvas (ChestPrompt: Panel with Label and Bar/Fill); this sits on the always-on
    /// root and shows or hides the panel.
    public class ChestPrompt : MonoBehaviour
    {
        public static LootChest Target { get; private set; }
        static ChestPrompt instance;

        public GameObject panel;
        public Text label;
        [Tooltip("The progress line's fill: its right edge (anchorMax.x) follows the hold.")]
        public RectTransform fill;
        [Tooltip("Prompt with a keyboard; {0} is the interact key, {1} the price in scrap.")]
        public string keyText = "Press and hold  [{0}]  to open the supply crate  ·  {1} SCRAP";
        [Tooltip("Prompt on touch controls; {0} is the price in scrap.")]
        public string touchText = "Hold here to open the supply crate  ·  {0} SCRAP";
        [Tooltip("Shown when the player has too little scrap; {0} is the price, {1} what they have.")]
        public string needText = "NEED {0} SCRAP TO OPEN  ·  YOU HAVE {1}";
        [Tooltip("Label colour when the player can pay, and when they cannot.")]
        public Color payColor = Color.white, needColor = new Color(1f, 0.35f, 0.3f);
        [Tooltip("Fade speed of the prompt (per second) and the scale it grows in from.")]
        public float fadeSpeed = 8f, startScale = 0.85f;
        float fade;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; Target = null; }

        void Awake()
        {
            instance = this;
            if (panel != null) panel.SetActive(false);
        }

        void OnDestroy() { if (instance == this) instance = null; }

        public static void Show(LootChest chest) => Target = chest;

        public static void Hide(LootChest chest)
        {
            if (Target != chest) return;
            Target = null;
            GameInput.TouchRelease(TouchAction.Interact);
        }

        void LateUpdate()
        {
            if (panel == null) return;
            bool show = Target != null && !Target.Opened;
            fade = Mathf.MoveTowards(fade, show ? 1f : 0f, Time.unscaledDeltaTime * fadeSpeed);
            if (panel.activeSelf != fade > 0.01f) panel.SetActive(fade > 0.01f);
            if (!panel.activeSelf) return;
            panel.transform.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, fade);
            if (label != null)
            {
                int cost = LootChest.Cost;
                bool pay = LootChest.CanAfford;
                int have = Player.PlayerCurrency.Instance != null ? Player.PlayerCurrency.Instance.Coins : 0;
                label.text = !pay ? string.Format(needText, cost, have)
                           : GameSettings.UseTouchControls ? string.Format(touchText, cost) : string.Format(keyText, GameInput.InteractKey, cost);
                label.color = pay ? payColor : needColor;
            }
            if (fill != null) fill.anchorMax = new Vector2(Target != null ? Target.Progress : 1f, fill.anchorMax.y);
        }
    }

    /// Touch: holding the prompt panel is holding "open".
    public class ChestPromptPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public void OnPointerDown(PointerEventData e) => GameInput.TouchPress(TouchAction.Interact);
        public void OnPointerUp(PointerEventData e) => GameInput.TouchRelease(TouchAction.Interact);
        public void OnPointerExit(PointerEventData e) => GameInput.TouchRelease(TouchAction.Interact);
    }
}
