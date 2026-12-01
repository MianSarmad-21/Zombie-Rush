using UnityEngine;

namespace ZombieRush.Weapons
{
    /// Fires several pellets in a spread cone per shot instead of one hitscan
    /// ray - shorter effective range, heavier close-up damage than the pistol.
    /// Damage per pellet comes from WeaponData.damage, grown by the wave and the workbench (WeaponBase.ShotDamage).
    public class ShotgunWeapon : WeaponBase
    {
        public int pelletCount = 8;
        public float spreadDegrees = 6f;
        [Header("Pellet pattern (fixed, so a shot at the same range does the same damage)")]
        [Tooltip("Pellets on the inner ring (after the one in the centre); the rest go on the outer ring.")]
        public int innerPellets = 3;
        [Tooltip("Ring sizes as a share of the cone.")]
        [Range(0f, 1f)] public float innerRing = 0.35f, outerRing = 0.75f;
        [Tooltip("Random wobble of each pellet, as a share of the cone.")]
        [Range(0f, 0.5f)] public float jitter = 0.1f;

        public override GunStyle Style => GunStyle.Shotgun;

        /// The pellet cone (the crosshair circle), a little tighter while aiming.
        public override float SpreadDegrees => spreadDegrees * (data != null ? Mathf.Lerp(1f, data.aimSpreadScale, AimAmount) : 1f);

        protected override void Fire()
        {
            float cone = SpreadDegrees;
            float turn = Random.value * 360f;   // the pattern turns from shot to shot, its shape stays
            int outer = Mathf.Max(0, pelletCount - 1 - innerPellets);
            BeginVolley();   // pellets on the same zombie add up into one hit
            for (int i = 0; i < pelletCount; i++)
                HitScan(PatternDirection(i, outer, cone, turn), ShotDamage);
            EndVolley();
        }

        /// Pellet i: the centre, then the inner ring, then the outer ring, each evenly spaced, plus a little wobble.
        Vector3 PatternDirection(int i, int outer, float cone, float turn)
        {
            Vector2 o;
            if (i == 0) o = Vector2.zero;
            else
            {
                bool inner = i <= innerPellets;
                int count = inner ? innerPellets : outer, k = inner ? i - 1 : i - 1 - innerPellets;
                float a = (turn + (inner ? 0f : 180f / Mathf.Max(1, count)) + 360f * k / Mathf.Max(1, count)) * Mathf.Deg2Rad;
                o = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * cone * (inner ? innerRing : outerRing);
            }
            o += Random.insideUnitCircle * cone * jitter;
            return playerCamera.transform.rotation * Quaternion.Euler(o.y, o.x, 0f) * Vector3.forward;
        }
    }
}
