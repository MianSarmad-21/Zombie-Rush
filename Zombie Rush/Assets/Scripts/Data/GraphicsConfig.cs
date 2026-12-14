using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// The player's graphics options (Options > GRAPHICS) and what each preset sets. Read by Core/GraphicsQuality.
    /// Asset: Resources/ZombieRush/GraphicsConfig.
    [CreateAssetMenu(menuName = "Zombie Rush/Graphics Config", fileName = "GraphicsConfig")]
    public class GraphicsConfig : ScriptableObject
    {
        /// One full set of options (a preset, or the player's own mix).
        [Serializable]
        public struct Choice
        {
            [Tooltip("Index into resolutionSteps.")] public int resolution;
            [Tooltip("0 off, 1 low, 2 high.")] public int shadows;
            [Tooltip("Smooth edges (MSAA).")] public bool smoothEdges;
            [Tooltip("Bloom glow on lights, fire and muzzle flashes.")] public bool glow;
            [Tooltip("Soft shading in corners (screen-space ambient occlusion, PC only).")] public bool softShading;
            [Tooltip("0 near, 1 far.")] public int viewDistance;
        }

        /// What one platform's presets and option steps are.
        [Serializable]
        public class Platform
        {
            [Tooltip("Preset names, low to high (the last ones may be PC only).")]
            public string[] presetNames = { "LOW", "MEDIUM", "HIGH" };
            public Choice[] presets = new Choice[3];
            [Tooltip("Render resolution steps (share of the screen) and their labels.")]
            public float[] resolutionSteps = { 0.7f, 0.8f, 0.9f, 1f };
            [Tooltip("Shadows LOW and HIGH: distance (metres), cascades, shadow map size.")]
            public Vector2 shadowDistance = new Vector2(20f, 35f);
            public Vector2Int shadowCascades = new Vector2Int(1, 1);
            public Vector2Int shadowResolution = new Vector2Int(1024, 2048);
            [Tooltip("MSAA samples when smooth edges is on.")]
            public int msaaSamples = 2;
            [Tooltip("Lights that can light one object, per shadows step (off, low, high): fewer is faster.")]
            public int[] extraLightsPerShadowStep = { 2, 4, 8 };
            [Tooltip("Whether the soft shading option is offered (it needs the PC renderer's SSAO).")]
            public bool softShadingAllowed;
            [Tooltip("Camera far distance and LOD bias for view distance NEAR and FAR.")]
            public Vector2 farClip = new Vector2(220f, 400f);
            public Vector2 lodBias = new Vector2(0.7f, 1.5f);
            [Tooltip("Device memory (MB) at or above which the first-launch preset steps up: Medium, then High.")]
            public Vector2Int autoMemoryMB = new Vector2Int(3000, 6000);
        }

        public Platform mobile = new Platform();
        public Platform pc = new Platform();

        [Tooltip("Label shown when the player has mixed their own options.")]
        public string customName = "CUSTOM";
        [Tooltip("Renderer index (in the PC pipeline asset's renderer list) used while soft shading is off: one without SSAO.")]
        public int noShadingRendererIndex = 1;

        public Platform Current => Application.isMobilePlatform ? mobile : pc;

        static GraphicsConfig cached;
        public static GraphicsConfig Load()
        {
            if (cached == null) cached = Resources.Load<GraphicsConfig>("ZombieRush/GraphicsConfig");
            return cached;
        }
    }
}
