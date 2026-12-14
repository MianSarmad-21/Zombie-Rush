using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.EditorTools
{
    /// Sky themes: Setup makes a panoramic material for every Assets/Environment/Sky/Sky_*_4K.exr (import settings
    /// copied from the original night sky) and fills Assets/Data/SkyThemeConfig.asset (the original night first, its
    /// colours read from the scene). ApplyToScene puts a theme into MainLevel and saves it.
    static class SkyThemeTools
    {
        const string SkyDir = "Assets/Environment/Sky", ConfigPath = "Assets/Data/SkyThemeConfig.asset";
        const string Original = "Night";

        // colours for the new themes (fog, moonlight, intensity, ambient sky/equator/ground)
        static readonly (string name, Color fog, Color moon, float moonInt, Color sky, Color eq, Color gr)[] Defaults =
        {
            ("MoonlitClouds", new Color(0.065f, 0.08f, 0.115f), new Color(0.62f, 0.72f, 0.98f), 2.7f, new Color(0.42f, 0.48f, 0.62f), new Color(0.32f, 0.36f, 0.44f), new Color(0.17f, 0.17f, 0.19f)),
            ("Moonlit",     new Color(0.1f, 0.125f, 0.18f),  new Color(0.66f, 0.75f, 0.95f), 2.2f, new Color(0.58f, 0.65f, 0.8f), new Color(0.46f, 0.5f, 0.58f), new Color(0.28f, 0.28f, 0.3f)),
            ("BloodMoon",   new Color(0.16f, 0.055f, 0.05f), new Color(0.95f, 0.58f, 0.52f), 2.2f, new Color(0.72f, 0.5f, 0.5f), new Color(0.6f, 0.45f, 0.42f), new Color(0.34f, 0.27f, 0.25f)),
            ("BurningCity", new Color(0.2f, 0.11f, 0.055f),  new Color(0.95f, 0.72f, 0.52f), 2.2f, new Color(0.62f, 0.52f, 0.46f), new Color(0.66f, 0.5f, 0.38f), new Color(0.36f, 0.3f, 0.25f)),
            ("ToxicStorm",  new Color(0.1f, 0.15f, 0.1f),    new Color(0.72f, 0.9f, 0.74f), 2.2f, new Color(0.56f, 0.68f, 0.58f), new Color(0.5f, 0.6f, 0.5f), new Color(0.3f, 0.33f, 0.28f)),
            ("DeadDusk",    new Color(0.18f, 0.09f, 0.11f),  new Color(0.88f, 0.72f, 0.88f), 2.2f, new Color(0.6f, 0.5f, 0.7f), new Color(0.7f, 0.5f, 0.45f), new Color(0.34f, 0.28f, 0.3f)),
        };

        /// Sky brightness for themes rendered as dim night HDR (Blender/render_sky_clouds.py); others stay at 1.
        static readonly System.Collections.Generic.Dictionary<string, float> SkyExposure = new System.Collections.Generic.Dictionary<string, float> { { "MoonlitClouds", 1.8f } };

        [MenuItem("Zombie Rush/Level/Sky Themes Setup")]
        static void SetupMenu() => Debug.Log(Setup());

        public static string Setup()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<SkyThemeConfig>(ConfigPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<SkyThemeConfig>(); AssetDatabase.CreateAsset(cfg, ConfigPath); }
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{SkyDir}/Sky_Night.mat");
            var baseImp = AssetImporter.GetAtPath($"{SkyDir}/Sky_Night_4K.exr") as TextureImporter;
            var list = cfg.themes.ToList();
            if (list.All(t => t.name != Original))
            {
                var sun = RenderSettings.sun;
                list.Insert(0, new SkyThemeConfig.Theme
                {
                    name = Original, sky = baseMat, fog = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity,
                    moonlight = sun != null ? sun.color : Color.white, moonlightIntensity = sun != null ? sun.intensity : 1f,
                    ambientSky = RenderSettings.ambientSkyColor, ambientEquator = RenderSettings.ambientEquatorColor, ambientGround = RenderSettings.ambientGroundColor,
                });
            }
            int made = 0;
            foreach (var d in Defaults)
            {
                string exr = $"{SkyDir}/Sky_{d.name}_4K.exr";
                if (!System.IO.File.Exists(exr)) continue;
                AssetDatabase.ImportAsset(exr);
                var imp = AssetImporter.GetAtPath(exr) as TextureImporter;
                if (imp != null && baseImp != null)
                {
                    var s = new TextureImporterSettings(); baseImp.ReadTextureSettings(s); imp.SetTextureSettings(s);
                    imp.maxTextureSize = baseImp.maxTextureSize; imp.textureCompression = baseImp.textureCompression;
                    foreach (var plat in new[] { "Android", "Standalone" })
                    {
                        var ps = baseImp.GetPlatformTextureSettings(plat); ps.name = plat; imp.SetPlatformTextureSettings(ps);
                    }
                    imp.SaveAndReimport();
                }
                string matPath = $"{SkyDir}/Sky_{d.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(baseMat); AssetDatabase.CreateAsset(mat, matPath); }
                mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture>(exr));
                EditorUtility.SetDirty(mat);
                var th = list.FirstOrDefault(t => t.name == d.name);
                if (th == null) { th = new SkyThemeConfig.Theme { name = d.name }; list.Add(th); }
                th.sky = mat; th.fog = d.fog; th.fogDensity = RenderSettings.fogDensity; th.moonlight = d.moon; th.moonlightIntensity = d.moonInt;
                th.ambientSky = d.sky; th.ambientEquator = d.eq; th.ambientGround = d.gr;
                th.skyExposure = SkyExposure.TryGetValue(d.name, out var ex) ? ex : 1f;
                made++;
            }
            cfg.themes = list.ToArray();
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            return $"Sky themes: {made} new materials, {cfg.themes.Length} themes in {ConfigPath}.";
        }

        /// Puts the named theme into the open scene and saves it.
        public static string ApplyToScene(string name)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<SkyThemeConfig>(ConfigPath);
            var t = cfg != null ? cfg.Find(name) : null;
            if (t == null) return "No sky theme " + name;
            SkyThemeConfig.Apply(t);
            cfg.current = System.Array.IndexOf(cfg.themes, t);
            EditorUtility.SetDirty(cfg);
            if (RenderSettings.sun != null) EditorUtility.SetDirty(RenderSettings.sun);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return $"Sky theme {name} applied to {scene.name}; re-bake lighting to match the bounce light.";
        }
    }
}
