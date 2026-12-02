using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieRush.Data;
using ZombieRush.Player;

namespace ZombieRush.EditorTools
{
    /// The player's body animations from Mixamo (Y Bot clips in Assets/Models/2026-11-26_MixamoPlayer):
    /// 1. "Import Mixamo Clips": every file humanoid on one shared Y Bot avatar, one clip named after the file,
    ///    cycles looped, the body kept in place (root motion is read off, never applied).
    /// 2. "Build Mixamo Controllers": a rifle and a pistol controller (SurvivorRigTools layout), each slot played at
    ///    the rate that matches the player's speed, written to PlayerClipSetConfig and put on the player body.
    /// Third person (WeaponHoldConfig.bodyAnimationOnly): these clips move legs, hips, torso and head; the guns' grip clips
    /// hold the arms. A TorsoSteady layer calms the torso while moving (AddTorsoLayer).
    /// Moving clips are put in step (AlignFeet) so blends never mix a left step with a right step.
    static class MixamoPlayerTools
    {
        const string Folder = "Assets/Models/2026-11-26_MixamoPlayer";
        const string AvatarSource = Folder + "/Unarmed/Y Bot@Idle.fbx";
        const string ConfigPath = "Assets/Data/PlayerClipSetConfig.asset";
        const string BodyModel = "Assets/Models/2026-11-25_HavenSurvivor_Final/HavenSurvivor.fbx";
        const string BodyPrefab = "Assets/Prefabs/Characters/HavenSurvivor.prefab";
        /// Clips play between these rates so the steps keep Mixamo's own cadence (sped-up walks looked frantic);
        /// where the player moves faster than a clip's feet, the feet slide a little.
        const float MinRate = 0.85f, MaxRate = 1.2f;
        const float SlowWalkSpeed = 1.5f;
        /// Crouch move speed (m/s); the Mixamo crouch walk creeps at 0.56 m/s and is capped like the rest.
        const float PlayerCrouchSpeed = 2f, CrouchMaxRate = MaxRate;

        /// Clips that loop (file name after the "@").
        static readonly HashSet<string> Loops = new HashSet<string>
        {
            "Idle", "Pistol Idle Aiming", "Pistol Idle Low Ready", "Pistol Kneeling Idle", "Pistol Run", "Pistol Strafe Left",
            "Pistol Strafe Right", "Pistol Walk Backward", "Pistol Walk", "Idle Crouching", "Rifle Aiming Idle", "Rifle Crouch Walk",
            "Rifle Idle Low Ready", "Rifle Run", "Run Backward", "Sprint Forward", "Walk Backward Left", "Walk Backward Right",
            "Walk Backward", "Walk Forward Left", "Walk Forward Right", "Walk Forward", "Walk Left", "Walk Right", "Crouch Idle",
            "Crouched Walking", "Falling Idle", "Left Strafe Walking", "Right Strafe Walking", "Sitting Ledge", "Sprint",
            "Standard Run", "Standard Walk", "Walking Backwards",
        };

