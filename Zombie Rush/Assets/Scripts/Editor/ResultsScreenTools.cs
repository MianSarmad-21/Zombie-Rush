using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.UI;

namespace ZombieRush.EditorTools
{
    /// Builds the animated results screen into GameOverCanvas/GameOver (Zombie Rush > UI > Build Results Screen):
    /// the painted lobby city as backdrop under a dark tint, a full-screen skip catcher, the rank stage (header, rays,
    /// badge, flash, banner, rank-point bar; it starts big in the centre and ResultsScreenUI moves it to the left),
    /// the title block top left, four stat cards and the total on the right, and a button row bottom right: REVIVE
    /// (a copy of TRY AGAIN), TRY AGAIN and MAIN MENU (the existing buttons moved in), in the dark plate style of
    /// ButtonStyleTools. Layout is anchors only (shares of the screen); square parts keep their shape
    /// with AspectRatioFitter. The old single-column rows and title are hidden (not deleted), the old ScoreTallyUI and
    /// RankResultUI switched off (ResultsScreenUI does their work). Running it again rebuilds only the Results object.
    static class ResultsScreenTools
    {
        const string ConfigPath = "Assets/Data/ResultsScreenConfig.asset";
        const string Backdrop = "Assets/UI/Lobby/lobby_bg_city.png";
        static readonly Color ReviveGreen = new Color(0.45f, 0.9f, 0.5f, 1f);
        const string Sprites = "Assets/UI/Rush/Sprites", Menu = "Assets/UI/Rush/Menu", Icons = "Assets/UI/Rush/Icons";
        static readonly string[] OldParts = { "Frame", "TitleRoot", "Rating", "Row_Wave", "Row_Score", "Row_Kills", "Row_Headshots", "Row_Scrap", "Row_Coins", "Row_Best", "Row_Rank" };
        static readonly string[] CardIcons = { "ri_biohazard", "ri_skull", "ri_aim", "ri_coin" };
        static Font bold, semi;

        [MenuItem("Zombie Rush/UI/Build Results Screen")]
        static void MenuItem() => Debug.Log(Build());

        public static string Build()
        {
            var over = Object.FindAnyObjectByType<GameOverUI>(FindObjectsInactive.Include);
            if (over == null) return "No GameOverUI in the open scene.";
            var cfg = AssetDatabase.LoadAssetAtPath<ResultsScreenConfig>(ConfigPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<ResultsScreenConfig>(); AssetDatabase.CreateAsset(cfg, ConfigPath); }
            bold = FontNamed("BarlowCondensed-Bold"); semi = FontNamed("BarlowCondensed-SemiBold") ?? bold;
            foreach (var n in new[] { "rn_rays", "rn_burst" }) SpriteImport($"{Sprites}/{n}.png");

            var panel = over.transform;
            Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, "Results screen");
            var old = panel.Find("Results");
            if (old != null)
            {
                // the real buttons live inside Results after a build: bring them back out before it goes
                foreach (var b in new[] { over.restartButton, over.menuButton }) if (b != null && b.transform.IsChildOf(old)) b.transform.SetParent(panel, false);
                Object.DestroyImmediate(old.gameObject);
            }
            foreach (var n in OldParts) { var t = panel.Find(n); if (t != null) t.gameObject.SetActive(false); }
            foreach (var comp in panel.GetComponentsInChildren<MonoBehaviour>(true))
                if (comp is ScoreTallyUI || comp is RankResultUI) comp.enabled = false;

            var root = Rect("Results", panel, 0f, 0f, 1f, 1f);
            var ui = root.gameObject.AddComponent<ResultsScreenUI>();
            ui.config = cfg;

            // backdrop: the lobby's painted city, covering the screen, under a dark tint
            var back = Img("Backdrop", root, Backdrop, 0f, 0f, 1f, 1f, Color.white, false);
            var env = back.gameObject.AddComponent<AspectRatioFitter>(); env.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            env.aspectRatio = back.sprite != null ? back.sprite.rect.width / back.sprite.rect.height : 16f / 9f;
            ui.backdrop = back.rectTransform;
            Img("Tint", root, null, 0f, 0f, 1f, 1f, cfg.backdropTint, false);
            Img("Vignette", root, $"{Sprites}/rn_burst.png", -0.2f, -0.6f, 1.2f, 1.6f, new Color(0.55f, 0.08f, 0.04f, 0.18f), false);

