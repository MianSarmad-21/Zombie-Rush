using UnityEngine;

namespace ZombieRush.EditorTools
{
    /// Settings for baking MainLevel's lighting (Editor/BakeLightingTools.cs, Zombie Rush > Level > Bake Lighting).
    /// Asset: Assets/Settings/LightBakeConfig.asset. Editor only: nothing here ships in the game.
    [CreateAssetMenu(menuName = "Zombie Rush/Light Bake Config", fileName = "LightBakeConfig")]
    public class LightBakeConfig : ScriptableObject
    {
        [Header("Area")]
        [Tooltip("Scene object whose position is the middle of the play area (detail rings are measured from it).")]
        public string centreObject = "PlayerBase";
        [Tooltip("Only objects within this flat distance are baked, metres (night fog hides what is further).")]
        public float bakeRadius = 250f;
        [Tooltip("Detail rings: lightmap scale inside each radius (metres): base area, near streets, the rest of the bake radius.")]
        public Vector2[] rings = { new Vector2(60f, 1.5f), new Vector2(150f, 0.6f), new Vector2(250f, 0.25f) };

        [Header("Which objects use light probes instead of lightmaps")]
        [Tooltip("Objects whose biggest side is under this many metres.")]
        public float smallSize = 1.5f;
        [Tooltip("Mesh or object names containing any of these (thin, see-through or leafy things bake badly into lightmaps).")]
        public string[] probeNames = { "Ivy", "Bush", "Grass", "Shrub", "Vine", "Leaf", "Fence", "Trash", "Weed", "Moss", "Flower", "Tree" };
        [Tooltip("Objects under parents with these components never bake (they move or switch on and off).")]
        public string[] movingComponents = { "Rigidbody", "Animator", "NetworkObject", "BasePickup", "AmmoPickup", "PowerFence", "GateCurrent", "GateSwitch", "SpawnPointPulse", "ZoneBoundaryFX", "LootChest", "PlayerController" };

        [Header("Lights")]
        [Tooltip("Point and spot lights without any of these scripts become Baked (others stay live).")]
        public string[] liveLightScripts = { "FlickerLight", "SearchlightSweep", "SafeBase", "GateCurrent", "Workbench", "WeaponViewModel", "PowerFence" };

        [Header("Light probes")]
        [Tooltip("Probe spacing in the base area and in the streets, metres; probe heights above the ground.")]
        public float baseProbeSpacing = 3f;
        public float streetProbeSpacing = 7f;
        public float baseProbeRadius = 35f;
        public float[] probeHeights = { 0.8f, 3f };

        [Header("Lightmaps")]
        [Tooltip("Texels per metre before the ring scale.")]
        public float texelsPerMetre = 3f;
        public int maxLightmapSize = 1024;
        public int padding = 2;
        public int directSamples = 32;
        public int indirectSamples = 128;
        public int environmentSamples = 64;
        public int bounces = 2;
        [Tooltip("Baked contact shadows in corners and under objects: reach in metres (0 = off).")]
        public float aoDistance = 1f;
        [Tooltip("Strength of the bounced light (1 = physical); a little more keeps the night readable.")]
        public float indirectScale = 1.3f;
        [Tooltip("Phone format for the baked lightmaps.")]
        public TextureFormatChoice androidFormat = TextureFormatChoice.ASTC6x6;
        public enum TextureFormatChoice { ASTC6x6, ASTC8x8 }
        [Tooltip("Terrain scale in the lightmap (it is 2 km wide; most of it is under roads or out in the fog).")]
        public float terrainScale = 0.05f;
    }
}
