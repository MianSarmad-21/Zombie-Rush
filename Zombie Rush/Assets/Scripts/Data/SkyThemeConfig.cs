using UnityEngine;

namespace ZombieRush.Data
{
    /// The level's sky looks (Assets/Data/SkyThemeConfig.asset): each one is a panoramic sky material (art from
    /// Blender/build_sky_themes.py) with the fog and moonlight colours that belong with it. Editor/SkyThemeTools.cs
    /// puts the chosen one into MainLevel (Zombie Rush > Level > Apply Sky Theme); Apply(...) also works at runtime
    /// for previews. Lighting is baked: after changing the theme for good, re-bake (BakeLightingTools) so the bounce
    /// light picks up the new colours.
    [CreateAssetMenu(menuName = "Zombie Rush/Sky Theme Config", fileName = "SkyThemeConfig")]
    public class SkyThemeConfig : ScriptableObject
    {
        [System.Serializable]
        public class Theme
        {
            public string name;
            public Material sky;
            [Tooltip("Sky brightness (the panoramic material's exposure): night renders are dim HDR, this lifts them.")]
            public float skyExposure = 1f;
            [Tooltip("Fog colour: the sky's colour near the horizon, so far buildings melt into it.")]
            public Color fog = new Color(0.17f, 0.2f, 0.27f);
            public float fogDensity = 0.009f;
            [Tooltip("The moonlight (the scene's directional light) colour and strength.")]
            public Color moonlight = new Color(0.8f, 0.84f, 0.92f);
            public float moonlightIntensity = 2.4f;
            [Tooltip("Trilight ambient: sky, horizon and ground colours.")]
            public Color ambientSky = new Color(0.72f, 0.76f, 0.84f);
            public Color ambientEquator = new Color(0.58f, 0.6f, 0.62f);
            public Color ambientGround = new Color(0.36f, 0.34f, 0.31f);
        }

        public Theme[] themes = new Theme[0];
        [Tooltip("Index of the theme the level uses.")]
        public int current;

        public Theme Find(string name)
        {
            foreach (var t in themes) if (t != null && t.name == name) return t;
            return null;
        }

        /// Puts a theme into the open scene's render settings (and onto its directional light).
        public static void Apply(Theme t)
        {
            if (t == null) return;
            if (t.sky != null) { RenderSettings.skybox = t.sky; if (t.sky.HasProperty("_Exposure")) t.sky.SetFloat("_Exposure", t.skyExposure); }
            RenderSettings.fogColor = t.fog;
            RenderSettings.fogDensity = t.fogDensity;
            RenderSettings.ambientSkyColor = t.ambientSky;
            RenderSettings.ambientEquatorColor = t.ambientEquator;
            RenderSettings.ambientGroundColor = t.ambientGround;
            var sun = RenderSettings.sun;
            if (sun != null) { sun.color = t.moonlight; sun.intensity = t.moonlightIntensity; }
            DynamicGI.UpdateEnvironment();
        }
    }
}
