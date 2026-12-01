using UnityEngine;

namespace ZombieRush.Player
{
    /// Drives a character's full-body Animator (Survivor.controller) from its movement: walk,
    /// run, strafe and back-pedal blend from the velocity, plus crouch, airborne, and one-shot
    /// upper-body actions (fire, reload, hit) and death. Holds the left hand on the weapon with IK.
    ///
    /// Sits on the model, next to its Animator. Reads the CharacterController and
    /// PlayerController above it when there are any; otherwise call Drive() yourself
    /// (e.g. for a networked squad mate or a menu showcase).
    [RequireComponent(typeof(Animator))]
    public class CharacterBodyAnimator : MonoBehaviour
    {
        [Tooltip("Ground speed that counts as walking (blend 1). Taken from the PlayerController when there is one.")]
        public float walkSpeed = 5f;
        [Tooltip("Ground speed that counts as running (blend 2). Taken from the PlayerController when there is one.")]
        public float runSpeed = 8f;
        [Tooltip("Side-step and backpedal speeds as a share of walkSpeed (PlayerController's strafe/back factors when there is one): " +
                 "the strafe and backpedal clips were made at those speeds, so at full side or back speed they play at full stride.")]
        [Range(0.3f, 1f)] public float sideFactor = 1f, backFactor = 1f;
        [Tooltip("How much further out diagonal movement is pushed in the blend tree, so it mixes the two nearest clips without idle.")]
        public float diagonalPush = 0.15f;
        [Tooltip("Floor this close under the feet still counts as standing (bumpy ground), metres.")]
        public float groundProbe = 0.45f;
        [Tooltip("Smoothing of the movement blend, seconds.")]
        public float blendDamping = 0.12f;
        [Tooltip("Slower than this (m/s) counts as standing still for the clips: the controller's leftover creep (ground " +
                 "snapping, a nudge) no longer mixes a bit of the walk into the idle, which pumped the crouched head up and down.")]
        public float moveDeadzone = 0.15f;
        [Tooltip("How fast the upper-body action layer fades in and out (weight per second).")]
        public float layerFade = 8f;

        [Header("Weapon")]
        [Tooltip("Where the left hand holds the weapon (e.g. a 'LeftGrip' child on the gun). Empty = no IK.")]
        public Transform leftHandTarget;
        [Range(0f, 1f)] public float leftHandWeight = 1f;
        [Tooltip("Gun sockets made by the character setup tool. Parent weapon models here.")]
        public Transform rightHandSocket, leftHandSocket;
        [Tooltip("Eye position for a first-person camera that follows the body.")]
        public Transform eyeAnchor;

        [Header("Animation sets")]
        [Tooltip("Body animation set per kind of gun. Empty = keep the Animator's own controller.")]
        public ZombieRush.Data.PlayerClipSetConfig clipSets;

        static readonly int MoveX = Animator.StringToHash("MoveX");
        static readonly int MoveY = Animator.StringToHash("MoveY");
        static readonly int Crouch = Animator.StringToHash("Crouch");
        static readonly int Grounded = Animator.StringToHash("Grounded");
        static readonly int FireId = Animator.StringToHash("Fire");
        static readonly int ReloadId = Animator.StringToHash("Reload");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DieId = Animator.StringToHash("Die");

        Animator animator;
        CharacterController body;
        PlayerController player;
        int upperLayer = -1;
        int torsoLayer = -1;
        float torsoWeight;
        bool driveMoving, driveGrounded, driveCrouching;   // the last Drive: what the torso layer follows
        RuntimeAnimatorController layerSource;   // the controller upperLayer was read from
        float upperBusy;   // seconds left of the current upper-body action
        float upperWeight;
        bool dead;
        float lastGrounded;
        const float CoyoteTime = 0.15f; // isGrounded flickers on slopes and steps: don't flash the air pose

        public Animator Animator => animator;
        public bool IsDead => dead;

        void Awake()
        {
            animator = GetComponent<Animator>();
            body = GetComponentInParent<CharacterController>();
            player = GetComponentInParent<PlayerController>();
            if (player != null)
            {
                walkSpeed = player.walkSpeed; runSpeed = player.sprintSpeed;
                sideFactor = player.strafeSpeedFactor; backFactor = player.backSpeedFactor;
            }
        }

        void Update()
        {
            if (body != null)
            {
                if (body.isGrounded || NearGround()) lastGrounded = Time.time;
                Drive(body.velocity, player != null && player.IsCrouching, Time.time - lastGrounded < CoyoteTime);
            }

            if (animator.runtimeAnimatorController != layerSource)
            {
                // a new animation set (UseClipSet, or the intro handing the body back): its own layer order
                layerSource = animator.runtimeAnimatorController;
                upperLayer = layerSource != null ? animator.GetLayerIndex("UpperBody") : -1;
                torsoLayer = layerSource != null && clipSets != null ? animator.GetLayerIndex(clipSets.torsoLayer) : -1;
                torsoWeight = 0f;
            }
            if (upperLayer >= 0)
            {
                upperBusy -= Time.deltaTime;
                upperWeight = Mathf.MoveTowards(upperWeight, upperBusy > 0f ? 1f : 0f, layerFade * Time.deltaTime);
                animator.SetLayerWeight(upperLayer, upperWeight);
            }
            if (torsoLayer >= 0)
            {
                // moving on the ground (not crouched): the standing torso is mixed in, so the run sways less
                bool calm = driveMoving && driveGrounded && !driveCrouching && !dead;
                torsoWeight = Mathf.MoveTowards(torsoWeight, calm ? clipSets.torsoSteady : 0f, layerFade * Time.deltaTime);
                animator.SetLayerWeight(torsoLayer, torsoWeight);
            }
        }