            // skip catcher (under the content)
            var catcher = Rect("SkipCatcher", root, 0f, 0f, 1f, 1f);
            catcher.gameObject.AddComponent<EmptyGraphic>();
            ui.skipCatcher = catcher.gameObject.AddComponent<Button>();
            ui.skipCatcher.transition = Selectable.Transition.None;

            // 1. title block
            var tb = Rect("TitleBlock", root, 0.04f, 0.71f, 0.49f, 0.95f);
            tb.pivot = new Vector2(0f, 0.5f); Anchor(tb, 0.04f, 0.71f, 0.49f, 0.95f);
            ui.titleBlock = tb;
            ui.titleGroup = tb.gameObject.AddComponent<CanvasGroup>();
            ui.title = Label("Title", tb, 0f, 0.42f, 1f, 1f, cfg.title, bold, 150, new Color(1f, 0.36f, 0.22f), TextAnchor.LowerLeft, true);
            ui.subtitle = Label("Subtitle", tb, 0f, 0.22f, 0.8f, 0.42f, "WAVE 0 REACHED", semi, 60, cfg.text, TextAnchor.MiddleLeft, false);
            var tag = Img("DifficultyTag", tb, $"{Sprites}/rn_pill_bg.png", 0f, 0.01f, 0.22f, 0.2f, Color.white, false);
            ui.difficultyTag = tag;
            ui.difficultyText = Label("Text", tag.rectTransform, 0.08f, 0.1f, 0.92f, 0.9f, "MEDIUM", bold, 44, new Color(0.08f, 0.08f, 0.08f), TextAnchor.MiddleCenter, false);
            var best = Rect("NewBest", tb, 0.6f, 0f, 1f, 0.3f);
            best.localRotation = Quaternion.Euler(0f, 0f, 6f);
            Img("Glow", best, $"{Sprites}/rn_pill_bg.png", 0f, 0f, 1f, 1f, new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.25f), false);
            Label("Text", best, 0.05f, 0.05f, 0.95f, 0.95f, cfg.newBest, bold, 60, cfg.gold, TextAnchor.MiddleCenter, true);
            ui.newBest = best;

            // 4. rank panel
            var c0 = ui.stageCentre;
            var rank = Rect("Rank", root, c0.xMin, c0.yMin, c0.xMax, c0.yMax);
            ui.rankStage = rank;
            ui.rankGroup = rank.gameObject.AddComponent<CanvasGroup>();
            Label("Header", rank, 0f, 0.89f, 1f, 1f, cfg.rankHeader, bold, 64, cfg.gold, TextAnchor.MiddleCenter, true);
            var area = Rect("BadgeRoot", rank, 0.12f, 0.33f, 0.88f, 0.88f);
            var fit = area.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 1f;
            ui.badgeRoot = area;
            ui.raysImage = Img("Rays", area, $"{Sprites}/rn_rays.png", -0.35f, -0.35f, 1.35f, 1.35f, cfg.gold, true);
            ui.rays = ui.raysImage.rectTransform;
            ui.glow = Img("Glow", area, $"{Sprites}/rn_burst.png", -0.15f, -0.15f, 1.15f, 1.15f, new Color(1f, 1f, 1f, 0.5f), true);
            ui.badge = Img("Badge", area, $"{Icons}/Ranks/rank_bronze_1.png", 0.06f, 0.06f, 0.94f, 0.94f, Color.white, true);
            ui.flash = Img("Flash", area, $"{Sprites}/rn_burst.png", -0.25f, -0.25f, 1.25f, 1.25f, new Color(1f, 1f, 1f, 0f), true);
            var banner = Rect("Banner", area, -0.3f, 0.36f, 1.3f, 0.64f);
            Img("Plate", banner, $"{Sprites}/rp_plate.png", 0f, 0f, 1f, 1f, Color.white, false);
            ui.bannerText = Label("Text", banner, 0.04f, 0.1f, 0.96f, 0.9f, cfg.rankUp, bold, 90, cfg.gold, TextAnchor.MiddleCenter, true);
            ui.banner = banner;
            ui.rankName = Label("RankName", rank, 0f, 0.21f, 1f, 0.32f, "BRONZE I", bold, 70, Color.white, TextAnchor.MiddleCenter, true);
            var bar = Rect("RpBar", rank, 0.06f, 0.12f, 0.94f, 0.19f);
            Img("Track", bar, $"{Sprites}/rn_bar_fill.png", 0f, 0f, 1f, 1f, new Color(1f, 1f, 1f, 0.12f), false).type = Image.Type.Simple;
            var fill = Img("Fill", bar, $"{Sprites}/rn_bar_fill.png", 0f, 0f, 1f, 1f, cfg.gold, false);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = (int)Image.OriginHorizontal.Left; fill.fillAmount = 0f;
            ui.rpFill = fill;
            Img("Frame", bar, $"{Sprites}/rn_bar_frame.png", 0f, 0f, 1f, 1f, new Color(1f, 1f, 1f, 0.8f), false);
            ui.rpText = Label("RpText", rank, 0.6f, 0.19f, 0.94f, 0.26f, "+0 RP", bold, 48, cfg.up, TextAnchor.MiddleRight, false);
            ui.nextText = Label("NextText", rank, 0.04f, 0.02f, 0.96f, 0.11f, "NEXT", semi, 40, new Color(cfg.text.r, cfg.text.g, cfg.text.b, 0.75f), TextAnchor.MiddleCenter, false);

