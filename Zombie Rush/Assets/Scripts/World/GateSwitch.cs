using UnityEngine;
using ZombieRush.Core;
using ZombieRush.Player;

namespace ZombieRush.World
{
    /// A gate's power switch on the yard wall (PowerSwitch.fbx), one inside and one outside each gate. Stand at it and
    /// press interact (E; touch: tap the prompt, GateSwitchPrompt) to cut the gate's current (GateCurrent.RequestOff).
    /// The handle drops while the current is off; the red LIVE lamp is lit while the gate is live, the green OFF lamp
    /// while it is cut, neither with no power.
    public class GateSwitch : MonoBehaviour
    {
        /// The switch the local player stands at, or null.
        public static GateSwitch Near { get; private set; }

        public GateCurrent gate;
        [Tooltip("On the outside face of the wall (only works while the gates aren't sealed).")]
        public bool outsideSwitch;
        [Tooltip("Flat way the switch faces, away from the wall (where the player stands to use it).")]
        public Vector3 front = Vector3.forward;
        public Transform lever;
        [Tooltip("Red lamp, lit while the gate's current is live.")]
        public Renderer lamp;
        [Tooltip("Green lamp, lit while the current is cut.")]
        public Renderer lampOff;

        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        Quaternion leverRest;
        float leverNow;
        bool interactWasHeld;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Near = null;

        void Awake()
        {
            if (lever != null) leverRest = lever.localRotation;
        }

        void OnDisable() { if (Near == this) Near = null; }

        /// Prompt for the local player at this switch: the action, or why it can't be used.
        public string PromptText(out bool usable)
        {
            var cfg = gate != null ? gate.config : null;
            usable = false;
            if (cfg == null) return "";
            if (!gate.CanSwitch(outsideSwitch, out string why)) return why;
            usable = true;
            return GameSettings.UseTouchControls ? cfg.promptTouch : string.Format(cfg.promptKey, GameInput.InteractKey);
        }

        void Update()
        {
            if (gate == null || gate.config == null) return;
            var cfg = gate.config;

            // the local player at this switch
            var player = PlayerHealth.Instance;
            Vector3 d = player != null ? player.transform.position - transform.position : Vector3.positiveInfinity;
            float up = d.y; d.y = 0f;
            bool near = player != null && !player.IsDead && d.magnitude < cfg.switchUseDistance && up > -2.5f && up < 1f
                        && (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing);
            if (near) Near = this;
            else if (Near == this) Near = null;

            // a fresh press of interact throws it (holding E from a chest or the bench doesn't)
            bool held = GameInput.InteractHeld;
            if (near && held && !interactWasHeld && !GameInput.MenuOpen && gate.CanSwitch(outsideSwitch, out _)) gate.RequestOff(outsideSwitch);
            interactWasHeld = held;

            // lever: down while the current is off
            float target = gate.SwitchedOff ? 1f : 0f;
            leverNow = Mathf.MoveTowards(leverNow, target, Time.deltaTime * cfg.leverSpeed / Mathf.Max(1f, Mathf.Abs(cfg.leverAngle)));
            // the hub turns on the box's width axis (the model's X, in the lever's parent space)
            if (lever != null) lever.localRotation = Quaternion.AngleAxis(leverNow * cfg.leverAngle, Vector3.right) * leverRest;

            // lamps: red while live, green while cut, both dark without power
            bool power = !BaseGates.PowerIsDown;
            Lamp(lamp, cfg.lampLive, power && !gate.SwitchedOff, cfg.lampGlow);
            Lamp(lampOff, cfg.lampOff, power && gate.SwitchedOff, cfg.lampGlow);
        }

        void Lamp(Renderer r, Color c, bool lit, float glow)
        {
            if (r == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(EmissionColor, lit ? c * glow : Color.black);
            block.SetColor(BaseColor, c * (lit ? 0.6f : 0.18f));
            r.SetPropertyBlock(block);
        }
    }
}
