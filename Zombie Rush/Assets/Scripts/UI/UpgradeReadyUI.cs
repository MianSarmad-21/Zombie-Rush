using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// Tells the player they can upgrade (hand-built on WorkbenchCanvas): a pulsing "UPGRADE READY" badge on the HUD
    /// while they have the scrap for any upgrade on a gun they carry (or a survivor upgrade), and an on-screen notice
    /// each time that becomes true (not more often than EconomyConfig.readyNoticeGap). Hidden outside play, in menus
    /// and while the player stands at the bench (its own prompt shows then).
    public class UpgradeReadyUI : MonoBehaviour
    {
        [Tooltip("The badge (shown and hidden).")]
        public RectTransform badge;
        [Tooltip("Pulses with the badge: its alpha goes between these.")]
        public Graphic glow;
        public Vector2 glowRange = new Vector2(0.3f, 1f);
        [Tooltip("Badge scale at the bottom and the top of a pulse, and pulses per second.")]
        public Vector2 scaleRange = new Vector2(1f, 1.06f);
        public float pulseSpeed = 1.1f;
        [Tooltip("Second line on the badge; {0} is the interact key on PC.")]
        public Text hintText;
        public string hintFar = "AT THE BASE WORKBENCH";
        public string hintNear = "PRESS [{0}] AT THE WORKBENCH";
        [Tooltip("Seconds between affordability checks.")]
        public float checkEvery = 0.25f;

        bool affordable, wasAffordable;
        float nextCheck, lastNotice = -999f, shownAt;

        void Awake() { if (badge != null) badge.gameObject.SetActive(false); }

        void OnEnable() => GameEvents.OnGameStateChanged += HandleState;
        void OnDisable() => GameEvents.OnGameStateChanged -= HandleState;

        // a new match: the first upgrade of it gets its notice again
        void HandleState(GameState s) { if (s != GameState.Playing) { wasAffordable = false; lastNotice = -999f; } }

        void Update()
        {
            var player = PlayerHealth.Instance;
            bool playing = (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing)
                           && player != null && !player.IsDead && !GameInput.MenuOpen
                           && !ZombieRush.Effects.IntroCutscene.Playing;
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + checkEvery;
                affordable = playing && WorkbenchUI.AnyAffordable();
                if (affordable && !wasAffordable) Announce();
                wasAffordable = affordable;
            }

            bool show = playing && affordable && Workbench.Near == null;
            if (badge == null) return;
            if (badge.gameObject.activeSelf != show) { badge.gameObject.SetActive(show); if (show) shownAt = Time.unscaledTime; }
            if (!show) return;

            float k = 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime - shownAt) * pulseSpeed * Mathf.PI * 2f);
            // pops in, then breathes
            float pop = Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.25f);
            float popScale = Mathf.Lerp(1.35f, 1f, 1f - (1f - pop) * (1f - pop));
            badge.localScale = Vector3.one * popScale * Mathf.Lerp(scaleRange.x, scaleRange.y, k);
            if (glow != null) { var c = glow.color; c.a = Mathf.Lerp(glowRange.x, glowRange.y, k); glow.color = c; }
            if (hintText != null)
                hintText.text = player != null && player.InSafeBase && !GameSettings.UseTouchControls
                    ? string.Format(hintNear, GameInput.InteractKey) : hintFar;
        }

        void Announce()
        {
            var cfg = EconomyConfig.Current;
            if (Time.unscaledTime - lastNotice < cfg.readyNoticeGap) return;
            lastNotice = Time.unscaledTime;
            GameEvents.RaiseNotice(cfg.readyTitle, cfg.readySubtitle);
            var lib = SoundManager.Library;
            if (lib != null) SoundManager.PlayUI(lib.coin, 0.9f);
        }
    }
}