            // 2. stat cards and 3. total
            var stats = Rect("Stats", root, 0.5f, 0.32f, 0.96f, 0.86f);
            int n4 = 4;
            ui.cards = new RectTransform[n4]; ui.cardGroups = new CanvasGroup[n4]; ui.cardValues = new Text[n4]; ui.cardPoints = new Text[n4];
            for (int i = 0; i < n4; i++)
            {
                float y1 = 1f - i * 0.25f - 0.015f, y0 = 1f - (i + 1) * 0.25f + 0.015f;
                var card = Rect("Card_" + i, stats, 0f, y0, 1f, y1);
                ui.cards[i] = card;
                ui.cardGroups[i] = card.gameObject.AddComponent<CanvasGroup>();
                Img("Bg", card, $"{Menu}/rp_row.png", 0f, 0f, 1f, 1f, Color.white, false, true);
                Img("Icon", card, $"{Icons}/{CardIcons[i]}.png", 0.03f, 0.18f, 0.11f, 0.82f, i == 3 ? cfg.gold : cfg.text, true);
                Label("Label", card, 0.14f, 0.1f, 0.6f, 0.9f, i < cfg.cardLabels.Length ? cfg.cardLabels[i] : "", semi, 46, cfg.text, TextAnchor.MiddleLeft, false);
                ui.cardValues[i] = Label("Value", card, 0.55f, 0.1f, i == 3 ? 0.96f : 0.77f, 0.9f, "0", bold, 58, i == 3 ? cfg.gold : Color.white, TextAnchor.MiddleRight, false);
                ui.cardPoints[i] = i == 3 ? null : Label("Points", card, 0.79f, 0.1f, 0.96f, 0.9f, "", bold, 46, cfg.gold, TextAnchor.MiddleRight, false);
            }
            var total = Rect("Total", root, 0.5f, 0.19f, 0.96f, 0.305f);
            ui.totalGroup = total.gameObject.AddComponent<CanvasGroup>();
            Img("Bg", total, $"{Menu}/rp_row.png", 0f, 0f, 1f, 1f, new Color(1f, 0.92f, 0.75f), false, true);
            Img("Glow", total, $"{Sprites}/rn_pill_bg.png", 0.4f, 0.05f, 1f, 0.95f, new Color(cfg.gold.r, cfg.gold.g, cfg.gold.b, 0.18f), false);
            Label("Label", total, 0.05f, 0.1f, 0.5f, 0.9f, cfg.totalLabel, bold, 64, cfg.gold, TextAnchor.MiddleLeft, false);
            ui.totalValue = Label("Value", total, 0.45f, 0.05f, 0.96f, 0.95f, "0", bold, 96, cfg.gold, TextAnchor.MiddleRight, true);

