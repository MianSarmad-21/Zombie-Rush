using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// "[E] CUT THE GATE CURRENT" while the local player stands at a gate switch (GateSwitch.Near), or why it can't be
    /// used right now (gates sealed, no power, already off). Hand-built on the HUD canvas (GateSwitchPrompt: a copy of the
    /// workbench prompt); on touch the prompt itself is the button. This sits on the always-on root and shows or hides
    /// the prompt.
    public class GateSwitchPrompt : MonoBehaviour
    {
        public GameObject prompt;
        public Text label;
        public Button button;
        [Tooltip("Label colour when the switch can be used, and when it can't.")]
        public Color usableColor = Color.white, blockedColor = new Color(1f, 0.55f, 0.35f);

        void Awake()
        {
            if (prompt != null) prompt.SetActive(false);
            if (button != null) button.onClick.AddListener(Press);
        }

        static void Press()
        {
            var s = GateSwitch.Near;
            if (s != null && s.gate != null) s.gate.RequestOff(s.outsideSwitch);
        }

        void LateUpdate()
        {
            if (prompt == null) return;
            var s = GateSwitch.Near;
            bool show = s != null && !GameInput.MenuOpen;
            if (prompt.activeSelf != show) prompt.SetActive(show);
            if (!show || label == null) return;
            label.text = s.PromptText(out bool usable);
            label.color = usable ? usableColor : blockedColor;
            if (button != null) button.interactable = usable;
        }
    }
}
