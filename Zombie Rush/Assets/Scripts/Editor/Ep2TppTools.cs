using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ZombieRush.EditorTools
{
    /// The Ep2 third-person moves (humanoid .anim clips in Assets/Models/2026-12-01_Ep2TPP: idle, walk, run and crouch
    /// in 8 directions). Blender cannot read humanoid clips, so "ep2bake" plays each one on the player body
    /// (HavenSurvivor) and writes every bone's pose per frame to Blender/Ep2Bake/<clip>.json for
    /// Blender/ep2_preview.py to key onto the same rig.
    /// Marker: Temp/ZR_RunMapCleanup with "ep2bake" (report in Temp/ZR_MapCleanup.log).
    static class Ep2TppTools
    {
        public const string Folder = "Assets/Models/2026-12-01_Ep2TPP";
        const string BodyModel = "Assets/Models/2026-11-25_HavenSurvivor_Final/HavenSurvivor.fbx";
        const string BakeFolder = "Blender/Ep2Bake";
        const float BakeFps = 30f;

        [MenuItem("Zombie Rush/Player/Ep2/Bake Clips For Blender")]
        static void BakeMenu() => Debug.Log("Zombie Rush: " + Bake());

        public static AnimationClip Clip(string name) => Clips().FirstOrDefault(c => c.name == name);

        /// Clip settings to match the Mixamo set: every move loops; turning and height stay in the pose (the Blender
        /// preview shows them that way), forward travel is left as root motion, which the Animator never applies.
        internal static string PrepareClips()
        {
            var sb = new StringBuilder();
            foreach (var clip in Clips())
            {
                var s = AnimationUtility.GetAnimationClipSettings(clip);
                s.loopTime = true;
                s.loopBlendOrientation = true; s.keepOriginalOrientation = true;
                s.loopBlendPositionY = true; s.keepOriginalPositionY = true;
                s.loopBlendPositionXZ = false; s.keepOriginalPositionXZ = true;
                AnimationUtility.SetAnimationClipSettings(clip, s);
                EditorUtility.SetDirty(clip);
            }
            AssetDatabase.SaveAssets();
            sb.AppendLine($"  Ep2 clips set to loop, turn and height kept in the pose ({Clips().Count()} clips).");
            return sb.ToString();
        }

        /// Imports a body FBX as Humanoid with its own avatar (for "ep2bake <path>" on a new body).
        internal static string SetUpHumanoid(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return "no model at " + path;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) return $"{path}: humanoid avatar FAILED";
            var map = string.Join(", ", avatar.humanDescription.human.Take(12).Select(h => $"{h.humanName}={h.boneName}"));
            return $"{path}: humanoid avatar OK, {avatar.humanDescription.human.Length} bones mapped ({map}, ...)";
        }

        public static IEnumerable<AnimationClip> Clips() =>
            AssetDatabase.FindAssets("t:AnimationClip", new[] { Folder })
                .Select(g => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null).OrderBy(c => c.name);

        static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        internal static string Bake() => Bake(BodyModel, BakeFolder);

        /// "ep2bake" bakes onto HavenSurvivor into Blender/Ep2Bake; "ep2bake <body.fbx> <out folder>" onto another body.
        internal static string Bake(string bodyPath, string outFolder)
        {
            var sb = new StringBuilder("Ep2 bake:\n");
            if (bodyPath != BodyModel) sb.AppendLine(SetUpHumanoid(bodyPath));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(bodyPath);
            if (model == null) return "no body model at " + bodyPath;
            string BakeFolder = outFolder;
            Directory.CreateDirectory(BakeFolder);
            var go = (GameObject)Object.Instantiate(model);
            go.hideFlags = HideFlags.HideAndDontSave;
            var root = go.transform;
            var animator = go.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Object.DestroyImmediate(go);
                return "body has no humanoid avatar";
            }
            var bones = go.GetComponentsInChildren<Transform>(true)
                .Where(t => t != root && t.GetComponent<Renderer>() == null).ToArray();
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);

            string Pose()
            {
                var p = new StringBuilder("[");
                for (int i = 0; i < bones.Length; i++)
                {
                    var pos = root.InverseTransformPoint(bones[i].position);
                    var rot = Quaternion.Inverse(root.rotation) * bones[i].rotation;
                    if (i > 0) p.Append(',');
                    p.Append('[').Append(F(pos.x)).Append(',').Append(F(pos.y)).Append(',').Append(F(pos.z)).Append(',')
                     .Append(F(rot.x)).Append(',').Append(F(rot.y)).Append(',').Append(F(rot.z)).Append(',').Append(F(rot.w)).Append(']');
                }
                return p.Append(']').ToString();
            }

            string names = "[" + string.Join(",", bones.Select(b => "\"" + b.name + "\"")) + "]";
            string rest = Pose();
            AnimationMode.StartAnimationMode();
            try
            {
                foreach (var clip in Clips())
                {
                    int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * BakeFps)) + 1;
                    var json = new StringBuilder();
                    json.Append("{\"clip\":\"").Append(clip.name).Append("\",\"fps\":").Append(F(BakeFps))
                        .Append(",\"length\":").Append(F(clip.length)).Append(",\"loop\":").Append(clip.isLooping ? "true" : "false")
                        .Append(",\"hips\":\"").Append(hips != null ? hips.name : "").Append("\",\"bones\":").Append(names)
                        .Append(",\"rest\":").Append(rest).Append(",\"frames\":[");
                    Vector3 hipStart = Vector3.zero, hipEnd = Vector3.zero;
                    for (int f = 0; f < frames; f++)
                    {
                        float t = Mathf.Min(clip.length, f / BakeFps);
                        root.position = Vector3.zero; root.rotation = Quaternion.identity;
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(go, clip, t);
                        AnimationMode.EndSampling();
                        if (f > 0) json.Append(',');
                        json.Append(Pose());
                        if (hips != null)
                        {
                            var h = root.InverseTransformPoint(hips.position);
                            if (f == 0) hipStart = h;
                            hipEnd = h;
                        }
                    }
                    json.Append("]}");
                    File.WriteAllText($"{BakeFolder}/{clip.name}.json", json.ToString());
                    var travel = hipEnd - hipStart;
                    sb.AppendLine($"  {clip.name}: {clip.length:0.00} s, {frames} frames, {(clip.isLooping ? "loops" : "one-shot")}, " +
                                  $"hips travel ({travel.x:0.00}, {travel.y:0.00}, {travel.z:0.00}) m");
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(go);
            }
            sb.AppendLine($"{bones.Length} bones per frame -> {BakeFolder}/");
            return sb.ToString();
        }
    }
}
