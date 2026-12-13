using UnityEngine;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;

namespace ZombieRush.World
{
    /// The players' base: a fixed-size safe zone around the PlayerBase marker.
    ///   - zombies can never enter it (ZombieAI keeps them at the edge) and players
    ///     inside can't be hurt;
    ///   - with an outline (Level > Safe Zone Power Fence) the zone is the yard wall's line plus the reach of the power
    ///     fence on it (SafeZonePowerConfig.shockReach): the reason the dead stay out (PowerFence, GateCurrent);
    ///     without one it is the old circle (radius, half circle);
    ///   - the starting gear (BasePickup) lives here;
    ///   - waves don't start until a player first steps out into the fight zone.
    /// The fight zone (ZoneManager) surrounds it and is what coins expand.
    /// Half circle mode: covers the base building from its back edge (shared with the
    /// fight zone's straight edge) to a little in front of it, opening toward transform.forward.
    public class SafeBase : MonoBehaviour
    {
        public static SafeBase Instance { get; private set; }

        [Tooltip("Radius of the safe zone in metres. Fixed - it never grows.")]
        public float radius = 12f;
        [Tooltip("Optional glowing edge ring (a ZoneBoundaryFX child).")]
        public ZoneBoundaryFX ring;
        [Tooltip("Show the glowing energy wall round the base. Off: the compound's sandbags and barriers mark it.")]
        public bool showRing = false;
        [Tooltip("Players can't shoot while inside the base (they can't be hurt there either).")]
        public bool noFiringInside = true;
        [Tooltip("Seconds after stepping back in before the base protects a player: no peeking out the door to shoot and " +
                 "ducking back in to dodge every hit. Zombies keep after the player until then.")]
        public float reentryGrace = 1.5f;
        [Tooltip("Where players start (and come back after falling): inside the hall, facing the door. Set by the compound tool.")]
        public Transform playerStart;

        [Header("Power fence (Level > Safe Zone Power Fence)")]
        [Tooltip("Shock reach, zombie flinch and wait distances, fence look, gate switches.")]
        [UnityEngine.Serialization.FormerlySerializedAs("uv")] public SafeZonePowerConfig power;
        [Tooltip("The yard wall's outer line, world X/Z, in order round the base (gates bridged). Empty: the circle.")]
        public Vector2[] outline = new Vector2[0];

        public bool HasOutline => outline != null && outline.Length >= 3;
        /// False while the fence power is down (BaseGates: someone was inside when the gates sealed): no protection, firing allowed, zombies walk in.
        public bool Powered => !BaseGates.PowerIsDown;
        /// Metres the safe zone reaches past the wall line: clearance off the stone plus the fence's shock reach.
        public float LightBand => HasOutline && power != null ? power.wallClearance + power.shockReach : 0f;

        /// A free spot at the start point (or right next to it) for a player capsule, facing the start's way.
        public bool TryGetStart(out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (playerStart == null) return false;
            Vector3 f = Vector3.ProjectOnPlane(playerStart.forward, Vector3.up);
            rotation = f.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(f.normalized, Vector3.up) : Quaternion.identity;
            for (float r = 0f; r <= 3f; r += 0.75f)
                for (int i = 0; i < (r <= 0f ? 1 : 8); i++)
                {
                    Vector3 p = playerStart.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * r;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    position = p + Vector3.up * 0.05f;
                    return true;
                }
            position = playerStart.position + Vector3.up * 0.05f;
            return true;
        }
        [Tooltip("The base building (set by Level > Fit Half-Circle Zones To Base Building).")]
        public Transform building;
        [Tooltip("Walk map (zombie paths): the building's ground floor up to this height above the base centre is baked as " +
                 "the base area zombies use while the fence power is down; everything higher (decks, roof, helipad) is never walkable.")]
        public float walkMapFloorHeight = 1.2f;

        [Header("Half circle")]
        [Tooltip("Half circle opening toward this object's forward, straight edge behind it.")]
        public bool halfCircle;
        [Tooltip("Metres from this marker back to the straight edge.")]
        public float backOffset = 10f;

        /// True once any player has left the base; WaveManager waits for this.
        public bool BattleStarted { get; private set; }

        public Vector3 Center => transform.position;

        public Vector3 Forward
        {
            get
            {
                if (!halfCircle) return Vector3.zero;
                var f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.zero;
            }
        }

        public ZoneShape Shape => new ZoneShape(Center - Forward * backOffset, radius, Forward);

        bool localInside = true;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (ring != null && !showRing) ring.gameObject.SetActive(false);   // the energy wall is off: the compound marks the base
            else if (ring != null)
            {
                var shape = Shape;
                ring.SetShape(shape.forward, straightEdge: false);   // the fight zone's wall already runs along the back
                ring.SetZone(shape.center, radius, false);
            }
            GameEvents.RaiseSafeBaseChanged(true);
            if (HasOutline && power != null) GameEvents.RaiseNotice(power.noticeTitle, power.noticeStart);
            else GameEvents.RaiseNotice("SAFE BASE", noFiringInside ? "GEAR UP  ·  NO FIRING IN THE BASE  ·  STEP OUT TO FIGHT" : "GEAR UP  ·  STEP OUT TO START THE WAVE");
            ZombieRush.UI.SafeZoneLabel.Ensure(this); // floating "SAFE ZONE" sign over the base building
        }