        /// Floor close under the feet while not jumping up. Walking over bumpy rubble the controller
        /// briefly loses contact; without this the body would drop into the falling pose mid-stride.
        bool NearGround()
        {
            if (body.velocity.y > 1.5f) return false; // taking off
            float r = body.radius * 0.9f;
            Vector3 start = body.transform.position + Vector3.up * (r + 0.05f);
            return Physics.SphereCast(start, r, Vector3.down, out _, groundProbe + 0.05f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// Feeds the movement blend: world velocity, crouching, standing on the ground.
        public void Drive(Vector3 worldVelocity, bool crouching, bool grounded)
        {
            Vector3 local = transform.InverseTransformDirection(worldVelocity);
            local.y = 0f;
            float speed = local.magnitude;
            // the full-stride speed in this direction: walkSpeed straight ahead, less to the side and back (an ellipse
            // through the clips' own speeds), so a full-speed strafe or backpedal plays its clip whole, with no idle mixed in
            float refWalk = walkSpeed;
            if (speed > 0.05f)
            {
                float ux = local.x / speed, uz = local.z / speed;
                float fz = uz >= 0f ? 1f : backFactor;
                refWalk = walkSpeed / Mathf.Sqrt(ux * ux / (sideFactor * sideFactor) + uz * uz / (fz * fz));
            }
            float amount = speed <= refWalk ? speed / Mathf.Max(0.01f, refWalk)
                                            : 1f + (speed - refWalk) / Mathf.Max(0.01f, runSpeed - refWalk);
            Vector3 dir = Vector3.zero;
            if (speed > moveDeadzone)
            {
                Vector3 unit = local / speed;
                // The blend tree only has straight clips (forward, back, strafes). Between two of them
                // it leaks some idle in, which makes the feet slide; pushing diagonals a little further
                // out removes that. sin(2 * angle) is 0 on the straight lines and 1 on the diagonals.
                float diag = 2f * Mathf.Abs(unit.x * unit.z);
                float boost = amount <= 1f ? 1f + diagonalPush * diag : 1f;
                dir = unit * Mathf.Min(amount, 2f) * boost;
            }
            animator.SetFloat(MoveX, dir.x, blendDamping, Time.deltaTime);
            animator.SetFloat(MoveY, dir.z, blendDamping, Time.deltaTime);
            animator.SetBool(Crouch, crouching);
            animator.SetBool(Grounded, grounded);
            driveMoving = speed > moveDeadzone; driveGrounded = grounded; driveCrouching = crouching;
        }

        /// Plays the body animation set made for this kind of gun (rifle, pistol, shotgun).
        public void UseClipSet(ZombieRush.Weapons.GunStyle style)
        {
            if (clipSets == null || animator == null) return;
            var c = style == ZombieRush.Weapons.GunStyle.Pistol ? clipSets.pistol
                  : style == ZombieRush.Weapons.GunStyle.Shotgun && clipSets.shotgun != null ? clipSets.shotgun : clipSets.rifle;
            if (c == null || animator.runtimeAnimatorController == c) return;
            animator.runtimeAnimatorController = c;
            layerSource = null;   // Update reads the new layer order
            upperBusy = 0f; upperWeight = 0f;
            if (dead) animator.SetTrigger(DieId);
        }

        public void PlayFire() => Upper(FireId, 0.25f);
        public void PlayReload(float seconds = 2.2f) => Upper(ReloadId, seconds);
        public void PlayHit() => Upper(HitId, 0.45f);

        public void PlayDie()
        {
            if (dead) return;
            dead = true;
            upperBusy = 0f;
            animator.SetTrigger(DieId);
        }

        /// Back to life (respawn, pooled squad mate).
        public void ResetBody()
        {
            dead = false;
            animator.Rebind();
            animator.Update(0f);
        }

        void Upper(int trigger, float seconds)
        {
            if (dead) return;
            animator.SetTrigger(trigger);
            upperBusy = Mathf.Max(upperBusy, seconds);
        }

        void OnAnimatorIK(int layer)
        {
            if (leftHandTarget == null) return; // hands left to WeaponAimRig, if there is one
            float w = !dead ? leftHandWeight : 0f;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, w);
            if (w <= 0f) return;
            animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHandTarget.position);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, leftHandTarget.rotation);
        }
    }
}
