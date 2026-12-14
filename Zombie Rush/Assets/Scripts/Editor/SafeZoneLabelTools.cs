using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.UI;

namespace ZombieRush.EditorTools
{
    /// Builds the floating BASE emblem (it replaced the "SAFE ZONE" sign) as a prefab in Resources (SafeBase spawns
    /// it over the base building) plus its tuning asset, which a rebuild keeps (an old SAFE ZONE asset is converted).
    /// Start from outside with the marker Temp/ZR_RunSafeZoneLabel (report: Temp/ZR_SafeZoneLabel.log).
    [InitializeOnLoad]
    public static class SafeZoneLabelTools
    {
        const string ConfigPath = "Assets/Data/SafeZoneLabelConfig.asset";
        const string PrefabPath = "Assets/Resources/" + SafeZoneLabel.ResourcePath + ".prefab";
        const string EmblemPath = "Assets/UI/Rush/Icons/ri_haven.png";   // drawn by Tools/UI/make_icon_haven.py
        const string FontPath = "Assets/UI/Fonts/Oswald-Bold.ttf";
        const string Marker = "Temp/ZR_RunSafeZoneLabel";
        const string Report = "Temp/ZR_SafeZoneLabel.log";
        static readonly Vector2 CanvasSize = new Vector2(700f, 900f);
        static double nextCheck;

        static SafeZoneLabelTools() => EditorApplication.update += Poll;

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 2.0;
            if (!File.Exists(Marker)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            string result;
            try { result = Build(); }
            catch (System.Exception e) { result = "FAILED: " + e; }
            File.WriteAllText(Report, result);
        }

        [MenuItem("Zombie Rush/UI/Build Safe Zone Label")]
        static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var config = AssetDatabase.LoadAssetAtPath<SafeZoneLabelConfig>(ConfigPath);
            bool newConfig = config == null;
            if (newConfig)
            {
                config = ScriptableObject.CreateInstance<SafeZoneLabelConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            if (config.text == "SAFE ZONE")
            {
                // the old green sign's look becomes the BASE emblem's
                var fresh = ScriptableObject.CreateInstance<SafeZoneLabelConfig>();
                config.text = fresh.text; config.textColor = fresh.textColor; config.outlineColor = fresh.outlineColor; config.panelColor = fresh.panelColor;
                Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(config);
            }
            var emblemSprite = ImportIcon(EmblemPath);
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

            var go = new GameObject("SafeZoneLabel", typeof(RectTransform));
            try
            {
                go.layer = 5;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = CanvasSize;
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var group = go.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;

                // anchors only (shares of the canvas): the ring parts are squares in a 7:9 canvas
                var glow = Img("Glow", rt, Kit("rn_ring_glow"), 0f, 0.27f, 1f, 1.05f, config.safeColor);
                Img("Disc", rt, Kit("rp_disc"), 0.12f, 0.36f, 0.88f, 0.95f, config.panelColor);
                var track = Img("Track", rt, Kit("tb_ring"), 0.1f, 0.345f, 0.9f, 0.965f, config.safeColor);
                var ring = Img("PowerRing", rt, Kit("tb_ring"), 0.1f, 0.345f, 0.9f, 0.965f, config.safeColor);
                ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top; ring.fillClockwise = true; ring.fillAmount = 1f;
                var spin = Img("Spinner", rt, Kit("rn_ring"), 0.03f, 0.29f, 0.97f, 1.02f, config.safeColor);
                var emblem = Img("Emblem", rt, emblemSprite, 0.28f, 0.47f, 0.72f, 0.81f, config.safeColor);
                var title = Txt("Title", rt, font, config.text, 150, config.textColor, 0f, 0.12f, 1f, 0.3f);
                var o = title.gameObject.AddComponent<Outline>(); o.effectColor = config.outlineColor; o.effectDistance = new Vector2(5f, -5f);
                var status = Txt("Status", rt, font, config.statusSafe, 80, config.safeColor, 0f, 0f, 1f, 0.12f);
                var o2 = status.gameObject.AddComponent<Outline>(); o2.effectColor = config.outlineColor; o2.effectDistance = new Vector2(4f, -4f);

                var label = go.AddComponent<SafeZoneLabel>();
                label.config = config;
                label.group = group;
                label.title = title;
                label.status = status;
                label.powerRing = ring;
                label.track = track;
                label.glow = glow;
                label.spinner = spin.rectTransform;
                label.spinnerImage = spin;
                label.emblem = emblem;
                label.canvasHeight = CanvasSize.y;
                rt.localScale = Vector3.one * (config.worldHeight / CanvasSize.y);

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath, out bool saved);
                AssetDatabase.SaveAssets();
                if (!saved) return $"FAILED: could not save {PrefabPath}.";
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            return $"BASE emblem built: {PrefabPath}. Tuning: {ConfigPath} ({(newConfig ? "new" : "kept")}). " +
                   $"Emblem {(emblemSprite != null ? emblemSprite.name : "MISSING (" + EmblemPath + ")")}, font {(font != null ? font.name : "MISSING")}.";
        }

        static Sprite Kit(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/UI/Rush/Sprites/{name}.png");

        static Image Img(string name, RectTransform parent, Sprite sprite, float x0, float y0, float x1, float y1, Color color)
        {
            var r = Node(name, parent);
            r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero;
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }

        static Text Txt(string name, RectTransform parent, Font font, string text, int size, Color color, float x0, float y0, float x1, float y1)
        {
            var r = Node(name, parent);
            r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero;
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        /// The icon is seen in the world at many sizes: import it as a sprite with mipmaps.
        static Sprite ImportIcon(string iconPath)
        {
            var importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (importer == null) return null;
            if (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        }

        static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
