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

            foreach (var n in new[] { "Store", "BattlePass", "Locker", "Loadout" })
            {
                var old = menu.Find(n);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            }
            var store = BuildStore(menu, skins);
            var pass = BuildPass(menu, skins, confirm, store);
            var locker = BuildLocker(menu, skins);
            var loadout = BuildLoadout(menu, skins);
            confirm.transform.SetAsLastSibling();                       // the question shows over every window

            // wallets show gems; the lobby's wallet opens the store
            foreach (var w in lobby.GetComponentsInChildren<WalletUI>(true)) ShowGems(w);
            var view = lobby.GetComponent<LobbyView>();
            view.store = store; view.battlePass = pass; view.locker = locker; view.loadout = loadout;
            view.lockerButton = SideTile(menu, "Locker", "COLLECTION", PI("menu_collection"), 0.346f);
            Anchor(view.lockerButton.transform.Find("Icon") as RectTransform, TileIconLo, TileIconLo, TileIconHi, TileIconHi);
            var skinsTile = menu.Find("SafeArea/MainMenu/SideTiles/Skins");
            foreach (var tx in skinsTile.GetComponentsInChildren<Text>(true)) if (tx.transform.parent == skinsTile) tx.text = "STORE";
            var skinsIcon = skinsTile.Find("Icon"); if (skinsIcon != null) { var im = skinsIcon.GetComponent<Image>(); im.sprite = PI("menu_store"); im.preserveAspect = true; Anchor(im.rectTransform, TileIconLo, TileIconLo, TileIconHi, TileIconHi); }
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
            var oldLoadoutTile = menu.Find("SafeArea/MainMenu/SideTiles/Loadout"); if (oldLoadoutTile != null) Object.DestroyImmediate(oldLoadoutTile.gameObject);
            view.loadoutButton = LoadoutButton(menu);
            BoosterHUD(lobby.scene);
            var oldPassTile = menu.Find("SafeArea/MainMenu/SideTiles/BattlePass");
            if (oldPassTile != null) Object.DestroyImmediate(oldPassTile.gameObject);
            view.battlePassButton = PassTile(menu);
            var oldCard = menu.Find("SafeArea/MainMenu/BattlePassCard"); if (oldCard != null) Object.DestroyImmediate(oldCard.gameObject);
            EdgeLayout(menu);
            view.storeButton = SplitWallet(menu);
            Logo(menu);
            Leaderboard(menu);
            ProfileCosmetics(menu);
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
            GameObject Sel(Button b) { return SelectedRing(b, selSprite); }
            ui.tabSpecials = Btn(tabsRow.transform, "Tab_Specials", "SPECIALS", 0, 0, 1, 1); ui.selSpecials = Sel(ui.tabSpecials);
            ui.tabSkins = Btn(tabsRow.transform, "Tab_Skins", "GUN SKINS", 0, 0, 1, 1);
            ui.tabAvatars = Btn(tabsRow.transform, "Tab_Avatars", "AVATARS", 0, 0, 1, 1); ui.selAvatars = Sel(ui.tabAvatars);
            ui.tabBanners = Btn(tabsRow.transform, "Tab_Banners", "BANNERS", 0, 0, 1, 1); ui.selBanners = Sel(ui.tabBanners);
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
            var row = new GameObject("PriceRow", typeof(RectTransform), typeof(HorizontalLayoutGroup)).transform as RectTransform;
            row.SetParent(ac, false); Anchor(row, 0.04f, 0.05f, 0.96f, 0.26f);
            var hr = row.GetComponent<HorizontalLayoutGroup>(); hr.childAlignment = TextAnchor.MiddleCenter; hr.spacing = 8;
            hr.childControlWidth = hr.childControlHeight = true; hr.childForceExpandWidth = hr.childForceExpandHeight = false;
            var coinImg = Img(row, "Coin", S("Assets/UI/Rush/Icons/ri_coin.png"), 0, 0, 1, 1, Gold).GetComponent<Image>();
            coinImg.preserveAspect = true;
            var le = coinImg.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 40; le.preferredHeight = 40;
            var priceT = Label(row, "Price", "750", 34, 0, 0, 1, 1, TextAnchor.MiddleCenter, Color.white);
            priceT.resizeTextForBestFit = false; priceT.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ribbon(ac, "Owned", "OWNED");
            var abt = Img(ac, "Button", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0));
            abt.GetComponent<Image>().raycastTarget = true; abt.gameObject.AddComponent<Button>().targetGraphic = abt.GetComponent<Image>();
            ui.avatarTemplate = ac.gameObject; ui.rarityTiles = Tiles();

            // BANNERS page: wide cards, the banner itself, its name and price
            var bp = Page(panel, "PageBanners"); ui.pageBanners = bp.gameObject;
            List(bp, "Banners", 0.04f, 0.055f, 0.96f, 0.765f, horizontal: false, out var bnContent, grid: true, clear: true);
            var bg = bnContent.GetComponent<GridLayoutGroup>(); bg.cellSize = new Vector2(560, 200); bg.spacing = new Vector2(20, 18);
            ui.bannerList = bnContent;
            var bc = Card(bnContent, "BannerTemplate", 0, 0);
            Img(bc, "Art", null, 0.03f, 0.3f, 0.97f, 0.95f, Color.white);
            Label(bc, "Name", "", 30, 0.04f, 0.04f, 0.6f, 0.28f, TextAnchor.MiddleLeft, Color.white);
            var prow = new GameObject("PriceRow", typeof(RectTransform), typeof(HorizontalLayoutGroup)).transform as RectTransform;
            prow.SetParent(bc, false); Anchor(prow, 0.55f, 0.03f, 0.97f, 0.29f);
            var ph = prow.GetComponent<HorizontalLayoutGroup>(); ph.childAlignment = TextAnchor.MiddleRight; ph.spacing = 8; ph.childControlWidth = ph.childControlHeight = true; ph.childForceExpandWidth = ph.childForceExpandHeight = false;
            foreach (var (nm, icoSprite, col) in new[] { ("Coin", S("Assets/UI/Rush/Icons/ri_coin.png"), Gold), ("Gem", S("Assets/UI/Rush/Icons/ri_gem.png"), Color.white) })
            { var ic = Img(prow, nm, icoSprite, 0, 0, 1, 1, col).GetComponent<Image>(); ic.preserveAspect = true; var le2 = ic.gameObject.AddComponent<LayoutElement>(); le2.preferredWidth = 36; le2.preferredHeight = 36; }
            var pt2 = Label(prow, "Price", "", 32, 0, 0, 1, 1, TextAnchor.MiddleRight, Color.white); pt2.resizeTextForBestFit = false; pt2.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ribbon(bc, "Owned", "OWNED");
            var bbt = Img(bc, "Button", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0)); bbt.GetComponent<Image>().raycastTarget = true; bbt.gameObject.AddComponent<Button>().targetGraphic = bbt.GetComponent<Image>();
            ui.bannerTemplate = bc.gameObject;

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
            var lockerWallet = panel.Find("Wallet"); if (lockerWallet != null) Object.DestroyImmediate(lockerWallet.gameObject);   // no money here
            var ui = go.AddComponent<LockerMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            // two sections at the top: WEAPONS | OTHERS
            var tabsRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(panel, false);
            Anchor((RectTransform)tabsRow.transform, 0.3f, 0.79f, 0.8f, 0.88f);
            var hl = tabsRow.GetComponent<HorizontalLayoutGroup>(); hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.spacing = 16;
            var selSprite = skins.transform.Find("Panel/Tabs/Tab_pistol/Selected").GetComponent<Image>().sprite;
            ui.weaponsButton = Btn(tabsRow.transform, "Tab_Weapons", "WEAPONS", 0, 0, 1, 1); ui.weaponsSelected = SelectedRing(ui.weaponsButton, selSprite);
            ui.othersButton = Btn(tabsRow.transform, "Tab_Others", "OTHERS", 0, 0, 1, 1); ui.othersSelected = SelectedRing(ui.othersButton, selSprite);
            // categories on the left: one button per gun or per kind
            var catBox = new GameObject("Categories", typeof(RectTransform), typeof(VerticalLayoutGroup)).transform as RectTransform;
            catBox.SetParent(panel, false); Anchor(catBox, 0.04f, 0.05f, 0.23f, 0.76f);
            var vl = catBox.GetComponent<VerticalLayoutGroup>(); vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false; vl.spacing = 12;
            var catT = Btn(catBox, "CategoryTemplate", "CATEGORY", 0, 0, 1, 1);
            catT.GetComponentInChildren<Text>().name = "Label";
            var cle = catT.gameObject.AddComponent<LayoutElement>(); cle.preferredHeight = 90; cle.minHeight = 70;
            SelectedRing(catT, selSprite).name = "Selected";
            ui.categoryList = catBox; ui.categoryTemplate = catT.gameObject;
            var skinsUi = skins.GetComponent<SkinsMenuUI>();
            var ws = new System.Collections.Generic.List<LockerMenuUI.Weapon>();
            if (skinsUi != null) foreach (var t in skinsUi.tabs) ws.Add(new LockerMenuUI.Weapon { key = t.weaponKey, label = TabWord(t), standardIcon = t.standardIcon });
            ui.weapons = ws.ToArray();
            var empty = Label(panel, "Empty", "NOTHING HERE YET · GET MORE IN THE STORE AND THE BATTLE PASS", 30, 0.26f, 0.3f, 0.96f, 0.45f, TextAnchor.MiddleCenter, Soft);
            ui.emptyNote = empty; empty.gameObject.SetActive(false);
            var scroll = List(panel, "Items", 0.26f, 0.05f, 0.96f, 0.76f, horizontal: false, out var content, grid: true, clear: true);
            ui.scroll = scroll; ui.list = content;
            content.GetComponent<GridLayoutGroup>().childAlignment = TextAnchor.UpperLeft;      // cards fill from the top-left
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
            Edge(mm.Find("StartGame"), 1f, 0f, 0.145f, 1f, 0f);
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
                if (names[i] == "BattlePass") { Edge(t, 0.125f, 0.25f, 0.41f, 0f, 0.5f); continue; }   // over the zombies left of centre, slightly bigger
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
            Img(bar, "Divider", null, 0.498f, 0f, 0.502f, 1f, new Color(0f, 0f, 0f, 0.95f));    // a thin black split between coins and gems
            var barLine = bar.gameObject.AddComponent<Outline>(); barLine.effectColor = new Color(0f, 0f, 0f, 0.9f); barLine.effectDistance = new Vector2(1.5f, -1.5f);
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
        /// LEADERBOARD restyle: a podium for places 1-3 (3D medals, first place raised in the middle) above the list,
        /// glass rows with the place in a disc, and the player's own row in gold. Rerunnable.
        static void Leaderboard(Transform menu)
        {
            var win = menu.Find("Leaderboard"); if (win == null) return;
            var panel = win.Find("Panel");
            var ui = win.GetComponent<LeaderboardMenuUI>();
            Undo.RecordObject(ui, "Leaderboard");
            var old = panel.Find("Podium"); if (old != null) Object.DestroyImmediate(old.gameObject);
            Anchor(panel.Find("List") as RectTransform, 0.07f, 0.29f, 0.93f, 0.56f);
            Anchor(panel.Find("Status") as RectTransform, 0.07f, 0.4f, 0.93f, 0.46f);
            var mineRow = ui.mine;
            var podium = new GameObject("Podium", typeof(RectTransform)).transform as RectTransform;
            podium.SetParent(panel, false); Anchor(podium, 0.07f, 0.58f, 0.93f, 0.87f);
            var tiles = Tiles();
            // place: (x0, y0, x1, y1, card, medal)
            var spots = new[] { (0.34f, 0.06f, 0.66f, 1.0f, tiles[3], "medal_1"), (0.0f, 0.0f, 0.32f, 0.86f, tiles[0], "medal_2"), (0.68f, 0.0f, 1.0f, 0.8f, P("tile_premium"), "medal_3") };
            ui.podium = new LeaderboardRowUI[3];
            for (int i = 0; i < 3; i++)
            {
                var sp = spots[i];
                var card = Img(podium, "Place" + (i + 1), sp.Item5, sp.Item1, sp.Item2, sp.Item3, sp.Item4, Color.white);
                var row = card.gameObject.AddComponent<LeaderboardRowUI>();
                row.background = card.GetComponent<Image>();
                Img(card, "Medal", PI(sp.Item6), 0.22f, 0.44f, 0.78f, 0.97f, Color.white).GetComponent<Image>().preserveAspect = true;
                row.playerName = Label(card, "Name", "", 30, 0.05f, 0.26f, 0.95f, 0.42f, TextAnchor.MiddleCenter, Color.white);
                row.score = Label(card, "Score", "", 34, 0.05f, 0.1f, 0.95f, 0.26f, TextAnchor.MiddleCenter, i == 0 ? Gold : Soft);
                var badge = Img(card, "RankBadge", null, 0.04f, 0.78f, 0.24f, 0.97f, Color.white); badge.GetComponent<Image>().preserveAspect = true;
                badge.GetComponent<Image>().enabled = false;                        // shown once it has a rank picture
                row.rankBadge = badge.GetComponent<Image>();
                ui.podium[i] = row;
                card.gameObject.SetActive(false);                                   // shown when the board has that place
            }
            // rows: glass bands, the place in a disc
            if (ui.rowTemplate != null) StyleRow(ui.rowTemplate, P("row_free"), new Color(1f, 1f, 1f, 1f));
            if (mineRow != null) StyleRow(mineRow, P("row_premium"), Color.white);
            EditorUtility.SetDirty(ui);
        }

        static void StyleRow(LeaderboardRowUI row, Sprite band, Color tint)
        {
            Undo.RecordObject(row, "Leaderboard");
            var bg = row.background != null ? row.background : row.GetComponent<Image>();
            if (bg != null) { Undo.RecordObject(bg, "Leaderboard"); bg.sprite = band; bg.type = Image.Type.Simple; bg.color = tint; }
            if (row.place != null)
            {
                var disc = row.transform.Find("Disc");
                if (disc == null)
                {
                    var d = Img(row.transform, "Disc", P("node_off"), 0f, 0f, 1f, 1f, Color.white);
                    d.SetSiblingIndex(row.place.transform.GetSiblingIndex());
                    d.GetComponent<Image>().preserveAspect = true;
                    var pr = row.place.rectTransform; d.anchorMin = pr.anchorMin; d.anchorMax = pr.anchorMax;
                    d.offsetMin = d.offsetMax = Vector2.zero;
                }
                row.place.alignment = TextAnchor.MiddleCenter; row.place.resizeTextForBestFit = true; row.place.resizeTextMinSize = 10;
            }
            if (row.score != null) { row.score.color = new Color(1f, 0.82f, 0.35f); row.score.alignment = TextAnchor.MiddleRight; }
        }

        /// The green "selected" ring drawn exactly on a styled button's own outline (ButtonStyleTools' Line).
        static string TabWord(SkinsMenuUI.Tab t)
        {
            var tx = t.button != null ? t.button.GetComponentInChildren<Text>(true) : null;
            return tx != null && !string.IsNullOrEmpty(tx.text) ? tx.text : t.weaponKey.ToUpperInvariant();
        }

        static GameObject SelectedRing(Button b, Sprite ring)
        {
            var sel = Img(b.transform, "Selected", ring, 0.012f, 0.07f, 0.988f, 0.93f, Green);
            var line = b.transform.Find("Line") as RectTransform;
            if (line != null) { sel.anchorMin = line.anchorMin; sel.anchorMax = line.anchorMax; sel.offsetMin = line.offsetMin; sel.offsetMax = line.offsetMax; }
            var li = line != null ? line.GetComponent<Image>() : null;
            var im = sel.GetComponent<Image>();
            if (li != null) { im.sprite = li.sprite; im.type = li.type; im.pixelsPerUnitMultiplier = li.pixelsPerUnitMultiplier; }
            else im.type = Image.Type.Sliced;
            return sel.gameObject;
        }

        /// The worn BANNER behind the lobby's profile card and the PROFILE window's top, the worn BADGE beside the name.
        static void ProfileCosmetics(Transform menu)
        {
            void Add(Transform panel, (float, float, float, float) bannerRect, (float, float, float, float) badgeRect, float nameRight)
            {
                if (panel == null) return;
                foreach (var n in new[] { "WornBanner", "WornBadge", "BannerFade" }) { var o = panel.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); }
                var ui = panel.GetComponent<CosmeticProfileUI>() ?? panel.gameObject.AddComponent<CosmeticProfileUI>();
                var bn = Img(panel, "WornBanner", null, bannerRect.Item1, bannerRect.Item2, bannerRect.Item3, bannerRect.Item4, Color.white);
                var frame = panel.Find("Frame");
                bn.SetSiblingIndex(frame != null ? frame.GetSiblingIndex() + 1 : 0);   // over the plate, under everything else
                ui.banner = bn.GetComponent<Image>(); ui.banner.enabled = false;
                var bd = Img(panel, "WornBadge", null, badgeRect.Item1, badgeRect.Item2, badgeRect.Item3, badgeRect.Item4, Color.white);
                ui.badge = null; Object.DestroyImmediate(bd.gameObject);                      // no badges in the game
                var name = panel.Find("Name") as RectTransform;
                if (name != null) { Undo.RecordObject(name, "Profile"); name.anchorMax = new Vector2(nameRight, name.anchorMax.y); }
                EditorUtility.SetDirty(ui);
            }
            // banner over the whole card (a dark fade on the left keeps the name readable); badge small on the avatar's corner
            // the badge is a pin on the card's right, next to the level badge (Free Fire style)
            Add(menu.Find("SafeArea/MainMenu/ProfileBanner"), (0.02f, 0.06f, 0.98f, 0.94f), (0.63f, 0.16f, 0.76f, 0.86f), 0.62f);
            Add(menu.Find("ProfileWindow/Profile"), (0.03f, 0.6f, 0.97f, 0.87f), (0.6f, 0.65f, 0.74f, 0.86f), 0.59f);
            foreach (var path in new[] { "SafeArea/MainMenu/ProfileBanner", "ProfileWindow/Profile" })
            {
                var panel = menu.Find(path); var wb = panel != null ? panel.Find("WornBanner") : null; if (wb == null) continue;
                var fade = Img(panel, "BannerFade", P("row_free"), ((RectTransform)wb).anchorMin.x, ((RectTransform)wb).anchorMin.y, ((RectTransform)wb).anchorMax.x, ((RectTransform)wb).anchorMax.y, new Color(0, 0, 0, 0.25f));
                fade.SetSiblingIndex(wb.GetSiblingIndex() + 1);
                var badge = panel.Find("WornBadge"); if (badge != null) badge.SetAsLastSibling();
                var cp = panel.GetComponent<CosmeticProfileUI>(); cp.defaultBanner = PI("banner_default"); EditorUtility.SetDirty(cp);
            }
            ProfileCard(menu.Find("SafeArea/MainMenu/ProfileBanner"));
        }

        /// Lobby profile card: no plate, a big avatar touching the card's edges on the left, the banner behind the name,
        /// level and XP bar, and the name in a thin white font with a black outline.
        static void ProfileCard(Transform card)
        {
            if (card == null) return;
            var plate = card.GetComponent<Image>(); Undo.RecordObject(plate, "Profile"); plate.color = new Color(1, 1, 1, 0); plate.raycastTarget = true;
            var fit = card.GetComponent<AspectRatioFitter>(); float aspect = fit != null && fit.aspectRatio > 0 ? fit.aspectRatio : 3.5f;
            float w = 1f / aspect;                                                   // a square the card's full height
            Anchor(card.Find("AvatarFrame") as RectTransform, 0f, 0f, w, 1f);
            Anchor(card.Find("Avatar") as RectTransform, w * 0.07f, 0.07f, w * 0.93f, 0.93f);
            var wb = card.Find("WornBanner") as RectTransform; var fade = card.Find("BannerFade") as RectTransform;
            Anchor(wb, w * 0.6f, 0.1f, 1f, 1f); wb.SetSiblingIndex(0);                       // up to the screen's top edge
            if (fade != null) { Anchor(fade, w * 0.6f, 0.1f, 1f, 1f); fade.SetSiblingIndex(1); fade.GetComponent<Image>().color = new Color(0, 0, 0, 0.18f); }
            float x0 = w + 0.03f;
            var name = card.Find("Name").GetComponent<Text>();
            Anchor(name.rectTransform, x0, 0.46f, 0.8f, 0.84f);
            name.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/BarlowCondensed-Medium.ttf");
            name.color = Color.white; name.alignment = TextAnchor.MiddleLeft;
            foreach (var sh in name.GetComponents<Shadow>()) Object.DestroyImmediate(sh);
            var ol = name.gameObject.AddComponent<Outline>(); ol.effectColor = Color.black; ol.effectDistance = new Vector2(2f, -2f);
            Anchor(card.Find("Bar") as RectTransform, x0, 0.24f, 0.8f, 0.35f);
            var lvl = card.Find("Badge") as RectTransform; Anchor(lvl, 0.83f, 0.17f, 0.97f, 0.83f); lvl.GetComponent<Image>().preserveAspect = true;
            EditorUtility.SetDirty(card.gameObject);
        }

        static LoadoutMenuUI BuildLoadout(Transform menu, GameObject skins)
        {
            var cfgPath = "Assets/Resources/ZombieRush/Boosters/BoosterConfig.asset";
            if (!AssetDatabase.IsValidFolder("Assets/Resources/ZombieRush/Boosters")) AssetDatabase.CreateFolder("Assets/Resources/ZombieRush", "Boosters");
            var cfg = AssetDatabase.LoadAssetAtPath<ZombieRush.Data.BoosterConfig>(cfgPath);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<ZombieRush.Data.BoosterConfig>(); AssetDatabase.CreateAsset(cfg, cfgPath); }
            var words = new System.Collections.Generic.Dictionary<string, (string, string)>
            {
                { "damage", ("DAMAGE", "+15% DAMAGE") }, { "health", ("HEALTH", "+25% MAX HEALTH") },
                { "ammo", ("QUICK RELOAD", "BIGGER MAGS, FASTER RELOAD") }, { "scrap", ("SCRAP RUSH", "+50% SCRAP") },
            };
            foreach (var bo in cfg.boosters)
            {
                bo.icon = PI("booster_" + bo.id);
                if (words.TryGetValue(bo.id, out var w)) { bo.displayName = w.Item1; bo.description = w.Item2; }
            }
            EditorUtility.SetDirty(cfg);

            var go = Window(menu, skins, "Loadout", "LOADOUT", out var panel);
            var ui = go.AddComponent<LoadoutMenuUI>();
            ui.window = go.GetComponent<MenuWindowUI>();
            var wallet = panel.Find("Wallet"); if (wallet != null) Object.DestroyImmediate(wallet.gameObject);   // no money here
            Label(panel, "Hint", "TAP A BOOSTER TO EQUIP IT  ·  TAKE 2 INTO THE MATCH", 30, 0.22f, 0.8f, 0.96f, 0.87f, TextAnchor.MiddleCenter, Color.white);
            ui.counter = Label(panel, "Counter", "", 26, 0.04f, 0.72f, 0.5f, 0.78f, TextAnchor.MiddleLeft, Green);
            // left: the four boosters, 2 x 2
            var scroll = List(panel, "Boosters", 0.04f, 0.05f, 0.5f, 0.72f, horizontal: false, out var content, grid: true, clear: true);
            var grid = content.GetComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(250, 250); grid.spacing = new Vector2(22, 22);
            ui.list = content;
            var card = Card(content, "CardTemplate", 0, 0);
            Img(card, "Glow", P("ready"), -0.02f, -0.02f, 1.02f, 1.02f, new Color(1f, 0.8f, 0.3f, 0.8f));   // a gold edge, the card keeps its size
            var cnt = Label(card, "Count", "x3", 34, 0.66f, 0.6f, 0.95f, 0.78f, TextAnchor.MiddleRight, Color.white);    // how many are left
            cnt.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Img(card, "Icon", null, 0.12f, 0.27f, 0.88f, 0.93f, Color.white).GetComponent<Image>().preserveAspect = true;
            Label(card, "Name", "", 34, 0.04f, 0.07f, 0.96f, 0.26f, TextAnchor.MiddleCenter, Color.white);
            Ribbon(card, "Equipped", "EQUIPPED");
            var bt = Img(card, "Button", null, 0f, 0f, 1f, 1f, new Color(0, 0, 0, 0));
            bt.GetComponent<Image>().raycastTarget = true; bt.gameObject.AddComponent<Button>().targetGraphic = bt.GetComponent<Image>();
            // right: the large frame with the picked booster's details
            var frame = Img(panel, "Details", P("tile_legendary"), 0.53f, 0.05f, 0.96f, 0.78f, Color.white);
            ui.detailIcon = Img(frame, "Icon", null, 0.18f, 0.48f, 0.82f, 0.95f, Color.white).GetComponent<Image>();
            ui.detailName = Label(frame, "Name", "", 54, 0.05f, 0.37f, 0.95f, 0.48f, TextAnchor.MiddleCenter, Color.white);
            ui.detailDesc = Label(frame, "Desc", "", 32, 0.05f, 0.29f, 0.95f, 0.37f, TextAnchor.MiddleCenter, Green);
            ui.detailStats = Label(frame, "Stats", "", 24, 0.05f, 0.17f, 0.95f, 0.29f, TextAnchor.MiddleCenter, Soft);
            ui.detailState = Label(frame, "State", "", 26, 0.05f, 0.13f, 0.95f, 0.18f, TextAnchor.MiddleCenter, Green);
            ui.detailButton = Btn(frame, "Equip", "EQUIP", 0.25f, 0.03f, 0.75f, 0.12f);
            ui.detailButtonLabel = ui.detailButton.GetComponentInChildren<Text>();
            ui.cardTemplate = card.gameObject;
            return ui;
        }

        /// LOADOUT tile attached to START's left, built from the COLLECTION tile (same frame, white icon, label under it);
        /// the rank badge moves left of it.
        static Button LoadoutButton(Transform menu)
        {
            var start = menu.Find("SafeArea/MainMenu/StartGame");
            var old = start.Find("Loadout"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var src = menu.Find("SafeArea/MainMenu/SideTiles/Locker").gameObject;
            var tile = Object.Instantiate(src, start); tile.name = "Loadout";
            var trt = (RectTransform)tile.transform;
            trt.anchorMin = new Vector2(0f, 0f); trt.anchorMax = new Vector2(0f, 1f);          // joined to START's left edge, same height
            trt.pivot = new Vector2(1f, 0.5f); trt.anchoredPosition = Vector2.zero; trt.sizeDelta = Vector2.zero;
            var fit = tile.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; fit.aspectRatio = 1f;
            var icon = tile.transform.Find("Icon").GetComponent<Image>(); icon.sprite = PI("menu_loadout"); icon.preserveAspect = true;
            Anchor(icon.rectTransform, 0.27f, 0.33f, 0.73f, 0.87f);
            var lt = tile.transform.Find("Label").GetComponent<Text>(); lt.text = "LOADOUT";
            Anchor(lt.rectTransform, 0.04f, 0.05f, 0.96f, 0.3f);                                   // inside the frame, under the chest
            lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 10; lt.resizeTextMaxSize = 30;
            var b = tile.GetComponent<Button>(); b.onClick = new Button.ButtonClickedEvent();
            // rank badge left of the tile: the tile is as wide as START is high, START's width = height * its aspect
            var sfit = start.GetComponent<AspectRatioFitter>(); float ar = sfit != null && sfit.aspectRatio > 0 ? sfit.aspectRatio : 3f;
            float x = -(1f / ar + 0.03f);
            var rank = start.Find("RankEmblem") as RectTransform;
            if (rank != null) { Undo.RecordObject(rank, "Lobby layout"); rank.anchorMin = new Vector2(x, rank.anchorMin.y); rank.anchorMax = new Vector2(x, rank.anchorMax.y); rank.pivot = new Vector2(1f, rank.pivot.y); rank.anchoredPosition = new Vector2(0f, rank.anchoredPosition.y); }
            return b;
        }

        /// The match HUD's two booster bars (top left, under the vitals): picture, a bar filling with scrap, a glow while on.
        static void BoosterHUD(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects()) if (r.name == "BoosterHUD") Object.DestroyImmediate(r);
            var lobbyCanvas = GameObject.Find("LobbyCanvas");
            var go = new GameObject("BoosterHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(BoosterHUDUI));
            Undo.RegisterCreatedObjectUndo(go, "Booster HUD");
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
            var src = lobbyCanvas.GetComponent<CanvasScaler>(); var cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = src.uiScaleMode; cs.referenceResolution = src.referenceResolution; cs.matchWidthOrHeight = src.matchWidthOrHeight;
            var hide = System.Type.GetType("ZombieRush.UI.Kit.HideInLobby, Assembly-CSharp");
            if (hide != null) go.AddComponent(hide);
            var ui = go.GetComponent<BoosterHUDUI>();
            ui.slots = new BoosterHUDUI.SlotView[2];
            for (int i = 0; i < 2; i++)
            {
                float y1 = 0.71f - i * 0.075f;                     // under the Vitals scrap counter (ends at ~0.73)
                var row = Img(go.transform, "Booster" + i, P("row_free"), 0.01f, y1 - 0.065f, 0.19f, y1, Color.white);
                var v = new BoosterHUDUI.SlotView { root = row.gameObject };
                v.glow = Img(row, "Glow", P("ready"), -0.04f, -0.2f, 1.04f, 1.2f, Gold).gameObject;
                v.icon = Img(row, "Icon", null, 0.02f, 0.05f, 0.24f, 0.95f, Color.white).GetComponent<Image>();
                var bar = Img(row, "Bar", P("track"), 0.27f, 0.18f, 0.97f, 0.42f, new Color(1, 1, 1, 0.18f));
                v.fill = Img(bar, "Fill", P("track"), 0f, 0f, 1f, 1f, Green).GetComponent<Image>();
                v.fill.type = Image.Type.Filled; v.fill.fillMethod = Image.FillMethod.Horizontal;
                v.label = Label(row, "Label", "", 24, 0.27f, 0.45f, 0.97f, 0.95f, TextAnchor.MiddleLeft, Color.white);
                ui.slots[i] = v;
            }
        }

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
        // icon inside the STORE / COLLECTION / LOADOUT tiles: a small centred picture with room around it
        const float TileIconLo = 0.25f, TileIconHi = 0.75f;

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
