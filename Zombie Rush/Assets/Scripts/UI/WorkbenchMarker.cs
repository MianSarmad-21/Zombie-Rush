using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// The floating sign over the base workbench (hand-built world-space canvas, Editor/WorkbenchMarkerTools.cs): the
    /// workbench icon in a neon ring with an UPGRADES plate, always facing the camera, bobbing, and growing with
    /// distance so it stays readable across the base. It turns gold and pulses with UPGRADE READY while the player
    /// can afford an upgrade, and dims while they stand at the bench. Also drives the glowing ring on the floor.
    public class WorkbenchMarker : MonoBehaviour
    {
        public WorkbenchMarkerConfig config;
        [Tooltip("The sign's canvas (faces the camera; its alpha fades it).")]
        public CanvasGroup sign;
        public Image glow;
        public Image ring;
        public Image icon;
        public Text label;
        [Tooltip("The floor ring's canvas group and its ring image.")]
        public CanvasGroup floor;
        public Image floorRing;

        Vector3 basePos, baseScale;
        float alpha;

        void Awake()
        {
            basePos = sign != null ? sign.transform.localPosition : Vector3.zero;
            baseScale = sign != null ? sign.transform.localScale : Vector3.one;
            if (sign != null) sign.alpha = 0f;
            if (floor != null) floor.alpha = 0f;
        }

        void LateUpdate()
        {
            if (config == null || sign == null) return;
            var player = PlayerHealth.Instance;
            var cam = Camera.main;
            bool playing = (GameManager.Instance == null || GameManager.Instance.State == GameState.Playing)
                           && player != null && !player.IsDead && cam != null
                           && !ZombieRush.Effects.IntroCutscene.Playing;
            Vector3 flat = player != null ? player.transform.position - transform.position : Vector3.positiveInfinity;
            flat.y = 0f;
            bool inRange = playing && flat.magnitude <= config.showDistance;
            bool atBench = Workbench.Near != null;
            float want = !inRange ? 0f : atBench ? config.atBenchAlpha : 1f;
            alpha = Mathf.MoveTowards(alpha, want, Time.unscaledDeltaTime / Mathf.Max(0.01f, config.fadeTime));
            sign.alpha = alpha;
            if (floor != null) floor.alpha = inRange ? 1f : 0f;
            if (alpha <= 0f && (floor == null || floor.alpha <= 0f)) return;

            bool ready = WorkbenchUI.AnyAffordable();
            float speed = ready ? config.readyPulseSpeed : config.idlePulseSpeed;
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed * Mathf.PI * 2f);
            Color tint = ready ? config.readyColor : config.idleColor;
            Vector2 g = ready ? config.readyGlow : config.idleGlow;

            // faces the camera, bobs, and grows with distance (never smaller than built)
            var t = sign.transform;
            float bob = Mathf.Sin(Time.unscaledTime * config.bobSpeed * Mathf.PI * 2f) * config.bobHeight;
            t.localPosition = basePos + Vector3.up * bob;
            Vector3 toSign = t.position - cam.transform.position;
            if (toSign.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(toSign, Vector3.up);
            float far = Mathf.Clamp(toSign.magnitude / Mathf.Max(0.01f, config.fullSizeDistance), 1f, config.maxDistanceScale);
            float pulse = ready ? Mathf.Lerp(1f, config.readyPulseScale, k) : 1f;
            t.localScale = baseScale * far * pulse;

            if (ring != null) ring.color = tint;
            if (glow != null) { var c = tint; c.a = Mathf.Lerp(g.x, g.y, k); glow.color = c; }
            if (icon != null) icon.color = config.iconColor;
            if (label != null) { label.text = ready ? config.readyText : config.idleText; label.color = ready ? config.readyColor : config.iconColor; }
            if (floorRing != null) { var c = tint; c.a = Mathf.Lerp(config.floorGlow.x, config.floorGlow.y, k); floorRing.color = c; }
        }
    }
}
