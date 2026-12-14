using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZombieRush.EditorTools
{
    /// Bakes MainLevel's lighting for phones and PC (settings in Assets/Settings/LightBakeConfig.asset):
    ///  Prepare: static objects within the bake radius take part in baked light (ContributeGI); big ones get lightmaps
    ///           (detail by distance ring), small, leafy or see-through ones use light probes; models without lightmap
    ///           UVs get them generated on import; point and spot lights no script touches become Baked, the moon becomes
    ///           Mixed (Baked Indirect: it keeps its live shadows); a light probe grid covers the base and the streets;
    ///           the scene gets its own lighting settings asset (non-directional 1024 maps, compressed).
    ///  Bake:    starts the bake in the background (Lightmapping.BakeAsync).
    ///  Report:  lightmap count, sizes and their disk and estimated in-game size.
    /// Prepare only adds the ContributeGI flag and clears it beyond the radius; other static flags (occlusion) are kept.
    static class BakeLightingTools
    {
        const string ConfigPath = "Assets/Settings/LightBakeConfig.asset";
        const string LightingPath = "Assets/Scenes/MainLevel_Lighting.lighting";
        const string ProbesName = "LightProbes_Bake";

        static LightBakeConfig Config()
        {
            var c = AssetDatabase.LoadAssetAtPath<LightBakeConfig>(ConfigPath);
            if (c == null) { c = ScriptableObject.CreateInstance<LightBakeConfig>(); AssetDatabase.CreateAsset(c, ConfigPath); }
            return c;
        }

        [MenuItem("Zombie Rush/Level/Bake Lighting/1. Prepare")]
        static void PrepareMenu() => Debug.Log(Prepare());
        [MenuItem("Zombie Rush/Level/Bake Lighting/2. Bake")]
        static void BakeMenu() => Debug.Log(Bake());
        [MenuItem("Zombie Rush/Level/Bake Lighting/3. Report")]
        static void ReportMenu() => Debug.Log(Report());

        public static string Prepare()
        {
            var cfg = Config();
            var sb = new StringBuilder();
            var centreGo = GameObject.Find(cfg.centreObject);
            if (centreGo == null) return $"No '{cfg.centreObject}' in the scene.";
            Vector3 c = centreGo.transform.position; c.y = 0f;

            // ---- renderers
            int lightmapped = 0, probed = 0, cleared = 0, skippedMoving = 0;
            var needUv2 = new HashSet<string>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var go = r.gameObject;
                if (!go.activeInHierarchy) continue;      // hidden objects never bake
                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                var b = r.bounds;
                float dist = Vector3.Distance(new Vector3(b.center.x, 0f, b.center.z), c) - new Vector2(b.extents.x, b.extents.z).magnitude;
                bool moving = Moving(r.transform, cfg);
                if (dist > cfg.bakeRadius || moving)
                {
                    if ((flags & StaticEditorFlags.ContributeGI) != 0) { GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.ContributeGI); cleared++; }
                    if (moving) skippedMoving++;
                    continue;
                }
                GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                var mf = r.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                bool small = Mathf.Max(b.size.x, b.size.y, b.size.z) < cfg.smallSize;
                bool leafy = cfg.probeNames.Any(n => go.name.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) >= 0
                                                  || (mesh != null && mesh.name.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) >= 0));
                if (small || leafy || mesh == null)
                {
                    r.receiveGI = ReceiveGI.LightProbes;
                    probed++;
                    continue;
                }
                r.receiveGI = ReceiveGI.Lightmaps;
                float scale = cfg.rings.Length > 0 ? cfg.rings[cfg.rings.Length - 1].y : 1f;
                foreach (var ring in cfg.rings) if (dist <= ring.x) { scale = ring.y; break; }
                var so = new SerializedObject(r);
                so.FindProperty("m_ScaleInLightmap").floatValue = scale;
                so.ApplyModifiedPropertiesWithoutUndo();
                lightmapped++;
                var uv2 = new List<Vector2>(); mesh.GetUVs(1, uv2);
                if (uv2.Count == 0) { var path = AssetDatabase.GetAssetPath(mesh); if (!string.IsNullOrEmpty(path)) needUv2.Add(path); }
            }
            sb.AppendLine($"Renderers: {lightmapped} lightmapped, {probed} on light probes, {skippedMoving} moving left out, ContributeGI cleared on {cleared}.");

            // ---- lightmap UVs for models that lack them
            int uvSet = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var path in needUv2)
                    if (AssetImporter.GetAtPath(path) is ModelImporter mi && !mi.generateSecondaryUV) { mi.generateSecondaryUV = true; mi.SaveAndReimport(); uvSet++; }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            sb.AppendLine($"Lightmap UVs generated for {uvSet} model files ({needUv2.Count - uvSet} had them or are not models).");

            // ---- terrain
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            {
                var so = new SerializedObject(t);
                var p = so.FindProperty("m_ScaleInLightmap"); if (p != null) { p.floatValue = cfg.terrainScale; so.ApplyModifiedPropertiesWithoutUndo(); }
            }

            // ---- lights
            int baked = 0, live = 0, mixed = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { l.lightmapBakeType = LightmapBakeType.Mixed; mixed++; continue; }
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                bool scripted = l.GetComponentsInParent<MonoBehaviour>(true).Any(m => m != null && cfg.liveLightScripts.Contains(m.GetType().Name));
                bool onMoving = Moving(l.transform, cfg);
                Vector3 lp = l.transform.position; lp.y = 0f;
                if (scripted || onMoving || Vector3.Distance(lp, c) > cfg.bakeRadius) { live++; continue; }
                l.lightmapBakeType = LightmapBakeType.Baked; baked++;
                EditorUtility.SetDirty(l);
            }
            sb.AppendLine($"Lights: {baked} baked, {live} kept live, {mixed} directional set to Mixed.");

            // ---- light probes
            var old = GameObject.Find(ProbesName); if (old != null) Object.DestroyImmediate(old);
            var probesGo = new GameObject(ProbesName);
            var group = probesGo.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            void Grid(float radius, float spacing, float skipInside)
            {
                for (float x = -radius; x <= radius; x += spacing)
                    for (float z = -radius; z <= radius; z += spacing)
                    {
                        float d = Mathf.Sqrt(x * x + z * z);
                        if (d > radius || d < skipInside) continue;
                        var top = c + new Vector3(x, 80f, z);
                        if (!Physics.Raycast(top, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        foreach (var h in cfg.probeHeights) pts.Add(hit.point + Vector3.up * h);
                    }
            }
            Grid(cfg.baseProbeRadius, cfg.baseProbeSpacing, 0f);
            Grid(cfg.bakeRadius, cfg.streetProbeSpacing, cfg.baseProbeRadius);
            group.probePositions = pts.Select(p => probesGo.transform.InverseTransformPoint(p)).ToArray();
            sb.AppendLine($"Light probes: {pts.Count}.");

            // ---- lighting settings
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (ls == null) { ls = new LightingSettings { name = "MainLevel_Lighting" }; AssetDatabase.CreateAsset(ls, LightingPath); }
            ls.bakedGI = true; ls.realtimeGI = false;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = cfg.texelsPerMetre;
            ls.lightmapMaxSize = cfg.maxLightmapSize;
            ls.lightmapPadding = cfg.padding;
            ls.directionalityMode = LightmapsMode.NonDirectional;
            ls.lightmapCompression = LightmapCompression.HighQuality;
            ls.directSampleCount = cfg.directSamples;
            ls.indirectSampleCount = cfg.indirectSamples;
            ls.environmentSampleCount = cfg.environmentSamples;
            ls.maxBounces = cfg.bounces;
            ls.ao = cfg.aoDistance > 0f; ls.aoMaxDistance = cfg.aoDistance; ls.aoExponentIndirect = 1f; ls.aoExponentDirect = 0f;
            ls.indirectScale = cfg.indirectScale;
            ls.filteringMode = LightingSettings.FilterMode.Auto;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;

            EditorSceneManager.MarkSceneDirty(centreGo.scene);
            EditorSceneManager.SaveScene(centreGo.scene);
            AssetDatabase.SaveAssets();
            sb.AppendLine("Scene saved; ready to bake.");
            return sb.ToString();
        }

        static bool Moving(Transform t, LightBakeConfig cfg)
        {
            foreach (var comp in t.GetComponentsInParent<Component>(true))
                if (comp != null && cfg.movingComponents.Contains(comp.GetType().Name)) return true;
            return false;
        }

        public static string Bake()
        {
            if (Lightmapping.isRunning) return "A bake is already running.";
            Lightmapping.bakeCompleted -= PhoneFormat;
            Lightmapping.bakeCompleted += PhoneFormat;
            bool ok = Lightmapping.BakeAsync();
            return ok ? "Bake started in the background." : "Bake did not start.";
        }

        /// After a bake: the lightmaps in the phone format (ASTC instead of the default ETC2, about half the size).
        public static void PhoneFormat()
        {
            Lightmapping.bakeCompleted -= PhoneFormat;
            var cfg = Config();
            var fmt = cfg.androidFormat == LightBakeConfig.TextureFormatChoice.ASTC8x8 ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6;
            foreach (var m in LightmapSettings.lightmaps)
            {
                var tex = m.lightmapColor; if (tex == null) continue;
                if (!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti)) continue;
                var a = ti.GetPlatformTextureSettings("Android");
                a.overridden = true; a.format = fmt; a.maxTextureSize = cfg.maxLightmapSize; a.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(a); ti.SaveAndReimport();
            }
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Bake running: {Lightmapping.isRunning} ({Lightmapping.buildProgress:P0}).");
            var maps = LightmapSettings.lightmaps;
            sb.AppendLine($"Lightmaps: {maps.Length}.");
            long disk = 0; double game = 0;
            foreach (var m in maps)
            {
                var tex = m.lightmapColor; if (tex == null) continue;
                var path = AssetDatabase.GetAssetPath(tex);
                long bytes = File.Exists(path) ? new FileInfo(path).Length : 0; disk += bytes;
                double est = tex.width * (double)tex.height * 3.56 / 8.0;   // ASTC 6x6 on phones
                game += est;
                sb.AppendLine($"  {tex.name} {tex.width}x{tex.height}, disk {bytes / 1048576.0:0.0} MB, in game about {est / 1048576.0:0.00} MB");
            }
            sb.AppendLine($"Total: disk {disk / 1048576.0:0.0} MB, in the phone build about {game / 1048576.0:0.0} MB (ASTC 6x6).");
            var probes = LightmapSettings.lightProbes;
            sb.AppendLine($"Baked light probes: {(probes != null ? probes.count : 0)}.");
            return sb.ToString();
        }
    }
}
