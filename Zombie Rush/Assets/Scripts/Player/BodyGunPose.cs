using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Data;
using ZombieRush.Weapons;

namespace ZombieRush.Player
{
    /// Plays a gun's body clips (made in Blender with the gun in hand, Blender/grip_<gun>.py) on the
    /// player's body, after the Animator, every frame:
    ///   1. the clip is sampled, at the gun clip's moment, on a hidden copy of the Blender skeleton;
    ///   2. arm, hand and finger rotations are copied onto the body; chest/neck/head are turned by
    ///      the clip's change from rest on top of the game's own pose;
    ///   3. the upper chest turns so the gun points along the view, as it does in Blender;
    ///   4. the gun (the body's copy, and in first person the camera's gun) is placed so its Gun bone
    ///      sits where the copy's Gun bone is: the copy's gun skeleton rides its right hand;
    ///   5. first person: the world camera sits at the eyes of a steady head point (the head with the
    ///      walk's sway filtered out, plus a small designed bob); the arms and gun are drawn by their own
    ///      camera (FirstPersonViewmodel) from each gun's spot, on top of the world.
    /// Guns without body clips are left to WeaponAimRig's arm IK.
    [DefaultExecutionOrder(1000)]   // after the Animator, WeaponAimRig and the camera switcher
    public class BodyGunPose : MonoBehaviour
    {
        public WeaponAimRig aimRig;
        public PlayerWeaponController weapons;
        public PlayerViewSwitcher view;
        [Tooltip("The first-person camera (moved to the eyes while a gun with body clips is held).")]
        public Camera eyeCamera;

        class Proxy
        {
            public GameObject go;
            public Dictionary<string, Transform> bones;
            public Dictionary<string, Quaternion> rest;
            public Transform hand, gun, head, rUpper, lUpper, lHand;
        }

        readonly Dictionary<GunRig, Proxy> proxies = new Dictionary<GunRig, Proxy>();
        readonly Dictionary<GunRig, Proxy> seatedProxies = new Dictionary<GunRig, Proxy>();
        Dictionary<string, Transform> body;
        Animator animator;
        Transform rightHand, head, chest, spine, midChest;
        Transform rUpper, rLower, lUpper, lLower, leftHand, rShoulder, lShoulder;
        Vector3 headLocal;
        bool headReady;
        float aimWeight;
        bool eyeReady;
        int anchorFrame = -1;
        FirstPersonViewmodel viewmodel;
        Vector3 lastRootPos;
        float bobPhase, bobAmount, smoothSpeed, eyeRootY, eyeRootVel;
        WeaponBase listening;

        /// The camera sits at the eyes: first person, or looking through a scope from third person.
        bool EyeView => view != null && (view.FullyFirstPerson || view.ScopedAtEye);

        float gunKick, gunKickRoll, kickR;
        float mix;                 // 0..1: how much the Mixamo hold (Animator layer) drives the torso and arms
        int mixLayer = -2, mixAimHash;

        /// 0..1: how much the Mixamo upper-body hold drives the body now (third person, long guns, not reloading).
        public float MixamoWeight => mix;   // first-person gun recoil, 0..1 (decays), and this shot's roll side

        /// True while the held gun is driven by body clips (the aim rig skips its arm IK).
        public bool Active { get; private set; }
        /// The body's own animation holds the gun (the match intro's pistol clips, made with the same grip): the gun
        /// only goes on the animated right hand; arms, torso and camera are left as the animation has them.
        public bool HandsFromBody { get; set; }
        /// With HandsFromBody: the most the right wrist may bend away from the forearm's line, degrees (its twist is
        /// kept); 0 leaves the animation's wrist alone. The gun follows the hand.
        public float WristBendLimit { get; set; }

        Quaternion wristRest;
        Vector3 wristToFingers;
        bool wristReady;

        /// Bends the right wrist back toward the forearm's line until it is at most `limit` degrees off it.
        void LimitWristBend(float limit)
        {
            if (limit <= 0f || rightHand == null || animator == null || animator.avatar == null) return;
            if (!wristReady)
            {
                var mid = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
                if (mid == null) return;
                bool found = false;
                foreach (var b in animator.avatar.humanDescription.skeleton)
                    if (b.name == rightHand.name) { wristRest = b.rotation; found = true; break; }
                if (!found) return;
                wristToFingers = rightHand.InverseTransformDirection(mid.position - rightHand.position).normalized;
                wristReady = true;
            }
            // the hand's line (wrist to knuckles) in the forearm's space: at rest (straight on the forearm) and now
            Vector3 restDir = wristRest * wristToFingers, nowDir = rightHand.localRotation * wristToFingers;
            float bend = Vector3.Angle(restDir, nowDir);
            if (bend <= limit) return;
            Quaternion swing = Quaternion.FromToRotation(restDir, nowDir);
            rightHand.localRotation = Quaternion.Slerp(Quaternion.identity, swing, limit / bend) * Quaternion.Inverse(swing) * rightHand.localRotation;
        }
        /// Third person with WeaponHoldConfig.bodyAnimationOnly: the body's animation keeps legs, hips, torso, head and
        /// collarbones (the aim rig's look-at and the bounce damper stand down); the grip clips hold the arms only.
        public bool BodyAnimationOnly { get; private set; }
        /// Test numbers (captures): the torso bend this frame (deg), the steady move (m), the right hand
        /// in the right shoulder's space of the body facing (m), the wanted vs. reached gun pitch.
        [System.NonSerialized] public float DebugFix, DebugMove, DebugWantPitch, DebugGunPitch;
        [System.NonSerialized] public Vector3 DebugHandFromShoulder;

        void Awake()
        {
            animator = GetComponent<Animator>();
            if (aimRig == null) aimRig = GetComponent<WeaponAimRig>();
            if (animator != null && GetComponent<PlayerBounceDamper>() == null) gameObject.AddComponent<PlayerBounceDamper>();
            body = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (!body.ContainsKey(t.name)) body[t.name] = t;
            if (animator != null && animator.isHuman)
            {
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                var upper = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                var mid = animator.GetBoneTransform(HumanBodyBones.Chest);
                chest = upper != null ? upper : mid;
                midChest = upper != null ? mid : null;
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                rUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                lUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                lLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                rShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
                lShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            }
        }

        void OnDestroy()
        {
            foreach (var p in proxies.Values)
                if (p.go != null) Destroy(p.go);
            foreach (var p in seatedProxies.Values)
                if (p.go != null) Destroy(p.go);
            if (armsRoot != null) Destroy(armsRoot.gameObject);
            if (listening != null) listening.Fired -= OnFired;
        }

