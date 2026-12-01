using UnityEngine;
using ZombieRush.Core;
using ZombieRush.Player;

namespace ZombieRush.World
{
    /// The gun workbench in the safe base. Stand at it and press E (touch: tap the prompt) to open the upgrade
    /// panel (WorkbenchUI), where scrap buys damage, magazine and reload levels for the guns the player carries.
    public class Workbench : MonoBehaviour
    {
        /// The workbench the local player stands at, or null.
        public static Workbench Near { get; private set; }

        [Tooltip("How close the player has to stand, metres (flat distance from this object).")]
        public float useDistance = 2.4f;
        [Tooltip("Optional glow light; it pulses while the player can afford an upgrade.")]
        public Light glow;
        [Tooltip("Glow intensity at rest and at the top of a pulse.")]
        public Vector2 glowRange = new Vector2(1.2f, 3f);
        [Tooltip("Pulses per second of the glow.")]
        public float glowSpeed = 1.5f;

        bool interactWasHeld;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Near = null;

        void OnDisable() { if (Near == this) Near = null; }

        void Update()
        {
            var player = PlayerHealth.Instance;
            Vector3 d = player != null ? player.transform.position - transform.position : Vector3.positiveInfinity;
            d.y = 0f;
            bool near = player != null && !player.IsDead && d.magnitude < useDistance
                        && (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing);
            if (near) Near = this;
            else if (Near == this) { Near = null; if (GameInput.MenuOpen && ZombieRush.UI.WorkbenchUI.IsOpen) GameInput.CloseMenu(); }

            // a fresh press of interact opens the panel (holding E from a chest doesn't)
            bool held = GameInput.InteractHeld;
            if (near && held && !interactWasHeld && !GameInput.MenuOpen) ZombieRush.UI.WorkbenchUI.Open();
            interactWasHeld = held;

            if (glow != null)
            {
                bool tempting = ZombieRush.UI.WorkbenchUI.AnyAffordable();
                float k = tempting ? 0.5f + 0.5f * Mathf.Sin(Time.time * glowSpeed * Mathf.PI * 2f) : 0f;
                glow.intensity = Mathf.Lerp(glowRange.x, glowRange.y, k);
            }
        }
    }
}
