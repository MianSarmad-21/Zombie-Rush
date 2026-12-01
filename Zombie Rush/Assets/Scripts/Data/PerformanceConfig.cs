using UnityEngine;

namespace ZombieRush.Data
{
    /// Physics layers and phone-only trims (Resources/ZombieRush/PerformanceConfig). The phone trims run from
    /// MobilePerformance on every level load; PC keeps the full look.
    [CreateAssetMenu(fileName = "PerformanceConfig", menuName = "Zombie Rush/Performance Config")]
    public class PerformanceConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/PerformanceConfig";

        [Header("Physics layers")]
        [Tooltip("Layer every zombie's collider goes on (must exist in Tags and Layers). Ground and wall checks skip it, " +
                 "so a zombie standing in front of a wall never hides the wall.")]
        public string zombieLayer = "Zombie";

        [Header("Level colliders (Zombie Rush > Level > Simplify Building Colliders)")]
        [Tooltip("Mesh colliders use this LOD level's model of their building instead of the full-detail one (1 = first simpler model).")]
        [Min(1)] public int colliderLod = 1;
        [Tooltip("Only colliders with at least this many triangles are swapped.")]
        [Min(0)] public int colliderMinTriangles = 3000;
        [Tooltip("The simpler model must cut the triangles to at most this share of the original, or the collider is left alone.")]
        [Range(0.1f, 1f)] public float colliderMaxShare = 0.6f;
        [Tooltip("A heavy collider with no simpler model whose bottom sits at least this high above the terrain (rooftop antennas) " +
                 "becomes a convex hull: nobody walks there, so the exact shape is wasted. 0 = off.")]
        [Min(0f)] public float colliderConvexAboveGround = 5f;

        [Header("Android textures (Zombie Rush > Build > Cap Android Textures)")]
        [Tooltip("Largest texture size on Android.")]
        public int androidTextureMax = 1024;
        [Tooltip("Largest texture size on Android for textures in the prop folders.")]
        public int androidPropTextureMax = 512;
        [Tooltip("Folders (path contains) whose textures count as small props.")]
        public string[] propTextureFolders = { "/2026-11-28_Loot/", "/2026-11-16_Chest/", "/2026-11-09_CityProps/", "/2026-11-15_BaseProps/" };
        [Tooltip("Folders (path contains) the cap never touches: guns, arms, grenade, sky.")]
        public string[] textureSkipFolders = { "/_Archive/", "/Editor/", "/2026-11-09_Guns/", "/2026-11-10_FPArms/", "/2026-11-18_Grenade/",
                                               "/2026-11-08_Shotgun/", "/DelthorGames/", "/Nokobot/", "/Sci-fi turrets/", "/Environment/Sky/" };

        [Header("Phone: camera and detail")]
        [Tooltip("Main camera view distance on phones (the fog hides the cut).")]
        public float farClip = 250f;
        [Tooltip("LOD bias on phones: lower switches buildings to their simpler model sooner.")]
        public float lodBias = 0.7f;
        [Tooltip("Mesh renderers whose name starts with one of these cast no shadow on phones.")]
        public string[] noShadowPrefixes = { "ZR_WildGrass", "ZR_DryWeeds", "ZR_IvyCard", "ZR_LeafyBush", "ZR_DeadShrub", "ZR_TireStack" };
        [Tooltip("Mesh renderers whose name starts with one of these are thinned to about half on phones.")]
        public string[] thinPrefixes = { "ZR_WildGrass", "ZR_DryWeeds" };
        [Tooltip("Static props smaller than this (largest side, metres) cast no shadow on phones. 0 = off.")]
        public float smallPropShadowSize = 1.2f;

        [Header("Phone: bloom")]
        public bool bloomHighQuality;
        public UnityEngine.Rendering.Universal.BloomDownscaleMode bloomDownscale = UnityEngine.Rendering.Universal.BloomDownscaleMode.Quarter;
        [Min(1)] public int bloomMaxIterations = 4;

        [Header("Phone: scene lights")]
        [Tooltip("Only this many of the nearest scene point/spot lights stay on.")]
        [Min(0)] public int maxLights = 8;
        [Tooltip("Lights further than this from the camera (to the edge of their reach) switch off.")]
        public float lightRange = 45f;
        [Tooltip("Seconds between light re-checks.")]
        public float lightInterval = 0.25f;

        [Header("Zombie middle-distance model (Blender/zombie_lod_mid.py, Zombie Rush > Zombies > Add Middle LOD)")]
        [Tooltip("Share of the full model's triangles the middle-distance model keeps (read by the Blender script).")]
        [Range(0.2f, 0.9f)] public float zombieMidLodRatio = 0.5f;
        [Tooltip("The full model is drawn while the zombie fills more than this share of the screen height; below it the " +
                 "middle model takes over until the far model's own switch point.")]
        [Range(0f, 1f)] public float zombieMidLodScreenHeight = 0.45f;

        [Header("Phone: zombies")]
        [Tooltip("Zombies cast shadows on phones.")]
        public bool zombieShadows;
        [Tooltip("Screen share a zombie must fill before its detailed model is used on phones (higher = detailed model only up close). 0 = keep the prefab's value.")]
        [Range(0f, 1f)] public float zombieDetailScreenHeight = 0.4f;

        static PerformanceConfig current;

        public static PerformanceConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<PerformanceConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<PerformanceConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