        Proxy GetProxy(GunRig rig)
        {
            if (proxies.TryGetValue(rig, out var p)) return p;
            p = new Proxy { go = Instantiate(rig.bodyProxy, rig.bodyProxy.transform.position, rig.bodyProxy.transform.rotation) };
            p.go.name = "BodyClipProxy_" + rig.name;
            p.go.hideFlags = HideFlags.HideInHierarchy;
            foreach (var r in p.go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            // posed by sampling only; a built game samples clips only onto an object with an Animator
            // TryGetComponent, not ??: in the editor a missing component is a fake null that ?? does not catch
            if (!p.go.TryGetComponent(out Animator anim)) anim = p.go.AddComponent<Animator>();
            anim.enabled = false;
            p.bones = new Dictionary<string, Transform>();
            foreach (var t in p.go.GetComponentsInChildren<Transform>(true))
                if (!p.bones.ContainsKey(t.name)) p.bones[t.name] = t;
            p.bones.TryGetValue("RightHand", out p.hand);
            p.bones.TryGetValue("Gun", out p.gun);
            p.bones.TryGetValue("Head", out p.head);
            p.bones.TryGetValue("RightUpperArm", out p.rUpper);
            p.bones.TryGetValue("LeftUpperArm", out p.lUpper);
            p.bones.TryGetValue("LeftHand", out p.lHand);
            if (rig.bodyRest != null) ClipSampler.Sample(p.go, rig.bodyRest, 0f);
            p.rest = new Dictionary<string, Quaternion>();
            if (rig.deltaBones != null)
                foreach (var n in rig.deltaBones)
                    if (p.bones.TryGetValue(n, out var t)) p.rest[n] = t.localRotation;
            proxies[rig] = p;
            return p;
        }

        /// The seated one-hand grip's skeleton (GunRig.seatedProxy), posed by its one take; null when the gun has none.
        Proxy GetSeatedProxy(GunRig rig)
        {
            if (rig.seatedProxy == null || rig.seatedClip == null) return null;
            if (seatedProxies.TryGetValue(rig, out var p)) return p;
            p = new Proxy { go = Instantiate(rig.seatedProxy, rig.seatedProxy.transform.position, rig.seatedProxy.transform.rotation) };
            p.go.name = "SeatedGripProxy_" + rig.name;
            p.go.hideFlags = HideFlags.HideInHierarchy;
            foreach (var r in p.go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            if (!p.go.TryGetComponent(out Animator anim)) anim = p.go.AddComponent<Animator>();
            anim.enabled = false;
            p.bones = new Dictionary<string, Transform>();
            foreach (var t in p.go.GetComponentsInChildren<Transform>(true))
                if (!p.bones.ContainsKey(t.name)) p.bones[t.name] = t;
            p.bones.TryGetValue("RightHand", out p.hand);
            p.bones.TryGetValue("Gun", out p.gun);
            ClipSampler.Sample(p.go, rig.seatedClip, 0f);
            seatedProxies[rig] = p;
            return p;
        }

        void LateUpdate()
        {
            var cfg = aimRig != null ? aimRig.config : null;
            var gun = aimRig != null ? aimRig.HeldGun : null;
            var rig = gun != null ? GunRig.Of(gun) : null;
            BodyAnimationOnly = cfg != null && cfg.bodyAnimationOnly && (view == null || (view.IsThirdPerson && !view.Scoped));
            Active = rig != null && rig.HasBodyClips && rightHand != null && aimRig.HoldWeight > 0.001f;
            Listen(Active && weapons != null ? weapons.CurrentWeapon : null);
            if (!Active)
            {
                ShowFpArms(null);
                HideCameraGun(null);
                eyeReady = false; headReady = false;
                if (mix > 0f) { mix = 0f; if (mixLayer >= 0 && animator != null) animator.SetLayerWeight(mixLayer, 0f); }
                if (viewmodel != null) { viewmodel.Hidden = false; viewmodel.SetOn(false); }
                return;
            }

            var p = GetProxy(rig);
            if (p.hand == null || p.gun == null) return;

            // 1. the body clip at the gun's moment
            rig.Now(out int clip, out float t);
            if (HandsFromBody)
            {
                // the grip (hand to gun and the fingers): the gun's seated one-hand grip (Blender/grip_<gun>_seated.py,
                // copied from the first-person hold) when it has one, else the Idle clip's two-hand grip. The animation's
                // own finger curls are not used: they close into a fist beside the handle (the hand and wrist stay the
                // animation's)
                var grip = GetSeatedProxy(rig);
                if (grip == null)
                {
                    grip = p;
                    ClipSampler.Sample(p.go, rig.bodyClips[0], 0f);
                }
                LimitWristBend(WristBendLimit);
                if (body != null)
                    foreach (var kv in grip.bones)
                        if (IsFinger(kv.Key) && kv.Key.StartsWith("RightHand") && body.TryGetValue(kv.Key, out var b))
                            b.localRotation = kv.Value.localRotation;
                if (grip.hand == null || grip.gun == null) return;
                Place(gun, rig, rightHand.localToWorldMatrix * (grip.hand.worldToLocalMatrix * grip.gun.localToWorldMatrix));
                ShowFpArms(null);
                return;
            }
            var held = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            if (clip == 0 && held != null && held.idleSteady > 0f)
            {
                // steady idle: only a small slice of the breathing loop, played forward and back (never a jump)
                t = (1f - held.idleSteady) * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t));
            }
            // shot kick (both views): decays here every frame
            gunKick = Mathf.MoveTowards(gunKick, 0f, Time.deltaTime * 9f * Mathf.Max(0.25f, gunKick));
            kickR = gunKick * gunKick * (3f - 2f * gunKick);
            var c = rig.bodyClips[clip] ?? rig.bodyClips[0];
            ClipSampler.Sample(p.go, c, t * c.length);

            // 1b. third person, long gun, holding or firing: the Mixamo hold (Animator layer) moves the torso and arms
            UpdateMixamo(cfg, rig, clip);

            // 2. arms, hands, fingers; chest/neck/head as a change from rest (fingers always: they are this gun's grip)
            float w = aimRig.HoldWeight;
            float armW = w * (1f - mix);
            if (rig.copyBones != null)
                foreach (var n in rig.copyBones)
                {
                    // body animation: the collarbones stay the animation's (the grip's lifted them into a shrug)
                    if (BodyAnimationOnly && IsCollarbone(n)) continue;
                    if (body.TryGetValue(n, out var b) && p.bones.TryGetValue(n, out var s))
                        b.localRotation = Quaternion.Slerp(b.localRotation, s.localRotation, IsFinger(n) ? w : armW);
                }
            if (rig.deltaBones != null && !BodyAnimationOnly)
                foreach (var n in rig.deltaBones)
                    if (body.TryGetValue(n, out var b) && p.bones.TryGetValue(n, out var s) && p.rest.TryGetValue(n, out var r))
                        b.localRotation = b.localRotation * Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(r) * s.localRotation, armW);

            // where the gun's Gun bone goes: the copy's hand-to-gun, on the body's hand
            Matrix4x4 handToGun = p.hand.worldToLocalMatrix * p.gun.localToWorldMatrix;

            // 2b. Mixamo hold: the gun lies along the clip's own (invisible) rifle, from the right hand toward the
            // animated left hand: the right hand turns so this gun's support grip points at the left hand
            if (mix > 0.001f && p.lHand != null && leftHand != null)
            {
                Matrix4x4 g0 = rightHand.localToWorldMatrix * handToGun;
                Vector3 grip = (g0 * (p.gun.worldToLocalMatrix * p.lHand.localToWorldMatrix)).GetPosition();
                Vector3 now = grip - rightHand.position, want = leftHand.position - rightHand.position;
                if (now.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                    rightHand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), mix) * rightHand.rotation;
            }

