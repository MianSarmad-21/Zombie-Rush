using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.UI;
using ZombieRush.World;

namespace ZombieRush.EditorTools
{
    /// Builds the workbench marker into the open scene once (then it is a normal saved scene object, tuned by hand or
    /// through Assets/Data/WorkbenchMarkerConfig.asset): a world-space sign over the bench (glow, dark disc, neon ring,
    /// the workbench icon ri_workbench.png, a metal plate with the label) and a glowing ring on the floor in front of
    /// it. Layout is anchors only (shares of the canvas), no pixel offsets. Rebuilding replaces only the two objects
    /// it made (WorkbenchMarker and its children).
    static class WorkbenchMarkerTools
    {
        const string ConfigPath = "Assets/Data/WorkbenchMarkerConfig.asset";
        const string Sprites = "Assets/UI/Rush/Sprites";
        const string Icons = "Assets/UI/Rush/Icons";
        const string MarkerName = "WorkbenchMarker";
        static readonly Vector2 SignCanvas = new Vector2(300f, 400f);   // canvas units (3:4); the world size comes from the config
        static readonly Vector2 FloorCanvas = new Vector2(400f, 400f);

        [MenuItem("Zombie Rush/UI/Build Workbench Marker")]
        static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var bench = Object.FindAnyObjectByType<Workbench>(FindObjectsInactive.Include);
            if (bench == null) return "No Workbench in the open scene.";
            var cfg = AssetDatabase.LoadAssetAtPath<WorkbenchMarkerConfig>(ConfigPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<WorkbenchMarkerConfig>(); AssetDatabase.CreateAsset(cfg, ConfigPath); }

            var old = bench.transform.Find(MarkerName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            var root = new GameObject(MarkerName);
            Undo.RegisterCreatedObjectUndo(root, "Workbench marker");
            root.transform.SetParent(bench.transform, false);
            var marker = root.AddComponent<WorkbenchMarker>();
            marker.config = cfg;

            // ---- the sign
            var sign = Canvas3D(root.transform, "Sign", SignCanvas, cfg.signWorldHeight / SignCanvas.y);
            // pivot on the bottom edge: growing with distance and the ready pulse go upward, never into the table
            ((RectTransform)sign.transform).pivot = new Vector2(0.5f, 0f);
            sign.transform.localPosition = Vector3.up * cfg.signBottom + Vector3.forward * cfg.signForward;
            marker.sign = sign.GetComponent<CanvasGroup>();
            marker.glow = Img(sign.transform, "Glow", Sprite($"{Sprites}/rn_ring_glow.png"), new Vector2(-0.1f, 0.19f), new Vector2(1.1f, 1.09f));
            Img(sign.transform, "Disc", Sprite($"{Sprites}/rp_disc.png"), new Vector2(0.1f, 0.34f), new Vector2(0.9f, 0.94f));
            marker.ring = Img(sign.transform, "Ring", Sprite($"{Sprites}/rn_ring.png"), new Vector2(0.02f, 0.28f), new Vector2(0.98f, 1f));
            marker.icon = Img(sign.transform, "Icon", Sprite($"{Icons}/ri_workbench.png", true), new Vector2(0.2f, 0.415f), new Vector2(0.8f, 0.865f));
            var plate = Img(sign.transform, "Plate", Sprite($"{Sprites}/rp_plate.png"), new Vector2(0f, 0.02f), new Vector2(1f, 0.25f));
            plate.preserveAspect = false;
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(plate.transform, false);
            Stretch(label.rectTransform, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f));
            label.font = Font("BarlowCondensed-Bold");
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 8; label.resizeTextMaxSize = 200; label.fontSize = 200;
            label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            label.text = cfg.idleText; label.color = cfg.iconColor;
            marker.label = label;

            // ---- the ring on the floor where the player stands
            var floor = Canvas3D(root.transform, "FloorRing", FloorCanvas, cfg.floorRingDiameter / FloorCanvas.x);
            floor.transform.localPosition = Vector3.forward * cfg.floorRingOffset + Vector3.up * cfg.floorRingLift;
            floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            marker.floor = floor.GetComponent<CanvasGroup>();
            marker.floorRing = Img(floor.transform, "Glow", Sprite($"{Sprites}/rn_ring_glow.png"), Vector2.zero, Vector2.one);
            var line = Img(floor.transform, "Line", Sprite($"{Sprites}/tb_ring.png"), new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f));
            line.color = new Color(1f, 1f, 1f, 0.8f);

            // starts idle-coloured in the editor so it reads in the Scene view
            marker.ring.color = cfg.idleColor; marker.glow.color = cfg.idleColor; marker.icon.color = cfg.iconColor; marker.floorRing.color = cfg.idleColor;
            EditorUtility.SetDirty(marker);
            EditorSceneManager.MarkSceneDirty(bench.gameObject.scene);
            return $"Workbench marker built on {bench.name}: sign {cfg.signWorldHeight} m tall from {cfg.signBottom} m up, {cfg.signForward} m out, floor ring {cfg.floorRingDiameter} m, {cfg.floorRingOffset} m in front.";
        }

        static GameObject Canvas3D(Transform parent, string name, Vector2 size, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform; rt.sizeDelta = size; rt.localScale = Vector3.one * scale;
            var g = go.GetComponent<CanvasGroup>(); g.interactable = false; g.blocksRaycasts = false;
            return go;
        }

        static Image Img(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max)
        {
            var im = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            im.transform.SetParent(parent, false);
            im.gameObject.layer = parent.gameObject.layer;
            Stretch(im.rectTransform, min, max);
            im.sprite = sprite; im.preserveAspect = true; im.raycastTarget = false;
            return im;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static Sprite Sprite(string path, bool makeSprite = false)
        {
            if (makeSprite && AssetImporter.GetAtPath(path) is TextureImporter ti && (ti.textureType != TextureImporterType.Sprite || !ti.mipmapEnabled))
            {
                // seen in the world at a distance: a sprite with mipmaps
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Font Font(string name)
        {
            foreach (var g in AssetDatabase.FindAssets($"{name} t:Font"))
            {
                var f = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(g));
                if (f != null && f.name == name) return f;
            }
            return null;
        }
    }
}