        /// Flat (XZ) test - height doesn't matter, the base is a cylinder (or half of one), or the wall outline and its light.
        public bool Contains(Vector3 position, float margin = 0f)
        {
            if (!HasOutline) return Shape.Contains(position, margin);
            var p = new Vector2(position.x, position.z);
            return InsideOutline(p) || Nearest(p, out _, out _) <= LightBand + margin;
        }

        /// False while this spot is inside a base where firing is not allowed.
        public static bool FiringAllowedAt(Vector3 position) =>
            Instance == null || !Instance.noFiringInside || !Instance.Powered || !Instance.Contains(position);

        /// Nearest point just outside the zone's edge (`outside` metres past it), towards `position`.
        public Vector3 EdgePoint(Vector3 position, float outside = 0.6f)
        {
            if (!HasOutline) return Shape.OutsidePoint(position, outside);
            var p = new Vector2(position.x, position.z);
            float d = Nearest(p, out var q, out var n);
            // past a corner the way out is straight away from it; on a side (or inside) it is the side's outward normal
            if (d > 0.01f && !InsideOutline(p)) n = (p - q) / d;
            var e = q + n * (LightBand + outside);
            return new Vector3(e.x, position.y, e.y);
        }

        float winding;   // +1: the outline runs anticlockwise seen from above (x right, z up), -1 clockwise

        bool InsideOutline(Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector2 a = outline[i], b = outline[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        /// Distance from `p` to the outline, the nearest point on it and that side's outward normal.
        float Nearest(Vector2 p, out Vector2 point, out Vector2 normal)
        {
            if (winding == 0f)
            {
                float area = 0f;
                for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++) area += outline[j].x * outline[i].y - outline[i].x * outline[j].y;
                winding = area >= 0f ? 1f : -1f;
            }
            float best = float.MaxValue;
            point = outline[0]; normal = Vector2.up;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length], ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                Vector2 q = a + ab * t;
                float d = (p - q).magnitude;
                if (d >= best) continue;
                best = d; point = q;
                normal = len2 > 1e-6f ? new Vector2(ab.y, -ab.x).normalized * winding : Vector2.up;
            }
            return best;
        }

        void Update()
        {
            if (!BattleStarted && !ZombieRush.Effects.IntroCutscene.Playing)   // the intro walks the player about: not a start
            {
                foreach (var p in PlayerHealth.All)
                    if (p != null && !p.IsDead && !Contains(p.transform.position))
                    {
                        BattleStarted = true;
                        GameEvents.RaiseBattleStarted();
                        break;
                    }
            }

            var local = PlayerHealth.Instance;
            if (local == null) return;
            bool inside = Contains(local.transform.position);
            if (inside == localInside) return;
            localInside = inside;
            GameEvents.RaiseSafeBaseChanged(inside);
            if (inside && BattleStarted && Powered && !local.LockedOut)
            {
                if (HasOutline && power != null) GameEvents.RaiseNotice(power.noticeTitle, power.noticeInside);
                else GameEvents.RaiseNotice("SAFE BASE", noFiringInside ? "ZOMBIES CAN'T GET IN  ·  NO FIRING HERE" : "ZOMBIES CAN'T GET IN");
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.8f);
            if (HasOutline)
            {
                float y = transform.position.y + 0.3f;
                for (int i = 0; i < outline.Length; i++)
                {
                    Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                    Gizmos.DrawLine(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y));
                }
                Gizmos.color = new Color(0.6f, 0.25f, 1f, 0.8f);   // the light strip's outer edge, where zombies stop
                for (int i = 0; i < 96; i++)
                {
                    var e = EdgePoint(Center + Quaternion.Euler(0f, i * 3.75f, 0f) * Vector3.forward * 40f, 0f); e.y = y;
                    var e2 = EdgePoint(Center + Quaternion.Euler(0f, (i + 1) * 3.75f, 0f) * Vector3.forward * 40f, 0f); e2.y = y;
                    Gizmos.DrawLine(e, e2);
                }
                return;
            }
            var shape = Shape;
            var lift = Vector3.up * 0.2f;
            const int n = 48;
            for (int i = 0; i < n; i++)
                Gizmos.DrawLine(shape.center + shape.Direction(i / (float)n) * radius + lift,
                                shape.center + shape.Direction((i + 1) / (float)n) * radius + lift);
            if (shape.Half)
                Gizmos.DrawLine(shape.center - shape.Right * radius + lift, shape.center + shape.Right * radius + lift);
        }
#endif
    }
}