            // 3. the upper body turns so the gun lines up with the view, as it was made in Blender
            float blendTime = cfg != null ? Mathf.Max(0.01f, cfg.bodyAimBlendTime) : 0.15f;
            aimWeight = Mathf.MoveTowards(aimWeight, aimRig.Aiming ? 1f : 0f, Time.deltaTime / blendTime);
            // aiming: along the view; carrying (third person, running without shooting): level, the way the body faces
            Quaternion aimRot = AimRotation();
            if (chest != null && aimRig.aimCamera != null)
            {
                // gun turn relative to the body facing: the copy stands at the world origin facing +Z
                // (its root node is the armature, turned by the FBX axis change, so it is not the facing)
                Quaternion inClip = p.gun.rotation;
                Quaternion want = aimRot * inClip;
                Quaternion have = (rightHand.localToWorldMatrix * handToGun).rotation;
                Quaternion fix = want * Quaternion.Inverse(have);
                fix = Quaternion.RotateTowards(Quaternion.identity, fix,
                    BodyAnimationOnly ? (cfg != null ? cfg.armAimMax : 35f) : (cfg != null ? cfg.aimBendMax : 50f));
                DebugFix = Quaternion.Angle(Quaternion.identity, fix);
                DebugWantPitch = -Mathf.Asin(Mathf.Clamp((want * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
                if (BodyAnimationOnly && ThirdPersonRightArm(p, handToGun, want, cfg, w)) { }
                else if (BodyAnimationOnly)
                {
                    // body animation: the torso stays the animation's; both arms turn at the shoulders instead
                    // (the left hand is put back on the gun after it is placed)
                    Quaternion armFix = Quaternion.Slerp(Quaternion.identity, fix, w);
                    if (rUpper != null) rUpper.rotation = armFix * rUpper.rotation;
                    if (lUpper != null) lUpper.rotation = armFix * lUpper.rotation;
                }
                else
                {
                // shared over the spine so the torso bends as one piece (the backpack rides the upper chest)
                Vector3 share = cfg != null ? cfg.aimBendShare : new Vector3(0.3f, 0.3f, 0.4f);
                float sx = spine != null ? share.x : 0f, sy = midChest != null ? share.y : 0f;
                float sz = Mathf.Max(0f, 1f - sx - sy);
                // the Mixamo low-ready hold keeps its own gun angle: the torso only lines the gun up while aiming
                float wf = w * Mathf.Lerp(1f, aimWeight, mix);
                if (spine != null) spine.rotation = Quaternion.Slerp(Quaternion.identity, fix, wf * sx) * spine.rotation;
                if (midChest != null) midChest.rotation = Quaternion.Slerp(Quaternion.identity, fix, wf * sy) * midChest.rotation;
                chest.rotation = Quaternion.Slerp(Quaternion.identity, fix, wf * sz) * chest.rotation;
                }
            }

            // 3a. third person shot kick: the upper body rocks back (arms and gun with it, so the hands stay on the gun)
            if (!BodyAnimationOnly && chest != null && held != null && kickR > 0f && view != null && view.IsThirdPerson && !view.Scoped)
            {
                Vector3 side = aimRot * Vector3.right;
                chest.rotation = Quaternion.AngleAxis(-held.bodyKickPitch * kickR * w, side) * chest.rotation;
            }

            // 3b. steady: the gun stays where it sits from the (slowly following) head in Blender, the arms
            // soak up the walk's bounce (body animation: the animation's own arms swing stays)
            if (!BodyAnimationOnly) SteadyHold(p, handToGun, cfg, w * (1f - mix), aimRot);

            // 4. the gun on the hand
            Matrix4x4 target = rightHand.localToWorldMatrix * handToGun;
            if (rUpper != null)
            {
                Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                DebugHandFromShoulder = Quaternion.Inverse(Quaternion.LookRotation(f, Vector3.up)) * (rightHand.position - rUpper.position);
                DebugGunPitch = -Mathf.Asin(Mathf.Clamp((target.rotation * (p.gun.rotation * Vector3.forward)).y, -1f, 1f)) * Mathf.Rad2Deg;
            }
            Place(gun, rig, target);
            // 4b. Mixamo hold / body animation: the left hand onto the gun where this gun's grip has it at this moment
            // (reloads included: the grip clip takes it to the magazine)
            float lw = BodyAnimationOnly ? w : mix;
            if (BodyAnimationOnly && lw > 0.001f && ThirdPersonLeftArm(p, target, lw)) { }
            else if (BodyAnimationOnly && lw > 0.001f && p.lHand != null && p.bones.TryGetValue("LeftUpperArm", out var pU)
                && p.bones.TryGetValue("LeftLowerArm", out var pL) && leftHand != null && lUpper != null && lLower != null)
            {
                // body animation: the left arm takes the grip's own shape against the gun (upper arm, forearm and hand
                // turned as in the grip clip, measured from the gun), so the forearm twist matches the hand; a reach
                // then only closes the gap left by the animation's shoulder being elsewhere
                Quaternion toBody = target.rotation * Quaternion.Inverse(p.gun.rotation);
                lUpper.rotation = Quaternion.Slerp(lUpper.rotation, toBody * pU.rotation, lw);
                lLower.rotation = Quaternion.Slerp(lLower.rotation, toBody * pL.rotation, lw);
                Matrix4x4 lt = target * (p.gun.worldToLocalMatrix * p.lHand.localToWorldMatrix);
                leftHand.rotation = Quaternion.Slerp(leftHand.rotation, lt.rotation, lw);
                Reach(lUpper, lLower, leftHand, Vector3.Lerp(leftHand.position, lt.GetPosition(), lw));
            }
            else if (lw > 0.001f && p.lHand != null && leftHand != null && lUpper != null && lLower != null)
            {
                Matrix4x4 lt = target * (p.gun.worldToLocalMatrix * p.lHand.localToWorldMatrix);
                Reach(lUpper, lLower, leftHand, Vector3.Lerp(leftHand.position, lt.GetPosition(), lw));
                leftHand.rotation = Quaternion.Slerp(leftHand.rotation, lt.rotation, lw);
            }
            bool fp = view != null && (!view.IsThirdPerson || view.Scoped);

            // 5. first person: the camera at the eyes. Before the camera's gun is placed: that gun is
            // the camera's child, so moving the camera afterwards would drag it off the hands.
            bool armsFp = fp && rig.HasFirstPersonArms && eyeCamera != null && EyeView;
            armsFov = !armsFp || rig.fpFov <= 0f ? 0f
                    : rig.fpFovHorizontal && eyeCamera != null   // a fixed width: the height follows the screen shape
                        ? 2f * Mathf.Atan(Mathf.Tan(rig.fpFov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.1f, eyeCamera.aspect)) * Mathf.Rad2Deg
                        : rig.fpFov;
            MoveEye(fp, cfg, armsFp);
            var vm = fp && weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.GetComponent<WeaponViewModel>() : null;
            FpArms shown = null;
            if (vm != null && vm.model != null)
            {
                var camRig = GunRig.Of(vm.model);
                if (camRig != null)
                {
                    if (armsFp && viewmodel != null && viewmodel.Ready && (shown = GetFpArms(rig)) != null && shown.gun != null)
                    {
                        // first-person arms: their clip at the gun's moment, the camera's gun on their Gun bone
                        UpdateArmsRoot(cfg);
                        var fc = rig.fpClips[clip] ?? rig.fpClips[0];
                        if (!shown.levelReady) MeasureRest(shown, camRig, rig, cfg);   // once, on the idle pose
                        ClipSampler.Sample(shown.go, fc, t * fc.length);
                        LineUpUnderScope(shown, camRig);
                        LevelGun(shown, camRig, rig, cfg);
                        KickArms();
                        Place(camRig.transform, camRig, shown.gun.localToWorldMatrix);
                        CopyFpParts(shown, camRig, rig.fpParts);
                        TrackRedDot(shown, camRig);
                    }
                    else Place(camRig.transform, camRig, target);
                }
            }
            ShowFpArms(shown);
            HideCameraGun(shown != null && rig.fpOwnGun && vm != null ? GunRig.Of(vm.model) : null);
        }

        GunRig hiddenGun;
        float armsFov;

        /// First-person arms that bring their own gun: the camera gun keeps riding their Gun bone (shots and the
        /// muzzle flash leave from it) but its meshes are not drawn. Null shows the last hidden gun again.
        void HideCameraGun(GunRig camRig)
        {
            if (camRig == hiddenGun) return;
            if (hiddenGun != null) DrawGun(hiddenGun, true);
            hiddenGun = camRig;
            if (camRig != null) DrawGun(camRig, false);
        }

        static void DrawGun(GunRig g, bool on)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer || r is SkinnedMeshRenderer) r.forceRenderingOff = !on || g.fpOwnGun;   // an own-gun rig's camera model never shows
        }

        // ---------------------------------------------------------------- first-person arms

        class FpArms
        {
            public GameObject go;
            public Transform gun;
            public Transform[] parts, camParts;   // FP_<part> bones and the camera gun's parts they drive
            public GunRig partsFor;
            // LevelGun: the turn that straightens the gun in the idle pose (arms' own space) and the point it turns about
            public bool levelReady;
            public Quaternion levelTurn = Quaternion.identity;
            public Vector3 levelPivot;
        }

