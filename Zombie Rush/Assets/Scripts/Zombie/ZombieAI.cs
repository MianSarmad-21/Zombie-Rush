using UnityEngine;
using UnityEngine.AI;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;
using ZombieRush.World;

namespace ZombieRush.Zombie
{
    /// Always-chases-the-player zombie. Far off it follows a walk-map (NavMesh) route round buildings; on the
    /// way it sphere-casts ahead and, when a wall or prop is in the way, steers along the surface tangent (like
    /// a hand sliding along a wall) until it clears it. Other zombies are on their own layer and never block
    /// that probe; Separation keeps them apart instead.
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(ZombieHealth))]
    public class ZombieAI : MonoBehaviour
    {
        const float Gravity = 20f;
        const float DefaultTargetRadius = 0.35f;

        [Tooltip("Optional override; normally the config on ZombieHealth is used.")]
        public ZombieConfigData config;

        /// Set by whatever spawned this zombie (e.g. WaveManager, from WaveBalanceConfig) to scale attack
        /// damage on later, harder waves. 1 = config's base values.
        public float difficultyMultiplier = 1f;
        /// Set by the spawner to scale walk and run speed on later waves. 1 = config's base values.
        public float speedMultiplier = 1f;

        [Tooltip("Chase the player from any distance, ignoring sightRange (set for wave-spawned zombies).")]
        public bool alwaysHunt;

        /// Ranged zombie (set by ZombieSpitter): never claws; stands still facing the target once within
        /// holdRange while hasShot says it can see it.
        [System.NonSerialized] public bool rangedOnly;
        [System.NonSerialized] public float holdRange;
        [System.NonSerialized] public System.Func<bool> hasShot;
        /// Never claws (set by BellyBurst): it keeps walking at the target and its own ability does the damage.
        [System.NonSerialized] public bool noMelee;

        [Header("Obstacle avoidance")]
        public float probeDistance = 1.6f;
        public float probeRadius = 0.45f;
        public float avoidCommitTime = 0.35f; // briefly commits to a tangent direction to avoid jittering
        [Tooltip("Tip: put zombies on their own layer and exclude it here to skip zombie-vs-zombie probe hits entirely.")]
        public LayerMask obstacleMask = ~0;

        [Header("Last-resort unstuck")]
        public float stuckCheckInterval = 0.5f;
        public float stuckDistanceThreshold = 0.15f;
        public float escapeDuration = 1.2f;
        [Tooltip("Must get this much closer to its target every progressWindow seconds, or it counts as stuck.")]
        public float progressMin = 0.6f;
        public float progressWindow = 2f;

        CharacterController controller;
        ZombieHealth health;
        ZombieConfigData cfg;
        Transform player;
        PlayerHealth playerHealth;
        float targetRadius = DefaultTargetRadius;
        bool guarding;          // every player is in the safe base: wait at its edge
        Vector3 guardPoint;
        Vector3 targetPosition;
        float retargetTimer;
        const float RetargetInterval = 0.4f;

        float attackTimer;
        const float SwingRecovery = 0.45f;   // seconds a swing keeps its attack slot after the hit lands
        bool hitPending;        // swing started, damage not landed yet (config.attackHitDelay > 0)
        float hitPendingTimer;
        float gravityVelocity;
        float groanTimer;

        Vector3 avoidTangent;
        float avoidHoldTimer;
        float nextProbeTime;

        const float RepathInterval = 0.5f;
        const float DirectChaseDistance = 3f;
        bool toBreach;    // routing to the base gate (BaseGates.TryBreachPoint) rather than to the player
        NavMeshPath path; // created in Awake: Unity forbids NavMeshPath in field initializers
        Vector3[] corners = new Vector3[16];   // reused route buffer (grows when a route has more corners)
        int cornerCount;
        int pathCorner = -1;
        float repathTimer;

        /// Result of the last route plan, for test logs ("complete path", "partial path", "no path", ...).
        public string RouteNote { get; private set; } = "";
        /// The player this zombie is after (null when none).
        public Transform Target => player;
        /// Every player is in the safe base and this zombie waits at its edge.
        public bool IsGuarding => guarding;
        float holdTimer;
        /// Stand still facing the target for a while (a ranged attack, e.g. ZombieSpitter).
        public void Hold(float seconds) => holdTimer = Mathf.Max(holdTimer, seconds);
        /// The route corner it is heading for, or -1 when walking straight at the target.
        public int RouteCorner => pathCorner;
        public int RouteCornerCount => pathCorner < 0 ? 0 : cornerCount;
        public Vector3 RouteCornerPoint => pathCorner < 0 ? targetPosition : corners[pathCorner];

        float stuckCheckTimer;
        Vector3 positionAtLastCheck;
        float escapeTimer;
        Vector3 escapeDir;
        int stuckStrikes;
        float progressTimer, distanceAtWindow = float.MaxValue;
        float progressAlong;        // metres walked along its own route this window
        Vector3 lastProgressPos;
        int failedEscapes;

        // Hysteresis: a zombie on the edge of a threshold (attack range, run distance) would
        // otherwise flip between two states every frame and visibly jerk back and forth.
        bool inAttackRange;
        bool isRunning;
        const float RunDistanceMargin = 1.5f;

        // Crowding: near the player but boxed out by other zombies. The legs follow the real speed (no running
        // on the spot) and the zombie circles round the player to an open side instead of pushing in behind.
        float blockedTimer;
        float speedRatio;       // smoothed real speed / wanted speed, drives the walk/run animation
        float flankSide;        // +1 / -1: which way round the player it circles when boxed out
        float flankTimer;

        /// Centre-to-centre distance at which the bodies are `gap` apart (both capsules' radii added).
        /// (The own radius is scaled like the target's: a scaled-up zombie's capsule stops it further out, and
        /// with the unscaled radius it could never get within reach to attack.)
        float CentreReach(float gap) => controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) + targetRadius + gap;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<ZombieHealth>();
            cfg = config != null ? config : health.Config;
            path = new NavMeshPath();
        }

        // Also runs when a pooled zombie is reused, so all steering state starts fresh.
        void OnEnable()
        {
            player = null;
            playerHealth = null;
            guarding = false;
            retargetTimer = 0f;
            attackTimer = 0f;
            hitPending = false;
            holdTimer = 0f;
            gravityVelocity = 0f;
            groanTimer = Random.Range(1f, 8f); // spread out so a fresh wave doesn't groan in unison
            avoidHoldTimer = 0f;
            escapeTimer = 0f;
            stuckCheckTimer = 0f;
            stuckStrikes = 0;
            progressTimer = 0f;
            distanceAtWindow = float.MaxValue;
            progressAlong = 0f;
            lastProgressPos = transform.position;
            failedEscapes = 0;
            inAttackRange = false;
            isRunning = false;
            blockedTimer = 0f;
            speedRatio = 1f;
            flankSide = Random.value < 0.5f ? 1f : -1f;   // half go round each way
            lane = Random.Range(-1f, 1f);                  // its own side of the approach (a horde, not a queue)
            pace = 1f + Random.Range(-cfg.paceVariation, cfg.paceVariation);
            flankTimer = 0f;
            targetRadius = DefaultTargetRadius;
            nextProbeTime = 0f;
            knockVelocity = Vector3.zero;
            staggerTimer = 0f;
            staggerReadyAt = 0f;
            repathTimer = Random.value * RepathInterval;
            pathCorner = -1;
            RouteNote = "";
            positionAtLastCheck = transform.position;
        }

        bool calmed;

        /// The player is dead and the run is over: drop any swing still to land, stop the legs and stand
        /// facing the body, so no zombie keeps running on the spot or clawing at nothing.
        void Calm()
        {
            calmed = true;
            hitPending = false;
            inAttackRange = false;
            isRunning = false;
            var anim = health.Anim;
            anim.SetSpeed(0f);
            if (anim.Animator != null && anim.HasAttack) anim.Animator.ResetTrigger(ZombieAnimatorUtil.AttackParam);
            if (player != null) FaceDirection(player.position - transform.position);
        }

        /// Hunts the nearest living player who is OUT of the safe base. If every player
        /// is inside, the zombie walks to the base edge nearest them and waits there.
        void ChooseTarget()
        {
            var safeBase = SafeBase.Instance;
            PlayerHealth best = null, nearestAny = null;
            float bestSqr = float.MaxValue, anySqr = float.MaxValue;
            var pos = transform.position;

            foreach (var p in PlayerHealth.All)
            {
                if (p == null || p.IsDead) continue;
                var d = p.transform.position - pos;
                d.y = 0f;
                float sqr = d.sqrMagnitude;
                if (sqr < anySqr) { anySqr = sqr; nearestAny = p; }
                if (p.Protected) continue;   // just stepped back in: still hunted until the base protects them
                if (sqr < bestSqr) { bestSqr = sqr; best = p; }
            }

            playerHealth = best;
            player = best != null ? best.transform : null;
            var body = best != null ? best.GetComponent<CharacterController>() : null;
            targetRadius = body != null ? body.radius * Mathf.Max(best.transform.lossyScale.x, best.transform.lossyScale.z) : DefaultTargetRadius;
            guarding = best == null && nearestAny != null && safeBase != null;
            if (guarding)
            {
                // wait just outside the base's edge (with a power fence: out of its reach, which shocks)
                var fence = safeBase.HasOutline ? safeBase.power : null;
                float wait = fence != null ? fence.waitDistance + Random.value * fence.waitSpread : 1.2f + Random.value;
                guardPoint = safeBase.EdgePoint(nearestAny.transform.position, wait);
            }
        }

        void Update()
        {
            if (health.IsDead) return;
            if (!GameManager.IsWorldRunning)
            {
                // the run is over (the player died): stop the hunt instead of freezing mid-run or mid-swing
                if (!calmed && GameManager.Instance != null && GameManager.Instance.State == GameState.GameOver) Calm();
                return;
            }
            calmed = false;

            if (staggerTimer > 0f) staggerTimer -= Time.deltaTime;
            ApplyKnock();

            if (hitPending)
            {
                hitPendingTimer -= Time.deltaTime;
                if (hitPendingTimer <= 0f) LandPendingHit();
            }

            if (holdTimer > 0f)
            {
                holdTimer -= Time.deltaTime;
                if (player != null) FaceDirection(player.position - transform.position);
                health.Anim.SetSpeed(0f);
                ApplyGravityOnly();
                return;
            }

            retargetTimer -= Time.deltaTime;
            if (retargetTimer <= 0f || (player == null && !guarding) || (playerHealth != null && playerHealth.IsDead))
            {
                retargetTimer = RetargetInterval + Random.value * 0.2f;
                ChooseTarget();
            }
            if (player == null && !guarding)
            {
                health.Anim.SetSpeed(0f);
                ApplyGravityOnly();
                return;
            }

            targetPosition = guarding ? guardPoint : player.position + (CrowdSpreading ? FlankOffset(player.position) : Vector3.zero);
            Vector3 toPlayer = targetPosition - transform.position;
            toPlayer.y = 0f;
            float sqrDistance = toPlayer.sqrMagnitude;

            if (!alwaysHunt && !guarding && sqrDistance > cfg.sightRange * cfg.sightRange)
            {
                health.Anim.SetSpeed(0f);
                ApplyGravityOnly();
                return;
            }

            attackTimer -= Time.deltaTime;
            Groan();

            // Waiting at the base edge: face the players inside and growl, never go in.
            if (guarding && sqrDistance <= 1f)
            {
                if (SafeBase.Instance != null) FaceDirection(SafeBase.Instance.Center - transform.position);
                health.Anim.SetSpeed(0f);
                ApplyGravityOnly();
                return;
            }

            if (rangedOnly && !guarding && sqrDistance <= holdRange * holdRange && (hasShot == null || hasShot()))
            {
                // in range with a clear shot: stand, face the target, let the spitter fire
                FaceDirection(toPlayer);
                ApplyGravityOnly();
                health.Anim.SetSpeed(0f);
                return;
            }

            float attackReach = CentreReach(cfg.attackReach + (inAttackRange ? cfg.attackHoldMargin : 0f));
            inAttackRange = !rangedOnly && !noMelee && !guarding && sqrDistance <= attackReach * attackReach;
            if (inAttackRange)
            {
                FaceDirection(toPlayer);
                ApplyGravityOnly();
                health.Anim.SetSpeed(0f);

                if (staggerTimer > 0f) attackTimer = Mathf.Max(attackTimer, staggerTimer);   // reeling from a hit: no swing yet
                // Only a few swing at one player at a time; the others wait their turn close by.
                if (attackTimer <= 0f && !AttackSlots.TryTake(playerHealth, cfg.attackHitDelay + SwingRecovery))
                {
                    // Every slot is taken: rather than stand frozen next to the player, now and then it lunges and
                    // claws at the air (no damage), so a crowd round the player looks hungry, not idle.
                    if (Random.value < cfg.feintChance) { health.Anim.TriggerAttack(); attackTimer = cfg.attackCooldown * Random.Range(cfg.feintCooldownScale.x, cfg.feintCooldownScale.y); }
                    else attackTimer = Random.Range(cfg.slotRetryDelay.x, cfg.slotRetryDelay.y);
                }
                else if (attackTimer <= 0f)
                {
                    health.Anim.TriggerAttack();
                    var lib = SoundManager.Library;
                    if (lib != null) SoundManager.PlayAt(lib.zombieAttack, transform.position + Vector3.up * 1.5f, 0.9f, 20f, 3);
                    attackTimer = cfg.attackCooldown;
                    if (cfg.attackHitDelay > 0f) { hitPending = true; hitPendingTimer = cfg.attackHitDelay; }
                    else if (playerHealth != null && !(cfg.highSwing && Ducked(playerHealth))) playerHealth.TakeDamage(cfg.attackDamage * difficultyMultiplier, transform.position);
                }
                return;
            }

            // Chase, steering around anything in the way.
            float distance = Mathf.Sqrt(sqrDistance);
            isRunning = cfg.runDistance <= 0f || distance <= cfg.runDistance + (isRunning ? RunDistanceMargin : 0f);
            bool running = isRunning;
            float speed = (running ? cfg.chaseSpeed : cfg.moveSpeed) * speedMultiplier
                          * (staggerTimer > 0f ? FeelConfig.Current.staggerSlow : 1f)    // reeling from a hit
                          * (CrowdSpreading ? pace : 1f);                                // its own pace

            // how fast it really moves (others in the way, a wall): the legs follow that, never running on the spot
            Vector3 realV = controller.velocity; realV.y = 0f;
            float ratio = speed > 0.01f ? Mathf.Clamp01(realV.magnitude / speed) : 0f;
            speedRatio = Mathf.MoveTowards(speedRatio, ratio, Time.deltaTime * 4f);
            bool crowded = distance < CentreReach(cfg.attackReach) + 2.5f;
            blockedTimer = ratio < 0.3f ? blockedTimer + Time.deltaTime : Mathf.Max(0f, blockedTimer - Time.deltaTime * 2f);
            health.Anim.SetSpeed((running ? 1f : 0.5f) * Mathf.Clamp01(speedRatio * 1.25f));

            Vector3 desired = PathDirection(toPlayer / distance, distance);
            Vector3 moveDir = ComputeMoveDirection(desired);
            if (CrowdSpreading)
            {
                // step away from neighbours: keeps a horde loose instead of a column
                Vector3 apart = Separation();
                if (apart.sqrMagnitude > 1e-4f) moveDir = (moveDir + apart * cfg.personalSpaceWeight).normalized;
            }
            if (crowded && blockedTimer > 0.35f)
            {
                // boxed out next to the player: circle round to an open side (swap sides if that one stays blocked)
                flankTimer += Time.deltaTime;
                if (flankTimer > 1.6f) { flankTimer = 0f; flankSide = -flankSide; }
                Vector3 round = Vector3.Cross(Vector3.up, toPlayer / distance) * flankSide;
                moveDir = (round + toPlayer / distance * 0.45f).normalized;
            }
            else flankTimer = 0f;
            FaceDirection(crowded && blockedTimer > 0.35f ? toPlayer : moveDir);

            UpdateLastResortUnstuck(moveDir, desired, distance, speed);
            if (escapeTimer > 0f)
            {
                escapeTimer -= Time.deltaTime;
                moveDir = escapeDir;
            }

            Vector3 move = moveDir * speed;
            move.y = UpdateGravity();
            controller.Move(move * Time.deltaTime);
            KeepOutOfSafeBase();
        }

        // ---- hit reactions: a shot shoves the zombie back and slows it for a moment (FeelConfig)
        Vector3 knockVelocity;
        float staggerTimer, staggerReadyAt;

        /// A hit pushed this zombie (`push`, m/s, flat) and may stagger it for `stagger` seconds. A zombie that
        /// was just staggered can be pushed but not slowed again for a moment, so fast guns can't stun-lock it.
        public void Knock(Vector3 push, float stagger)
        {
            var feel = FeelConfig.Current;
            push.y = 0f;
            knockVelocity = Vector3.ClampMagnitude(knockVelocity + push, feel.maxKnock);
            if (stagger > 0f && Time.time >= staggerReadyAt)
            {
                staggerTimer = Mathf.Max(staggerTimer, stagger);
                staggerReadyAt = Time.time + stagger + feel.staggerCooldown;
            }
        }

        void ApplyKnock()
        {
            if (knockVelocity.sqrMagnitude < 0.0004f) { knockVelocity = Vector3.zero; return; }
            if (controller.enabled) { controller.Move(knockVelocity * Time.deltaTime); KeepOutOfSafeBase(); }
            knockVelocity *= Mathf.Exp(-FeelConfig.Current.knockDecay * Time.deltaTime);
        }

        /// Lands a delayed swing (attackHitDelay): hurts the player only if they are still
        /// within reach. Returns true if it hit. Called on the timer.
        public bool LandPendingHit()
        {
            if (!hitPending || health.IsDead) return false;
            hitPending = false;
            if (playerHealth == null || playerHealth.IsDead || guarding) return false;
            Vector3 d = playerHealth.transform.position - transform.position;
            d.y = 0f;
            float reach = CentreReach(cfg.attackReach + cfg.attackLandTolerance);
            if (d.sqrMagnitude > reach * reach) return false;
            if (cfg.highSwing && Ducked(playerHealth)) return false;   // a giant's swing passes over a crouched player
            playerHealth.TakeDamage(cfg.attackDamage * difficultyMultiplier, transform.position);
            return true;
        }

        /// The target is crouched (its own machine's input, or a teammate copy's synced crouch on the host).
        static bool Ducked(PlayerHealth target)
        {
            var pc = target.GetComponent<PlayerController>();
            if (pc == null || !pc.IsCrouching) return false;
            if (pc.enabled) ZombieRush.UI.PickupToast.Show("DUCKED!", new Color(0.55f, 1f, 0.45f));   // the local player sees it
            return true;
        }

        /// Occasional growl while hunting. SoundManager caps how many play at once.
        void Groan()
        {
            groanTimer -= Time.deltaTime;
            if (groanTimer > 0f) return;
            groanTimer = Random.Range(5f, 11f);
            var lib = SoundManager.Library;
            if (lib != null) SoundManager.PlayAt(lib.zombieGroan, transform.position + Vector3.up * 1.6f, 0.85f, 30f, 4);
        }

        float shockReadyAt;

        /// The safe base is off-limits: anything that slides inside is pushed back to the edge. With a power fence, a
        /// zombie that steps up to it is zapped back first (pushed out, staggered; PowerFence draws the sparks).
        void KeepOutOfSafeBase()
        {
            var safeBase = SafeBase.Instance;
            if (safeBase == null || !safeBase.Powered) return;   // fence power down (BaseGates): the dead walk in
            var fence = safeBase.HasOutline ? safeBase.power : null;
            if (fence != null && Time.time >= shockReadyAt && safeBase.Contains(transform.position, controller.radius + fence.flinchDepth))
            {
                shockReadyAt = Time.time + fence.flinchCooldown;
                var away = safeBase.EdgePoint(transform.position, controller.radius + fence.flinchDepth + 1f) - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-4f) Knock(away.normalized * fence.pushBack, fence.stagger);
            }
            if (!safeBase.Contains(transform.position, controller.radius)) return;
            var push = safeBase.EdgePoint(transform.position, controller.radius + 0.05f) - transform.position;
            push.y = 0f;
            controller.Move(push);
        }

        /// Sphere-casts along the desired direction; if something's in the way,
        /// slides along its surface (perpendicular to the hit normal, on whichever
        /// side keeps making progress toward the player) instead of pushing
        /// straight into it. Probes are staggered (~10/s per zombie) to spread the physics cost.
        Vector3 ComputeMoveDirection(Vector3 desired)
        {
            if (avoidHoldTimer > 0f)
            {
                avoidHoldTimer -= Time.deltaTime;
                return avoidTangent;
            }

            if (Time.time < nextProbeTime) return desired;
            nextProbeTime = Time.time + 0.08f + Random.value * 0.04f;

            Vector3 origin = transform.position + Vector3.up;
            if (Physics.SphereCast(origin, probeRadius, desired, out var hit, probeDistance, obstacleMask & GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                && IsRealObstacle(hit.collider))
            {
                Vector3 tangent = Vector3.Cross(hit.normal, Vector3.up).normalized;
                if (Vector3.Dot(tangent, desired) < 0f) tangent = -tangent;

                avoidTangent = (tangent + desired * 0.35f).normalized;
                avoidHoldTimer = avoidCommitTime;
                return avoidTangent;
            }

            return desired;
        }

        /// Direction along the walk-map route to the player (around buildings), re-planned
        /// a couple of times a second. Straight at the player when close or with no walk map.
        Vector3 PathDirection(Vector3 straight, float distance)
        {
            if (!ArenaNavMesh.Ready || distance < DirectChaseDistance) return straight;

            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = RepathInterval + Random.value * 0.2f;
                pathCorner = -1;
                toBreach = false;
                if (!ArenaNavMesh.TrySnap(transform.position, out var from)) RouteNote = "zombie off walk map";
                else if (!ArenaNavMesh.TrySnap(targetPosition, out var to, 3f)
                         && !(player != null && !guarding && ArenaNavMesh.TrySnap(player.position, out to, 3f))   // its side spot is off the map: the player then
                         && !(toBreach = player != null && !guarding && BaseGates.TryBreachPoint(player.position, out to)))   // fence power down, player in the base: the gate
                    RouteNote = "target off walk map";
                else if (toBreach && FlatDistance(transform.position, to) <= BaseGates.Instance.config.breachReach)
                    RouteNote = "through the gate";   // at the gate: straight in
                else if (!NavMesh.CalculatePath(from, to, ArenaNavMesh.WalkMask, path) || path.status == NavMeshPathStatus.PathInvalid) RouteNote = "no path";
                else if ((cornerCount = ReadCorners()) <= 1) RouteNote = "path has no corners";
                else
                {
                    pathCorner = 1;
                    RouteNote = path.status == NavMeshPathStatus.PathPartial ? "partial path" : "complete path";
                }
            }
            if (pathCorner < 0) return straight;

            // Skip corners already reached - or already run past: a fast zombie can overshoot a
            // corner by more than the reach radius, and turning back for it looks like a glitch.
            while (pathCorner < cornerCount - 1)
            {
                Vector3 c = corners[pathCorner];
                Vector3 segment = corners[pathCorner + 1] - c; segment.y = 0f;
                Vector3 fromCorner = transform.position - c; fromCorner.y = 0f;
                float d = FlatDistance(transform.position, c);
                bool passed = d < 3f && Vector3.Dot(fromCorner, segment) > 0f; // close, and already beyond it along the next leg
                if (d < 1.2f || passed) pathCorner++;
                else break;
            }
            Vector3 toCorner = corners[pathCorner] - transform.position;
            toCorner.y = 0f;
            return toCorner.sqrMagnitude > 0.01f ? toCorner.normalized : straight;
        }

        /// Copies the planned route into the reused buffer (path.corners would make a new array every re-plan).
        int ReadCorners()
        {
            int n = path.GetCornersNonAlloc(corners);
            while (n >= corners.Length)
            {
                corners = new Vector3[corners.Length * 2];
                n = path.GetCornersNonAlloc(corners);
            }
            return n;
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- crowd: zombies fan out on the way in and keep a little apart, so a group reads as a horde
        /// Off = the old behaviour (every zombie on the exact shortest route): tests use it to compare.
        public static bool CrowdSpreading = true;
        float lane;   // -1..1: which side of the player it heads for while far off
        float pace;   // its own speed factor

        /// Where this zombie heads for while far off, relative to the player: a spot on its own side of the player
        /// (the line from the player to it, turned by up to approachAngle), up to approachSpread metres out. As it closes
        /// in the spot shrinks to the player, so a group spirals in from several sides instead of one file.
        Vector3 FlankOffset(Vector3 target)
        {
            Vector3 fromTarget = transform.position - target; fromTarget.y = 0f;
            float d = fromTarget.magnitude;
            if (d < 0.01f) return Vector3.zero;
            float k = Mathf.InverseLerp(cfg.approachNear, Mathf.Max(cfg.approachNear + 0.1f, cfg.approachFar), d);
            Vector3 slot = Quaternion.AngleAxis(lane * cfg.approachAngle, Vector3.up) * (fromTarget / d);
            return slot * (Mathf.Min(cfg.approachSpread, d * 0.5f) * k);
        }

        /// A push away from zombies closer than personalSpace (stronger the closer they are).
        Vector3 Separation()
        {
            float r = cfg.personalSpace;
            if (r <= 0f) return Vector3.zero;
            Vector3 pos = transform.position, push = Vector3.zero;
            var all = ZombieHealth.Active;
            for (int i = 0; i < all.Count; i++)
            {
                var z = all[i];
                if (z == null || z == health || z.IsDead) continue;
                Vector3 d = pos - z.transform.position; d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq >= r * r || sq < 1e-6f) continue;
                float dist = Mathf.Sqrt(sq);
                push += d / dist * (1f - dist / r);
            }
            return push;
        }

        bool IsRealObstacle(Collider col)
        {
            if (col.CompareTag(GameTags.Player)) return false;
            if (col.GetComponentInParent<ZombieHealth>() != null) return false;
            return true;
        }

        /// If, despite avoidance, it's genuinely still not making progress (a
        /// concave corner the tangent-follow can bounce around in, say), pick a
        /// random escape direction for a bit rather than getting permanently wedged.
        /// Only after two slow checks in a row, never in the scrum around the player (where being
        /// blocked by other zombies is normal), and sideways rather than backwards - a zombie
        /// that keeps reversing for a second at a time looks like it is glitching to and fro.
        void UpdateLastResortUnstuck(Vector3 currentMoveDir, Vector3 routeDir, float distanceToTarget, float speed)
        {
            // how far it really walked along its own route (the path corner it heads for) since last frame
            Vector3 stepMoved = transform.position - lastProgressPos; stepMoved.y = 0f;
            lastProgressPos = transform.position;
            if (escapeTimer > 0f) { progressTimer = 0f; progressAlong = 0f; return; }
            progressAlong += Vector3.Dot(stepMoved, routeDir);

            // No progress: a zombie can keep moving (sliding to and fro along a fence or a rubble
            // pile) without getting anywhere. Every progressWindow it must have walked a fair share
            // of its speed ALONG ITS ROUTE, or it escapes sideways - each time further, alternating sides.
            // (It used to need to get closer to the player: a slow far-off walker chasing a player who
            // runs away, or a route bending round a building, "failed" that and wandered off sideways.)
            bool nearTarget = distanceToTarget < CentreReach(cfg.attackReach) + 4f;
            progressTimer += Time.deltaTime;
            if (nearTarget) { progressTimer = 0f; progressAlong = 0f; distanceAtWindow = distanceToTarget; failedEscapes = 0; }
            else if (progressTimer >= progressWindow)
            {
                float need = Mathf.Min(progressMin, speed * progressWindow * 0.3f);
                bool closedIn = progressAlong >= need;
                progressTimer = 0f;
                progressAlong = 0f;
                distanceAtWindow = distanceToTarget;
                if (closedIn) failedEscapes = 0;
                else
                {
                    failedEscapes++;
                    repathTimer = 0f;
                    pathCorner = -1;
                    avoidHoldTimer = 0f;
                    escapeTimer = escapeDuration * Mathf.Min(1f + 0.5f * failedEscapes, 3f);
                    float turn = failedEscapes % 2 == 0 ? -1f : 1f;
                    escapeDir = (Quaternion.Euler(0f, turn * Random.Range(60f, 100f), 0f) * currentMoveDir).normalized;
                    return;
                }
            }

            stuckCheckTimer += Time.deltaTime;
            if (stuckCheckTimer < stuckCheckInterval) return;

            float movedSqr = (transform.position - positionAtLastCheck).sqrMagnitude;
            stuckCheckTimer = 0f;
            positionAtLastCheck = transform.position;

            bool slow = movedSqr < stuckDistanceThreshold * stuckDistanceThreshold;
            stuckStrikes = slow && !nearTarget ? stuckStrikes + 1 : 0;
            if (stuckStrikes < 2) return;

            stuckStrikes = 0;
            repathTimer = 0f; // re-plan the route once the escape ends
            escapeTimer = escapeDuration * 0.6f;
            float side = Random.value < 0.5f ? -1f : 1f;
            escapeDir = (Quaternion.Euler(0f, side * Random.Range(70f, 110f), 0f) * currentMoveDir).normalized;
        }

        void FaceDirection(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
        }

        float UpdateGravity()
        {
            if (controller.isGrounded) gravityVelocity = -1f;
            else gravityVelocity -= Gravity * Time.deltaTime;
            return gravityVelocity;
        }

        void ApplyGravityOnly()
        {
            controller.Move(new Vector3(0f, UpdateGravity(), 0f) * Time.deltaTime);
        }
    }
}
