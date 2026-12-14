using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Cosmetics;
using ZombieRush.UI;
using ZombieRush.Net;

namespace ZombieRush.EditorTools
{
    /// Zombie Rush > UI > Build Store, Battle Pass, Locker: builds the three lobby windows into MainLevel's
    /// LobbyCanvas/Menu from the SKINS window's own parts (frame, header, back button, wallet pill, list), so they
    /// match it; everything is placed by anchors (scale), lists are ScrollRects with their template inside.
    /// Also: the wallet pills show gems and the lobby's wallet opens the GEMS store; two new side tiles (BATTLE PASS,
    /// LOCKER) under the existing ones. Rerunning rebuilds the three windows (hand edits inside them are lost).
    public static class MonetizationUIBuilder
    {
        static Sprite S(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
        static readonly Color Green = new Color(0.55f, 1f, 0.12f), Dim = new Color(0f, 0f, 0f, 0.55f);
        static Text titleTemplate;
        static GameObject buttonTemplate;

        [MenuItem("Zombie Rush/UI/Build Store, Battle Pass, Locker")]
        public static void Build()
        {
            var lobby = GameObject.Find("LobbyCanvas");
            var menu = lobby.transform.Find("Menu");
            var skins = menu.Find("Skins").gameObject;
            titleTemplate = skins.transform.Find("Panel/Header/Title").GetComponent<Text>();
            buttonTemplate = skins.transform.Find("Panel/Back").gameObject;
            var confirm = menu.Find("QuitConfirm").GetComponent<ConfirmDialogUI>();

            foreach (var n in new[] { "Store", "BattlePass", "Locker" })
            {
                var old = menu.Find(n);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            }
            var store = BuildStore(menu, skins);
            var pass = BuildPass(menu, skins, confirm, store);
            var locker = BuildLocker(menu, skins);
            confirm.transform.SetAsLastSibling();                       // the question shows over every window

            // wallets show gems; the lobby's wallet opens the store
            foreach (var w in lobby.GetComponentsInChildren<WalletUI>(true)) ShowGems(w);
            var view = lobby.GetComponent<LobbyView>();
            var topWallet = menu.Find("SafeArea/MainMenu/TopRight/Wallet");
            var wb = topWallet.GetComponent<Button>() ?? Undo.AddComponent<Button>(topWallet.gameObject);
            wb.targetGraphic = topWallet.GetComponent<Image>();
            view.storeButton = wb;
            view.store = store; view.battlePass = pass; view.locker = locker;
            view.lockerButton = SideTile(menu, "Locker", "LOCKER", S("Assets/UI/Outbreak/Icons/ic_star.png"), 0.346f);
            var oldPassTile = menu.Find("SafeArea/MainMenu/SideTiles/BattlePass");
            if (oldPassTile != null) Object.DestroyImmediate(oldPassTile.gameObject);
            view.battlePassButton = PassCard(menu);
            EdgeLayout(menu);
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(lobby.scene);
            EditorSceneManager.SaveScene(lobby.scene);
            Debug.Log("[Zombie Rush] Store, Battle Pass and Locker windows built; MainLevel saved.");
        }

        // ------------------------------------------------------------------ windows
        static GameObject Window(Transform menu, GameObject skins, string name, string title, out Transform panel)
        {
            var go = Object.Instantiate(skins, menu);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Build window");
            Object.DestroyImmediate(go.GetComponent<SkinsMenuUI>());
            panel = go.transform.Find("Panel");
            foreach (var n in new[] { "List", "Tabs", "Preview" }) { var c = panel.Find(n); if (c != null) Object.DestroyImmediate(c.gameObject); }
            panel.Find("Header/Title").GetComponent<Text>().text = title;
            var w = go.AddComponent<MenuWindowUI>();
            w.root = go; w.closeButton = panel.Find("Back").GetComponent<Button>();
            go.transform.SetSiblingIndex(skins.transform.GetSiblingIndex() + 1);
            go.SetActive(false);
            return go;
        }

        const string Art = "Assets/UI/Pass/";
        static Sprite P(string name) => LoadSprite(Art + name + ".png");
        static Sprite PI(string name) => LoadSprite(Art + "Icons/" + name + ".png");
        static Sprite LoadSprite(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single))
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        static Sprite[] Tiles() => new[] { P("tile_common"), P("tile_rare"), P("tile_epic"), P("tile_legendary") };
        static readonly Color Gold = new Color(1f, 0.8f, 0.3f), Soft = new Color(1f, 1f, 1f, 0.72f);