        /// Gun parts the first-person take moves (the hand pack's magazines): each FP_<part> bone's place on the
        /// arms' Gun bone is put on the camera gun's part. A part named <base>2 (the old magazine falling out) is a
        /// copy of <base> made once on the camera gun; it rests inside <base> when not moving.
        static void CopyFpParts(FpArms a, GunRig camRig, string[] names)
        {
            if (names == null || names.Length == 0 || a.gun == null || camRig == null || camRig.GunBone == null) return;
            if (a.partsFor != camRig || a.parts == null)
            {
                a.partsFor = camRig;
                a.parts = new Transform[names.Length]; a.camParts = new Transform[names.Length];
                var fp = a.go.GetComponentsInChildren<Transform>(true);
                var cam = camRig.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < names.Length; i++)
                {
                    a.parts[i] = System.Array.Find(fp, t => t.name == "FP_" + names[i]);
                    a.camParts[i] = System.Array.Find(cam, t => t.name == names[i]);
                    string baseName = names[i].TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                    if (a.camParts[i] == null && baseName != names[i])
                    {
                        var src = System.Array.Find(cam, t => t.name == baseName);
                        if (src != null)
                        {
                            var copy = Instantiate(src.gameObject, src.parent, false);
                            copy.name = names[i];
                            a.camParts[i] = copy.transform;
                        }
                    }
                }
            }
            Matrix4x4 toCam = camRig.GunBone.localToWorldMatrix * a.gun.worldToLocalMatrix;
            for (int i = 0; i < a.parts.Length; i++)
            {
                if (a.parts[i] == null || a.camParts[i] == null) continue;
                Matrix4x4 m = toCam * a.parts[i].localToWorldMatrix;
                a.camParts[i].SetPositionAndRotation(m.GetPosition(), m.rotation);
            }
        }

        readonly Dictionary<GunRig, FpArms> fpArms = new Dictionary<GunRig, FpArms>();
        Transform armsRoot;
        FpArms fpShown;
        Quaternion lastView, sway = Quaternion.identity;
        bool swayReady;

        /// The first-person arms of a gun: FP_<Gun>.fbx under the camera (its origin is the eye), on the
        /// first-person layer, dressed in the body's own material.
        FpArms GetFpArms(GunRig rig)
        {
            if (fpArms.TryGetValue(rig, out var a)) return a;
            if (armsRoot == null)
            {
                armsRoot = new GameObject("FirstPersonArmsRoot").transform;
                armsRoot.SetParent(eyeCamera.transform, false);
            }
            a = new FpArms { go = Instantiate(rig.fpArms, armsRoot, false) };
            a.go.name = "FirstPersonArms_" + rig.name;
            a.go.transform.localPosition = Vector3.zero;
            a.go.transform.localRotation = Quaternion.identity;
            if (!a.go.TryGetComponent(out Animator anim)) anim = a.go.AddComponent<Animator>();
            anim.enabled = false;   // posed by sampling only (an Animator must be there for it in a built game)
            foreach (var t in a.go.GetComponentsInChildren<Transform>(true))
                if (t.name == "Gun") { a.gun = t; break; }
            Material[] mats = null;
            if (view != null && view.body != null && view.body.firstPersonOnly != null)
                foreach (var r in view.body.firstPersonOnly)
                    if (r != null) { mats = r.sharedMaterials; break; }
            foreach (var r in a.go.GetComponentsInChildren<Renderer>(true))
            {
                if (rig.fpKeepMaterials) { }   // the file's own materials (set up by GunSetupTools)
                else if (rig.fpOwnMaterials && rig.fpMaterials != null && rig.fpMaterials.Length > 0)
                {
                    // hand-pack arms: their own sleeve and glove in every slot
                    int slots = r is SkinnedMeshRenderer pk && pk.sharedMesh != null ? pk.sharedMesh.subMeshCount : rig.fpMaterials.Length;
                    var own = new Material[Mathf.Max(1, slots)];
                    for (int i = 0; i < own.Length; i++) own[i] = rig.fpMaterials[Mathf.Min(i, rig.fpMaterials.Length - 1)];
                    r.sharedMaterials = own;
                }
                else if (mats != null && mats.Length > 0)
                {
                    // slot 0 is the sleeve (the body's material); the hands' own materials follow
                    int slots = r is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.subMeshCount : mats.Length;
                    var use = new Material[Mathf.Max(1, slots)];
                    for (int i = 0; i < use.Length; i++)
                        use[i] = i == 0 ? mats[0] : (rig.fpMaterials != null && i - 1 < rig.fpMaterials.Length && rig.fpMaterials[i - 1] != null ? rig.fpMaterials[i - 1] : mats[0]);
                    r.sharedMaterials = use;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    // the arms fill the screen: always bend each vertex by up to 4 bones (the Mobile quality level
                    // allows 2, which twists the fingers of a hand rigged with 4)
                    smr.quality = SkinQuality.Bone4;
                }
            }
            if (viewmodel != null) viewmodel.Claim(a.go);
            ZombieRush.Cosmetics.GunSkinTarget.Attach(a.go);   // the equipped gun skin on the arms' gun
            a.go.SetActive(false);
            fpArms[rig] = a;
            return a;
        }

        /// Only the held gun's arms show; while they do, the body's own first-person arms are hidden.
        void ShowFpArms(FpArms a)
        {
            if (a == fpShown) return;
            if (fpShown != null && fpShown.go != null) fpShown.go.SetActive(false);
            fpShown = a;
            if (a != null) a.go.SetActive(true);
            if (view != null && view.body != null && view.body.firstPersonOnly != null)
                foreach (var r in view.body.firstPersonOnly)
                    if (r != null) r.forceRenderingOff = a != null;
            if (a == null) swayReady = false;
        }

        /// The arms' holder under the camera: a little lag behind mouse look, a bob while walking,
        /// pulled back a touch at speed. Shots still come from the camera.
        void UpdateArmsRoot(WeaponHoldConfig cfg)
        {
            if (armsRoot == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Quaternion now = eyeCamera.transform.rotation;
            if (!swayReady) { lastView = now; sway = Quaternion.identity; swayReady = true; }
            Quaternion delta = Quaternion.Inverse(lastView) * now;   // this frame's turn, in camera space
            lastView = now;
            Vector3 e = delta.eulerAngles;
            float yaw = Mathf.DeltaAngle(0f, e.y) / dt, pitch = Mathf.DeltaAngle(0f, e.x) / dt;
            float k = cfg != null ? cfg.vmSway : 1.2f, max = cfg != null ? cfg.vmSwayMax : 3f;
            Quaternion want = Quaternion.Euler(Mathf.Clamp(-pitch * k / 100f, -max, max), Mathf.Clamp(-yaw * k / 100f, -max, max), 0f);
            sway = Quaternion.Slerp(sway, want, 1f - Mathf.Exp(-(cfg != null ? cfg.vmSwayFollow : 10f) * dt));
            Vector2 bobSize = cfg != null ? cfg.vmBob : new Vector2(0.003f, 0.002f);
            Vector3 run = cfg != null ? cfg.vmRunOffset : Vector3.zero;
            // a soft figure-eight: one sway left-right per stride, one smooth dip per step (the old |sin| dip had
            // a sharp kink at every footfall, which read as the gun shaking)
            Vector3 bob = new Vector3(Mathf.Sin(bobPhase) * bobSize.x, -(1f - Mathf.Cos(2f * bobPhase)) * 0.5f * bobSize.y, 0f) * bobAmount;
            // recoil (added after the scope line-up, see KickArms): the gun punches back and the muzzle flips up
            var data = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            float r = kickR;
            kickPos = data != null ? new Vector3(0f, 0.002f * r, -data.gunKickBack * r) : Vector3.zero;
            kickRot = data != null ? Quaternion.Euler(-data.gunKickPitch * r, 0f, gunKickRoll * 1.2f * r) : Quaternion.identity;
            scopeBlend = data != null && data.AimsAtEye && view != null ? view.AimAmount : 0f;
            // aiming at the eye: the gun settles behind the eye (sway and bob damped), so the sight stays on the eye line
            float bobKeep = cfg != null ? cfg.aimBobKeep : 0.3f, swayKeep = cfg != null ? cfg.aimSwayKeep : 0.2f;
            armsRoot.localPosition = bob * Mathf.Lerp(1f, bobKeep, scopeBlend) + run * bobAmount * (1f - scopeBlend);
            armsRoot.localRotation = Quaternion.Slerp(sway, Quaternion.Slerp(Quaternion.identity, sway, swayKeep), scopeBlend);
        }

        Vector3 kickPos;
        Quaternion kickRot = Quaternion.identity;
        float scopeBlend;
        readonly Dictionary<GunRig, (Vector3 dir, Vector3 centre, Vector3 tip)> barrels = new Dictionary<GunRig, (Vector3, Vector3, Vector3)>();

        /// Looking through a scope: the arms turn (about the eye) so the gun's barrel points straight along the
        /// view, and shift so the gun sits centred under the eye, its centre line WeaponData.scopeEyeHeight below
        /// it (the scope's height over the gun): the gun's top shows below the sight, as through a real scope.
        /// Call after the arms clip is sampled (the gun bone is in this frame's pose).
        void LineUpUnderScope(FpArms arms, GunRig camRig)
        {
            var data = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            if (scopeBlend <= 0f || data == null || arms.gun == null || camRig == null) return;
            if (!barrels.TryGetValue(camRig, out var b)) barrels[camRig] = b = BarrelOf(camRig);
            if (b.dir == Vector3.zero) return;
            Transform cam = eyeCamera.transform;
            Vector3 axis = cam.InverseTransformDirection(arms.gun.TransformDirection(b.dir));
            Vector3 centre = cam.InverseTransformPoint(arms.gun.TransformPoint(b.centre));
            Quaternion q = Quaternion.FromToRotation(axis, Vector3.forward);
            Vector3 c2 = q * centre;
            Vector3 t = new Vector3(-c2.x, -data.scopeEyeHeight - c2.y, -data.scopeEyeBack);
            if (data.redDotReticle && camRig.hasSight)
            {
                // red dot: the sight's own tube (rear glass -> front glass) along the view with its axis through the eye,
                // so the window sits square around the screen centre; how far forward the gun sits stays the iron-sight
                // setting (WeaponData.sightForward)
                Vector3 rr = cam.InverseTransformPoint(arms.gun.TransformPoint(camRig.sightRear));
                Vector3 fr = cam.InverseTransformPoint(arms.gun.TransformPoint(camRig.sightFront));
                q = Quaternion.FromToRotation((fr - rr).normalized, Vector3.forward);
                Vector3 r2 = q * rr;
                t = new Vector3(-r2.x, -r2.y, data.sightForward);
            }
            else if (!data.hasScope && data.ironSights)
            {
                // iron sights: the gun lined up along the view with its FRONT SIGHT on the middle of the screen:
                // the sight sits WeaponData.sightHeight above the bore at the muzzle (and the rear sight at the
                // same height, the gun being straight), so the eye looks along the slide / barrel rib to it;
                // WeaponData.sightPitch tips the muzzle up so the eye clears a tall receiver to a low bead
                if (data.sightPitch != 0f) q = Quaternion.AngleAxis(-data.sightPitch, Vector3.right) * q;
                Vector3 m = q * cam.InverseTransformPoint(arms.gun.TransformPoint(b.tip));
                t = new Vector3(-m.x, -m.y - data.sightHeight, data.sightForward);
            }
            q = Quaternion.Slerp(Quaternion.identity, q, scopeBlend);
            t *= scopeBlend;
            // turning the holder about the eye (the camera's origin) turns everything under it the same way
            armsRoot.localPosition = q * armsRoot.localPosition + t;
            armsRoot.localRotation = q * armsRoot.localRotation;
        }

        /// The hip-fire gun straightened (WeaponData.hipStraighten): the whole arms turned by one fixed turn, measured
        /// once on the idle pose (MeasureRest), about the gun's middle, so the gun points at the crosshair
        /// WeaponHoldConfig.hipAimDistance ahead and stands upright. A fixed turn leaves every clip (reload, fire,
        /// draw) playing as made; it fades out while aiming (the aim line-up takes over) and while reloading (the
        /// reload stays exactly the hand pack's own, WeaponHoldConfig.straightenFadeTime).
        float levelReloadOff;   // 0..1: how far the hip straightening is faded out for a reload

        void LevelGun(FpArms arms, GunRig camRig, GunRig rig, WeaponHoldConfig cfg)
        {
            var data = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            if (data == null || armsRoot == null || !arms.levelReady) return;
            float aimW = data.AimsAtEye ? scopeBlend : 0f;
            // the reload plays in the hand pack's own hold, exactly as made: the straightening fades out for it
            bool reloading = weapons.CurrentWeapon.IsReloading;
            float fade = cfg != null ? cfg.straightenFadeTime : 0.15f;
            levelReloadOff = Mathf.MoveTowards(levelReloadOff, reloading ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fade));
            float k = levelReloadOff * levelReloadOff * (3f - 2f * levelReloadOff);
            float w = data.hipStraighten * (1f - aimW) * (1f - k);
            if (w <= 0f) return;
            // the arms' own space -> the camera's (the holder's parent): the holder's pose this frame
            Quaternion r = armsRoot.localRotation;
            Vector3 pivot = armsRoot.localPosition + r * arms.levelPivot;
            Quaternion q = Quaternion.Slerp(Quaternion.identity, r * arms.levelTurn * Quaternion.Inverse(r), w);
            armsRoot.localPosition = q * (armsRoot.localPosition - pivot) + pivot;
            armsRoot.localRotation = q * r;
        }

        /// The idle pose (first frame of the arms' idle clip): where the gun's barrel, top and middle are in the arms'
        /// own space, and the turn that would point it at the crosshair, upright. The current clip is sampled after.
        void MeasureRest(FpArms arms, GunRig camRig, GunRig rig, WeaponHoldConfig cfg)
        {
            arms.levelReady = true;
            if (arms.gun == null || rig.fpClips == null || rig.fpClips.Length == 0 || rig.fpClips[0] == null) return;
            if (!barrels.TryGetValue(camRig, out var b)) barrels[camRig] = b = BarrelOf(camRig);
            if (b.dir == Vector3.zero) return;
            ClipSampler.Sample(arms.go, rig.fpClips[0], 0f);
            Transform space = arms.go.transform;
            // of the two other bone axes, the one the camera gun's meshes reach further along is the gun's height
            Vector3 a1 = Mathf.Abs(b.dir.x) > 0.5f ? Vector3.up : Vector3.right;
            Vector3 a2 = Vector3.Cross(b.dir, a1).normalized;
            Vector3 upAxis = BoundsExtent(camRig, a1) >= BoundsExtent(camRig, a2) ? a1 : a2;
            Vector3 f = space.InverseTransformDirection(arms.gun.TransformDirection(b.dir)).normalized;
            Vector3 u = space.InverseTransformDirection(arms.gun.TransformDirection(upAxis)).normalized;
            Vector3 c = space.InverseTransformPoint(arms.gun.TransformPoint(b.centre));
            if (Vector3.Dot(u, Vector3.up) < 0f) u = -u;   // the gun's top: the side facing up
            float dist = cfg != null ? cfg.hipAimDistance : 20f;
            Quaternion q = Quaternion.FromToRotation(f, (new Vector3(0f, 0f, dist) - c).normalized);
            f = q * f; u = q * u;
            Vector3 have = Vector3.ProjectOnPlane(u, f), want = Vector3.ProjectOnPlane(Vector3.up, f);
            if (have.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f) q = Quaternion.AngleAxis(Vector3.SignedAngle(have, want, f), f) * q;
            arms.levelTurn = q;
            arms.levelPivot = c;
        }

        /// How far the camera gun's meshes reach along one Gun-bone axis.
        static float BoundsExtent(GunRig rig, Vector3 axis)
        {
            Transform bone = rig.GunBone;
            if (bone == null) return 0f;
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                if (mesh == null || r is ParticleSystemRenderer) continue;
                Bounds mb = mesh.bounds;
                Matrix4x4 m = bone.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    float d = Vector3.Dot(m.MultiplyPoint3x4(corner), axis);
                    lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d);
                }
            }
            return hi > lo ? hi - lo : 0f;
        }

        int redDotFrame = -1;
        Vector2 redDotViewport = new Vector2(0.5f, 0.5f);

        /// Where the red dot sight's dot shows on screen this frame (viewport, 0..1): the centre of the sight's
        /// front glass, so when a shot kicks the gun the dot rides with the sight window instead of staying at the
        /// screen centre. False when no red dot sight was lined up at the eye this frame.
        public bool TryGetRedDot(out Vector2 viewport)
        {
            viewport = redDotViewport;
            return redDotFrame == Time.frameCount;
        }

        /// After the kick and the camera gun's placement: the front glass's centre projected through the arms' camera.
        void TrackRedDot(FpArms arms, GunRig camRig)
        {
            var data = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            if (scopeBlend <= 0f || data == null || !data.redDotReticle || camRig == null || !camRig.hasSight
                || arms.gun == null || viewmodel == null || viewmodel.Overlay == null) return;
            Vector3 vp = viewmodel.Overlay.WorldToViewportPoint(arms.gun.TransformPoint(camRig.sightFront));
            if (vp.z <= 0f) return;
            redDotViewport = vp;
            redDotFrame = Time.frameCount;
        }

        /// The shot's kick on the arms' holder, about the eye, after any scope line-up.
        void KickArms()
        {
            if (armsRoot == null) return;
            armsRoot.localPosition = kickRot * armsRoot.localPosition + kickPos;
            armsRoot.localRotation = kickRot * armsRoot.localRotation;
        }

        /// The gun's barrel line in its Gun bone's space: the bone axis along the gun's longest side (the mesh
        /// bounds), pointing to the muzzle; and the middle of the gun.
        static (Vector3 dir, Vector3 centre, Vector3 tip) BarrelOf(GunRig rig)
        {
            Transform bone = rig.GunBone;
            if (bone == null) return (Vector3.zero, Vector3.zero, Vector3.zero);
            bool any = false;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                if (mesh == null || r is ParticleSystemRenderer) continue;
                Bounds mb = mesh.bounds;
                Matrix4x4 toBone = bone.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 pt = toBone.MultiplyPoint3x4(corner);
                    min = Vector3.Min(min, pt); max = Vector3.Max(max, pt);
                    any = true;
                }
            }
            if (!any) return (Vector3.zero, Vector3.zero, Vector3.zero);
            Vector3 size = max - min, centre = (min + max) * 0.5f;
            Vector3 dir = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            // the muzzle end: the WeaponViewModel's muzzle if there is one, else the end farther from the bone (the grip)
            var vm = rig.GetComponentInParent<WeaponViewModel>();
            Vector3 tip = vm != null && vm.muzzle != null ? bone.InverseTransformPoint(vm.muzzle.position) : centre * 2f;
            if (Vector3.Dot(tip - centre, dir) < 0f) dir = -dir;
            return (dir, centre, tip);
        }

        /// Where the gun points: the camera's view while aiming, level along the body's facing while carrying.
        Quaternion AimRotation()
        {
            Quaternion view = aimRig.aimCamera != null ? aimRig.aimCamera.transform.rotation : transform.rotation;
            Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            // carrying: along the body's facing with the muzzle tipped down (WeaponHoldConfig.carryTilt), a low ready
            float tilt = aimRig.config != null ? aimRig.config.carryTilt : 0f;
            Quaternion carry = f.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(f.normalized, Vector3.up) * Quaternion.Euler(tilt, 0f, 0f) : view;
            return Quaternion.Slerp(carry, view, aimWeight);
        }

        void SteadyHold(Proxy p, Matrix4x4 handToGun, WeaponHoldConfig cfg, float w, Quaternion aimRot)
        {
            if (head == null || p.head == null || aimRig.aimCamera == null || rUpper == null || lUpper == null) return;
            // the steady head point (shared with the first-person camera), in the body's space
            UpdateAnchor(cfg);
            Transform root = AnchorSpace;
            float steady = (cfg != null ? cfg.holdSteady : 0.85f) * w;
            if (steady <= 0f) return;
            // the copy faces +Z at the origin: its offsets are in body-facing space.
            // Looking up or down, the hold turns about the shoulder pocket (where a long gun's stock sits; between
            // the shoulders for a pistol), not about the head: turned about the head, the stock swung into the face
            // looking down and into the chest looking up. The pocket rides the body as it bends (the steady head
            // point plus the body's own head-to-shoulder offset now).
            float s = transform.lossyScale.y;
            Vector3 pivClip = p.head.position, pivBody = head.position;
            if (p.rUpper != null && p.lUpper != null && rUpper != null && lUpper != null)
            {
                // long gun (support hand far out from the trigger hand): the right shoulder; pistol: mostly the middle
                float k = p.lHand != null && Vector3.Distance(p.lHand.position, p.hand.position) > 0.22f ? 1f : 0.3f;
                pivClip = Vector3.Lerp((p.rUpper.position + p.lUpper.position) * 0.5f, p.rUpper.position, k);
                pivBody = Vector3.Lerp((rUpper.position + lUpper.position) * 0.5f, rUpper.position, k);
            }
            Vector3 rel = (p.gun.position - pivClip) * s;
            Vector3 ideal = root.TransformPoint(headLocal) + (pivBody - head.position) + aimRot * rel;
            // first person: the whole hold rides up into view (shoulders lifted, the arms keep their natural shape)
            var data = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            if (data != null && data.fpLift != Vector3.zero && view != null && !view.IsThirdPerson && rShoulder != null && lShoulder != null)
            {
                Vector3 lift = aimRot * (data.fpLift * transform.lossyScale.y) * w;
                rShoulder.position += lift;
                lShoulder.position += lift;
                ideal += lift;
            }
            if (data != null && kickR > 0f) ideal -= aimRot * Vector3.forward * (data.gunKickBack * 1.5f * kickR * w);   // shot: the gun punches back
            Vector3 raw = (rightHand.localToWorldMatrix * handToGun).GetPosition();
            Vector3 move = Vector3.ClampMagnitude((ideal - raw) * steady, cfg != null ? cfg.holdSteadyMax : 0.15f);
            DebugMove = move.magnitude;
            if (move.sqrMagnitude < 1e-8f) return;
            Reach(rUpper, rLower, rightHand, rightHand.position + move);
            Reach(lUpper, lLower, leftHand, leftHand.position + move);
        }

        static bool IsCollarbone(string bone) => bone == "LeftShoulder" || bone == "RightShoulder";

        static bool IsFinger(string bone) =>
            bone.Contains("Thumb") || bone.Contains("Index") || bone.Contains("Middle") || bone.Contains("Ring") || bone.Contains("Pinky");

        /// The Mixamo hold's weight: on in third person for the gun types the config allows, while the gun is held
        /// or fired (reload and draw keep the Blender body clips, their hands follow the magazine and the draw).
        void UpdateMixamo(WeaponHoldConfig cfg, GunRig rig, int clip)
        {
            if (animator == null || cfg == null) return;
            if (mixLayer == -2)
            {
                mixLayer = animator.runtimeAnimatorController != null ? animator.GetLayerIndex(cfg.mixamoLayer) : -1;
                mixAimHash = Animator.StringToHash(cfg.mixamoAimParam);
            }
            if (mixLayer < 0) { mix = 0f; return; }
            bool third = view == null || (view.IsThirdPerson && !view.Scoped);
            bool style = rig.style == GunStyle.Pistol ? cfg.mixamoPistol : cfg.mixamoLongGuns;
            bool want = third && style && (clip == 0 || clip == 1);
            mix = Mathf.MoveTowards(mix, want ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, cfg.mixamoBlendTime));
            animator.SetLayerWeight(mixLayer, mix);
            animator.SetBool(mixAimHash, aimRig.Aiming);
        }

        // ---------------------------------------------------------------- third-person arm IK (body animation only)

        /// The grip clip's pose carried onto the body's upper chest: clip space -> world, so the gun and the elbows
        /// sit against the chest the way the grip was made, whatever the body animation does with the torso.
        bool ClipToBody(Proxy p, out Matrix4x4 m)
        {
            m = Matrix4x4.identity;
            if (chest == null || !p.bones.TryGetValue(chest.name, out var pc)) return false;
            m = chest.localToWorldMatrix * pc.worldToLocalMatrix;
            return true;
        }

        /// Third person: the gun goes where the grip clip has it against the upper chest, turned (about the right
        /// shoulder, up to armAimMax) toward `want`; the right arm is solved onto its grip with the elbow where the
        /// clip has it. False: not set up for it (the older copy-and-turn hold runs instead).
        bool ThirdPersonRightArm(Proxy p, Matrix4x4 handToGun, Quaternion want, WeaponHoldConfig cfg, float w)
        {
            if (cfg == null || !cfg.armIk || rUpper == null || rLower == null || rightHand == null) return false;
            if (!ClipToBody(p, out var toBody) || !p.bones.TryGetValue("RightLowerArm", out var pElbow)) return false;
            Matrix4x4 gunWant = toBody * p.gun.localToWorldMatrix;
            Quaternion turn = Quaternion.RotateTowards(Quaternion.identity, want * Quaternion.Inverse(gunWant.rotation), cfg.armAimMax);
            Vector3 piv = rUpper.position;
            gunWant = Matrix4x4.Translate(piv) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-piv) * gunWant;
            DebugFix = Quaternion.Angle(Quaternion.identity, turn);
            Matrix4x4 handWant = gunWant * handToGun.inverse;
            Vector3 pole = (Matrix4x4.Translate(piv) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-piv) * toBody).MultiplyPoint3x4(pElbow.position);
            Quaternion handRot = Quaternion.Slerp(rightHand.rotation, handWant.rotation, w);
            Reach(rUpper, rLower, rightHand, Vector3.Lerp(rightHand.position, handWant.GetPosition(), w), pole);
            rightHand.rotation = handRot;
            SpreadTwist(rLower, rightHand, p.bones.TryGetValue("RightLowerArm", out var pl) ? pl : null, p.hand, cfg.forearmTwistShare * w);
            return true;
        }

        /// Third person: the left arm solved onto this gun's support grip (the clip's left hand against the gun, reloads
        /// included), elbow where the clip has it; the wrist twist shared into the forearm.
        bool ThirdPersonLeftArm(Proxy p, Matrix4x4 gunTarget, float lw)
        {
            var cfg = aimRig != null ? aimRig.config : null;
            if (cfg == null || !cfg.armIk || p.lHand == null || leftHand == null || lUpper == null || lLower == null) return false;
            if (!ClipToBody(p, out var toBody) || !p.bones.TryGetValue("LeftLowerArm", out var pElbow)) return false;
            Matrix4x4 lt = gunTarget * (p.gun.worldToLocalMatrix * p.lHand.localToWorldMatrix);
            // the clip's elbow, moved with the gun (the gun may sit off the clip's spot after the aim turn)
            Matrix4x4 gunClip = toBody * p.gun.localToWorldMatrix;
            Vector3 pole = (gunTarget * gunClip.inverse).MultiplyPoint3x4(toBody.MultiplyPoint3x4(pElbow.position));
            Quaternion handRot = Quaternion.Slerp(leftHand.rotation, lt.rotation, lw);
            Reach(lUpper, lLower, leftHand, Vector3.Lerp(leftHand.position, lt.GetPosition(), lw), pole);
            leftHand.rotation = handRot;
            SpreadTwist(lLower, leftHand, pElbow, p.lHand, cfg.forearmTwistShare * lw);
            return true;
        }

        /// Moves `share` of the hand's twist about the forearm (measured against the grip clip's own forearm-to-hand
        /// turn) into the forearm, keeping the hand where and how it is.
        static void SpreadTwist(Transform lower, Transform hand, Transform clipLower, Transform clipHand, float share)
        {
            if (share <= 0f || clipLower == null || clipHand == null) return;
            Vector3 axisW = hand.position - lower.position;
            if (axisW.sqrMagnitude < 1e-8f) return;
            Quaternion handWorld = hand.rotation;
            Quaternion now = Quaternion.Inverse(lower.rotation) * handWorld;             // hand in the forearm's frame
            Quaternion clip = Quaternion.Inverse(clipLower.rotation) * clipHand.rotation;
            Quaternion diff = now * Quaternion.Inverse(clip);                             // in the forearm's frame
            Vector3 axis = (Quaternion.Inverse(lower.rotation) * axisW).normalized;
            // swing-twist: the twist part of diff about the forearm's own axis
            Vector3 v = new Vector3(diff.x, diff.y, diff.z);
            Vector3 proj = Vector3.Dot(v, axis) * axis;
            var twist = new Quaternion(proj.x, proj.y, proj.z, diff.w);
            float mag = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (mag < 1e-6f) return;
            twist = new Quaternion(twist.x / mag, twist.y / mag, twist.z / mag, twist.w / mag);
            twist.ToAngleAxis(out float ang, out Vector3 ax);
            if (ang > 180f) ang -= 360f;
            if (Vector3.Dot(ax, axis) < 0f) ang = -ang;
            lower.rotation = Quaternion.AngleAxis(ang * share, axisW.normalized) * lower.rotation;
            hand.rotation = handWorld;
        }

        /// Two-bone reach: the wrist goes to `target`, the elbow bends toward `poleAt` (world; null: stays in its
        /// current bend plane), the hand keeps its turn.
        static void Reach(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3? poleAt = null)
        {
            Quaternion handRot = hand.rotation;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            Vector3 to = target - a;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            Vector3 dir = to.normalized;
            Vector3 pole = Vector3.ProjectOnPlane((poleAt.HasValue ? poleAt.Value : b) - a, dir);
            if (pole.sqrMagnitude < 1e-8f) pole = Vector3.ProjectOnPlane(Vector3.down, dir);
            pole.Normalize();
            float x = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
            Vector3 elbow = a + dir * x + pole * h;
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, a + dir * d - lower.position) * lower.rotation;
            hand.rotation = handRot;
        }

        /// The body's space: it turns towards where the player runs in third person, so smoothing in it never lags a turn.
        Transform AnchorSpace => transform.parent != null ? transform.parent : transform;

        /// The steady head point (headLocal, in AnchorSpace): the head with the walk's sway and bounce
        /// filtered out. The gun hold hangs off it, and so does the first-person camera. Side to side and
        /// front to back it follows slowly; up and down a little faster, so crouching still follows.
        void UpdateAnchor(WeaponHoldConfig cfg)
        {
            if (head == null || anchorFrame == Time.frameCount) return;
            anchorFrame = Time.frameCount;
            float dt = Time.deltaTime;
            float ks = cfg != null && cfg.anchorSmoothSide > 0f ? 1f - Mathf.Exp(-dt / cfg.anchorSmoothSide) : 1f;
            float kh = cfg != null && cfg.anchorSmoothHeight > 0f ? 1f - Mathf.Exp(-dt / cfg.anchorSmoothHeight) : 1f;
            Vector3 hl = AnchorSpace.InverseTransformPoint(head.position);
            if (!headReady) { headLocal = hl; headReady = true; return; }
            headLocal = new Vector3(Mathf.Lerp(headLocal.x, hl.x, ks), Mathf.Lerp(headLocal.y, hl.y, kh), Mathf.Lerp(headLocal.z, hl.z, ks));
        }

        /// First person: the world camera at the eyes of the steady head point, with a small designed walk
        /// bob; the arms-and-gun camera at the gun's own spot (WeaponData.eyeOffset) with its own field of view.
        void MoveEye(bool fp, WeaponHoldConfig cfg, bool armsFp)
        {
            if (viewmodel == null && eyeCamera != null)
            {
                viewmodel = FirstPersonViewmodel.For(eyeCamera);
                ClaimFirstPersonObjects();
            }
            if (viewmodel != null) viewmodel.Hidden = false;   // scoped: the gun stays in view below the sight
            if (fp && eyeCamera != null && head != null && EyeView)
            {
                UpdateAnchor(cfg);
                float dt = Mathf.Max(Time.deltaTime, 1e-4f);
                var data = weapons != null && weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
                Vector3 fwd = Vector3.ProjectOnPlane(eyeCamera.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                float s = transform.lossyScale.y;
                Vector3 anchor = AnchorSpace.TransformPoint(headLocal);

                // walk rhythm (drives the arms' gentle sway): the speed is smoothed, the stride follows the real
                // run (2.4 m per stride at 4 m/s) and the rhythm is capped, so a sprint never turns it into a buzz
                Transform player = view.transform;
                Vector3 v = (player.position - lastRootPos) / dt; v.y = 0f;
                lastRootPos = player.position;
                float rawSpeed = eyeReady ? v.magnitude : 0f;
                smoothSpeed = Mathf.Lerp(smoothSpeed, rawSpeed, 1f - Mathf.Exp(-8f * dt));
                float speed = smoothSpeed;
                float full = cfg != null ? Mathf.Max(0.1f, cfg.bobFullSpeed) : 4f;
                bobAmount = Mathf.MoveTowards(bobAmount, Mathf.Clamp01(speed / full), dt * 3f);
                float strides = speed / (cfg != null ? Mathf.Max(0.1f, cfg.strideLength) : 2.4f);
                bobPhase += dt * Mathf.Min(strides, cfg != null ? cfg.bobMaxRate : 1.6f) * 2f * Mathf.PI;
                // IGI-steady eye: no camera bob by default (bobHeight/bobSide 0); when set, a smooth one
                Vector3 bob = Vector3.up * (-(1f - Mathf.Cos(2f * bobPhase)) * 0.5f * (cfg != null ? cfg.bobHeight : 0f) * bobAmount)
                            + right * (Mathf.Sin(bobPhase) * (cfg != null ? cfg.bobSide : 0f) * bobAmount);
                // small bumps, kerbs and step-ups lift the controller in one frame: the eye glides up/down
                // over them instead of jolting (big drops and jumps are followed at once)
                float stepSmooth = cfg != null ? cfg.eyeStepSmooth : 0.08f;
                float rootY = player.position.y;
                if (!eyeReady || stepSmooth <= 0f || Mathf.Abs(rootY - eyeRootY) > 0.6f) { eyeRootY = rootY; eyeRootVel = 0f; }
                else eyeRootY = Mathf.SmoothDamp(eyeRootY, rootY, ref eyeRootVel, stepSmooth, Mathf.Infinity, dt);
                bob += Vector3.up * (eyeRootY - rootY);
                Vector3 Spot(Vector3 off) => anchor + right * (off.x * s) + Vector3.up * (off.y * s) + fwd * (off.z * s) + bob;

                Vector3 eyeOff = cfg != null ? cfg.eyeOffset : new Vector3(0f, 0.09f, 0.09f);
                Vector3 gunOff = data != null && data.overrideEyeOffset ? data.eyeOffset : eyeOff;
                if (armsFp && viewmodel != null && viewmodel.Ready && (cfg == null || cfg.eyeFromPivot))
                {
                    // first-person arms: the camera stays at the player's fixed eye spot (set by the view
                    // switcher this frame, crouch included), not the animated head, so it never shakes with
                    // the walk; the arms and gun hang off the camera and are drawn from the same spot
                    eyeCamera.transform.position += bob;
                    float zoom2 = view.ViewmodelZoom;
                    viewmodel.Pose(eyeCamera.transform.position, eyeCamera.transform.rotation,
                                   (armsFov > 0f ? armsFov : cfg != null ? cfg.viewmodelFov : 55f) * zoom2, cfg != null ? cfg.fpArmsNearClip : 0.03f);
                    viewmodel.SetOn(true);
                }
                else if (viewmodel != null && viewmodel.Ready)
                {
                    eyeCamera.transform.position = Spot(eyeOff);
                    float zoom = view.ViewmodelZoom;   // the aim zoom PlayerViewSwitcher set this frame (not the scope's)
                    viewmodel.Pose(Spot(gunOff), eyeCamera.transform.rotation, (cfg != null ? cfg.viewmodelFov : 55f) * zoom, cfg != null ? cfg.viewmodelNearClip : 0.12f);
                    viewmodel.SetOn(true);
                }
                else eyeCamera.transform.position = Spot(gunOff);   // no overlay: the one camera shows the gun from its spot
                eyeReady = true;
            }
            else
            {
                eyeReady = false;
                if (viewmodel != null) viewmodel.SetOn(false);
            }
        }

        /// The first-person arms and the camera's guns go on the FirstPersonView layer (drawn by the overlay).
        void ClaimFirstPersonObjects()
        {
            if (viewmodel == null || view == null) return;
            if (view.body != null && view.body.firstPersonOnly != null)
                foreach (var r in view.body.firstPersonOnly)
                    if (r != null) viewmodel.Claim(r.gameObject);
            if (view.firstPersonModels != null)
                foreach (var m in view.firstPersonModels)
                    if (m != null) viewmodel.Claim(m.gameObject);
        }

        /// Moves a gun so its Gun bone matches `target` (world).
        static void Place(Transform gunRoot, GunRig rig, Matrix4x4 target)
        {
            Transform g = rig.GunBone;
            if (g == null) return;
            Matrix4x4 rootToGun = rig.transform.worldToLocalMatrix * g.localToWorldMatrix;
            Matrix4x4 rigWorld = target * rootToGun.inverse;
            // the rig object may sit under a holder: move the holder's child (gunRoot) so the rig lands on rigWorld
            Matrix4x4 rootFromRig = gunRoot.worldToLocalMatrix * rig.transform.localToWorldMatrix;
            Matrix4x4 rootWorld = rigWorld * rootFromRig.inverse;
            var parent = gunRoot.parent;
            Matrix4x4 local = parent != null ? parent.worldToLocalMatrix * rootWorld : rootWorld;
            gunRoot.localPosition = local.GetPosition();
            gunRoot.localRotation = local.rotation;
        }

        // Third person: the body's gun flashes (the camera's gun is hidden there).
        void Listen(WeaponBase w)
        {
            if (w == listening) return;
            if (listening != null) listening.Fired -= OnFired;
            listening = w;
            if (listening != null) listening.Fired += OnFired;
        }

        void OnFired()
        {
            gunKick = Mathf.Min(1f, gunKick + 0.85f);
            gunKickRoll = Random.Range(-1f, 1f);
            if (view == null || !view.IsThirdPerson || view.Scoped || aimRig == null || aimRig.HeldGun == null) return;
            foreach (var ps in aimRig.HeldGun.GetComponentsInChildren<ParticleSystem>(true))
                if (ps.transform.parent == null || ps.transform.parent.GetComponent<ParticleSystem>() == null) ps.Play(true);
            foreach (var l in aimRig.HeldGun.GetComponentsInChildren<Light>(true)) StartCoroutine(Flash(l));
            // a legendary skin's burst at the body gun's muzzle
            var held = aimRig.HeldGun.GetComponentInChildren<GunRig>(true);
            var cam = Camera.main;
            if (held != null && held.muzzle != null && listening != null)
                ZombieRush.Cosmetics.GunSkinFx.Muzzle(listening.data, held.muzzle, cam != null ? cam.transform.forward : held.muzzle.forward, aimRig.HeldGun.gameObject.layer);
        }

        static System.Collections.IEnumerator Flash(Light l)
        {
            l.enabled = true;
            yield return new WaitForSeconds(0.05f);
            if (l != null) l.enabled = false;
        }
    }
}
