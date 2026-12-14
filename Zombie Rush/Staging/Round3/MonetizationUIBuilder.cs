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
            view.store = store; view.battlePass = pass; view.locker = locker;
            view.lockerButton = SideTile(menu, "Locker", "COLLECTION", PI("collection_white"), 0.346f);
            var skinsTile = menu.Find("SafeArea/MainMenu/SideTiles/Skins");
            foreach (var tx in skinsTile.GetComponentsInChildren<Text>(true)) if (tx.transform.parent == skinsTile) tx.text = "STORE";
            var skinsIcon = skinsTile.Find("Icon"); if (skinsIcon != null) { var im = skinsIcon.GetComponent<Image>(); im.sprite = PI("store_white"); im.preserveAspect = true; }
            view.storeTileButton = skinsTile.GetComponent<Button>();
            view.skinsButton = null;                                  // the STORE's GUN SKINS tab opens the skins window now
            var lb = menu.Find("SafeArea/MainMenu/SideTiles/Leaderboard"); if (lb != null) lb.gameObject.SetActive(false);
            var rank = menu.Find("SafeArea/MainMenu/StartGame/RankEmblem");
            if (rank != null)
            {
                var rb = rank.GetComponent<Button>() ?? rank.gameObject.AddComponent<Button>();
                var rimg = rank.GetComponent<Image>() ?? rank.gameObject.AddComponent<Image>();
                rimg.color = new Color(0, 0, 0, 0); rimg.raycastTarget = true; rb.targetGraphic = rimg;
                view.rankButton = rb;
            }
            view.creditsButton = MoreMenu(menu);
            var oldPassTile = menu.Find("SafeArea/MainMenu/SideTiles/BattlePass");
            if (oldPassTile != null) Object.DestroyImmediate(oldPassTile.gameObject);
            view.battlePassButton = PassTile(menu);
            var oldCard = menu.Find("SafeArea/MainMenu/BattlePassCard"); if (oldCard != null) Object.DestroyImmediate(oldCard.gameObject);
            EdgeLayout(menu);
            view.storeButton = SplitWallet(menu);
            Logo(menu);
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
            var go = Window(menu, skins, "Store", "STORE", out var panel);
            var ui = go.AddComponent<StoreMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            var selSprite = skins.transform.Find("Panel/Tabs/Tab_pistol/Selected").GetComponent<Image>().sprite;

            // tabs
            var tabsRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(panel, false);
            Anchor((RectTransform)tabsRow.transform, 0.22f, 0.79f, 0.96f, 0.88f);
            var hl = tabsRow.GetComponent<HorizontalLayoutGroup>(); hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.spacing = 12;
            GameObject Sel(Button b) { var s = Img(b.transform, "Selected", selSprite, 0f, 0f, 1f, 1f, Green); s.GetComponent<Image>().type = Image.Type.Sliced; return s.gameObject; }
            ui.tabSpecials = Btn(tabsRow.transform, "Tab_Specials", "SPECIALS", 0, 0, 1, 1); ui.selSpecials = Sel(ui.tabSpecials);
            ui.tabSkins = Btn(tabsRow.transform, "Tab_Skins", "GUN SKINS", 0, 0, 1, 1);
            ui.tabAvatars = Btn(tabsRow.transform, "Tab_Avatars", "AVATARS", 0, 0, 1, 1); ui.selAvatars = Sel(ui.tabAvatars);
            ui.tabGems = Btn(tabsRow.transform, "Tab_Gems", "GEMS", 0, 0, 1, 1); ui.selGems = Sel(ui.tabGems);
            ui.message = Label(panel, "Message", "", 26, 0.04f, 0.005f, 0.96f, 0.045f, TextAnchor.MiddleCenter, Green);

            // GEMS page
            var gems = Page(panel, "PageGems"); ui.pageGems = gems.gameObject;
            var scroll = List(gems, "Packs", 0.04f, 0.2f, 0.96f, 0.765f, horizontal: true, out var content);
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
            var ads = Img(gems, "RemoveAds", P("row_premium"), 0.04f, 0.055f, 0.64f, 0.185f, Color.white);
            Img(ads, "Icon", PI("noads"), 0.02f, 0.08f, 0.14f, 0.92f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(ads, "Title", "REMOVE ADS", 40, 0.16f, 0.48f, 0.62f, 0.95f, TextAnchor.MiddleLeft, Color.white);
            Label(ads, "Note", "NO MORE BANNERS. REVIVE ADS STAY OPTIONAL.", 22, 0.16f, 0.06f, 0.66f, 0.48f, TextAnchor.MiddleLeft, Soft);
            var adsBuy = Btn(ads, "Buy", "$2.99", 0.68f, 0.15f, 0.98f, 0.85f);
            ui.removeAdsCard = ads.gameObject; ui.removeAdsButton = adsBuy; ui.removeAdsPrice = adsBuy.GetComponentInChildren<Text>();
            ui.removeAdsOwned = Label(ads, "Owned", "ADS REMOVED", 34, 0.68f, 0.15f, 0.98f, 0.85f, TextAnchor.MiddleCenter, Green).gameObject;
            ui.removeAdsOwned.SetActive(false);
            ui.restoreButton = Btn(gems, "Restore", "RESTORE PURCHASES", 0.66f, 0.08f, 0.96f, 0.16f);

            // AVATARS page
            var av = Page(panel, "PageAvatars"); ui.pageAvatars = av.gameObject;
            var avScroll = List(av, "Avatars", 0.04f, 0.055f, 0.96f, 0.765f, horizontal: false, out var avContent, grid: true, clear: true);
            ui.avatarList = avContent;
            var ac = Card(avContent, "AvatarTemplate", 0, 0);
            Img(ac, "Icon", null, 0.12f, 0.3f, 0.88f, 0.94f, Color.white).GetComponent<Image>().preserveAspect = true;
            Img(ac, "Coin", S("Assets/UI/Rush/Icons/ri_coin.png"), 0.12f, 0.07f, 0.3f, 0.24f, Gold).GetComponent<Image>().preserveAspect = true;
            Label(ac, "Price", "750", 34, 0.32f, 0.05f, 0.92f, 0.26f, TextAnchor.MiddleLeft, Color.white);
            Ribbon(ac, "Owned", "OWNED");
            var abt = Img(ac, "Button", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0));
            abt.GetComponent<Image>().raycastTarget = true; abt.gameObject.AddComponent<Button>().targetGraphic = abt.GetComponent<Image>();
            ui.avatarTemplate = ac.gameObject; ui.rarityTiles = Tiles();

            // SPECIALS page: starter pack + XP boost
            var sp = Page(panel, "PageSpecials"); ui.pageSpecials = sp.gameObject;
            var bundle = Img(sp, "Starter", P("tile_legendary"), 0.04f, 0.055f, 0.62f, 0.765f, Color.white);
            Ribbon(bundle, "Tag", "ONE TIME ONLY");
            Anchor(bundle.Find("Tag") as RectTransform, -0.015f, 0.88f, 0.34f, 0.96f);
            Label(bundle, "Title", "STARTER PACK", 56, 0.06f, 0.7f, 0.94f, 0.84f, TextAnchor.MiddleCenter, Color.white);
            var cfg = ZombieRush.Data.MonetizationConfig.Current;
            var skin = ZombieRush.Cosmetics.GunSkinCatalog.Current.Find(cfg.starterSkin);
            var avs = ZombieRush.Data.ProgressConfig.Current.avatars;
            Img(bundle, "Gems", PI("gems_4"), 0.05f, 0.32f, 0.33f, 0.68f, Color.white).GetComponent<Image>().preserveAspect = true;
            Img(bundle, "Skin", skin != null ? skin.icon : null, 0.34f, 0.36f, 0.68f, 0.64f, Color.white).GetComponent<Image>().preserveAspect = true;
            Img(bundle, "Avatar", avs.Length > cfg.starterAvatar ? avs[cfg.starterAvatar] : null, 0.69f, 0.33f, 0.95f, 0.67f, Color.white).GetComponent<Image>().preserveAspect = true;
            ui.bundleContents = Label(bundle, "Contents", "", 26, 0.05f, 0.21f, 0.95f, 0.3f, TextAnchor.MiddleCenter, Soft);
            ui.bundleButton = Btn(bundle, "Buy", "$4.99", 0.25f, 0.05f, 0.75f, 0.18f);
            ui.bundlePrice = ui.bundleButton.GetComponentInChildren<Text>();
            ui.bundleOwned = Label(bundle, "Owned", "OWNED", 40, 0.25f, 0.05f, 0.75f, 0.18f, TextAnchor.MiddleCenter, Green).gameObject; ui.bundleOwned.SetActive(false);
            var boost = Img(sp, "Boost", P("tile_epic"), 0.64f, 0.055f, 0.96f, 0.765f, Color.white);
            Label(boost, "Title", "XP BOOST", 48, 0.06f, 0.76f, 0.94f, 0.9f, TextAnchor.MiddleCenter, Color.white);
            Img(boost, "Icon", PI("xpboost"), 0.18f, 0.36f, 0.82f, 0.74f, Color.white).GetComponent<Image>().preserveAspect = true;
            ui.boostNote = Label(boost, "Note", "", 24, 0.06f, 0.22f, 0.94f, 0.33f, TextAnchor.MiddleCenter, Soft);
            ui.boostButton = Btn(boost, "Buy", "1,500", 0.12f, 0.05f, 0.88f, 0.18f);
            ui.boostPrice = ui.boostButton.GetComponentInChildren<Text>();
            var bl = ui.boostPrice.rectTransform; bl.anchorMin = new Vector2(0.3f, 0); bl.anchorMax = new Vector2(0.95f, 1);
            Img(ui.boostButton.transform, "Coin", S("Assets/UI/Rush/Icons/ri_coin.png"), 0.08f, 0.15f, 0.26f, 0.85f, Gold).GetComponent<Image>().preserveAspect = true;

            var busy = Img(panel, "Busy", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0.8f));
            Label(busy, "Text", "TALKING TO THE STORE...", 40, 0f, 0.4f, 1f, 0.6f, TextAnchor.MiddleCenter, Color.white);
            busy.gameObject.SetActive(false);
            ui.busy = busy.gameObject;
            return ui;
        }

        static RectTransform Page(Transform panel, string name)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(panel, false);
            var rt = (RectTransform)g.transform; Anchor(rt, 0, 0, 1, 1);
            return rt;
        }

        static BattlePassMenuUI BuildPass(Transform menu, GameObject skins, ConfirmDialogUI confirm, StoreMenuUI store)
        {
            var go = Window(menu, skins, "BattlePass", "BATTLE PASS", out var panel);
            var ui = go.AddComponent<BattlePassMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            ui.confirm = confirm; ui.store = store;
            var hero = Img(panel, "Hero", P("header"), 0.22f, 0.775f, 0.96f, 0.885f, Color.white);
            ui.seasonTitle = Label(hero, "SeasonTitle", "TOXIC OUTBREAK", 58, 0.03f, 0.32f, 0.62f, 0.98f, TextAnchor.MiddleLeft, Green);
            ui.seasonSubtitle = Label(hero, "SeasonSubtitle", "SEASON 1", 26, 0.03f, 0.1f, 0.3f, 0.38f, TextAnchor.MiddleLeft, Color.white);
            ui.timeLeft = Label(hero, "TimeLeft", "ENDS IN 60D", 26, 0.6f, 0.1f, 0.97f, 0.38f, TextAnchor.MiddleRight, Soft);

            var tierBadge = Img(panel, "TierBadge", P("node_on"), 0.04f, 0.66f, 0.1f, 0.75f, Color.white);
            tierBadge.GetComponent<Image>().preserveAspect = true;
            ui.tierNumber = Label(tierBadge, "Number", "0", 44, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, new Color(0.12f, 0.07f, 0.01f));
            ui.tierText = Label(panel, "Tier", "TIER 0/50", 36, 0.11f, 0.705f, 0.3f, 0.75f, TextAnchor.LowerLeft, Color.white);
            ui.xpText = Label(panel, "Xp", "0 / 1,000 XP", 24, 0.11f, 0.66f, 0.3f, 0.705f, TextAnchor.UpperLeft, Soft);
            var bar = Img(panel, "XpBar", P("track"), 0.31f, 0.693f, 0.6f, 0.717f, new Color(1, 1, 1, 0.15f));
            var fill = Img(bar, "Fill", P("track"), 0f, 0f, 1f, 1f, Green).GetComponent<Image>();
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0.3f;
            ui.xpFill = fill;
            ui.boostText = Label(panel, "Boost", "", 22, 0.31f, 0.655f, 0.6f, 0.69f, TextAnchor.MiddleLeft, new Color(0.6f, 1f, 0.2f));

            var prem = Btn(panel, "Premium", "UNLOCK PREMIUM", 0.62f, 0.665f, 0.96f, 0.745f);
            Img(prem.transform, "Crown", PI("premium"), 0.02f, 0.05f, 0.16f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            var pl = prem.GetComponentInChildren<Text>(); pl.rectTransform.anchorMin = new Vector2(0.17f, 0); pl.rectTransform.anchorMax = new Vector2(0.68f, 1);
            Img(prem.transform, "Gem", PI("gems_1"), 0.69f, 0.12f, 0.8f, 0.88f, Color.white).GetComponent<Image>().preserveAspect = true;
            ui.premiumPrice = Label(prem.transform, "Price", "950", 34, 0.81f, 0f, 0.98f, 1f, TextAnchor.MiddleLeft, Color.white);
            ui.premiumButton = prem;
            var owned = Img(panel, "PremiumOwned", P("row_premium"), 0.62f, 0.665f, 0.96f, 0.745f, Color.white);
            Img(owned, "Crown", PI("premium"), 0.02f, 0.05f, 0.16f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(owned, "Text", "PREMIUM ACTIVE", 34, 0.18f, 0f, 0.98f, 1f, TextAnchor.MiddleLeft, Gold);
            ui.premiumOwned = owned.gameObject; ui.premiumOwned.SetActive(false);
            ui.claimAllButton = Btn(panel, "ClaimAll", "CLAIM ALL", 0.62f, 0.6f, 0.96f, 0.65f);

            // row labels: a band per row behind the list, with its name
            var freeRow = Img(panel, "FreeRow", P("row_free"), 0.04f, 0.29f, 0.96f, 0.52f, Color.white);
            Label(freeRow, "Label", "FREE", 26, 0.005f, 0.4f, 0.07f, 0.6f, TextAnchor.MiddleCenter, Soft);
            var premRow = Img(panel, "PremiumRow", P("row_premium"), 0.04f, 0.04f, 0.96f, 0.275f, Color.white);
            Img(premRow, "Crown", PI("premium"), 0.008f, 0.55f, 0.062f, 0.9f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(premRow, "Label", "PREMIUM", 22, 0.003f, 0.3f, 0.07f, 0.5f, TextAnchor.MiddleCenter, Gold);
            var scroll = List(panel, "Tiers", 0.11f, 0.04f, 0.96f, 0.59f, horizontal: true, out var content, clear: true);
            ui.scroll = scroll; ui.list = content;
            var col = Card(content, "TierTemplate", 170, 0, plate: false);
            Img(col, "Track", P("track"), 0f, 0.905f, 1f, 0.935f, Color.white);
            Img(col, "Node", P("node_off"), 0.3f, 0.87f, 0.7f, 0.97f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(col.Find("Node"), "Number", "1", 30, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, Color.white);
            PassCard(col, "Free", 0.49f, 0.87f);
            PassCard(col, "Premium", 0.02f, 0.4f);
            ui.tierTemplate = col.gameObject;
            ui.coinsIcon = ui.coinsBigIcon = S("Assets/UI/Rush/Icons/ri_coin.png");   // the same coin as the lobby wallet
            var walletCoin = menu.Find("SafeArea/MainMenu/TopRight/Wallet/CoinIcon") ?? menu.Find("SafeArea/MainMenu/ProfileBanner/Wallet/CoinIcon");
            if (walletCoin != null) ui.coinsTint = walletCoin.GetComponent<Image>().color;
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
            Img(c, "Icon", null, 0.1f, 0.33f, 0.9f, 0.9f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(c, "Name", "", 30, 0.04f, 0.17f, 0.96f, 0.32f, TextAnchor.MiddleCenter, Color.white);
            Label(c, "Amount", "", 18, 0.04f, 0.065f, 0.96f, 0.17f, TextAnchor.MiddleCenter, Soft);
            Img(c, "Dim", P("dim"), 0f, 0f, 1f, 1f, Color.white);
            Img(c, "Lock", PI("lock"), 0.62f, 0.74f, 0.96f, 0.98f, Color.white).GetComponent<Image>().preserveAspect = true;
            Ribbon(c, "Check", "CLAIMED");
            var claim = Img(c, "Claim", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0));
            claim.GetComponent<Image>().raycastTarget = true;
            claim.gameObject.AddComponent<Button>().targetGraphic = claim.GetComponent<Image>();
        }

        static LockerMenuUI BuildLocker(Transform menu, GameObject skins)
        {
            var go = Window(menu, skins, "Locker", "COLLECTION", out var panel);
            var ui = go.AddComponent<LockerMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            var tabsRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(panel, false);
            Anchor((RectTransform)tabsRow.transform, 0.22f, 0.79f, 0.96f, 0.88f);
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
            Ribbon(card, "Worn", "EQUIPPED");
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
            Edge(mm.Find("StartGame"), 1f, 0f, 0.17f, 1f, 0f);
            Edge(mm.Find("AdSlot"), 1f, 0.19f, 0.29f, 1f, 0f);
            // the rank emblem beside START keeps its name above the screen's bottom edge
            var rank = mm.Find("StartGame/RankEmblem") as RectTransform;
            if (rank != null) { Undo.RecordObject(rank, "Lobby layout"); rank.anchorMin = new Vector2(rank.anchorMin.x, 0.02f); rank.anchorMax = new Vector2(rank.anchorMax.x, 1.0f); }
            var tiles = mm.Find("SideTiles");
            string[] names = { "Skins", "Locker", "BattlePass" };
            var credits = tiles.Find("Credits"); if (credits != null) { Undo.RecordObject(credits.gameObject, "Lobby layout"); credits.gameObject.SetActive(false); }
            float top = 0.82f, h = 0.122f, step = 0.176f;
            for (int i = 0; i < names.Length; i++)
            {
                var t = tiles.Find(names[i]); if (t == null) continue;
                float y1 = top - i * step;
                if (names[i] == "BattlePass") { Edge(t, 0.32f, y1 - h * 1.3f, y1 + h * 0.1f, 0f, 0.5f); continue; }   // well in, slightly bigger
                Edge(t, 0.013f, y1 - h, y1, 0f, 0.5f);
                var label = t.Find("Label") as RectTransform;      // labels centred under the tile, never past the screen edge
                if (label != null)
                {
                    Undo.RecordObject(label, "Lobby layout");
                    label.anchorMin = new Vector2(-0.12f, label.anchorMin.y); label.anchorMax = new Vector2(1.12f, label.anchorMax.y);
                    var tx = label.GetComponent<Text>();
                    if (tx != null) { Undo.RecordObject(tx, "Lobby layout"); tx.alignment = TextAnchor.UpperCenter; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 10; tx.resizeTextMaxSize = tx.fontSize; }
                }
            }
        }

        /// The ZR mark, small, in the bottom-left corner, in place of the full ZOMBIE RUSH title (Assets/UI/Logo/zr_logo.png).
        static void Logo(Transform menu)
        {
            var title = menu.Find("SafeArea/Title") as RectTransform; if (title == null) return;
            var im = title.GetComponent<Image>();
            Undo.RecordObject(im, "Logo"); Undo.RecordObject(title, "Logo");
            im.sprite = LoadSprite("Assets/UI/Logo/zr_logo.png"); im.preserveAspect = true; im.color = Color.white;
            title.anchorMin = new Vector2(0.004f, 0.01f); title.anchorMax = new Vector2(0.04f, 0.07f);
            title.offsetMin = title.offsetMax = Vector2.zero;
        }

        /// Coins and gems in two pills; the gem pill has a + and opens the GEMS store. Returns the store button.
        static Button SplitWallet(Transform menu)
        {
            var tr = menu.Find("SafeArea/MainMenu/TopRight");
            Undo.RecordObject(tr.GetComponent<AspectRatioFitter>(), "Wallet");
            var prof = menu.Find("SafeArea/MainMenu/ProfileBanner");
            var coins = tr.Find("Wallet") ?? prof.Find("Wallet");
            var old = tr.Find("GemsPill") ?? prof.Find("GemsPill"); if (old != null) Object.DestroyImmediate(old.gameObject);
            coins.SetParent(tr, false);
            var oldBtn = coins.GetComponent<Button>(); if (oldBtn != null) Object.DestroyImmediate(oldBtn);
            var gems = Object.Instantiate(coins.gameObject, tr); gems.name = "GemsPill";
            Undo.RegisterCreatedObjectUndo(gems, "Wallet");

            // coins pill: coins only
            foreach (var n in new[] { "Divider", "GemIcon", "Gems" }) { var c = coins.Find(n); if (c != null) c.gameObject.SetActive(false); }
            Anchor(coins.Find("CoinIcon") as RectTransform, 0.06f, 0.14f, 0.26f, 0.86f);
            Anchor(coins.Find("Coins") as RectTransform, 0.3f, 0.08f, 0.94f, 0.92f);
            var cw = coins.GetComponent<WalletUI>(); cw.gemsText = null; cw.coinsText = coins.Find("Coins").GetComponent<Text>();
            var profile = menu.Find("SafeArea/MainMenu/ProfileBanner");
            coins.SetParent(profile, false);                       // beside the profile (anchors past its right edge)
            coins.GetComponent<Image>().raycastTarget = false;      // a tap on the coins doesn't open the profile
            Anchor((RectTransform)coins, 1.02f, 0.28f, 1.52f, 1f);
            Big(cw.coinsText);

            // gems pill: gems only, + on the right
            foreach (var n in new[] { "Divider", "CoinIcon", "Coins" }) { var c = gems.transform.Find(n); if (c != null) c.gameObject.SetActive(false); }
            var gi = gems.transform.Find("GemIcon"); gi.gameObject.SetActive(true); Anchor(gi as RectTransform, 0.06f, 0.14f, 0.24f, 0.86f);
            var gt = gems.transform.Find("Gems"); gt.gameObject.SetActive(true); Anchor(gt as RectTransform, 0.28f, 0.08f, 0.74f, 0.92f);
            var gw = gems.GetComponent<WalletUI>(); gw.coinsText = null; gw.gemsText = gt.GetComponent<Text>();
            gems.transform.SetParent(profile, false);
            Anchor((RectTransform)gems.transform, 1.52f, 0.28f, 2.02f, 1f);
            Big(gw.gemsText);
            Anchor(gt as RectTransform, 0.28f, 0.08f, 0.78f, 0.92f);
            var barOld = profile.Find("CurrencyBar"); if (barOld != null) Object.DestroyImmediate(barOld.gameObject);
            var refPill = menu.Find("Skins/Panel/Wallet").GetComponent<Image>();   // an untouched pill: its look for the bar
            var bar = Img(profile, "CurrencyBar", refPill.sprite, 1.02f, 0.28f, 2.02f, 1f, refPill.color);
            bar.GetComponent<Image>().type = refPill.type;
            bar.SetSiblingIndex(coins.GetSiblingIndex());           // drawn first, under both
            Img(bar, "Divider", null, 0.497f, 0.18f, 0.503f, 0.82f, new Color(1f, 1f, 1f, 0.25f));
            coins.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            var gemsImg = gems.GetComponent<Image>(); gemsImg.color = new Color(0, 0, 0, 0.001f);   // still catches the tap
            var pt = Label(gems.transform, "Plus", "+", 64, 0.78f, 0.0f, 0.98f, 1.0f, TextAnchor.MiddleCenter, Color.white);
            pt.fontStyle = FontStyle.Bold; pt.resizeTextMinSize = 30;
            var b = gems.GetComponent<Button>() ?? gems.AddComponent<Button>();
            b.targetGraphic = gems.GetComponent<Image>(); b.onClick = new Button.ButtonClickedEvent();

            var trt = (RectTransform)tr;
            Undo.RecordObject(trt, "Wallet");
            trt.anchorMin = new Vector2(1f, 0.925f); trt.anchorMax = new Vector2(1f, 0.995f); trt.pivot = new Vector2(1f, 1f); trt.anchoredPosition = Vector2.zero;
            tr.GetComponent<AspectRatioFitter>().aspectRatio = 2.1f;     // two square buttons side by side
            Anchor(tr.Find("Settings") as RectTransform, 0.53f, 0f, 1f, 1f);
            Anchor(tr.Find("CustomizeHud") as RectTransform, 0f, 0f, 0.47f, 1f);
            return b;
        }

        static void Big(Text t)
        {
            if (t == null) return;
            t.fontSize = 62; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 62;
            t.alignment = TextAnchor.MiddleLeft;
        }

        /// BATTLE PASS as a 3D icon right beside the SKINS tile (a child of it, placed past its right edge), with the
        /// player's tier under it and a red dot while rewards wait.
        /// A gold ribbon across a card's top edge with a word on it (CLAIMED, EQUIPPED).
        static void Ribbon(Transform card, string name, string word)
        {
            var r = Img(card, name, P("ribbon"), -0.04f, 0.8f, 0.86f, 0.95f, Color.white);
            Label(r, "Text", word, 22, 0.08f, 0.05f, 0.9f, 0.95f, TextAnchor.MiddleCenter, new Color(0.12f, 0.07f, 0.01f));
        }

        /// A small "more" button beside the ZR mark (bottom left) with a little popup: CREDITS, PRIVACY POLICY.
        /// Returns the CREDITS button (LobbyView.creditsButton).
        static Button MoreMenu(Transform menu)
        {
            var sa = menu.Find("SafeArea");
            var old = sa.Find("More"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("More", typeof(RectTransform), typeof(MoreMenuUI));
            Undo.RegisterCreatedObjectUndo(root, "More menu");
            root.transform.SetParent(sa, false);
            Anchor((RectTransform)root.transform, 0.045f, 0.015f, 0.085f, 0.065f);
            var ui = root.GetComponent<MoreMenuUI>();
            var tg = Img(root.transform, "Toggle", null, 0f, 0f, 1f, 1f, new Color(0f, 0f, 0f, 0.45f));
            tg.GetComponent<Image>().raycastTarget = true;
            Label(tg, "Dots", "\u2022\u2022\u2022", 34, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f));
            ui.toggle = tg.gameObject.AddComponent<Button>(); ui.toggle.targetGraphic = tg.GetComponent<Image>();
            bool privacy = !string.IsNullOrEmpty(ZombieRush.Data.MonetizationConfig.Current.privacyPolicyUrl);
            var src = menu.Find("SafeArea/MainMenu/SideTiles/Credits").gameObject;
            var popGo = Object.Instantiate(src, root.transform); popGo.name = "Popup"; popGo.SetActive(true);
            var prt = (RectTransform)popGo.transform;
            prt.anchorMin = new Vector2(0.5f, 1.7f); prt.anchorMax = new Vector2(0.5f, 3.3f); prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = Vector2.zero;
            var credits = popGo.GetComponent<Button>(); credits.onClick = new Button.ButtonClickedEvent();
            var pop = prt;
            ui.privacyButton = null;
            if (privacy)
            {
                var pb = Label(root.transform, "Privacy", "PRIVACY", 22, 1.2f, 0f, 3.2f, 1f, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.8f));
                pb.raycastTarget = true; ui.privacyButton = pb.gameObject.AddComponent<Button>(); ui.privacyButton.targetGraphic = pb;
                pb.transform.SetParent(pop, true);
            }
            ui.popup = pop.gameObject;
            pop.gameObject.SetActive(false);
            return credits;
        }

        /// BATTLE PASS: its own 3D picture (no plate), at the height of the row under COLLECTION but well in from the
        /// left (about a third of the screen across); a label under it like the tiles', its tier on a small tag and a
        /// red dot while rewards wait.
        static Button PassTile(Transform menu)
        {
            var tiles = menu.Find("SafeArea/MainMenu/SideTiles");
            foreach (var n in new[] { "Skins/BattlePassTile", "BattlePass" }) { var o = tiles.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
            var go = new GameObject("BattlePass", typeof(RectTransform), typeof(Image), typeof(Button), typeof(AspectRatioFitter), typeof(BattlePassCardUI));
            Undo.RegisterCreatedObjectUndo(go, "Battle pass");
            go.transform.SetParent(tiles, false);
            var fit = go.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 1f;
            var img = go.GetComponent<Image>(); img.sprite = PI("battlepass"); img.preserveAspect = true;
            var b = go.GetComponent<Button>(); b.targetGraphic = img;
            var ui = go.GetComponent<BattlePassCardUI>();
            var skinsLabel = tiles.Find("Skins/Label").GetComponent<Text>();
            var label = Object.Instantiate(skinsLabel, go.transform); label.name = "Label"; label.text = "BATTLE PASS";
            label.alignment = TextAnchor.UpperCenter;
            Anchor(label.rectTransform, -0.3f, -0.3f, 1.3f, -0.02f);
            var tag = Img(go.transform, "TierTag", P("ribbon"), 0.12f, -0.04f, 0.88f, 0.16f, Color.white);
            ui.tier = Label(tag, "Tier", "TIER 0", 22, 0.08f, 0.05f, 0.92f, 0.95f, TextAnchor.MiddleCenter, new Color(0.12f, 0.07f, 0.01f));
            ui.tierFormat = "TIER {0}";
            var dot = Img(go.transform, "Dot", P("node_on"), 0.72f, 0.74f, 1.0f, 1.02f, new Color(1f, 0.25f, 0.2f));
            dot.GetComponent<Image>().preserveAspect = true;
            ui.dotCount = Label(dot, "Count", "3", 26, 0f, 0f, 1f, 1f, TextAnchor.MiddleCenter, Color.white);
            ui.dot = dot.gameObject;
            return b;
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
            Img(go.transform, "Frame", P("ready"), -0.03f, -0.08f, 1.03f, 1.08f, new Color(1f, 0.8f, 0.3f, 0.3f));
            Img(go.transform, "Crown", PI("premium"), 0.03f, 0.52f, 0.17f, 0.95f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(go.transform, "Title", "BATTLE PASS", 46, 0.18f, 0.62f, 0.97f, 0.95f, TextAnchor.MiddleLeft, Color.white);
            ui.season = Label(go.transform, "Season", "TOXIC OUTBREAK", 30, 0.04f, 0.36f, 0.97f, 0.6f, TextAnchor.MiddleLeft, Green);
            ui.tier = Label(go.transform, "Tier", "TIER 0/50", 26, 0.04f, 0.16f, 0.5f, 0.36f, TextAnchor.MiddleLeft, Color.white);
            var bar = Img(go.transform, "Bar", P("track"), 0.5f, 0.22f, 0.95f, 0.3f, new Color(1, 1, 1, 0.2f));
            var fill = Img(bar, "Fill", P("track"), 0f, 0f, 1f, 1f, Green).GetComponent<Image>();
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; ui.fill = fill;
            var dot = Img(go.transform, "Dot", P("node_on"), 0.85f, 0.72f, 0.97f, 1.06f, new Color(1f, 0.25f, 0.2f));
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
            var copiedPass = go.transform.Find("BattlePassTile"); if (copiedPass != null) Object.DestroyImmediate(copiedPass.gameObject);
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
            if (t.parent != null && t.parent.name == "Panel")            // a window's pill: wide enough for coins | gems
            {
                Undo.RecordObject(t, "Wallet");
                Anchor((RectTransform)t, 0.7f, 0.9f, 0.96f, 0.97f);
                Anchor(t.Find("CoinIcon") as RectTransform, 0.03f, 0.14f, 0.12f, 0.86f);
                Anchor(t.Find("Coins") as RectTransform, 0.14f, 0.04f, 0.48f, 0.96f);
                Anchor(t.Find("Divider") as RectTransform, 0.5f, 0.2f, 0.505f, 0.8f);
                Anchor(t.Find("GemIcon") as RectTransform, 0.53f, 0.14f, 0.62f, 0.86f);
                Anchor(t.Find("Gems") as RectTransform, 0.64f, 0.04f, 0.97f, 0.96f);
                foreach (var n in new[] { "Coins", "Gems" }) { var tx = t.Find(n).GetComponent<Text>(); tx.alignment = TextAnchor.MiddleLeft; tx.resizeTextForBestFit = true; tx.resizeTextMinSize = 12; tx.resizeTextMaxSize = 34; }
            }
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
