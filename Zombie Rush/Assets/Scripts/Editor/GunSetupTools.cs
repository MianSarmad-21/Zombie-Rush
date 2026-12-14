using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieRush.Data;
using ZombieRush.Weapons;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > Weapons > Install Blender Guns (marker: Temp/ZR_RunMapCleanup with "guns")
    ///
    /// Sets up the three guns made by Blender/gun_build.py (Assets/Models/2026-11-09_Guns/<Name>/):
    ///   - import: generic animation, Idle loops; URP material from the gun's textures, plain ones for
    ///     the magazine body and the shotgun shells;
    ///   - an Animator controller (Idle, Fire, Reload, Draw) and a prefab (Assets/Prefabs/Guns/) with GunRig;
    ///   - puts each gun on the matching weapon in the open scene (first person, under the camera; the
    ///     body's copy is made from it at runtime), with the muzzle flash on its Muzzle bone;
    ///   - a gun whose first-person file brings its own gun takes its numbers from FP_<Gun>_Own/own.json (the
    ///     shotgun: the Remington pump); otherwise the shotgun is a double barrel: 2 shells, 2.4 s reload.
    static class GunSetupTools
    {
        const string ModelRoot = "Assets/Models/2026-11-09_Guns";
        const string PrefabDir = "Assets/Prefabs/Guns";
        /// First person: where the right hand's grip sits in front of the camera (right, up, forward in
        /// metres) and a small turn (degrees: yaw towards the middle, roll) so it reads well on screen.
        /// Close enough that the left arm reaches the fore-end of the long guns.
        static readonly Dictionary<string, (Vector3 grip, Vector3 turn)> FirstPerson = new Dictionary<string, (Vector3, Vector3)>
        {
            { "Pistol", (new Vector3(0.15f, -0.21f, 0.52f), new Vector3(2f, -8f, -8f)) },
            { "Rifle", (new Vector3(0.09f, -0.17f, 0.04f), new Vector3(1f, -2f, -3f)) },
            { "Shotgun", (new Vector3(0.09f, -0.18f, 0.03f), new Vector3(1f, -2f, -3f)) },
        };
        static readonly (string name, string weaponKey, GunStyle style)[] Guns =
        {
            ("Pistol", "pistol", GunStyle.Pistol), ("Shotgun", "shotgun", GunStyle.Shotgun), ("Rifle", "rifle", GunStyle.Rifle),
        };

        [MenuItem("Zombie Rush/Weapons/Install Blender Guns", priority = 3)]
        static void Menu() => Debug.Log("Zombie Rush: " + Run());

        /// Every transform of a gun prefab: local position/rotation/scale and position relative to the root.
        public static string Dump(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{name}/{name}.fbx");
            if (go == null) return "no fbx";
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
            var sb = new StringBuilder();
            try
            {
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    var r = t.GetComponent<Renderer>();
                    sb.AppendLine($"  {t.name} (parent {(t.parent ? t.parent.name : "-")}): local {t.localPosition.ToString("F3")} rot {t.localEulerAngles.ToString("F0")} scale {t.localScale.ToString("F3")} | root-space {inst.transform.InverseTransformPoint(t.position).ToString("F3")}" +
                              (r != null ? $" bounds c{inst.transform.InverseTransformPoint(r.bounds.center).ToString("F3")} s{r.bounds.size.ToString("F3")}" : ""));
                }
            }
            finally { Object.DestroyImmediate(inst); }
            return sb.ToString();
        }

        public static string Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine(SharpTextures());
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var (name, _, style) in Guns)
            {
                var p = BuildPrefab(name, style, sb);
                if (p != null) prefabs[name] = p;
            }
            AssetDatabase.SaveAssets();
            sb.AppendLine(Install(prefabs));
            return sb.ToString();
        }

        /// Guns are seen up close and at a slant (first person): trilinear filtering with 8x anisotropy (the default
        /// 1x blurred them along the barrel), and on Android the colour maps at 2048 in the finer ASTC 4x4.
        static string SharpTextures()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModelRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("_orig") || !(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool albedo = path.Contains("_Albedo");
                var a = ti.GetPlatformTextureSettings("Android");
                var wantFmt = albedo ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                int wantSize = albedo ? 2048 : 1024;
                if (ti.anisoLevel == 8 && ti.filterMode == FilterMode.Trilinear && a.overridden && a.format == wantFmt && a.maxTextureSize == wantSize) continue;
                ti.anisoLevel = 8; ti.filterMode = FilterMode.Trilinear;
                a.overridden = true; a.format = wantFmt; a.maxTextureSize = wantSize; a.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(a);
                ti.SaveAndReimport();
                n++;
            }
            return $"Gun textures: {n} set to trilinear, aniso 8 (Android colour maps ASTC 4x4 at 2048).";
        }

        // ------------------------------------------------------------ import + prefab

        static Material Lit(string path, Color color, float metal, float smooth, Texture2D albedo = null, Texture2D normal = null, Texture2D ms = null)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", albedo);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
            // ambient occlusion baked in Blender (Blender/gun_texture_enhance.py), next to the albedo when present
            var aoPath = albedo != null ? AssetDatabase.GetAssetPath(albedo).Replace("_Albedo.png", "_Occlusion.png") : null;
            var ao = aoPath != null && aoPath.EndsWith("_Occlusion.png") ? Tex(aoPath, false, false) : null;
            if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP"); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Tex(string path, bool normal, bool srgb)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != want || imp.sRGBTexture != srgb || imp.maxTextureSize != 2048)
            {
                imp.textureType = want; imp.sRGBTexture = srgb; imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static GameObject BuildPrefab(string name, GunStyle style, StringBuilder sb)
        {
            string dir = $"{ModelRoot}/{name}";
            string fbx = $"{dir}/{name}.fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) { sb.AppendLine($"{name}: SKIPPED, {fbx} not found (run Blender/gun_build.py {name})."); return null; }
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importNormals = ModelImporterNormals.Import;
            var takes = imp.defaultClipAnimations;
            foreach (var c in takes)
            {
                bool loop = c.name.EndsWith("Idle");
                c.loopTime = loop; c.loopPose = loop;
            }
            imp.clipAnimations = takes;
            imp.SaveAndReimport();

            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n || c.name.EndsWith("|" + n));

            // controller: one state per clip; GunRig picks the state and the time
            string ctrlPath = $"{dir}/{name}.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in new[] { "Idle", "Fire", "Reload", "Draw" })
            {
                var s = sm.AddState(st);
                s.motion = Clip(st);
                if (s.motion == null) sb.AppendLine($"  {name}: MISSING clip {st}");
                if (st == "Idle") sm.defaultState = s;
            }

            // materials
            string matDir = $"{dir}/Materials";
            Directory.CreateDirectory(matDir);
            var body = Lit($"{matDir}/{name}.mat", Color.white, 1f, 0.5f,
                Tex($"{dir}/{name}_Albedo.png", false, true), Tex($"{dir}/{name}_Normal.png", true, false), Tex($"{dir}/{name}_MetalSmooth.png", false, false));
            var dark = Lit($"{matDir}/Gun_DarkMetal.mat", new Color(0.07f, 0.07f, 0.075f), 0.8f, 0.45f);
            var hull = Lit($"{matDir}/Gun_ShellHull.mat", new Color(0.55f, 0.07f, 0.05f), 0f, 0.35f);
            var brass = Lit($"{matDir}/Gun_ShellBrass.mat", new Color(0.8f, 0.6f, 0.25f), 0.9f, 0.6f);
            // parts cut from the first-person file's own gun (Blender/pistol_pack_tp.py: <Part>_PackFrame / _PackSlide)
            // wear that gun's materials, so both views look the same and a gun skin swaps them together
            var ownSpec = OwnSpec(name);
            Material OwnPart(string mat)
            {
                var d = ownSpec?.materials?.FirstOrDefault(m => m.name == mat);
                return d != null ? OwnMaterial(name, d) : body;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                go.name = name;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                // the file's default pose is a clip frame: measure on the rest pose (Idle's first frame)
                var idleClip = Clip("Idle");
                if (idleClip != null) idleClip.SampleAnimation(go, 0f);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var n = r.gameObject.name;
                    int slots = r.sharedMaterials.Length;
                    Material[] mats = n.StartsWith("MagBody") ? new[] { dark }
                        : n.EndsWith("_PackFrame") ? new[] { OwnPart("FP2_GunFrame") }
                        : n.EndsWith("_PackSlide") ? new[] { OwnPart("FP2_GunSlide") }
                        : n.StartsWith("Shell") ? (slots >= 2 ? new[] { hull, brass } : new[] { hull })
                        : Enumerable.Repeat(body, Mathf.Max(1, slots)).ToArray();
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                sb.AppendLine("  " + AttachRedDot(go, dir));
                var anim = go.GetComponent<Animator>();
                if (anim == null) anim = go.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                Transform Find(string n) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
                var rig = go.GetComponent<GunRig>();
                if (rig == null) rig = go.AddComponent<GunRig>();
                rig.style = style;
                rig.controller = ctrl;
                rig.idleClip = Clip("Idle"); rig.fireClip = Clip("Fire"); rig.reloadClip = Clip("Reload"); rig.drawClip = Clip("Draw");
                rig.handR = Find("HandR"); rig.handL = Find("HandL"); rig.muzzle = Find("Muzzle");
                sb.AppendLine("  " + SightAxis(go, rig, Find("Gun")));
                rig.idleLength = Clip("Idle") != null ? Clip("Idle").length : 2.4f;
                rig.fireLength = Clip("Fire") != null ? Clip("Fire").length : 0.2f;
                rig.drawLength = Clip("Draw") != null ? Clip("Draw").length : 0.45f;
                // the gun's frame from its Gun bone (bone axes are Blender's: -Y muzzle, +Z top)
                var gunBone = Find("Gun");
                Vector3 fwd = go.transform.InverseTransformDirection(gunBone.TransformDirection(Vector3.down)).normalized;
                Vector3 top = go.transform.InverseTransformDirection(gunBone.TransformDirection(Vector3.forward)).normalized;
                rig.frame = Quaternion.LookRotation(fwd, top);
                if (rig.handR != null) rig.restRight = Quaternion.Inverse(go.transform.rotation) * rig.handR.rotation;
                if (rig.handL != null) rig.restLeft = Quaternion.Inverse(go.transform.rotation) * rig.handL.rotation;
                // the body has no finger bones: an open hand lying along the gun would cover it, so the
                // fingers point down the grip and the hand sits below the slide / receiver
                rig.rightFingers = style == GunStyle.Pistol ? new Vector3(0f, -0.75f, 0.65f) : new Vector3(0f, -0.55f, 0.85f);
                if (style == GunStyle.Pistol)
                {
                    rig.leftFingers = new Vector3(0.4f, -0.3f, 0.8f);
                    rig.leftPalm = new Vector3(1f, 0f, 0f);
                }
                sb.AppendLine("  " + BodyClips(name, rig));
                sb.AppendLine("  " + SeatedGrip(name, rig));
                sb.AppendLine("  " + FirstPersonClips(name, rig));
                // orientation check: muzzle ahead (+Z), grip at the origin
                Vector3 m = rig.muzzle != null ? Quaternion.Inverse(rig.frame) * go.transform.InverseTransformPoint(rig.muzzle.position) : Vector3.zero;
                string facing = m.z > Mathf.Abs(m.x) * 3f && m.z > Mathf.Abs(m.y) * 2f ? "muzzle forward" : $"CHECK FACING (muzzle at {m})";
                Directory.CreateDirectory(PrefabDir);
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
                sb.AppendLine($"{name}: {clips.Length} clips ({string.Join(", ", clips.Select(c => $"{c.name.Split('|').Last()} {c.length:0.00}s"))}), " +
                              $"{go.GetComponentsInChildren<Renderer>(true).Length} parts, {facing}, muzzle {m.z:0.00} m ahead of the grip.");
                return prefab;
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------ red dot sight

        /// RedDot.json (Blender/meshy_sight_build.py or reddot_build.py): the sight line, and the sight's materials: a textured
        /// body (albedo/normal/metalSmooth next to the json) or plain colours, a dark sleeve, see-through glass, the dot.
        [System.Serializable] class RedDotSpec
        {
            public float sightHeight, sightPitch, sightForward, sightBack, dotBack, glassAlpha = 0.22f, glassSmooth = 0.6f, dotGlow = 6f;
            public float[] body, edge, sleeve, glass, dot;
            public string albedo, normal, metalSmooth;
            public string bodyMaterial = "RD_Body", edgeMaterial = "RD_Edge", sleeveMaterial = "MS_Sleeve", glassMaterial = "RD_Glass", dotMaterial = "RD_Dot";
        }

        static RedDotSpec RedDotOf(string dir)
        {
            string json = $"{dir}/RedDot.json";
            return File.Exists(json) ? JsonUtility.FromJson<RedDotSpec>(File.ReadAllText(json)) : null;
        }

        /// The optic's rear and front glass centres in the Gun bone's space, read off the sight mesh's glass discs (the two
        /// clusters along the glass vertices' longest spread); the front one is the nearer to the muzzle.
        static string SightAxis(GameObject go, GunRig rig, Transform gunBone)
        {
            rig.hasSight = false;
            var sight = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "RedDot");
            var mf = sight != null ? sight.GetComponentInChildren<MeshFilter>(true) : null;
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || gunBone == null) return $"{go.name}: no sight axis.";
            var mesh = mf.sharedMesh;
            int glass = System.Array.FindIndex(mr.sharedMaterials, m => m != null && m.name.Contains("Glass"));
            if (glass < 0 || glass >= mesh.subMeshCount) return $"{go.name}: sight has no glass.";
            Matrix4x4 toBone = gunBone.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var pts = mesh.GetTriangles(glass).Distinct().Select(i => toBone.MultiplyPoint3x4(verts[i])).ToList();
            Vector3 c = pts.Aggregate(Vector3.zero, (a, p) => a + p) / pts.Count;
            // longest spread: the farthest point pair from the centre picks the axis well enough for two discs
            Vector3 far = pts.OrderByDescending(p => (p - c).sqrMagnitude).First();
            Vector3 axis = Vector3.zero;
            foreach (var p in pts) { var d = p - c; axis += Vector3.Dot(d, far - c) >= 0 ? d : -d; }
            axis.Normalize();
            var a0 = pts.Where(p => Vector3.Dot(p - c, axis) < 0).ToList(); var a1 = pts.Where(p => Vector3.Dot(p - c, axis) >= 0).ToList();
            if (a0.Count == 0 || a1.Count == 0) return $"{go.name}: sight glass not two discs.";
            Vector3 p0 = a0.Aggregate(Vector3.zero, (a, p) => a + p) / a0.Count, p1 = a1.Aggregate(Vector3.zero, (a, p) => a + p) / a1.Count;
            Vector3 mz = rig.muzzle != null ? gunBone.InverseTransformPoint(rig.muzzle.position) : p0;
            bool p0Front = (p0 - mz).sqrMagnitude < (p1 - mz).sqrMagnitude;
            rig.sightFront = p0Front ? p0 : p1; rig.sightRear = p0Front ? p1 : p0; rig.hasSight = true;
            return $"{go.name}: sight axis rear {rig.sightRear.ToString("F4")} front {rig.sightFront.ToString("F4")} ({(rig.sightFront - rig.sightRear).magnitude * 1000f:0} mm).";
        }

        static Color Rgb(float[] c, float a = 1f) => c != null && c.Length >= 3 ? new Color(c[0], c[1], c[2], a) : new Color(0.04f, 0.04f, 0.04f, a);

        /// <Gun>/RedDot.fbx (Blender/reddot_build.py): the sight, modelled in the gun mesh's own space, goes on the Gun bone
        /// (where the gun mesh hangs) with its materials: dark body, worn edges, see-through coated glass, glowing dot.
        static string AttachRedDot(GameObject go, string dir)
        {
            string fbx = $"{dir}/RedDot.fbx";
            var spec = RedDotOf(dir);
            if (!File.Exists(fbx) || spec == null) return $"{go.name}: no red dot.";
            string matDir = $"{dir}/Materials";
            Texture2D T(string f, bool normal, bool srgb) => string.IsNullOrEmpty(f) ? null : Tex($"{dir}/{f}", normal, srgb);
            var body = !string.IsNullOrEmpty(spec.albedo)
                ? Lit($"{matDir}/{spec.bodyMaterial}.mat", Color.white, 0f, 0.5f, T(spec.albedo, false, true), T(spec.normal, true, false), T(spec.metalSmooth, false, false))
                : Lit($"{matDir}/{spec.bodyMaterial}.mat", Rgb(spec.body), 0.55f, 0.45f);
            var edge = Lit($"{matDir}/{spec.edgeMaterial}.mat", Rgb(spec.edge), 0.8f, 0.6f);
            var sleeve = Lit($"{matDir}/{spec.sleeveMaterial}.mat", Rgb(spec.sleeve), 0f, 0.05f);   // matte: no sky glare inside the tube
            var glass = Lit($"{matDir}/{spec.glassMaterial}.mat", Rgb(spec.glass, spec.glassAlpha), 0f, spec.glassSmooth);
            glass.SetFloat("_Surface", 1f); glass.SetFloat("_Blend", 0f); glass.SetOverrideTag("RenderType", "Transparent");
            // see-through glass keeps its reflections only as strong as its alpha: with URP's "preserve specular" on, the
            // sky's reflection stayed full strength and the glass read as a solid pink disc
            glass.SetFloat("_BlendModePreserveSpecular", 0f); glass.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f); glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glass.renderQueue = (int)RenderQueue.Transparent;
            var dot = Lit($"{matDir}/{spec.dotMaterial}.mat", Rgb(spec.dot), 0f, 0.3f);
            dot.EnableKeyword("_EMISSION"); dot.SetColor("_EmissionColor", Rgb(spec.dot) * spec.dotGlow);
            dot.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            foreach (var m in new[] { glass, dot }) EditorUtility.SetDirty(m);
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp != null)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.importAnimation = false;
                foreach (var (n, m) in new[] { (spec.bodyMaterial, body), (spec.edgeMaterial, edge), (spec.sleeveMaterial, sleeve), (spec.glassMaterial, glass), (spec.dotMaterial, dot) })
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), m);
                imp.SaveAndReimport();
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var gunBone = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Gun");
            if (model == null || gunBone == null) return $"{go.name}: red dot NOT attached (model {model != null}, Gun bone {gunBone != null}).";
            var sight = Object.Instantiate(model, gunBone, false);
            sight.name = "RedDot";
            // the FBX root carries the axis turn; the gun mesh under the Gun bone has none: the same space with none
            sight.transform.localPosition = Vector3.zero; sight.transform.localRotation = Quaternion.identity; sight.transform.localScale = Vector3.one;
            foreach (var r in sight.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            return $"{go.name}: red dot on the Gun bone, sight line {spec.sightHeight:0.000} m over the muzzle, materials {string.Join("/", sight.GetComponentInChildren<Renderer>().sharedMaterials.Select(m => m != null ? m.name : "-"))}.";
        }

        // ------------------------------------------------------------ body clips

        static readonly string[] DeltaBoneNames = { "Chest", "UpperChest", "Neck", "Head" };

        /// Survivor_<Gun>.fbx (Blender/grip_<gun>.py): the body's arms, hands and fingers made with the
        /// gun in hand. Imported as Generic; its <Gun>_Idle/Fire/Reload/Draw takes go on the GunRig with
        /// the bones they move (BodyGunPose plays them on the player).
        static string BodyClips(string name, GunRig rig)
        {
            string fbx = $"{ModelRoot}/{name}/Survivor_{name}.fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            rig.bodyProxy = null;
            rig.bodyClips = new AnimationClip[4];
            rig.bodyRest = null;
            rig.copyBones = rig.deltaBones = new string[0];
            if (imp == null) return $"{name}: no body clips (arm IK holds it).";
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.importBlendShapes = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationCompression = ModelImporterAnimationCompression.Off;
            var takes = imp.defaultClipAnimations.Where(c => c.name.Split('|').Last().StartsWith(name + "_")).ToArray();
            foreach (var c in takes)
            {
                bool loop = c.name.EndsWith("_Idle");
                c.loopTime = loop; c.loopPose = false;
                c.name = c.name.Split('|').Last();
            }
            imp.clipAnimations = takes;
            imp.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            AnimationClip Take(string n) => clips.FirstOrDefault(c => c.name == $"{name}_{n}");
            rig.bodyProxy = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            rig.bodyClips = new[] { Take("Idle"), Take("Fire"), Take("Reload"), Take("Draw") };
            rig.bodyRest = Take("Rest");
            // the bones the clips move: arms, hands, fingers copied; chest, neck, head as a change from rest
            var moved = new HashSet<string>();
            foreach (var c in rig.bodyClips.Where(c => c != null))
                foreach (var b in AnimationUtility.GetCurveBindings(c))
                    if (b.propertyName.StartsWith("m_LocalRotation"))
                        moved.Add(b.path.Split('/').Last());
            rig.copyBones = moved.Where(n => n.Contains("Shoulder") || n.Contains("Arm") || n.Contains("Hand")).OrderBy(n => n).ToArray();
            rig.deltaBones = moved.Where(n => DeltaBoneNames.Contains(n)).ToArray();
            int missing = rig.bodyClips.Count(c => c == null);
            return $"{name}: body clips {string.Join(", ", rig.bodyClips.Where(c => c != null).Select(c => $"{c.name} {c.length:0.00}s"))}" +
                   (missing > 0 ? $", {missing} MISSING" : "") + $"; {rig.copyBones.Length} bones copied, {rig.deltaBones.Length} turned" +
                   (rig.deltaBones.Length > 0 && rig.bodyRest == null ? " (no _Rest take: rest taken from the file's default pose)" : "") + ".";
        }

        /// Survivor_<Gun>_Seated.fbx (Blender/grip_<gun>_seated.py): the one-hand grip the match intro's rider holds the
        /// gun with. Imported as Generic like the body clips; its one take goes on the GunRig (BodyGunPose, HandsFromBody).
        public static string SeatedGrip(string name, GunRig rig)
        {
            string fbx = $"{ModelRoot}/{name}/Survivor_{name}_Seated.fbx";
            rig.seatedProxy = null;
            rig.seatedClip = null;
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) return $"{name}: no seated grip (the intro uses the Idle grip).";
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.importBlendShapes = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationCompression = ModelImporterAnimationCompression.Off;
            var takes = imp.defaultClipAnimations.Take(1).ToArray();
            foreach (var c in takes) { c.name = $"{name}_Seated"; c.loopTime = false; c.loopPose = false; }
            imp.clipAnimations = takes;
            imp.SaveAndReimport();
            rig.seatedProxy = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            rig.seatedClip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == $"{name}_Seated");
            return rig.seatedClip != null ? $"{name}: seated grip {rig.seatedClip.name}." : $"{name}: seated grip file has no take.";
        }

        const string FirstPersonRoot = "Assets/Models/2026-11-10_FPArms";

        /// FP_<Gun>.fbx (Blender/fp_viewmodel.py): first-person arms and the gun's skeleton, posed against
        /// the camera (the file's origin is the eye). Imported as Generic; its FP<Gun>_* takes go on the GunRig.
        static string FirstPersonClips(string name, GunRig rig)
        {
            string fbx = $"{FirstPersonRoot}/FP_{name}.fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            rig.fpArms = null;
            rig.fpClips = new AnimationClip[4];
            if (imp == null) return $"{name}: no first-person arms (the body's arms show).";
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.importBlendShapes = false;
            // a file that brings its own gun and textures (Blender/fp_pistol2_build.py) keeps its materials, made here
            // from FP_<Gun>_Own/own.json; otherwise the body's material is used at runtime
            var own = OwnSpec(name);
            imp.materialImportMode = own != null ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
            if (own != null)
                foreach (var m in own.materials)
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), OwnMaterial(name, m));
            imp.animationCompression = ModelImporterAnimationCompression.Off;
            var takes = imp.defaultClipAnimations.Where(c => c.name.Split('|').Last().StartsWith($"FP{name}_")).ToArray();
            foreach (var c in takes)
            {
                c.loopTime = c.name.EndsWith("_Idle"); c.loopPose = false;
                c.name = c.name.Split('|').Last();
            }
            imp.clipAnimations = takes;
            imp.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            AnimationClip Take(string n) => clips.FirstOrDefault(c => c.name == $"FP{name}_{n}");
            rig.fpArms = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            rig.fpClips = new[] { Take("Idle"), Take("Fire"), Take("Reload"), Take("Draw") };
            var bones = rig.fpArms.GetComponentsInChildren<Transform>(true);
            // hand-pack arms (Blender/fp_ak74m_build.py, or the old fp_pack_rifle.py) carry the pack skeleton (j_gun) and
            // their own textures; the AK-74M pack's arms are the pistol's (camera bone cam_controller, the pistol's UVs)
            rig.fpOwnMaterials = bones.Any(t => t.name == "j_gun");
            bool pistolArms = bones.Any(t => t.name == "cam_controller");
            rig.fpMaterials = own != null ? null : rig.fpOwnMaterials ? PackMaterials(pistolArms) : FirstPersonMaterials();
            rig.fpOwnGun = rig.fpKeepMaterials = own != null;
            // the arms' shot (a pump's rack) and draw run their own length, not the hidden camera gun's
            if (own != null && own.fireLength > 0f) rig.fireLength = own.fireLength;
            if (own != null && own.drawLength > 0f) rig.drawLength = own.drawLength;
            rig.fpFovHorizontal = own != null && own.fovHorizontal > 0f;
            rig.fpFov = own == null ? 0f : rig.fpFovHorizontal ? own.fovHorizontal : own.fov;
            rig.fpParts = bones.Where(t => t != rig.fpArms.transform && t.name.StartsWith("FP_") && t.name != "FP_Rig" && t.name != "FP_Arms")
                               .Select(t => t.name.Substring(3)).Distinct().ToArray();
            int missing = rig.fpClips.Count(c => c == null);
            bool gunBone = bones.Any(t => t.name == "Gun");
            return $"{name}: first-person arms {string.Join(", ", rig.fpClips.Where(c => c != null).Select(c => $"{c.name} {c.length:0.00}s"))}" +
                   (missing > 0 ? $", {missing} MISSING" : "") + (gunBone ? "" : ", NO GUN BONE") +
                   (rig.fpOwnMaterials ? ", pack arms" : "") + (rig.fpParts.Length > 0 ? $", parts {string.Join("/", rig.fpParts)}" : "") + ".";
        }

        [System.Serializable] class OwnMat { public string name, albedo, normal, metalSmooth; public float smoothness = 0.5f, tiling = 1f; public bool smoothFromAlbedo, twoSided; }
        /// The weapon's numbers that follow from the file's takes (a pump's magazine is the shells its reload loads).
        [System.Serializable] class OwnWeapon { public string name; public int magazineSize, maxReserveAmmo; public float fireRate, reloadTime; }
        /// fireLength / drawLength (seconds, 0 = the camera gun's own clips): how long the arms' shot and draw play.
        [System.Serializable] class Own { public float fov, fovHorizontal, fireLength, drawLength; public OwnWeapon weapon; public OwnMat[] materials; }

        /// FP_<Gun>_Own/own.json (written by Blender/fp_pistol2_build.py): the arms' view angle and materials, or null.
        static Own OwnSpec(string name)
        {
            string path = $"{FirstPersonRoot}/FP_{name}_Own/own.json";
            if (!File.Exists(path)) return null;
            var o = JsonUtility.FromJson<Own>(File.ReadAllText(path));
            return o != null && o.materials != null && o.materials.Length > 0 ? o : null;
        }

        /// One of the own-gun file's materials (URP Lit next to its textures).
        static Material OwnMaterial(string name, OwnMat d)
        {
            string dir = $"{FirstPersonRoot}/FP_{name}_Own";
            Texture2D T(string f, bool normal, bool srgb) => string.IsNullOrEmpty(f) ? null : Tex($"{dir}/{f}", normal, srgb);
            var m = Lit($"{dir}/{d.name}.mat", Color.white, 0f, d.smoothness, T(d.albedo, false, true), T(d.normal, true, false), T(d.metalSmooth, false, false));
            m.SetTextureScale("_BaseMap", new Vector2(d.tiling, d.tiling));
            // both sides drawn: the camera sees into the open sleeve end and the glove cuff from inside
            m.SetFloat("_Cull", d.twoSided ? 0f : 2f);
            m.doubleSidedGI = d.twoSided;
            if (d.smoothFromAlbedo)
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); m.SetFloat("_Smoothness", 1f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// The hand pack's arms (slot 0 sleeve, slot 1 glove). pistolArms: the AK-74M pack's arms (Blender/fp_ak74m_build.py),
        /// which are the pistol's arms and take the pistol's glove textures; otherwise the old G36 pack (fp_pack_rifle.py).
        static Material[] PackMaterials(bool pistolArms)
        {
            // the pistol's look on the rifle's pack arms: black leather gloves (Blender/fp_glove_black.py) and the tiled
            // black jacket cloth (Blender/fp_sleeve_cloth.py), both sides drawn (the camera sees into the sleeve end)
            string tex = $"{FirstPersonRoot}/Textures";
            string pistolTex = $"{FirstPersonRoot}/FP_Pistol_Own";
            float tiling = pistolArms ? PistolArmsSleeveTiling : PackSleeveTiling;
            var sleeve = Lit($"{FirstPersonRoot}/FP_PackSleeve.mat", Color.white, 0f, 1f, Tex($"{tex}/FP2_Sleeve_Albedo.png", false, true), Tex($"{tex}/FP2_Sleeve_Normal.png", true, false));
            sleeve.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            sleeve.SetFloat("_SmoothnessTextureChannel", 1f); sleeve.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            var glove = pistolArms
                ? Lit($"{FirstPersonRoot}/FP_PackGlove.mat", Color.white, 0f, PackGloveSmoothness, Tex($"{pistolTex}/FP2_Gloves_Albedo.png", false, true), Tex($"{pistolTex}/FP2_Gloves_Normal.png", true, false))
                : Lit($"{FirstPersonRoot}/FP_PackGlove.mat", Color.white, 0f, PackGloveSmoothness, Tex($"{tex}/Pack_Glove_Black_Albedo.png", false, true), Tex($"{tex}/Pack_Glove_Black_Normal.png", true, false));
            foreach (var m in new[] { sleeve, glove }) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; EditorUtility.SetDirty(m); }
            return new[] { sleeve, glove };
        }
        const float PackSleeveTiling = 3f;      // cloth repeats across the pack sleeve's UV sheet
        const float PistolArmsSleeveTiling = 2f; // the pistol arms' sleeve UVs (FP_Pistol_Own/own.json FP2_Sleeve tiling)
        const float PackGloveSmoothness = 0.2f; // matte black leather, as the pistol's gloves

        /// The first-person arms' own materials (slots 1..3 of FP_Arms after the survivor slot, Blender/fp_gloves.py):
        /// dark synthetic-leather tactical gloves, the olive canvas jacket sleeve, and the gloves' rubber strap and
        /// knuckle pad. Tileable maps from Tools/Fx/make_glove_textures.py.
        static Material[] FirstPersonMaterials()
        {
            string tex = $"{FirstPersonRoot}/Textures";
            var gA = Tex($"{tex}/Glove_Albedo.png", false, true); var gN = Tex($"{tex}/Glove_Normal.png", true, false);
            var cA = Tex($"{tex}/Cloth_Albedo.png", false, true); var cN = Tex($"{tex}/Cloth_Normal.png", true, false);
            var glove = Lit($"{FirstPersonRoot}/FP_Glove.mat", new Color(1f, 1f, 1f), 0f, 0.3f, gA, gN);
            var cloth = Lit($"{FirstPersonRoot}/FP_Cloth.mat", new Color(1f, 1f, 1f), 0f, 0.12f, cA, cN);
            var trim = Lit($"{FirstPersonRoot}/FP_Trim.mat", new Color(0.55f, 0.55f, 0.55f), 0f, 0.5f, gA, gN);
            glove.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            cloth.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            trim.SetTextureScale("_BaseMap", new Vector2(6f, 6f));
            foreach (var m in new[] { glove, cloth, trim }) EditorUtility.SetDirty(m);
            return new[] { glove, cloth, trim };
        }

        /// Compares the body-clip skeleton (rest take) with the game's survivor skeleton, bone by bone.
        public static string BodyCheck()
        {
            var sb = new StringBuilder();
            var surv = AssetDatabase.LoadAssetAtPath<GameObject>($"{MeshyBodyTools.Folder}/{MeshyBodyTools.Name}.fbx");
            var prox = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/Pistol/Survivor_Pistol.fbx");
            var clips = AssetDatabase.LoadAllAssetsAtPath($"{ModelRoot}/Pistol/Survivor_Pistol.fbx").OfType<AnimationClip>().ToArray();
            var a = Object.Instantiate(surv); var b = Object.Instantiate(prox);
            try
            {
                var rest = clips.FirstOrDefault(c => c.name == "Pistol_Rest");
                if (rest != null) rest.SampleAnimation(b, 0f);
                var ta = a.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                var tb = b.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                sb.AppendLine($"survivor root rot {a.transform.rotation.eulerAngles}, proxy root rot {b.transform.rotation.eulerAngles}, rest clip {(rest != null)}");
                foreach (var n in new[] { "ShadowOperative_Rig", "Hips", "Chest", "UpperChest", "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand", "RightHandIndex1", "LeftHand", "Pistol_Rig", "Root", "Gun" })
                {
                    ta.TryGetValue(n, out var x); tb.TryGetValue(n, out var y);
                    string S(Transform t) => t == null ? "none" : $"lp {t.localPosition.ToString("F3")} lr {t.localRotation.eulerAngles.ToString("F1")} ls {t.localScale.ToString("F2")} wp {t.position.ToString("F3")}";
                    sb.AppendLine($"  {n}: game {S(x)}");
                    sb.AppendLine($"  {new string(' ', n.Length)}  clip {S(y)}{(x != null && y != null ? $"  rot diff {Quaternion.Angle(x.localRotation, y.localRotation):0.0}" : "")}");
                }
                var idle = clips.FirstOrDefault(c => c.name == "Pistol_Idle");
                if (idle != null)
                {
                    idle.SampleAnimation(b, 0f);
                    sb.AppendLine($"Idle: RightHand at {tb["RightHand"].position.ToString("F3")}, Gun at {tb["Gun"].position.ToString("F3")}, Gun axes x {tb["Gun"].right.ToString("F2")} y {tb["Gun"].up.ToString("F2")} z {tb["Gun"].forward.ToString("F2")}, Head at {tb["Head"].position.ToString("F3")}");
                }
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
            return sb.ToString();
        }

        /// "pistol 0 0.03 -0.06" sets that gun's first-person camera spot (WeaponData); "pistol off" clears it.
        public static string SetEye(string args)
        {
            var a = args.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (a.Length < 2) return "eye: use 'eye <weapon> x y z' or 'eye <weapon> off'.";
            var controller = Object.FindAnyObjectByType<ZombieRush.Player.PlayerWeaponController>(FindObjectsInactive.Include);
            var w = controller != null ? controller.weapons.FirstOrDefault(x => x != null && WeaponTools.Named(x, a[0])) : null;
            if (w == null || w.data == null) return $"eye: no weapon '{a[0]}' with data.";
            Undo.RecordObject(w.data, "Eye offset");
            if (a[1] == "off") w.data.overrideEyeOffset = false;
            else
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                w.data.eyeOffset = new Vector3(float.Parse(a[1], inv), float.Parse(a[2], inv), float.Parse(a[3], inv));
                w.data.overrideEyeOffset = true;
            }
            EditorUtility.SetDirty(w.data);
            AssetDatabase.SaveAssets();
            return $"eye: {w.name} ({w.data.name}) override {w.data.overrideEyeOffset}, offset {w.data.eyeOffset.ToString("F3")}.";
        }

        /// "pistol 0.05 0.11 0" sets that gun's first-person lift (WeaponData.fpLift); "pistol 0 0 0" clears it.
        public static string SetLift(string args)
        {
            var a = args.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (a.Length < 4) return "lift: use 'lift <weapon> x y z'.";
            var controller = Object.FindAnyObjectByType<ZombieRush.Player.PlayerWeaponController>(FindObjectsInactive.Include);
            var w = controller != null ? controller.weapons.FirstOrDefault(x => x != null && WeaponTools.Named(x, a[0])) : null;
            if (w == null || w.data == null) return $"lift: no weapon '{a[0]}' with data.";
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Undo.RecordObject(w.data, "FP lift");
            w.data.fpLift = new Vector3(float.Parse(a[1], inv), float.Parse(a[2], inv), float.Parse(a[3], inv));
            EditorUtility.SetDirty(w.data);
            AssetDatabase.SaveAssets();
            return $"lift: {w.name} ({w.data.name}) first-person lift {w.data.fpLift.ToString("F3")}.";
        }

        /// The player's body gets BodyGunPose (plays the body clips) wired to its aim rig, weapons and camera.
        static string InstallBodyPose(ZombieRush.Player.PlayerWeaponController controller)
        {
            var aim = Object.FindAnyObjectByType<ZombieRush.Player.WeaponAimRig>(FindObjectsInactive.Include);
            if (aim == null) return "  BodyGunPose: no WeaponAimRig, skipped.";
            // The body setup rebuilds the controller file, and a body placed in the same run can be left
            // pointing at the old one (null): no animation, no IK pass, the gun never comes up. Re-link it.
            string fix = "";
            var anim = aim.GetComponent<Animator>();
            if (anim != null && anim.runtimeAnimatorController == null)
            {
                var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MeshyBodyTools.ControllerPath);
                if (ctrl != null)
                {
                    Undo.RecordObject(anim, "Body controller");
                    anim.runtimeAnimatorController = ctrl;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(anim);
                    // and the body prefab, so a new body placed from it is right too
                    var contents = PrefabUtility.LoadPrefabContents(MeshyBodyTools.PrefabPath);
                    try
                    {
                        var pa = contents.GetComponentInChildren<Animator>(true);
                        if (pa != null && pa.runtimeAnimatorController == null)
                        {
                            pa.runtimeAnimatorController = ctrl;
                            PrefabUtility.SaveAsPrefabAsset(contents, MeshyBodyTools.PrefabPath);
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                    fix = $" Body animator had no controller: set to {ctrl.name}.";
                }
                else fix = $" Body animator has NO controller ({MeshyBodyTools.ControllerPath} missing).";
            }
            var pose = aim.GetComponent<ZombieRush.Player.BodyGunPose>();
            if (pose == null) pose = Undo.AddComponent<ZombieRush.Player.BodyGunPose>(aim.gameObject);
            Undo.RecordObject(pose, "Body gun pose");
            pose.aimRig = aim;
            pose.weapons = controller;
            pose.view = controller.GetComponentInParent<ZombieRush.Player.PlayerViewSwitcher>() ?? Object.FindAnyObjectByType<ZombieRush.Player.PlayerViewSwitcher>();
            pose.eyeCamera = pose.view != null ? pose.view.playerCamera : aim.aimCamera;
            EditorUtility.SetDirty(pose);
            return $"  BodyGunPose on '{aim.name}' (camera '{(pose.eyeCamera != null ? pose.eyeCamera.name : "none")}').{fix}";
        }

        // ------------------------------------------------------------ scene install

        static string Install(Dictionary<string, GameObject> prefabs)
        {
            var controller = Object.FindAnyObjectByType<ZombieRush.Player.PlayerWeaponController>(FindObjectsInactive.Include);
            if (controller == null) return "Scene: no PlayerWeaponController (open MainLevel).";
            var sb = new StringBuilder("Scene:\n");
            var weapons = (controller.weapons ?? new WeaponBase[0]).Where(w => w != null).ToList();
            Undo.SetCurrentGroupName("Install Blender guns");
            int undo = Undo.GetCurrentGroup();
            foreach (var (name, key, _) in Guns)
            {
                var w = weapons.FirstOrDefault(x => WeaponTools.Named(x, key));
                if (w == null || !prefabs.TryGetValue(name, out var prefab)) { sb.AppendLine($"  {name}: no weapon or no prefab, skipped."); continue; }
                var root = w.transform;
                for (int i = root.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(root.GetChild(i).gameObject);
                var holder = new GameObject("Model");
                Undo.RegisterCreatedObjectUndo(holder, "Gun model");
                holder.layer = w.gameObject.layer;
                holder.transform.SetParent(root, false);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                inst.transform.localPosition = Vector3.zero;
                var idle = AssetDatabase.LoadAllAssetsAtPath($"{ModelRoot}/{name}/{name}.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name.EndsWith("Idle"));
                if (idle != null) idle.SampleAnimation(inst, 0f);
                // turn the model so the gun's frame lines up with the weapon: muzzle +Z, top +Y
                inst.transform.localRotation = Quaternion.Inverse(inst.GetComponent<GunRig>().frame);
                foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = w.gameObject.layer;
                // first person: the grip (the model's root) at a set spot in front of the camera
                var fp = FirstPerson[name];
                Undo.RecordObject(root, "Gun place");
                root.localPosition = fp.grip;
                root.localRotation = Quaternion.Euler(fp.turn.x, fp.turn.y, fp.turn.z);
                inst.transform.localPosition = Vector3.zero;
                var rs = inst.GetComponentsInChildren<Renderer>(true);
                var b = new Bounds(holder.transform.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
                foreach (var r in rs) { b.Encapsulate(holder.transform.InverseTransformPoint(r.bounds.min)); b.Encapsulate(holder.transform.InverseTransformPoint(r.bounds.max)); }

                var rig = inst.GetComponent<GunRig>();
                Undo.RecordObject(rig, "Gun source");
                rig.source = w;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
                // muzzle flash and its light ride the Muzzle bone
                var muzzle = new GameObject("MuzzleFX").transform;
                muzzle.SetParent(rig.muzzle != null ? rig.muzzle : inst.transform, false);
                ParticleSystem flash = null;
                var flashSource = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponTools.MuzzleFlashPath);
                float len = b.size.z;
                if (flashSource != null)
                {
                    var fx = (GameObject)PrefabUtility.InstantiatePrefab(flashSource, muzzle);
                    PrefabUtility.UnpackPrefabInstance(fx, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    fx.transform.localPosition = Vector3.zero;
                    fx.transform.rotation = inst.transform.rotation * rig.frame;   // flash out of the muzzle (+Z of the gun's frame), not along the rig root's axes
                    fx.transform.localScale = Vector3.one * Mathf.Clamp(len / 0.22f, 1f, 3f) * 0.6f;
                    foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var main = ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.Local;
                        var pr = ps.GetComponent<ParticleSystemRenderer>();
                        if (pr != null) pr.sharedMaterial = WeaponTools.ParticleToUrp(pr.sharedMaterial);
                        ps.gameObject.layer = w.gameObject.layer;
                    }
                    flash = fx.GetComponent<ParticleSystem>();
                }
                var lightGo = new GameObject("FlashLight");
                lightGo.transform.SetParent(muzzle, false);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point; light.range = 5f; light.intensity = 2.5f; light.color = new Color(1f, 0.75f, 0.4f);
                light.shadows = LightShadows.None; light.enabled = false;

                var vm = w.GetComponent<WeaponViewModel>();
                if (vm == null) vm = Undo.AddComponent<WeaponViewModel>(w.gameObject);
                Undo.RecordObject(vm, "Gun view model");
                vm.model = holder.transform; vm.muzzle = muzzle; vm.muzzleFlash = flash; vm.flashLight = light;
                EditorUtility.SetDirty(vm);

                // a red dot on the gun: aiming looks through it (iron-sight line-up on the dot's sight line)
                var redDot = RedDotOf($"{ModelRoot}/{name}");
                bool hasDot = redDot != null && File.Exists($"{ModelRoot}/{name}/RedDot.fbx");
                if (w.data != null && w.data.redDotReticle != hasDot) { Undo.RecordObject(w.data, "Red dot reticle"); w.data.redDotReticle = hasDot; EditorUtility.SetDirty(w.data); }
                if (hasDot && w.data != null)
                {
                    Undo.RecordObject(w.data, "Red dot sight line");
                    w.data.hasScope = false; w.data.ironSights = true; w.data.sightHeight = redDot.sightHeight;
                    w.data.sightPitch = redDot.sightPitch;   // the barrel's tilt from the Gun bone axis, undone so the sight line runs along the view
                    if (redDot.sightForward != 0f) w.data.sightForward = redDot.sightForward;   // the eye this far behind the sight
                    EditorUtility.SetDirty(w.data);
                }
                var ownWeapon = OwnSpec(name)?.weapon;
                if (ownWeapon != null && !string.IsNullOrEmpty(ownWeapon.name) && w.data != null)
                {
                    // the first-person file's own gun (FP_<Gun>_Own/own.json, Blender/fp_shotgun2_build.py)
                    Undo.RecordObject(w.data, "Own gun numbers");
                    w.data.weaponName = ownWeapon.name;
                    if (ownWeapon.magazineSize > 0) w.data.magazineSize = ownWeapon.magazineSize;
                    if (ownWeapon.fireRate > 0f) w.data.fireRate = ownWeapon.fireRate;
                    if (ownWeapon.reloadTime > 0f) w.data.reloadTime = ownWeapon.reloadTime;
                    if (ownWeapon.maxReserveAmmo > 0) w.data.maxReserveAmmo = ownWeapon.maxReserveAmmo;
                    EditorUtility.SetDirty(w.data);
                }
                else if (name == "Shotgun" && w.data != null)
                {
                    Undo.RecordObject(w.data, "Double barrel");
                    w.data.weaponName = "Double Barrel";
                    w.data.magazineSize = 2;
                    w.data.fireRate = 2.5f;
                    w.data.reloadTime = 2.4f;
                    w.data.maxReserveAmmo = 24;
                    EditorUtility.SetDirty(w.data);
                }
                sb.AppendLine($"  {name}: on '{w.name}' ({b.size.z:0.00} m long), reload {(w.data != null ? w.data.reloadTime : 0f)} s.");
            }
            sb.AppendLine(InstallBodyPose(controller));
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            EditorSceneManager.SaveScene(controller.gameObject.scene);
            return sb + "  Scene saved.";
        }
    }
}
