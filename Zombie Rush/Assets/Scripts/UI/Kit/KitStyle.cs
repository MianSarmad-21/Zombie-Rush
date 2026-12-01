using UnityEngine;

namespace ZombieRush.UI.Kit
{
    /// Colours and motion of the whole UI (Resources/ZombieRush/UI/KitStyle): the one place the palette lives.
    /// UITheme reads its colours from here, and the live widgets (health, ammo, heartbeat, radar) do too.
    [CreateAssetMenu(fileName = "KitStyle", menuName = "Zombie Rush/UI Kit Style")]
    public class KitStyle : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/UI/KitStyle";

        [Header("Palette")]
        public Color amber = new Color(1f, 0.72f, 0.22f);
        public Color bone = new Color(0.95f, 0.92f, 0.86f);
        public Color olive = new Color(0.16f, 0.38f, 0.14f);
        public Color charcoal = new Color(0.05f, 0.05f, 0.05f);
        public Color blood = new Color(0.8f, 0.07f, 0.06f);
        public Color ink = new Color(0.45f, 0.03f, 0.03f);
        public Color inkDark = new Color(0.1f, 0.095f, 0.095f);
        public Color radar = new Color(0.52f, 0.95f, 0.38f);
        public Color muted = new Color(0.66f, 0.63f, 0.58f);
        public Color armor = new Color(0.45f, 0.75f, 0.95f);
        [Tooltip("Reward and highlight colour: score pop-ups, streaks, the selected item.")]
        public Color gold = new Color(0.94f, 0.78f, 0.37f);
        [Tooltip("Safety colour: the safe base, friendly markers.")]
        public Color safe = new Color(0.25f, 0.84f, 0.91f);
        [Tooltip("Faint text and disabled items.")]
        public Color dim = new Color(0.29f, 0.31f, 0.34f);
        [Tooltip("Darkest red: blood backings, danger fills.")]
        public Color bloodDark = new Color(0.29f, 0.03f, 0.03f);
        [Tooltip("Panel backing (dark, see-through) and its softer variant.")]
        public Color panel = new Color(0.03f, 0.04f, 0.05f, 0.62f), panelSoft = new Color(0.03f, 0.04f, 0.05f, 0.38f);
        [Tooltip("Thin dividers and frames.")]
        public Color line = new Color(1f, 1f, 1f, 0.18f);
        [Header("Neon HUD")]
        [Tooltip("Health bar, heart and HP number.")]
        public Color hp = new Color(1f, 0.16f, 0.2f);
        [Tooltip("Health bar when health is low.")]
        public Color hpLow = new Color(1f, 0.05f, 0.05f);
        [Tooltip("Armour bar, shield and AP number.")]
        public Color ap = new Color(0.18f, 0.66f, 1f);
        [Tooltip("Cyan button rings and icons (move, view, jump, crouch, swap).")]
        public Color neonCyan = new Color(0.25f, 0.85f, 1f);
        [Tooltip("Orange button rings and icons (fire, reload, turret) and the wave title.")]
        public Color neonOrange = new Color(1f, 0.55f, 0.15f);
        [Tooltip("Red neon: kill counter, crosshair, wave plate line.")]
        public Color neonRed = new Color(1f, 0.22f, 0.16f);
        [Tooltip("XP bar.")]
        public Color xp = new Color(0.2f, 0.75f, 1f);
        [Tooltip("Shadow under white text (keeps it readable over a bright sky or fire).")]
        public Color textShadow = new Color(0f, 0f, 0f, 0.85f);

        [Header("Heartbeat")]
        [Tooltip("Beats per minute at full health and at almost none.")]
        public Vector2 bpm = new Vector2(68f, 150f);
        [Tooltip("Below this share of health the trace turns amber, below lowHealth red.")]
        [Range(0f, 1f)] public float hurtHealth = 0.6f;
        [Range(0f, 1f)] public float lowHealth = 0.3f;

        [Header("Motion")]
        [Tooltip("How long a slapped-on tape or plate takes to settle, seconds.")]
        public float slapTime = 0.22f;
        [Tooltip("Punch size when a number changes (share of its size).")]
        public float punch = 0.25f;

        static KitStyle current;
        public static KitStyle Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<KitStyle>(ResourcePath);
                if (current == null) { current = CreateInstance<KitStyle>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