            // 5. buttons: REVIVE | TRY AGAIN | MAIN MENU (the existing buttons moved in)
            var buttons = Rect("Buttons", root, 0.5f, 0.045f, 0.96f, 0.155f);
            ui.buttons = buttons;
            ui.buttonsGroup = buttons.gameObject.AddComponent<CanvasGroup>();
            Transform replay = over.restartButton != null ? over.restartButton.transform : panel.Find("Replay");
            Transform home = over.menuButton != null ? over.menuButton.transform : panel.Find("Home");
            Move(replay, buttons, 0.34f, 0f, 0.66f, 1f);
            Move(home, buttons, 0.68f, 0f, 1f, 1f);
            if (replay != null)
            {
                Restyle(replay, ButtonStyleTools.Gold);
                var rv = Object.Instantiate(replay.gameObject, buttons);
                rv.name = "Revive";
                rv.transform.SetAsFirstSibling();
                Anchor((RectTransform)rv.transform, 0f, 0f, 0.32f, 1f);
                foreach (var t in rv.GetComponentsInChildren<Text>(true)) t.text = cfg.revive;
                foreach (var im in rv.GetComponentsInChildren<Image>(true)) if (im.name == "Icon") { var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Icons}/ri_heartbeat.png"); if (sp != null) im.sprite = sp; }
                var btn = rv.GetComponent<Button>();
                while (btn.onClick.GetPersistentEventCount() > 0) UnityEditor.Events.UnityEventTools.RemovePersistentListener(btn.onClick, 0);
                Restyle(rv.transform, ReviveGreen);
                ui.reviveButton = btn;
                ui.reviveGroup = rv.AddComponent<CanvasGroup>();
            }
            ui.skipText = Label("SkipHint", root, 0.3f, 0.005f, 0.7f, 0.045f, cfg.skipHint, semi, 34, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter, false);
            var countdown = over.countdownText != null ? over.countdownText.rectTransform : null;
            if (countdown != null) Anchor(countdown, 0.5f, 0.155f, 0.96f, 0.19f);

            over.titleRoot = null;   // ResultsScreenUI brings the title in after the rank stage
            over.stars = new Image[0];
            catcher.SetAsFirstSibling();
            EditorUtility.SetDirty(over); EditorUtility.SetDirty(ui);
            EditorSceneManager.MarkSceneDirty(over.gameObject.scene);
            EditorSceneManager.SaveScene(over.gameObject.scene);
            return "Results screen built on " + panel.name + " (old rows hidden, old tally and rank line switched off); scene saved.";
        }

        // ---------------------------------------------------------------- pieces

        static void Restyle(Transform button, Color accent)
        {
            var paint = button.Find("Content/Paint")?.GetComponent<Image>() ?? button.GetComponent<Image>();
            ButtonStyleTools.Apply(paint, accent);
        }

        static RectTransform Rect(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; Anchor(rt, x0, y0, x1, y1);
            return rt;
        }

        static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Move(Transform t, Transform parent, float x0, float y0, float x1, float y1)
        {
            if (t == null) return;
            t.SetParent(parent, false);
            Anchor((RectTransform)t, x0, y0, x1, y1);
        }

        static Image Img(string name, Transform parent, string sprite, float x0, float y0, float x1, float y1, Color color, bool keepAspect, bool sliced = false)
        {
            var rt = Rect(name, parent, x0, y0, x1, y1);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = string.IsNullOrEmpty(sprite) ? null : AssetDatabase.LoadAssetAtPath<Sprite>(sprite);
            im.color = color; im.preserveAspect = keepAspect; im.raycastTarget = false;
            if (sliced && im.sprite != null && im.sprite.border != Vector4.zero) { im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 1.6f; }
            return im;
        }

        static Text Label(string name, Transform parent, float x0, float y0, float x1, float y1, string text, Font font, int size, Color color, TextAnchor align, bool outline)
        {
            var rt = Rect(name, parent, x0, y0, x1, y1);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.color = color; t.alignment = align; t.raycastTarget = false;
            t.fontSize = size; t.resizeTextForBestFit = true; t.resizeTextMinSize = 8; t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Truncate;
            var sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.7f); sh.effectDistance = new Vector2(2f, -2f);
            if (outline) { var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.85f); o.effectDistance = new Vector2(3f, -3f); }
            return t;
        }

        static Font FontNamed(string name)
        {
            foreach (var g in AssetDatabase.FindAssets($"{name} t:Font"))
            {
                var f = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(g));
                if (f != null && f.name == name) return f;
            }
            return null;
        }

        static void SpriteImport(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.SaveAndReimport();
            }
        }
    }
}