        /// Slot -> "Subfolder/Clip" per set.
        static readonly Dictionary<string, string> Rifle = new Dictionary<string, string>
        {
            { "Idle", "Rifle/Rifle Idle Low Ready" }, { "Walk", "Rifle/Rifle Run" }, { "Run", "Rifle/Sprint Forward" },
            { "Back", "Rifle/Run Backward" }, { "StrafeLeft", "Rifle/Walk Left" }, { "StrafeRight", "Rifle/Walk Right" },
            { "FwdLeft", "Rifle/Walk Forward Left" }, { "FwdRight", "Rifle/Walk Forward Right" },
            { "BackLeft", "Rifle/Walk Backward Left" }, { "BackRight", "Rifle/Walk Backward Right" },
            { "SlowWalk", "Rifle/Walk Forward" }, { "CrouchIdle", "Rifle/Idle Crouching" }, { "CrouchWalk", "Rifle/Rifle Crouch Walk" },
            { "Air", "Unarmed/Falling Idle" }, { "Die", "Rifle/Death From The Front" }, { "Fire", "Rifle/Firing Rifle" },
            { "Reload", "Rifle/Rifle Reloading" }, { "Hit", "Rifle/Rifle Hit Reaction" },
        };
        static readonly Dictionary<string, string> Pistol = new Dictionary<string, string>
        {
            { "Idle", "Pistol/Pistol Idle Low Ready" }, { "Walk", "Pistol/Pistol Run" }, { "Run", "Rifle/Sprint Forward" },
            { "Back", "Rifle/Run Backward" }, { "StrafeLeft", "Pistol/Pistol Strafe Left" }, { "StrafeRight", "Pistol/Pistol Strafe Right" },
            { "SlowWalk", "Pistol/Pistol Walk" }, { "CrouchIdle", "Pistol/Pistol Kneeling Idle" }, { "CrouchWalk", "Rifle/Rifle Crouch Walk" },
            { "Air", "Unarmed/Falling Idle" }, { "Die", "Pistol/Dying Backwards" }, { "Fire", "Pistol/Shooting Gun" },
            { "Reload", "Pistol/Pistol Reloading" }, { "Hit", "Pistol/Pistol Hit Reaction" },
        };

        /// Ep2 moves (humanoid .anim clips, Ep2TppTools.Folder) laid over both sets by "3. Build Controllers With Ep2 Moves":
        /// standing, walking, jogging, strafing, back and crouch. Sprint, air, death and the upper-body actions stay Mixamo
        /// (Ep2 has none). The Ep2 back diagonals are the back run turned 45 degrees; the crouch back is the crouch walk reversed.
        static readonly Dictionary<string, string> Ep2 = new Dictionary<string, string>
        {
            { "Idle", "Ep2/Idle" }, { "Walk", "Ep2/Run" }, { "Back", "Ep2/RunBack" },
            { "StrafeLeft", "Ep2/LeftRun" }, { "StrafeRight", "Ep2/RightRun" },
            { "BackLeft", "Ep2/RunBackLeft" }, { "BackRight", "Ep2/RunBackRight" }, { "SlowWalk", "Ep2/Walk" },
            { "CrouchIdle", "Ep2/CrouchIdle" }, { "CrouchWalk", "Ep2/CrouchWalk" },
            { "CrouchLeft", "Ep2/CrouchWalkLeft" }, { "CrouchRight", "Ep2/CrouchWalkRight" },
        };
        /// Mixamo slots with no Ep2 clip that would mix badly with it (forward diagonals: the blend of Ep2 run and side run covers them).
        static readonly string[] Ep2Drops = { "FwdLeft", "FwdRight" };

        static Dictionary<string, string> WithEp2(Dictionary<string, string> set)
        {
            var map = new Dictionary<string, string>(set);
            foreach (var k in Ep2Drops) map.Remove(k);
            foreach (var kv in Ep2) map[kv.Key] = kv.Value;
            return map;
        }

        static string ClipName(string path) { var f = System.IO.Path.GetFileNameWithoutExtension(path); return f.Substring(f.IndexOf('@') + 1); }

        [MenuItem("Zombie Rush/Player/Mixamo/1. Import Mixamo Clips")]
        static void ImportMenu() => Debug.Log("Zombie Rush: " + Import());

        [MenuItem("Zombie Rush/Player/Mixamo/2. Build Mixamo Controllers")]
        static void BuildMenu() => Debug.Log("Zombie Rush: " + Build());

        [MenuItem("Zombie Rush/Player/Mixamo/3. Build Controllers With Ep2 Moves")]
        static void BuildEp2Menu() => Debug.Log("Zombie Rush: " + Build(true));

