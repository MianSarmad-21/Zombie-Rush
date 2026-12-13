using System.IO;
using UnityEditor;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.EditorTools
{
    /// Renders a head-and-chest portrait of every zombie in the ZombieRosterConfig from its own model, posed in its
    /// Idle clip, lit by a warm key and a red back light, on a clear background. Saves
    /// Assets/UI/Rush/Icons/Zombies/zp_<prefab>.png as a sprite and puts it on the roster entry.
    /// All framing and light settings are on the roster config.
    public static class ZombiePortraitTools
    {
        public const string Folder = "Assets/UI/Rush/Icons/Zombies";

        [MenuItem("Zombie Rush/UI/Render Zombie Portraits")]
        public static void RenderAll()
        {
            var cfg = Resources.Load<ZombieRosterConfig>(ZombieRosterConfig.ResourcePath);
            if (cfg == null) { Debug.LogError("[Zombie Rush] No ZombieRosterConfig in Resources/" + ZombieRosterConfig.ResourcePath); return; }
            if (!AssetDatabase.IsValidFolder(Folder)) Directory.CreateDirectory(Folder);

            foreach (var z in cfg.zombies)
            {
                if (z == null || z.prefab == null) continue;
                string stem = $"{Folder}/zp_{z.prefab.name.Replace("Zombie_", "").ToLowerInvariant()}";
                z.portrait = Save(cfg, $"{stem}.png", Render(cfg, z.prefab, false));
                z.elitePortrait = Save(cfg, $"{stem}_elite.png", Render(cfg, z.prefab, true));
            }
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
        }

        static Sprite Save(ZombieRosterConfig cfg, string path, byte[] png)
        {
            File.WriteAllBytes(path, png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = Mathf.NextPowerOfTwo(cfg.portraitSize);
            ti.SaveAndReimport();
            Debug.Log($"[Zombie Rush] Portrait {path}");
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static byte[] Render(ZombieRosterConfig cfg, GameObject prefab, bool elite)
        {
            var pru = new PreviewRenderUtility();
            try
            {
                var go = pru.InstantiatePrefabInScene(prefab);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f + cfg.portraitYaw, 0f));
                var anim = Pose(go, cfg);
                if (elite) Tint(go, cfg.eliteTint);

                // frame on the head: a little room above it, down portraitBust of the body's height, face centred
                var b = Bounds(go);
                var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 headPos = head != null ? head.position : new Vector3(b.center.x, b.max.y, b.center.z);
                float body = Mathf.Max(0.1f, headPos.y - b.min.y);
                float top = headPos.y + body * cfg.portraitHeadroom;
                float h = body * cfg.portraitBust + body * cfg.portraitHeadroom;
                var focus = new Vector3(headPos.x, top - h * 0.5f, headPos.z);
                var cam = pru.camera;
                cam.fieldOfView = cfg.portraitFov;
                cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                float dist = h * 0.5f / Mathf.Tan(cfg.portraitFov * 0.5f * Mathf.Deg2Rad) * 1.08f;
                cam.transform.SetPositionAndRotation(focus + new Vector3(0f, 0f, -dist), Quaternion.identity);

                pru.lights[0].color = cfg.portraitKeyColor;
                pru.lights[0].intensity = cfg.portraitKeyIntensity;
                pru.lights[0].transform.rotation = Quaternion.Euler(25f, -35f, 0f);
                pru.lights[1].color = cfg.portraitRimColor;
                pru.lights[1].intensity = cfg.portraitRimIntensity;
                pru.lights[1].transform.rotation = Quaternion.Euler(10f, 160f, 0f);
                pru.ambientColor = cfg.portraitAmbient;

                int size = cfg.portraitSize;
                // the first frame of a fresh preview scene can come out empty: render it twice, keep the second
                RenderTexture rt = null;
                for (int pass = 0; pass < 2; pass++)
                {
                    pru.BeginPreview(new Rect(0, 0, size, size), GUIStyle.none);
                    cam.Render();
                    rt = (RenderTexture)pru.EndPreview();
                }

                var copy = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(rt, copy);
                var prev = RenderTexture.active;
                RenderTexture.active = copy;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(copy);
                var png = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);
                return png;
            }
            finally { pru.Cleanup(); }
        }

        /// Puts the model in its idle state's pose through its own Animator (humanoid clips need the avatar).
        static Animator Pose(GameObject go, ZombieRosterConfig cfg)
        {
            var anim = go.GetComponentInChildren<Animator>(true);
            if (anim == null || anim.runtimeAnimatorController == null) return anim;
            anim.enabled = true;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            anim.Rebind();
            anim.Play(cfg.portraitIdleState, 0, cfg.portraitPoseTime);
            anim.Update(0f);
            return anim;
        }

        /// The elite look in the picture: the same tint the game puts on an elite (ZombieHealth.SetElite).
        static void Tint(GameObject go, Color tint)
        {
            int id = Shader.PropertyToID("_BaseColor");
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(id)) continue;
                block.Clear();
                block.SetColor(id, r.sharedMaterial.GetColor(id) * tint);
                r.SetPropertyBlock(block);
            }
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                var rb = r is SkinnedMeshRenderer smr ? SkinnedBounds(smr) : r.bounds;
                if (first) { b = rb; first = false; } else b.Encapsulate(rb);
            }
            return b;
        }

        /// Bounds of the posed mesh (a skinned renderer's own bounds stay at the bind pose in edit mode).
        static Bounds SkinnedBounds(SkinnedMeshRenderer smr)
        {
            var mesh = new Mesh();
            smr.BakeMesh(mesh);   // the baked mesh already carries the transform's scale: place it without scale
            var verts = mesh.vertices;
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var b = new Bounds(m.MultiplyPoint3x4(verts.Length > 0 ? verts[0] : Vector3.zero), Vector3.zero);
            foreach (var v in verts) b.Encapsulate(m.MultiplyPoint3x4(v));
            Object.DestroyImmediate(mesh);
            return b;
        }
    }
}