        static StoreMenuUI BuildStore(Transform menu, GameObject skins)
        {
            var go = Window(menu, skins, "Store", "GEMS", out var panel);
            var ui = go.AddComponent<StoreMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            var hero = Img(panel, "Hero", P("header"), 0.22f, 0.765f, 0.8f, 0.885f, Color.white);
            Label(hero, "Title", "GET GEMS", 54, 0.04f, 0.3f, 0.6f, 0.95f, TextAnchor.MiddleLeft, Color.white);
            ui.message = Label(hero, "Message", "UNLOCK THE PREMIUM PASS AND MORE", 24, 0.04f, 0.08f, 0.8f, 0.38f, TextAnchor.MiddleLeft, Green);
            var scroll = List(panel, "Packs", 0.04f, 0.2f, 0.96f, 0.74f, horizontal: true, out var content);
            ui.scroll = scroll; ui.list = content;
            var card = Card(content, "CardTemplate", 250, 0);
            Img(card, "Icon", PI("gems_1"), 0.08f, 0.38f, 0.92f, 0.88f, Color.white).GetComponent<Image>().preserveAspect = true;
            Img(card, "GemMark", PI("gems_1"), 0.12f, 0.27f, 0.28f, 0.37f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(card, "Gems", "100", 50, 0.3f, 0.25f, 0.95f, 0.39f, TextAnchor.MiddleLeft, Color.white);
            var rib = Img(card, "Ribbon", P("ribbon"), -0.04f, 0.86f, 0.7f, 0.97f, Color.white);
            Label(rib, "Badge", "BEST VALUE", 24, 0.08f, 0.05f, 0.9f, 0.95f, TextAnchor.MiddleCenter, new Color(0.12f, 0.07f, 0.01f));
            Btn(card, "Buy", "$0.99", 0.08f, 0.05f, 0.92f, 0.21f);
            ui.cardTemplate = card.gameObject;
            ui.packIcons = new[] { PI("gems_1"), PI("gems_2"), PI("gems_3"), PI("gems_4"), PI("gems_5") };
            var t = Tiles(); ui.packTiles = new[] { t[0], t[1], t[1], t[2], t[3] };

            var ads = Img(panel, "RemoveAds", P("row_premium"), 0.04f, 0.04f, 0.64f, 0.17f, Color.white);
            Img(ads, "Icon", PI("noads"), 0.02f, 0.08f, 0.14f, 0.92f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(ads, "Title", "REMOVE ADS", 40, 0.16f, 0.48f, 0.62f, 0.95f, TextAnchor.MiddleLeft, Color.white);
            Label(ads, "Note", "NO MORE BANNERS. REVIVE ADS STAY OPTIONAL.", 22, 0.16f, 0.06f, 0.66f, 0.48f, TextAnchor.MiddleLeft, Soft);
            var adsBuy = Btn(ads, "Buy", "$2.99", 0.68f, 0.15f, 0.98f, 0.85f);
            ui.removeAdsCard = ads.gameObject; ui.removeAdsButton = adsBuy; ui.removeAdsPrice = adsBuy.GetComponentInChildren<Text>();
            ui.removeAdsOwned = Label(ads, "Owned", "ADS REMOVED", 34, 0.68f, 0.15f, 0.98f, 0.85f, TextAnchor.MiddleCenter, Green).gameObject;
            ui.removeAdsOwned.SetActive(false);
            ui.restoreButton = Btn(panel, "Restore", "RESTORE PURCHASES", 0.68f, 0.06f, 0.96f, 0.15f);
            var busy = Img(panel, "Busy", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0.8f));
            Label(busy, "Text", "TALKING TO THE STORE...", 40, 0f, 0.4f, 1f, 0.6f, TextAnchor.MiddleCenter, Color.white);
            busy.gameObject.SetActive(false);
            ui.busy = busy.gameObject;
            return ui;
        }

        static BattlePassMenuUI BuildPass(Transform menu, GameObject skins, ConfirmDialogUI confirm, StoreMenuUI store)
        {
            var go = Window(menu, skins, "BattlePass", "BATTLE PASS", out var panel);
            var ui = go.AddComponent<BattlePassMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            ui.confirm = confirm; ui.store = store;
            var hero = Img(panel, "Hero", P("header"), 0.22f, 0.765f, 0.8f, 0.885f, Color.white);
            ui.seasonTitle = Label(hero, "SeasonTitle", "TOXIC OUTBREAK", 58, 0.03f, 0.32f, 0.62f, 0.98f, TextAnchor.MiddleLeft, Green);
            ui.seasonSubtitle = Label(hero, "SeasonSubtitle", "SEASON 1", 26, 0.03f, 0.1f, 0.3f, 0.38f, TextAnchor.MiddleLeft, Color.white);
            ui.timeLeft = Label(hero, "TimeLeft", "ENDS IN 60D", 26, 0.3f, 0.1f, 0.7f, 0.38f, TextAnchor.MiddleLeft, Soft);

            var tierBadge = Img(panel, "TierBadge", P("node_on"), 0.04f, 0.645f, 0.1f, 0.755f, Color.white);
            tierBadge.GetComponent<Image>().preserveAspect = true;
            ui.tierNumber = Label(tierBadge, "Number", "0", 44, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, new Color(0.12f, 0.07f, 0.01f));
            ui.tierText = Label(panel, "Tier", "TIER 0/50", 36, 0.11f, 0.7f, 0.3f, 0.755f, TextAnchor.MiddleLeft, Color.white);
            ui.xpText = Label(panel, "Xp", "0 / 1,000 XP", 24, 0.11f, 0.645f, 0.3f, 0.7f, TextAnchor.MiddleLeft, Soft);
            var bar = Img(panel, "XpBar", P("track"), 0.3f, 0.685f, 0.6f, 0.715f, new Color(1, 1, 1, 0.15f));
            var fill = Img(bar, "Fill", P("track"), 0f, 0f, 1f, 1f, Green).GetComponent<Image>();
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0.3f;
            ui.xpFill = fill;
            ui.boostText = Label(panel, "Boost", "", 22, 0.3f, 0.645f, 0.6f, 0.68f, TextAnchor.MiddleLeft, new Color(0.6f, 1f, 0.2f));

            var prem = Btn(panel, "Premium", "UNLOCK PREMIUM", 0.62f, 0.67f, 0.96f, 0.755f);
            Img(prem.transform, "Crown", PI("premium"), 0.02f, 0.05f, 0.16f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            var pl = prem.GetComponentInChildren<Text>(); pl.rectTransform.anchorMin = new Vector2(0.17f, 0); pl.rectTransform.anchorMax = new Vector2(0.68f, 1);
            Img(prem.transform, "Gem", PI("gems_1"), 0.69f, 0.12f, 0.8f, 0.88f, Color.white).GetComponent<Image>().preserveAspect = true;
            ui.premiumPrice = Label(prem.transform, "Price", "950", 34, 0.81f, 0f, 0.98f, 1f, TextAnchor.MiddleLeft, Color.white);
            ui.premiumButton = prem;
            var owned = Img(panel, "PremiumOwned", P("row_premium"), 0.62f, 0.67f, 0.96f, 0.755f, Color.white);
            Img(owned, "Crown", PI("premium"), 0.02f, 0.05f, 0.16f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(owned, "Text", "PREMIUM ACTIVE", 34, 0.18f, 0f, 0.98f, 1f, TextAnchor.MiddleLeft, Gold);
            ui.premiumOwned = owned.gameObject; ui.premiumOwned.SetActive(false);
            ui.claimAllButton = Btn(panel, "ClaimAll", "CLAIM ALL", 0.62f, 0.6f, 0.96f, 0.655f);

            // row labels: a band per row behind the list, with its name
            var freeRow = Img(panel, "FreeRow", P("row_free"), 0.04f, 0.33f, 0.96f, 0.575f, Color.white);
            Label(freeRow, "Label", "FREE", 26, 0.005f, 0.4f, 0.07f, 0.6f, TextAnchor.MiddleCenter, Soft);
            var premRow = Img(panel, "PremiumRow", P("row_premium"), 0.04f, 0.05f, 0.96f, 0.315f, Color.white);
            Img(premRow, "Crown", PI("premium"), 0.008f, 0.55f, 0.062f, 0.9f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(premRow, "Label", "PREMIUM", 22, 0.003f, 0.3f, 0.07f, 0.5f, TextAnchor.MiddleCenter, Gold);
            var scroll = List(panel, "Tiers", 0.11f, 0.05f, 0.96f, 0.64f, horizontal: true, out var content, clear: true);
            ui.scroll = scroll; ui.list = content;
            var col = Card(content, "TierTemplate", 170, 0, plate: false);
            Img(col, "Track", P("track"), 0f, 0.905f, 1f, 0.935f, Color.white);
            Img(col, "Node", P("node_off"), 0.3f, 0.87f, 0.7f, 0.97f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(col.Find("Node"), "Number", "1", 30, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, Color.white);
            PassCard(col, "Free", 0.47f, 0.85f);
            PassCard(col, "Premium", 0.01f, 0.41f);
            ui.tierTemplate = col.gameObject;
            ui.coinsIcon = ui.coinsBigIcon = S("Assets/UI/Rush/Icons/ri_coin.png");   // the same coin as the lobby wallet
            ui.boostIcon = PI("xpboost");
            ui.rarityTiles = Tiles(); ui.freeTile = P("tile_common"); ui.premiumTile = P("tile_premium");
            ui.nodeOn = P("node_on"); ui.nodeOff = P("node_off");
            ui.reachedColor = Gold;
            return ui;
        }

        static void PassCard(RectTransform col, string name, float y0, float y1)
        {
            var c = Img(col, name, P("tile_common"), 0.07f, y0, 0.93f, y1, Color.white);
            Img(c, "Glow", P("ready"), -0.09f, -0.07f, 1.09f, 1.07f, Gold);
            Img(c, "Icon", null, 0.08f, 0.3f, 0.92f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(c, "Name", "", 20, 0.04f, 0.1f, 0.96f, 0.28f, TextAnchor.MiddleCenter, Color.white);
            Label(c, "Amount", "", 17, 0.04f, 0.0f, 0.96f, 0.11f, TextAnchor.MiddleCenter, Soft);
            Img(c, "Dim", P("dim"), 0f, 0f, 1f, 1f, Color.white);
            Img(c, "Lock", PI("lock"), 0.62f, 0.74f, 0.96f, 0.98f, Color.white).GetComponent<Image>().preserveAspect = true;
            Img(c, "Check", PI("check"), 0.64f, 0.76f, 0.96f, 0.98f, Color.white).GetComponent<Image>().preserveAspect = true;
            var claim = Img(c, "Claim", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0));
            claim.GetComponent<Image>().raycastTarget = true;
            claim.gameObject.AddComponent<Button>().targetGraphic = claim.GetComponent<Image>();
        }

        static LockerMenuUI BuildLocker(Transform menu, GameObject skins)
        {
            var go = Window(menu, skins, "Locker", "LOCKER", out var panel);
            var ui = go.AddComponent<LockerMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            var tabsRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(panel, false);
            Anchor((RectTransform)tabsRow.transform, 0.22f, 0.79f, 0.8f, 0.88f);
            var hl = tabsRow.GetComponent<HorizontalLayoutGroup>(); hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.spacing = 12;
            var kinds = new[] { (CosmeticKind.Badge, "BADGES"), (CosmeticKind.Banner, "BANNERS"), (CosmeticKind.TurretSkin, "TURRET"), (CosmeticKind.GrenadeSkin, "GRENADE") };
            ui.tabs = new LockerMenuUI.Tab[kinds.Length];
            var selSprite = skins.transform.Find("Panel/Tabs/Tab_pistol/Selected").GetComponent<Image>().sprite;
            for (int i = 0; i < kinds.Length; i++)
            {
                var b = Btn(tabsRow.transform, "Tab_" + kinds[i].Item2, kinds[i].Item2, 0, 0, 1, 1);
                var sel = Img(b.transform, "Selected", selSprite, 0f, 0f, 1f, 1f, Green);
                sel.GetComponent<Image>().type = Image.Type.Sliced;
                ui.tabs[i] = new LockerMenuUI.Tab { kind = kinds[i].Item1, button = b, selected = sel.gameObject };
            }
            var scroll = List(panel, "Items", 0.04f, 0.05f, 0.96f, 0.76f, horizontal: false, out var content, grid: true, clear: true);
            ui.scroll = scroll; ui.list = content;
            var card = Card(content, "CardTemplate", 0, 0);
            Img(card, "Icon", null, 0.08f, 0.3f, 0.92f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(card, "Name", "", 24, 0.04f, 0.13f, 0.96f, 0.29f, TextAnchor.MiddleCenter, Color.white);
            Label(card, "Rarity", "", 20, 0.04f, 0.02f, 0.96f, 0.14f, TextAnchor.MiddleCenter, Color.white);
            Img(card, "Lock", PI("lock"), 0.66f, 0.76f, 0.96f, 0.98f, Color.white).GetComponent<Image>().preserveAspect = true;
            Img(card, "Worn", PI("check"), 0.66f, 0.76f, 0.96f, 0.98f, Color.white).GetComponent<Image>().preserveAspect = true;
            var bt = Img(card, "Button", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0));
            bt.GetComponent<Image>().raycastTarget = true;
            bt.gameObject.AddComponent<Button>().targetGraphic = bt.GetComponent<Image>();
            ui.cardTemplate = card.gameObject;
            ui.rarityTiles = Tiles();
            ui.defaultIcons = new[] { S("Assets/UI/Outbreak/Icons/ic_star_empty.png"), S("Assets/UI/Outbreak/Icons/ic_star_empty.png"),
                S("Assets/UI/Outbreak/Icons/ic_turret.png"), S("Assets/UI/Outbreak/Icons/ic_grenade.png") };
            return ui;
        }


        // ------------------------------------------------------------------ lobby: everything flush to the screen edges
        static void Edge(Transform t, float ax, float y0, float y1, float px, float py)
        {
            var rt = t as RectTransform; if (rt == null) return;
            Undo.RecordObject(rt, "Lobby layout");
            var w = rt.rect.width;
            rt.pivot = new Vector2(px, py);
            rt.anchorMin = new Vector2(ax, y0); rt.anchorMax = new Vector2(ax, y1);
            rt.anchoredPosition = Vector2.zero;
        }

        /// Profile top-left, wallet + settings top-right, START bottom-right, the left tiles on the left edge (spaced so
        /// their labels never meet), the ad space and the battle pass card on the right above START.
        static void EdgeLayout(Transform menu)
        {
            var mm = menu.Find("SafeArea/MainMenu");
            Edge(mm.Find("ProfileBanner"), 0f, 0.85f, 1f, 0f, 1f);
            Edge(mm.Find("TopRight"), 1f, 0.87f, 1f, 1f, 1f);
            Edge(mm.Find("StartGame"), 1f, 0f, 0.17f, 1f, 0f);
            Edge(mm.Find("AdSlot"), 1f, 0.19f, 0.29f, 1f, 0f);
            Edge(mm.Find("BattlePassCard"), 1f, 0.32f, 0.54f, 1f, 0f);
            var tiles = mm.Find("SideTiles");
            string[] names = { "Leaderboard", "Skins", "Locker", "Credits" };
            float top = 0.82f, h = 0.122f, step = 0.176f;
            for (int i = 0; i < names.Length; i++)
            {
                var t = tiles.Find(names[i]); if (t == null) continue;
                float y1 = top - i * step;
                Edge(t, 0.004f, y1 - h, y1, 0f, 0.5f);
            }
        }

        static Button PassCard(Transform menu)
        {
            var mm = menu.Find("SafeArea/MainMenu");
            var old = mm.Find("BattlePassCard"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("BattlePassCard", typeof(RectTransform), typeof(Image), typeof(Button), typeof(AspectRatioFitter), typeof(BattlePassCardUI));
            Undo.RegisterCreatedObjectUndo(go, "Battle pass card");
            go.transform.SetParent(mm, false);
            var fit = go.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 2.9f;
            var img = go.GetComponent<Image>(); img.sprite = P("header"); img.color = Color.white;
            var b = go.GetComponent<Button>(); b.targetGraphic = img;
            var ui = go.GetComponent<BattlePassCardUI>();
            Img(go.transform, "Frame", P("ready"), -0.035f, -0.09f, 1.035f, 1.09f, new Color(1f, 0.8f, 0.3f, 0.55f));
            Img(go.transform, "Crown", PI("premium"), 0.03f, 0.52f, 0.17f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(go.transform, "Title", "BATTLE PASS", 46, 0.18f, 0.62f, 0.97f, 0.95f, TextAnchor.MiddleLeft, Color.white);
            ui.season = Label(go.transform, "Season", "TOXIC OUTBREAK", 30, 0.04f, 0.36f, 0.97f, 0.6f, TextAnchor.MiddleLeft, Green);
            ui.tier = Label(go.transform, "Tier", "TIER 0/50", 26, 0.04f, 0.16f, 0.5f, 0.36f, TextAnchor.MiddleLeft, Color.white);
            var bar = Img(go.transform, "Bar", P("track"), 0.5f, 0.22f, 0.95f, 0.3f, new Color(1, 1, 1, 0.2f));
            var fill = Img(bar, "Fill", P("track"), 0f, 0f, 1f, 1f, Green).GetComponent<Image>();
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; ui.fill = fill;
            var dot = Img(go.transform, "Dot", P("node_on"), 0.9f, 0.78f, 1.02f, 1.12f, new Color(1f, 0.25f, 0.2f));
            dot.GetComponent<Image>().preserveAspect = true;
            ui.dotCount = Label(dot, "Count", "3", 26, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, Color.white);
            ui.dot = dot.gameObject;
            return b;
        }

        // ------------------------------------------------------------------ parts
        static Button SideTile(Transform menu, string name, string label, Sprite icon, float y)
        {
            var tiles = menu.Find("SafeArea/MainMenu/SideTiles");
            var old = tiles.Find(name); if (old != null) Object.DestroyImmediate(old.gameObject);
            var src = tiles.Find("Skins").gameObject;
            var go = Object.Instantiate(src, tiles); go.name = name;
            var rt = (RectTransform)go.transform;
            var srt = (RectTransform)src.transform;
            float h = srt.anchorMax.y - srt.anchorMin.y;
            rt.anchorMin = new Vector2(srt.anchorMin.x, y); rt.anchorMax = new Vector2(srt.anchorMax.x, y + h);
            foreach (var t in go.GetComponentsInChildren<Text>(true)) t.text = label;
            foreach (var im in go.GetComponentsInChildren<Image>(true))
                if (im.gameObject != go && im.name.ToLower().Contains("icon") && icon != null) { im.sprite = icon; im.preserveAspect = true; }
            var b = go.GetComponent<Button>(); b.onClick = new Button.ButtonClickedEvent();
            return b;
        }

        static void ShowGems(WalletUI w)
        {
            var t = w.transform;
            foreach (var n in new[] { "Divider", "GemIcon", "Gems" }) { var c = t.Find(n); if (c != null) c.gameObject.SetActive(true); }
            var coins = t.Find("Coins") as RectTransform;
            if (coins != null) { coins.anchorMin = new Vector2(0.3f, coins.anchorMin.y); coins.anchorMax = new Vector2(0.52f, coins.anchorMax.y); }
            var gems = t.Find("Gems");
            if (gems != null) w.gemsText = gems.GetComponent<Text>();
            EditorUtility.SetDirty(w);
        }

        static ScrollRect List(Transform parent, string name, float x0, float y0, float x1, float y1, bool horizontal, out Transform content, bool grid = false, bool clear = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            go.transform.SetParent(parent, false);
            Anchor((RectTransform)go.transform, x0, y0, x1, y1);
            go.GetComponent<Image>().color = new Color(0, 0, 0, clear ? 0f : 0.25f);
            var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vp.transform.SetParent(go.transform, false); Anchor((RectTransform)vp.transform, 0, 0, 1, 1);
            var c = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter));
            c.transform.SetParent(vp.transform, false);
            var crt = (RectTransform)c.transform;
            var fit = c.GetComponent<ContentSizeFitter>();
            if (grid)
            {
                crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1);
                var g = c.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(220, 275); g.spacing = new Vector2(16, 16);
                g.padding = new RectOffset(16, 16, 16, 16); g.childAlignment = TextAnchor.UpperCenter;
                fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else if (horizontal)
            {
                crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(0, 1); crt.pivot = new Vector2(0, 0.5f);
                var h = c.AddComponent<HorizontalLayoutGroup>(); h.spacing = 16; h.padding = new RectOffset(16, 16, 12, 12);
                h.childControlHeight = true; h.childForceExpandHeight = true; h.childControlWidth = true; h.childForceExpandWidth = false;
                fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            crt.offsetMin = crt.offsetMax = Vector2.zero;
            var sr = go.GetComponent<ScrollRect>();
            sr.viewport = (RectTransform)vp.transform; sr.content = crt;
            sr.horizontal = horizontal && !grid; sr.vertical = !horizontal || grid;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30;
            content = c.transform;
            return sr;
        }

        static RectTransform Card(Transform content, string name, float width, float height, bool plate = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(content, false);
            var im = go.GetComponent<Image>();
            if (plate) { im.sprite = P("tile_common"); im.type = Image.Type.Simple; }
            else im.color = new Color(0, 0, 0, 0);
            var le = go.GetComponent<LayoutElement>();
            if (width > 0) le.preferredWidth = width;
            if (height > 0) le.preferredHeight = height;
            go.SetActive(false);
            return (RectTransform)go.transform;
        }

        static RectTransform Img(Transform parent, string name, Sprite sprite, float x0, float y0, float x1, float y1, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; Anchor(rt, x0, y0, x1, y1);
            var im = go.GetComponent<Image>(); im.sprite = sprite; im.color = color; im.raycastTarget = false;
            if (sprite != null) im.preserveAspect = false;
            return rt;
        }

        static Text Label(Transform parent, string name, string text, int size, float x0, float y0, float x1, float y1, TextAnchor align, Color color)
        {
            var t = Object.Instantiate(titleTemplate, parent);
            t.name = name; t.text = text; t.fontSize = size; t.alignment = align; t.color = color;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = size; t.raycastTarget = false;
            Anchor(t.rectTransform, x0, y0, x1, y1);
            return t;
        }

        static Button Btn(Transform parent, string name, string text, float x0, float y0, float x1, float y1)
        {
            var go = Object.Instantiate(buttonTemplate, parent);
            go.name = name;
            Anchor((RectTransform)go.transform, x0, y0, x1, y1);
            var label = go.GetComponentInChildren<Text>(true);
            if (label != null) { label.text = text; label.resizeTextForBestFit = true; label.resizeTextMinSize = 10; label.resizeTextMaxSize = label.fontSize; }
            var b = go.GetComponent<Button>(); b.onClick = new Button.ButtonClickedEvent();
            ButtonStyleTools.Apply(go.GetComponent<Image>(), ButtonStyleTools.Gold);
            return b;
        }

        static void Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one;
        }
    }
}
