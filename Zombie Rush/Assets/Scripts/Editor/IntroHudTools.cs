using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Effects;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > UI > Build Intro Camera HUD: builds the night-vision camera feed into the level's IntroCanvas
    /// (IntroOverlay): frame corners (no crosshair in the middle), REC, feed name, clock, telemetry and status in Share Tech Mono,
    /// scanlines and a static layer; restyles the radio caption (Share Tech Mono, bottom left) and the orders (Black Ops
    /// One stencil). Everything lands in the scene as ordinary UI (all sizes by anchors), so it can be tuned by hand
    /// afterwards; running it again rebuilds CamHUD and re-applies the text styles. Saves the scene.
    static class IntroHudTools
    {
        const string Folder = "Assets/UI/Intro";
        const string ScanPath = Folder + "/Intro_Scanlines.png", NoisePath = Folder + "/Intro_Static.png";
        const string MonoFont = "Assets/UI/Fonts/ShareTechMono-Regular.ttf", StencilFont = "Assets/UI/Fonts/BlackOpsOne-Regular.ttf";
        static readonly Color Hud = new Color(0.78f, 1f, 0.82f, 0.92f);

        [MenuItem("Zombie Rush/UI/Build Intro Camera HUD")]
        public static void Build() => Debug.Log(Run());

        public static string Run()
        {
            var overlay = Object.FindAnyObjectByType<IntroOverlay>(FindObjectsInactive.Include);
            if (overlay == null) return "Intro HUD: no IntroOverlay (IntroCanvas) in the open scene.";
            var mono = AssetDatabase.LoadAssetAtPath<Font>(MonoFont);
            var stencil = AssetDatabase.LoadAssetAtPath<Font>(StencilFont);
            if (mono == null || stencil == null) return $"Intro HUD: fonts missing ({MonoFont}, {StencilFont}).";
            var scan = MakeTexture(ScanPath, 4, 3, (x, y) => y == 0 ? new Color(0f, 0f, 0f, 1f) : new Color(0f, 0f, 0f, 0f), FilterMode.Point);
            var rng = new System.Random(47);
            var noise = MakeTexture(NoisePath, 256, 256, (x, y) => { float g = (float)rng.NextDouble(); return new Color(g, g, g, 1f); }, FilterMode.Bilinear);

            Undo.RegisterFullObjectHierarchyUndo(overlay.gameObject, "Build intro camera HUD");
            var root = overlay.transform;
            var old = root.Find("CamHUD");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // under the fader, so a black screen covers it; the words stay above
            var hud = Rect("CamHUD", root, 0f, 0f, 1f, 1f);
            int faderIndex = overlay.fader != null ? overlay.fader.transform.GetSiblingIndex() : 0;
            hud.SetSiblingIndex(faderIndex);

            var scanImg = Rect("Scanlines", hud, 0f, 0f, 1f, 1f).gameObject.AddComponent<RawImage>();
            scanImg.texture = scan; scanImg.color = new Color(1f, 1f, 1f, 0.28f); scanImg.raycastTarget = false;

            // corner brackets: a short bar along each edge from every corner
            const float ix = 0.03f, iy = 0.05f, lx = 0.06f, ly = 0.1f, tx = 0.0035f, ty = 0.006f;
            for (int c = 0; c < 4; c++)
            {
                bool right = (c & 1) == 1, top = (c & 2) == 2;
                float x0 = right ? 1f - ix : ix, y0 = top ? 1f - iy : iy;
                float sx = right ? -1f : 1f, sy = top ? -1f : 1f;
                Bar($"Corner{c}_H", hud, x0, y0, x0 + sx * lx, y0 + sy * ty);
                Bar($"Corner{c}_V", hud, x0, y0, x0 + sx * tx, y0 + sy * ly);
            }

            var dot = Rect("RecDot", hud, 0.045f, 0.877f, 0.057f, 0.907f).gameObject.AddComponent<Image>();
            dot.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            dot.color = new Color(1f, 0.2f, 0.15f, 1f); dot.raycastTarget = false;
            var fit = dot.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 1f;
            Label("Rec", hud, mono, "REC", TextAnchor.MiddleLeft, 0.062f, 0.872f, 0.11f, 0.912f, new Color(1f, 0.3f, 0.25f, 1f));
            var feedLabel = Label("FeedLabel", hud, mono, "HAWK 4-7 // DOOR CAM", TextAnchor.MiddleLeft, 0.115f, 0.872f, 0.55f, 0.912f, Hud);
            var clock = Label("Clock", hud, mono, "DAY 47  23:47:12", TextAnchor.MiddleRight, 0.55f, 0.872f, 0.955f, 0.912f, Hud);
            var telemetry = Label("Telemetry", hud, mono, "ALT 026M   SPD 098KM/H   HDG 274", TextAnchor.MiddleLeft, 0.045f, 0.075f, 0.6f, 0.11f, Hud);
            var status = Label("Status", hud, mono, "NV GEN3   ZOOM x1", TextAnchor.MiddleRight, 0.6f, 0.075f, 0.955f, 0.11f, Hud);

            var staticImg = Rect("Static", hud, 0f, 0f, 1f, 1f).gameObject.AddComponent<RawImage>();
            staticImg.texture = noise; staticImg.color = new Color(1f, 1f, 1f, 0f); staticImg.raycastTarget = false;
            staticImg.gameObject.SetActive(false);

            // no logo card after the landing (an earlier build added one): take it out
            var oldLogo = root.Find("EndLogo");
            if (oldLogo != null) Object.DestroyImmediate(oldLogo.gameObject);

            // the words: radio lines bottom left in the feed's mono, the orders in stencil on black
            Restyle(overlay.caption, mono, 38, TextAnchor.LowerLeft, 0.045f, 0.13f, 0.8f, 0.24f, new Color(0.86f, 1f, 0.88f, 1f), true);
            Restyle(overlay.orders, stencil, 74, TextAnchor.MiddleCenter, 0.05f, 0.5f, 0.95f, 0.62f, new Color(0.95f, 0.95f, 0.92f, 1f), false);
            Restyle(overlay.ordersSub, mono, 34, TextAnchor.MiddleCenter, 0.05f, 0.42f, 0.95f, 0.49f, new Color(0.7f, 1f, 0.76f, 1f), false);
            Restyle(overlay.skipHint, mono, 24, TextAnchor.MiddleCenter, 0.35f, 0.03f, 0.65f, 0.065f, new Color(0.78f, 1f, 0.82f, 1f), false);

            overlay.camHud = hud.gameObject;
            overlay.scanlines = scanImg;
            overlay.noise = staticImg;
            overlay.feedLabel = feedLabel;
            overlay.clockText = clock;
            overlay.telemetry = telemetry;
            overlay.status = status;
            overlay.recDot = dot;
            hud.gameObject.SetActive(false);   // the intro turns it on
            EditorUtility.SetDirty(overlay);

            var scene = overlay.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Intro HUD: CamHUD built under {overlay.name} ({hud.childCount} parts), captions restyled, scene saved.";
        }

        static RectTransform Rect(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(Mathf.Min(x0, x1), Mathf.Min(y0, y1));
            rt.anchorMax = new Vector2(Mathf.Max(x0, x1), Mathf.Max(y0, y1));
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static void Bar(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            var img = Rect(name, parent, x0, y0, x1, y1).gameObject.AddComponent<Image>();
            img.color = Hud; img.raycastTarget = false;
        }

        static Text Label(string name, Transform parent, Font font, string text, TextAnchor align, float x0, float y0, float x1, float y1, Color color)
        {
            var t = Rect(name, parent, x0, y0, x1, y1).gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.alignment = align; t.color = color; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 8; t.resizeTextMaxSize = 34; t.fontSize = 34;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        static void Restyle(Text t, Font font, int size, TextAnchor align, float x0, float y0, float x1, float y1, Color color, bool shadow)
        {
            if (t == null) return;
            Undo.RecordObject(t, "Restyle intro text");
            Undo.RecordObject(t.rectTransform, "Restyle intro text");
            t.font = font; t.fontSize = size; t.alignment = align; t.color = new Color(color.r, color.g, color.b, 0f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = size;
            t.supportRichText = true;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = rt.offsetMax = Vector2.zero;
            var sh = t.GetComponent<Shadow>();
            if (shadow && sh == null) sh = Undo.AddComponent<Shadow>(t.gameObject);
            if (sh != null) { sh.effectColor = new Color(0f, 0.08f, 0.02f, 0.85f); sh.effectDistance = new Vector2(2f, -2f); }
            EditorUtility.SetDirty(t);
        }

        /// A small texture saved as a PNG under Assets/UI/Intro, imported for tiling UI (repeat, no mipmaps).
        static Texture2D MakeTexture(string path, int w, int h, System.Func<int, int, Color> pixel, FilterMode filter)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/UI", "Intro");
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, pixel(x, y));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = filter;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
