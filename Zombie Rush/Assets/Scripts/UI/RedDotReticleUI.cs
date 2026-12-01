using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Player;

namespace ZombieRush.UI
{
    /// The red dot sight's dot: a glowing point on the HUD while aiming a gun that carries a red dot
    /// (WeaponData.redDotReticle). A real red dot is projected along the sight's own line, so it sits in the middle of
    /// the sight window: at rest that is the screen centre, and when a shot kicks the gun the dot rides up with the
    /// sight (BodyGunPose.TryGetRedDot) and settles back with it. The dot lives on the HUD (built by hand in the scene:
    /// HUD/RedDotReticle, anchored in scale at the centre of a full-screen parent) and fades in with the aim.
    [DefaultExecutionOrder(1100)]   // after BodyGunPose (1000) has placed the kicked gun this frame
    public class RedDotReticleUI : MonoBehaviour
    {
        [Tooltip("The dot image (white sprite, tinted by `color`).")]
        public Image dot;
        public Color color = new Color(1f, 0.08f, 0.05f, 1f);
        [Tooltip("Aim amount (0..1) where the dot starts to show, and where it is full.")]
        public Vector2 fadeIn = new Vector2(0.75f, 0.98f);

        PlayerWeaponController weapons;
        BodyGunPose pose;
        PlayerViewSwitcher seenView;
        Vector2 restMin, restMax;
        bool restReady;

        void LateUpdate()
        {
            if (dot == null) return;
            var view = PlayerViewSwitcher.Local;
            if (view != seenView) { seenView = view; weapons = null; pose = null; }
            if (weapons == null && view != null) weapons = view.TryGetComponent(out PlayerWeaponController own) ? own : view.GetComponentInChildren<PlayerWeaponController>(true);
            if (pose == null && view != null) pose = view.GetComponentInChildren<BodyGunPose>(true);
            var gun = weapons != null ? weapons.CurrentWeapon : null;
            bool on = view != null && view.ScopedAtEye && gun != null && gun.data != null && gun.data.redDotReticle && !gun.IsReloading;
            float a = on ? Mathf.InverseLerp(fadeIn.x, fadeIn.y, view.AimAmount) : 0f;
            var c = color; c.a *= a;
            dot.color = c;
            dot.enabled = a > 0.001f;
            Follow(dot.enabled && pose != null && pose.TryGetRedDot(out Vector2 vp) ? vp - new Vector2(0.5f, 0.5f) : Vector2.zero);
        }

        /// Shifts the dot's anchors (fractions of the full-screen parent) by this much of the screen from its rest spot.
        void Follow(Vector2 shift)
        {
            var rt = dot.rectTransform;
            if (!restReady) { restMin = rt.anchorMin; restMax = rt.anchorMax; restReady = true; }
            rt.anchorMin = restMin + shift;
            rt.anchorMax = restMax + shift;
        }
    }
}
