using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Player;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// The HUD guide arrow (hand-built on the HUD: GuideMarker with Arrow and Label). Before the fight starts it
    /// points at the nearest gun on a base table the player hasn't taken; once they carry a second gun it points at
    /// the exit. Whenever the player can afford a gun upgrade and can get to the workbench (in the base, or the gates
    /// open) it points at the bench. Off screen, it sits on the screen edge with the arrow turned towards the target.
    public class GuideMarkerUI : MonoBehaviour
    {
        public RectTransform content;
        [Tooltip("Arrow image; its art points right (+X) and it is turned towards an off-screen target.")]
        public RectTransform arrow;
        public Text label;
        [Tooltip("Where to send the player once they have a gun: the hall door they walk out of (scene object).")]
        public Transform exitPoint;
        public string gunText = "GRAB A GUN";
        public string exitText = "HEAD OUT TO START THE FIGHT";
        [Tooltip("Label over the workbench while an upgrade is affordable.")]
        public string benchText = "UPGRADE READY";
        [Tooltip("Marker size, as a share of the screen (width, height): it is placed by anchors only.")]
        public Vector2 size = new Vector2(0.2f, 0.12f);
        [Tooltip("Keep the marker this far inside the screen edges (share of the screen).")]
        [Range(0f, 0.3f)] public float edgeMargin = 0.08f;
        [Tooltip("Off screen, the marker never goes below this height (share of the screen): the ammo panel is there.")]
        [Range(0f, 0.5f)] public float minHeight = 0.32f;
        [Tooltip("Marker height above the target, metres.")]
        public float heightOffset = 1.2f;
        [Tooltip("The arrow points down at the target while it is on screen: this angle, degrees (art points right).")]
        public float onScreenAngle = -90f;

        RectTransform area;
        float nextSearch, nextBenchCheck;
        BasePickup gunTarget;
        Workbench bench;
        bool benchReady;

        // a hint's target (FeatureHints): shown during the fight too, until it times out
        static Transform hintTarget;
        static string hintText;
        static float hintUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { hintTarget = null; hintText = null; hintUntil = 0f; }

        /// Points the marker at `target` with `text` for `seconds` (a hint), before or during the fight.
        public static void PointAt(Transform target, string text, float seconds)
        {
            hintTarget = target; hintText = text; hintUntil = Time.unscaledTime + seconds;
        }

        /// Stops pointing at a hint's target.
        public static void ClearPoint() => hintTarget = null;

        void Awake()
        {
            area = (RectTransform)transform;
            if (content != null) content.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var player = PlayerHealth.Instance;
            bool before = SafeBase.Instance != null && !SafeBase.Instance.BattleStarted;
            bool playing = GameManager.Instance == null || GameManager.Instance.State == GameState.Playing;
            Vector3? target = null;
            string text = null;
            if (hintTarget != null && Time.unscaledTime < hintUntil && hintTarget.gameObject.activeInHierarchy
                && playing && cam != null && player != null && !player.IsDead && !GameInput.MenuOpen)
            {
                target = hintTarget.position; text = hintText;
            }
            else if (before && playing && cam != null && player != null && !player.IsDead && !GameInput.MenuOpen)
            {
                if (Time.unscaledTime >= nextSearch) { nextSearch = Time.unscaledTime + 0.5f; gunTarget = NearestFreeGun(player); }
                if (gunTarget != null) { target = gunTarget.transform.position; text = gunText; }
                else if (exitPoint != null) { target = exitPoint.position; text = exitText; }
            }
            if (!target.HasValue && playing && cam != null && player != null && !player.IsDead && !GameInput.MenuOpen)
            {
                // an upgrade the player can pay for: the arrow on the workbench, unless they are already at it or
                // can't get there (outside while the gates are sealed)
                if (Time.unscaledTime >= nextBenchCheck)
                {
                    nextBenchCheck = Time.unscaledTime + 0.5f;
                    if (bench == null) bench = Object.FindAnyObjectByType<Workbench>();
                    bool reachable = player.InSafeBase || !BaseGates.Active || BaseGates.Instance.PitStop || BaseGates.Instance.Phase == GatePhase.Open;
                    benchReady = bench != null && reachable && WorkbenchUI.AnyAffordable();
                }
                if (benchReady && Workbench.Near != bench) { target = bench.transform.position; text = benchText; }
            }
            bool show = target.HasValue;
            if (content != null && content.gameObject.activeSelf != show) content.gameObject.SetActive(show);
            if (!show) return;

            Vector3 vp = cam.WorldToViewportPoint(target.Value + Vector3.up * heightOffset);
            bool behind = vp.z < 0f;
            if (behind) { vp.x = 1f - vp.x; vp.y = 1f - vp.y; }
            bool onScreen = !behind && vp.x > edgeMargin && vp.x < 1f - edgeMargin && vp.y > edgeMargin && vp.y < 1f - edgeMargin;
            Vector2 p = new Vector2(vp.x, vp.y);
            float angle = onScreenAngle;
            if (!onScreen)
            {
                Vector2 d = p - new Vector2(0.5f, 0.5f);
                // behind the player: on the side edge it is nearer to (turn that way), level with the screen centre,
                // clear of the ammo panel at the bottom
                if (behind || d.sqrMagnitude < 1e-6f) d = new Vector2(d.x >= 0f ? 1f : -1f, 0f);
                float k = Mathf.Min((0.5f - edgeMargin) / Mathf.Max(1e-4f, Mathf.Abs(d.x)), (0.5f - edgeMargin) / Mathf.Max(1e-4f, Mathf.Abs(d.y)));
                p = new Vector2(0.5f, 0.5f) + d * k;
                p.y = Mathf.Max(p.y, minHeight);
                angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            }
            if (content != null) { content.anchorMin = p - size * 0.5f; content.anchorMax = p + size * 0.5f; content.offsetMin = content.offsetMax = Vector2.zero; }
            if (arrow != null) arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (label != null && label.text != text) label.text = text;
        }

        static BasePickup NearestFreeGun(PlayerHealth player)
        {
            var weapons = player.GetComponent<PlayerWeaponController>();
            BasePickup best = null; float bestD = float.MaxValue;
            foreach (var p in Object.FindObjectsByType<BasePickup>())
            {
                if (p.kind != PickupKind.Weapon || p.weapon == null || !p.isActiveAndEnabled) continue;
                if (p.display != null && !p.display.activeInHierarchy) continue;     // taken off the table
                if (weapons != null && weapons.IsUnlocked(p.weapon)) continue;
                if (!WaveUnlocks.IsOpen(p.weapon)) continue;   // not open yet this match
                float d = (p.transform.position - player.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            // carrying anything beyond the starting gun is enough: send them out
            if (weapons != null && weapons.weapons != null)
            {
                int owned = 0;
                foreach (var w in weapons.weapons) if (w != null && w.data != null && weapons.IsUnlocked(w.data)) owned++;
                if (owned > Mathf.Max(1, weapons.startingWeapons)) return null;
            }
            return best;
        }
    }
}
