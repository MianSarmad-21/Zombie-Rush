using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.UI;
using ZombieRush.UI.Kit;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > UI > Build Workbench Panel: builds the workbench upgrade panel and the HUD "UPGRADE READY" badge
    /// into the level's WorkbenchCanvas (WorkbenchUI), in the Rush paint-and-metal look:
    ///   - left: the gun card: name, upgrades bought, a big picture of the gun (WeaponData.picture) between the
    ///     gun arrows, and its stat bars (damage, fire rate, magazine, reload: grey as it came, gold from upgrades,
    ///     a faint stripe for the next level);
    ///   - right: one card per upgrade line (gun lines, then the survivor lines): icon, name, level pips, the bonus
    ///     now and after the next level, and the buy button with the scrap price; the card glows while affordable;
    ///   - top right the scrap the player has; DONE at the bottom.
    /// All sizes are anchors (scale); the frame keeps its shape on any screen (AspectRatioFitter). Everything lands
    /// in the scene as ordinary UI, so it can be tuned by hand afterwards; running it again rebuilds Panel/Frame and
    /// UpgradeReady. Buttons are copies of the existing DONE button (its StampButton feel). Saves the scene.
    static class WorkbenchPanelTools
    {
        const string Rush = "Assets/UI/Rush/";
        const string Bold = "Assets/UI/Fonts/BarlowCondensed-Bold.ttf", Semi = "Assets/UI/Fonts/BarlowCondensed-SemiBold.ttf",
                     Medium = "Assets/UI/Fonts/BarlowCondensed-Medium.ttf";
        static readonly Color Cream = new Color(0.93f, 0.90f, 0.84f), Gold = new Color(0.94f, 0.78f, 0.37f),
                              Dim = new Color(0.62f, 0.62f, 0.58f), Ink = new Color(1f, 0.92f, 0.8f);
        const float FrameAspect = 1.9f;

        static Font bold, semi, medium;

        [MenuItem("Zombie Rush/UI/Build Workbench Panel")]
        public static void Build() => Debug.Log(Run());

        public static string Run()
        {
            var ui = Object.FindAnyObjectByType<WorkbenchUI>(FindObjectsInactive.Include);
            if (ui == null) return "Workbench panel: no WorkbenchUI (WorkbenchCanvas) in the open scene.";
            var panel = ui.transform.Find("Panel");
            var oldFrame = panel != null ? panel.Find("Frame") : null;
            var template = oldFrame != null ? oldFrame.Find("Done") : null;
            if (panel == null || template == null) return "Workbench panel: WorkbenchCanvas/Panel/Frame/Done (the button template) is missing.";
            bold = AssetDatabase.LoadAssetAtPath<Font>(Bold); semi = AssetDatabase.LoadAssetAtPath<Font>(Semi); medium = AssetDatabase.LoadAssetAtPath<Font>(Medium);
            if (bold == null || semi == null || medium == null) return "Workbench panel: Barlow Condensed fonts missing in Assets/UI/Fonts.";
            foreach (var icon in new[] { "ri_upgrade", "ri_magazine" }) SpriteImport(Rush + "Icons/" + icon + ".png");

            Undo.RegisterFullObjectHierarchyUndo(ui.gameObject, "Build workbench panel");
            // the button template outlives the old frame
            var buttonTemplate = Object.Instantiate(template.gameObject, ui.transform);
            buttonTemplate.name = "ButtonTemplate";
            buttonTemplate.SetActive(false);
            Object.DestroyImmediate(oldFrame.gameObject);

            // ---------------------------------------------------------------- frame
            var area = Rect("Frame", panel, 0.03f, 0.05f, 0.97f, 0.95f);
            var fit = area.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = FrameAspect;
            Sliced("Bg", area, 0f, 0f, 1f, 1f, "Menu/rp_panel", 1f);

            var header = Sliced("Header", area, 0.33f, 0.905f, 0.67f, 0.985f, "Menu/rp_header", 1f).transform;
            Label("Title", header, 0f, 0f, 1f, 1f, "WORKBENCH", bold, 54, Cream, TextAnchor.MiddleCenter);

            var scrap = Rect("Scrap", area, 0.765f, 0.905f, 0.975f, 0.975f);
            Sliced("Plate", scrap, 0f, 0f, 1f, 1f, "Sprites/rp_tag", 1f);
            Icon("Icon", scrap, 0.14f, 0.2f, 0.26f, 0.8f, "Icons/ri_scrap", Gold);
            var scrapValue = Label("Value", scrap, 0.29f, 0.05f, 0.95f, 0.95f, "0 SCRAP", bold, 36, Cream, TextAnchor.MiddleLeft);

            // ---------------------------------------------------------------- left: the gun card
            var gun = Sliced("GunCard", area, 0.025f, 0.12f, 0.49f, 0.885f, "Sprites/rp_weapon", 1f).transform;
            var gunName = Label("GunName", gun, 0.05f, 0.865f, 0.95f, 0.975f, "PISTOL", bold, 60, Cream, TextAnchor.MiddleCenter);
            var gunLevel = Label("GunLevel", gun, 0.05f, 0.80f, 0.95f, 0.87f, "UPGRADES 0/10", semi, 28, Gold, TextAnchor.MiddleCenter);
            var glow = Image("PictureGlow", gun, 0.12f, 0.45f, 0.88f, 0.80f, Sprite("Sprites/rn_pill_bg"), new Color(Gold.r, Gold.g, Gold.b, 0.09f));
            glow.raycastTarget = false;
            var picture = Image("Picture", gun, 0.13f, 0.44f, 0.87f, 0.80f, null, Color.white);
            picture.preserveAspect = true; picture.raycastTarget = false;
            var prev = Button(buttonTemplate, "PrevGun", gun, 0.025f, 0.55f, 0.11f, 0.70f, "Menu/rp_button", "Icons/ri_back", null, false);
            var next = Button(buttonTemplate, "NextGun", gun, 0.89f, 0.55f, 0.975f, 0.70f, "Menu/rp_button", "Icons/ri_back", null, true);
            var gunCount = Label("GunCount", gun, 0.40f, 0.395f, 0.60f, 0.445f, "1 / 2", semi, 26, Dim, TextAnchor.MiddleCenter);

            var stats = Rect("Stats", gun, 0.06f, 0.04f, 0.94f, 0.38f);
            var bars = new WeaponStatBarUI[4];
            var kinds = new[] { GunStat.Damage, GunStat.FireRate, GunStat.Magazine, GunStat.Reload };
            for (int i = 0; i < 4; i++)
            {
                float y1 = 1f - i * 0.25f, y0 = y1 - 0.21f;
                var row = Rect("Stat_" + kinds[i], stats, 0f, y0, 1f, y1);
                var bar = row.gameObject.AddComponent<WeaponStatBarUI>();
                bar.stat = kinds[i];
                bar.label = Label("Label", row, 0f, 0f, 0.30f, 1f, kinds[i].ToString().ToUpperInvariant(), semi, 30, Cream, TextAnchor.MiddleLeft);
                var track = Rect("Bar", row, 0.31f, 0.2f, 0.83f, 0.8f);
                Image("Back", track, 0f, 0f, 1f, 1f, Sprite("Sprites/rn_bar_fill"), new Color(0f, 0f, 0f, 0.92f)).type = UnityEngine.UI.Image.Type.Sliced;
                bar.nextFill = Fill("Next", track, new Color(Gold.r, Gold.g, Gold.b, 0.4f));
                bar.upgradedFill = Fill("Upgraded", track, Gold);
                bar.baseFill = Fill("Base", track, Cream);
                Sliced("Frame", track, 0f, 0f, 1f, 1f, "Sprites/rn_bar_frame", 1f).color = new Color(1f, 1f, 1f, 0.55f);
                bar.valueText = Label("Value", row, 0.85f, 0f, 1f, 1f, "0", bold, 32, Cream, TextAnchor.MiddleRight);
                bars[i] = bar;
            }

            // ---------------------------------------------------------------- right: the upgrade cards
            var cards = Rect("Upgrades", area, 0.51f, 0.12f, 0.975f, 0.885f);
            Section("GunSection", cards, 0.935f, 1f, "GUN UPGRADES");
            var rows = new UpgradeRowUI[5];
            var lines = new[] { UpgradeStat.Damage, UpgradeStat.Magazine, UpgradeStat.Reload, UpgradeStat.Health, UpgradeStat.Scavenger };
            var icons = new[] { "Icons/ri_skull", "Icons/ri_magazine", "Icons/ri_reload", "Icons/ri_shield", "Icons/ri_scrap" };
            float[] tops = { 0.92f, 0.745f, 0.57f, 0.33f, 0.155f };
            const float cardHeight = 0.155f;
            Section("SurvivorSection", cards, 0.35f, 0.415f, "SURVIVOR");
            var eco = EconomyConfig.Current;
            for (int i = 0; i < 5; i++)
                rows[i] = Card(buttonTemplate, cards, lines[i], icons[i], eco.Track(lines[i]).label, tops[i] - cardHeight, tops[i]);

            var done = Button(buttonTemplate, "Done", area, 0.41f, 0.02f, 0.59f, 0.105f, "Menu/rp_button", "Icons/ri_check", "DONE", false);
            ButtonStyleTools.Apply(done.transform.Find("Content/Paint").GetComponent<Image>(), ButtonStyleTools.Gold);   // the orange plate is retired

            // ---------------------------------------------------------------- hook it up
            ui.gunName = gunName;
            ui.gunIcon = null;
            ui.gunPicture = picture;
            ui.gunLevelText = gunLevel;
            ui.gunCountText = gunCount;
            ui.scrapText = scrapValue;
            ui.prevGun = prev; ui.nextGun = next; ui.closeButton = done;
            ui.rows = rows;
            ui.statBars = bars;
            EditorUtility.SetDirty(ui);

            // ---------------------------------------------------------------- the HUD badge
            var oldBadge = ui.transform.Find("UpgradeReady");
            if (oldBadge != null) Object.DestroyImmediate(oldBadge.gameObject);
            var ready = Rect("UpgradeReady", ui.transform, 0f, 0f, 1f, 1f);
            ready.SetSiblingIndex(0);   // under the prompt and the panel
            var readyUi = ready.gameObject.AddComponent<UpgradeReadyUI>();
            // next to the scrap counter (top left): clear of the touch buttons on the right and the joystick
            // a compact dark plate with a thin gold outline (the HUD's metal look, not the loud orange button), the text
            // kept well inside the frame
            var badge = Rect("Badge", ready, 0.115f, 0.728f, 0.265f, 0.8f);
            var badgeGlow = Sliced("Glow", badge, -0.03f, -0.1f, 1.03f, 1.1f, "Menu/rn_button_line_glow", 2f);
            badgeGlow.color = Gold; badgeGlow.raycastTarget = false;
            Sliced("Bg", badge, 0f, 0f, 1f, 1f, "Menu/rp_button", 2f).raycastTarget = false;
            var badgeLine = Sliced("Line", badge, 0.012f, 0.07f, 0.988f, 0.93f, "Menu/rn_button_line", 2f);
            badgeLine.color = new Color(Gold.r, Gold.g, Gold.b, 0.85f); badgeLine.raycastTarget = false;
            Icon("Icon", badge, 0.06f, 0.22f, 0.17f, 0.78f, "Icons/ri_upgrade", Gold);
            var readyTitle = Label("Title", badge, 0.21f, 0.5f, 0.93f, 0.84f, "UPGRADE READY", bold, 38, Gold, TextAnchor.MiddleLeft);
            readyUi.hintText = Label("Hint", badge, 0.21f, 0.18f, 0.93f, 0.47f, "AT THE BASE WORKBENCH", semi, 24, new Color(1f, 0.95f, 0.85f, 0.75f), TextAnchor.MiddleLeft);
            foreach (var tx in new[] { readyTitle, readyUi.hintText })
            {
                // one line each, shrunk to fit the small badge (never wrapped onto the other line)
                tx.raycastTarget = false; tx.resizeTextMinSize = 6;
                tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Truncate;
            }
            readyUi.badge = badge; readyUi.glow = badgeGlow;
            readyUi.glowRange = new Vector2(0f, 0.25f); readyUi.scaleRange = new Vector2(1f, 1.03f);
            badge.gameObject.SetActive(false);
            EditorUtility.SetDirty(readyUi);

            Object.DestroyImmediate(buttonTemplate);
            EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
            EditorSceneManager.SaveScene(ui.gameObject.scene);
            return $"Workbench panel: built in {ui.gameObject.scene.name} (gun card, {bars.Length} stat bars, {rows.Length} upgrade cards, UPGRADE READY badge); scene saved.";
        }

        // ---------------------------------------------------------------- pieces

        /// An upgrade card: icon tile, name and level, pips, the bonus now > next, the buy button; glows while affordable.
        static UpgradeRowUI Card(GameObject template, Transform parent, UpgradeStat stat, string icon, string title, float y0, float y1)
        {
            var card = Rect("Card_" + stat, parent, 0f, y0, 1f, y1);
            var row = card.gameObject.AddComponent<UpgradeRowUI>();
            row.stat = stat;
            var glow = Sliced("Glow", card, -0.012f, -0.08f, 1.012f, 1.08f, "Menu/rn_row_line_glow", 1.6f);
            glow.color = Gold; glow.raycastTarget = false;
            row.readyGlow = glow;
            Sliced("Bg", card, 0f, 0f, 1f, 1f, "Menu/rp_row", 1.6f);
            var tile = Image("Tile", card, 0.015f, 0.1f, 0.125f, 0.9f, Sprite("Sprites/rp_square"), Color.white);
            tile.preserveAspect = true;
            Icon("Icon", tile.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f, icon, Cream);
            row.label = Label("Label", card, 0.145f, 0.5f, 0.47f, 0.95f, title, bold, 36, Cream, TextAnchor.MiddleLeft);
            row.levelText = Label("Level", card, 0.47f, 0.5f, 0.685f, 0.95f, "LV 0/4", semi, 26, Dim, TextAnchor.MiddleRight);
            var pips = Rect("Pips", card, 0.145f, 0.14f, 0.325f, 0.44f);
            row.pips = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var pip = Image("Pip" + i, pips, i * 0.2f, 0.1f, i * 0.2f + 0.16f, 0.9f, Sprite("Sprites/rn_bar_fill"), Color.white);
                pip.type = UnityEngine.UI.Image.Type.Sliced; pip.pixelsPerUnitMultiplier = 2f;
                row.pips[i] = pip;
            }
            row.effectText = Label("Effect", card, 0.34f, 0.08f, 0.685f, 0.5f, "+0%  >  +25%", semi, 28, Cream, TextAnchor.MiddleRight);
            var buy = Button(template, "Buy", card, 0.70f, 0.12f, 0.985f, 0.88f, "Menu/rp_button", "Icons/ri_scrap", "100", false);
            ButtonStyleTools.Apply(buy.transform.Find("Content/Paint").GetComponent<Image>(), ButtonStyleTools.Gold);
            row.buyButton = buy;
            row.costText = buy.transform.Find("Content/Label").GetComponent<Text>();
            return row;
        }

        /// A section title with a gold line under it.
        static void Section(string name, Transform parent, float y0, float y1, string text)
        {
            var s = Rect(name, parent, 0f, y0, 1f, y1);
            Label("Title", s, 0.01f, 0.1f, 0.6f, 1f, text, bold, 32, Gold, TextAnchor.MiddleLeft);
            Image("Line", s, 0f, 0f, 1f, 0.06f, null, new Color(Gold.r, Gold.g, Gold.b, 0.55f)).raycastTarget = false;
        }

        /// A copy of the DONE button, restyled: paint, icon, and a label (or none: the icon fills the button).
        static Button Button(GameObject template, string name, Transform parent, float x0, float y0, float x1, float y1,
                             string paint, string icon, string label, bool flipIcon)
        {
            var go = Object.Instantiate(template, parent);
            go.name = name; go.SetActive(true);
            var rt = (RectTransform)go.transform;
            Anchor(rt, x0, y0, x1, y1);
            var content = rt.Find("Content");
            var p = content.Find("Paint").GetComponent<Image>();
            p.sprite = Sprite(paint); p.type = UnityEngine.UI.Image.Type.Sliced;
            var ic = content.Find("Icon").GetComponent<Image>();
            ic.sprite = Sprite(icon); ic.preserveAspect = true;
            var lb = content.Find("Label").GetComponent<Text>();
            if (string.IsNullOrEmpty(label))
            {
                Object.DestroyImmediate(lb.gameObject);
                Anchor(ic.rectTransform, 0.25f, 0.2f, 0.75f, 0.8f);
            }
            else
            {
                lb.text = label;
                Anchor(ic.rectTransform, 0.08f, 0.22f, 0.24f, 0.78f);
                Anchor(lb.rectTransform, 0.26f, 0f, 0.94f, 1f);
                lb.alignment = TextAnchor.MiddleCenter;
            }
            if (flipIcon) ic.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            return b;
        }

        static Image Fill(string name, Transform parent, Color color)
        {
            var img = Image(name, parent, 0.012f, 0.14f, 0.988f, 0.86f, Sprite("Sprites/rn_bar_fill"), color);
            img.type = UnityEngine.UI.Image.Type.Filled; img.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            img.fillOrigin = 0; img.fillAmount = 0.5f; img.raycastTarget = false;
            return img;
        }

        static Image Sliced(string name, Transform parent, float x0, float y0, float x1, float y1, string sprite, float ppu)
        {
            var img = Image(name, parent, x0, y0, x1, y1, Sprite(sprite), Color.white);
            img.type = UnityEngine.UI.Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppu;
            return img;
        }

        static Image Icon(string name, Transform parent, float x0, float y0, float x1, float y1, string sprite, Color color)
        {
            var img = Image(name, parent, x0, y0, x1, y1, Sprite(sprite), color);
            img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }

        static Image Image(string name, Transform parent, float x0, float y0, float x1, float y1, Sprite sprite, Color color)
        {
            var img = Rect(name, parent, x0, y0, x1, y1).gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color;
            return img;
        }

        static Text Label(string name, Transform parent, float x0, float y0, float x1, float y1, string text, Font font, int size, Color color, TextAnchor align)
        {
            var t = Rect(name, parent, x0, y0, x1, y1).gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = align; t.text = text;
            t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(10, size / 2); t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(1.5f, -2f);
            return t;
        }

        static RectTransform Rect(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Anchor(rt, x0, y0, x1, y1);
            return rt;
        }

        static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
        }

        static Sprite Sprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(Rush + path + ".png");

        /// The new Rush icons import like the rest of the set (sprite, see-through, no mipmaps).
        static void SpriteImport(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null || ti.textureType == TextureImporterType.Sprite) return;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }
    }
}