        internal static string Import()
        {
            var sb = new StringBuilder("Mixamo import:\n");
            var src = (ModelImporter)AssetImporter.GetAtPath(AvatarSource);
            Setup(src, null);
            src.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(AvatarSource).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman) return $"no humanoid avatar from {AvatarSource}";
            sb.AppendLine($"Avatar from {AvatarSource}: {avatar.humanDescription.human.Length} bones.");
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path == AvatarSource) continue;
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                Setup(imp, avatar);
                imp.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
                sb.AppendLine($"  {ClipName(path)}: {(clip != null ? $"{clip.length:0.00} s{(clip.isLooping ? ", loops" : "")}" : "NO CLIP")}");
            }
            return sb.ToString();
        }

        static void Setup(ModelImporter imp, Avatar avatar)
        {
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = avatar == null ? ModelImporterAvatarSetup.CreateFromThisModel : ModelImporterAvatarSetup.CopyFromOther;
            imp.sourceAvatar = avatar;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importAnimation = true;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            var clips = imp.defaultClipAnimations;
            string name = ClipName(imp.assetPath);
            bool loop = Loops.Contains(name);
            foreach (var c in clips)
            {
                c.name = name;
                c.loopTime = loop; c.loopPose = loop;
                // turning and height stay in the pose; forward travel is left as root motion, which the Animator
                // never applies (applyRootMotion off), so the body runs on the spot while the controller moves it
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clips.Take(1).ToArray();
        }

        static AnimationClip Load(string key) =>
            key.StartsWith("Ep2/") ? Ep2TppTools.Clip(key.Substring(4)) :
            AssetDatabase.LoadAllAssetsAtPath($"{Folder}/{key.Split('/')[0]}/Y Bot@{key.Split('/')[1]}.fbx")
                .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));

        internal static string Build(bool ep2 = false)
        {
            var sb = new StringBuilder(ep2 ? "Controllers with Ep2 moves:\n" : "Mixamo controllers:\n");
            if (ep2) sb.Append(Ep2TppTools.PrepareClips());
            var body = AssetDatabase.LoadAssetAtPath<GameObject>(BodyModel);
            var pc = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (pc != null && !Mathf.Approximately(pc.crouchSpeed, PlayerCrouchSpeed))
            {
                Undo.RecordObject(pc, "Player crouch speed");
                pc.crouchSpeed = PlayerCrouchSpeed;
                EditorUtility.SetDirty(pc);
                sb.AppendLine($"Player crouch speed set to {PlayerCrouchSpeed} m/s.");
            }
            float jog = pc != null ? pc.walkSpeed : 4f, sprint = pc != null ? pc.sprintSpeed : 6.5f, crouch = pc != null ? pc.crouchSpeed : 2.5f;
            float sf = pc != null ? pc.strafeSpeedFactor : 0.75f, bf = pc != null ? pc.backSpeedFactor : 0.75f;
            float diagF = jog * Mathf.Sqrt(0.5f + 0.5f * sf * sf), diagB = jog * Mathf.Sqrt(0.5f * bf * bf + 0.5f * sf * sf);
            var target = new Dictionary<string, float>
            {
                { "Walk", jog }, { "Run", sprint }, { "StrafeLeft", jog * sf }, { "StrafeRight", jog * sf }, { "Back", jog * bf },
                { "CrouchWalk", crouch }, { "FwdLeft", diagF }, { "FwdRight", diagF }, { "BackLeft", diagB }, { "BackRight", diagB },
                { "SlowWalk", SlowWalkSpeed }, { "CrouchLeft", crouch * sf }, { "CrouchRight", crouch * sf },
            };
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(SurvivorRigTools.UpperBodyMaskPath);
            RuntimeAnimatorController Make(string setName, Dictionary<string, string> map)
            {
                var slots = new Dictionary<string, AnimationClip>();
                foreach (var kv in map)
                {
                    var c = Load(kv.Value);
                    if (c == null) { sb.AppendLine($"  {setName} {kv.Key}: MISSING {kv.Value}"); continue; }
                    slots[kv.Key] = c;
                }
                var speed = new Dictionary<string, float>();
                foreach (var kv in target)
                {
                    if (!slots.TryGetValue(kv.Key, out var clip)) continue;
                    float ground = MeshyBodyTools.MeasureGroundSpeed(body, clip, 1.9f);
                    float rate = ground > 0.2f ? Mathf.Clamp(kv.Value / ground, MinRate, kv.Key.StartsWith("Crouch") ? CrouchMaxRate : MaxRate) : 1f;
                    speed[kv.Key] = rate;
                    sb.AppendLine($"  {setName} {kv.Key} = {clip.name}: feet {ground:0.00} m/s, player {kv.Value:0.00} m/s, plays x{rate:0.00}" +
                                  (ground > 0.2f && Mathf.Abs(kv.Value / ground - rate) > 0.01f ? "  (CLAMPED)" : ""));
                }
                if (slots.ContainsKey("SlowWalk")) speed["SlowWalkAt"] = SlowWalkSpeed / Mathf.Max(0.1f, jog);
                speed["CrouchWalkAt"] = Mathf.Clamp01(crouch / Mathf.Max(0.1f, jog));
                string path = $"{Folder}/Player{setName}.controller";
                var ac = SurvivorRigTools.BuildController(path, slots, mask, speed);
                AlignFeet(ac as UnityEditor.Animations.AnimatorController, body, setName, sb);
                if (slots.TryGetValue("Idle", out var idleClip))
                    AddTorsoLayer(ac as UnityEditor.Animations.AnimatorController, idleClip, setName, sb);
                foreach (var kv in slots) if (!target.ContainsKey(kv.Key)) sb.AppendLine($"  {setName} {kv.Key} = {kv.Value.name}");
                sb.AppendLine($"  -> {path}");
                return ac;
            }
            var rifle = Make("Rifle", ep2 ? WithEp2(Rifle) : Rifle);
            var pistol = Make("Pistol", ep2 ? WithEp2(Pistol) : Pistol);
            AssetDatabase.SaveAssets();

            var cfg = AssetDatabase.LoadAssetAtPath<PlayerClipSetConfig>(ConfigPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<PlayerClipSetConfig>(); AssetDatabase.CreateAsset(cfg, ConfigPath); }
            cfg.rifle = rifle; cfg.pistol = pistol; cfg.shotgun = null;
            EditorUtility.SetDirty(cfg);

            // the Mixamo arms are replaced by the guns' grips: the old Mixamo rifle-hold layer is not in these controllers
            var hold = AssetDatabase.LoadAssetAtPath<WeaponHoldConfig>("Assets/Data/WeaponHoldConfig.asset");
            if (hold != null && hold.mixamoLongGuns) { hold.mixamoLongGuns = false; EditorUtility.SetDirty(hold); sb.AppendLine("WeaponHoldConfig.mixamoLongGuns off."); }

            int n = 0;
            void Hook(CharacterBodyAnimator b)
            {
                b.clipSets = cfg;
                var a = b.GetComponent<Animator>();
                a.runtimeAnimatorController = rifle;
                a.applyRootMotion = false;
                EditorUtility.SetDirty(b); EditorUtility.SetDirty(a);
                n++;
            }
            var prefab = PrefabUtility.LoadPrefabContents(BodyPrefab);
            foreach (var b in prefab.GetComponentsInChildren<CharacterBodyAnimator>(true)) Hook(b);
            PrefabUtility.SaveAsPrefabAsset(prefab, BodyPrefab);
            PrefabUtility.UnloadPrefabContents(prefab);
            foreach (var b in Object.FindObjectsByType<CharacterBodyAnimator>(FindObjectsInactive.Include)) Hook(b);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            sb.AppendLine($"Hooked {n} body animators (prefab + scene) to the rifle set, swapping by gun.");
            return sb.ToString();
        }

        const string TorsoMaskPath = Folder + "/Survivor_Torso.mask";

        /// A layer right above the base one, masked to spine, chest and head, playing the set's standing idle. Its weight
        /// (CharacterBodyAnimator, PlayerClipSetConfig.torsoSteady) mixes the upright torso into walking and running so
        /// the Mixamo run's sway and lean calm down; the upper-body actions (fire, reload, hit) stay on top of it.
        static void AddTorsoLayer(UnityEditor.Animations.AnimatorController ac, AnimationClip idle, string setName, StringBuilder sb)
        {
            if (ac == null || idle == null) return;
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(TorsoMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                    mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
                AssetDatabase.CreateAsset(mask, TorsoMaskPath);
            }
            var cfg = AssetDatabase.LoadAssetAtPath<PlayerClipSetConfig>(ConfigPath);
            string name = cfg != null ? cfg.torsoLayer : "TorsoSteady";
            var layers = ac.layers.Where(l => l.name != name).ToList();
            var sm = new UnityEditor.Animations.AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, ac);
            var st = sm.AddState("Stand");
            st.motion = idle;
            st.writeDefaultValues = true;
            var layer = new UnityEditor.Animations.AnimatorControllerLayer
            {
                name = name, stateMachine = sm, avatarMask = mask, defaultWeight = 0f,
                blendingMode = UnityEditor.Animations.AnimatorLayerBlendingMode.Override,
            };
            layers.Insert(Mathf.Min(1, layers.Count), layer);
            ac.layers = layers.ToArray();
            EditorUtility.SetDirty(ac);
            sb.AppendLine($"  {setName} layer {name}: {idle.name} on spine, chest and head (weight from PlayerClipSetConfig.torsoSteady)");
        }

        /// Samples per cycle when finding a clip's footstep timing.
        const int FootSamples = 60;

        /// The Mixamo cycles start on different feet, and a blend tree plays its clips in step (same normalized time):
        /// mixing a left step with a right step folds the legs (a squat, knees knocking). Each moving clip gets the
        /// cycle offset that puts its left foot down (right foot at its highest) at the start of the cycle, so
        /// neighbouring clips always step together. Measured on the player body.
        static void AlignFeet(UnityEditor.Animations.AnimatorController ac, GameObject bodyModel, string setName, StringBuilder sb)
        {
            if (ac == null || bodyModel == null) return;
            var go = (GameObject)Object.Instantiate(bodyModel);
            go.hideFlags = HideFlags.HideAndDontSave;
            var an = go.GetComponent<Animator>();
            var lf = an != null ? an.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            var rf = an != null ? an.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            var phase = new Dictionary<AnimationClip, float>();
            AnimationMode.StartAnimationMode();
            try
            {
                if (lf == null || rf == null) return;
                foreach (var st in ac.layers[0].stateMachine.states)
                {
                    if (!(st.state.motion is UnityEditor.Animations.BlendTree bt)) continue;
                    var kids = bt.children;
                    for (int i = 0; i < kids.Length; i++)
                    {
                        if (!(kids[i].motion is AnimationClip clip) || !clip.isLooping || kids[i].position.sqrMagnitude < 1e-4f) continue;
                        if (!phase.TryGetValue(clip, out float p))
                        {
                            float best = float.MinValue;
                            p = 0f;
                            for (int k = 0; k < FootSamples; k++)
                            {
                                float u = k / (float)FootSamples;
                                AnimationMode.BeginSampling();
                                AnimationMode.SampleAnimationClip(go, clip, u * clip.length);
                                AnimationMode.EndSampling();
                                float lift = go.transform.InverseTransformPoint(rf.position).y - go.transform.InverseTransformPoint(lf.position).y;
                                if (lift > best) { best = lift; p = u; }
                            }
                            phase[clip] = p;
                        }
                        kids[i].cycleOffset = p;
                        sb.AppendLine($"  {setName} {st.state.name} {clip.name}: left foot down at {p:0.00} of the cycle");
                    }
                    bt.children = kids;
                    EditorUtility.SetDirty(bt);
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(go);
            }
            EditorUtility.SetDirty(ac);
        }
    }
}
