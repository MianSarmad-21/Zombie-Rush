using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// GEMS store (LobbyCanvas/Menu/Store): the gem packs as cards in a scrolling list (cloned from `cardTemplate`, kept
    /// inside the list), each with its gem count, badge and local price; a Remove Ads card; Restore Purchases (iPhone).
    /// Buying goes through the platform store (IapService); the wallet pill updates itself when the gems arrive.
    public class StoreMenuUI : MonoBehaviour
    {
        public MenuWindowUI window;

        [Header("Gem packs")]
        public Transform list;
        [Tooltip("One card (Icon, Gems, Badge, Price button), inside the list, kept hidden.")]
        public GameObject cardTemplate;
        public ScrollRect scroll;
        [Tooltip("Pack pictures, smallest pack first (used when a pack has no icon of its own).")]
        public Sprite[] packIcons = new Sprite[0];
        [Tooltip("Card art per pack, smallest first (bigger packs get rarer-looking cards).")]
        public Sprite[] packTiles = new Sprite[0];

        [Header("Remove Ads")]
        public GameObject removeAdsCard;
        public Button removeAdsButton;
        public Text removeAdsPrice;
        public GameObject removeAdsOwned;

        [Header("Other")]
        public Button restoreButton;
        [Tooltip("Shown while a purchase is with the store.")]
        public GameObject busy;
        public Text message;

        [Header("Words")]
        [Tooltip("{0} = gems.")]
        public string gemsFormat = "{0:N0}";
        public string thanksWord = "THANK YOU! GEMS ADDED";
        public string failedWord = "PURCHASE NOT COMPLETED";
        public string offlineWord = "STORE NOT AVAILABLE - CHECK YOUR CONNECTION";
        public string noAdsWord = "ADS REMOVED";

        readonly List<(MonetizationConfig.GemPack pack, Text price, Button buy)> cards = new List<(MonetizationConfig.GemPack, Text, Button)>();
        bool built, buying;

        public enum Page { Specials, Skins, Avatars, Gems, Banners }

        [Header("Tabs (GUN SKINS opens the SKINS window through OpenSkins)")]
        public Button tabSpecials, tabSkins, tabAvatars, tabGems;
        public GameObject selSpecials, selAvatars, selGems;
        public GameObject pageSpecials, pageAvatars, pageGems, pageBanners;
        public Button tabBanners;
        public GameObject selBanners;
        public Transform bannerList;
        [Tooltip("One banner card (Art, Name, Price, Coin, Gem, Owned, Button), inside the list, kept hidden.")]
        public GameObject bannerTemplate;
        readonly List<(ZombieRush.Cosmetics.CosmeticItem item, GameObject card)> bannerCards = new List<(ZombieRush.Cosmetics.CosmeticItem, GameObject)>();
        public System.Action OpenSkins;

        [Header("Avatars")]
        public Transform avatarList;
        [Tooltip("One portrait card (Icon, Price, Coin, Owned, Button), inside the list, kept hidden.")]
        public GameObject avatarTemplate;
        public Sprite[] rarityTiles = new Sprite[4];

        [Header("Specials")]
        public Button bundleButton;
        public Text bundlePrice;
        public GameObject bundleOwned;
        public Text bundleContents;
        public Button boostButton;
        public Text boostPrice;
        public Text boostNote;

        readonly List<(int index, GameObject card)> avatarCards = new List<(int, GameObject)>();
        Page page = Page.Specials;

        public bool IsOpen => window != null && window.IsOpen;

        void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (removeAdsButton != null) removeAdsButton.onClick.AddListener(BuyRemoveAds);
            if (restoreButton != null)
            {
                restoreButton.onClick.AddListener(IapService.Restore);
                restoreButton.gameObject.SetActive(Application.platform == RuntimePlatform.IPhonePlayer || Application.isEditor);
            }
            IapService.Changed += Refresh;
            StoreService.Purchased += OnPurchased;
            if (avatarTemplate != null) avatarTemplate.SetActive(false);
            if (tabSpecials != null) tabSpecials.onClick.AddListener(() => ShowPage(Page.Specials));
            if (tabAvatars != null) tabAvatars.onClick.AddListener(() => ShowPage(Page.Avatars));
            if (tabGems != null) tabGems.onClick.AddListener(() => ShowPage(Page.Gems));
            if (tabBanners != null) tabBanners.onClick.AddListener(() => ShowPage(Page.Banners));
            if (bannerTemplate != null) bannerTemplate.SetActive(false);
            ZombieRush.Cosmetics.Cosmetic.Owned += _ => RefreshBanners();
            if (tabSkins != null) tabSkins.onClick.AddListener(() => { MenuSounds.Tap(); OpenSkins?.Invoke(); });
            if (bundleButton != null) bundleButton.onClick.AddListener(BuyBundle);
            if (boostButton != null) boostButton.onClick.AddListener(BuyBoost);
            AvatarShop.Owned += _ => RefreshAvatars();
        }

        void OnDestroy()
        {
            IapService.Changed -= Refresh;
            StoreService.Purchased -= OnPurchased;
        }

        public void Open(Page start, Action closed = null) { page = start; Open(closed); }

        public void Open(Action closed = null)
        {
            Build();
            BuildAvatars();
            ShowPage(page, silent: true);
            Refresh();
            Say("");
            if (busy != null) busy.SetActive(false);
            if (IapService.State == IapService.Status.Failed || IapService.State == IapService.Status.Off) IapService.Connect();
            window.Open(closed);
            MenuSounds.Open();
            if (scroll != null) scroll.horizontalNormalizedPosition = 0f;
        }

        public void Close() => window.Close();

        public void ShowPage(Page p, bool silent = false)
        {
            if (p == Page.Skins) { OpenSkins?.Invoke(); return; }
            page = p;
            if (!silent) MenuSounds.Tap();
            if (pageSpecials != null) pageSpecials.SetActive(p == Page.Specials);
            if (pageAvatars != null) pageAvatars.SetActive(p == Page.Avatars);
            if (pageGems != null) pageGems.SetActive(p == Page.Gems);
            if (selSpecials != null) selSpecials.SetActive(p == Page.Specials);
            if (selAvatars != null) selAvatars.SetActive(p == Page.Avatars);
            if (selGems != null) selGems.SetActive(p == Page.Gems);
            if (pageBanners != null) pageBanners.SetActive(p == Page.Banners);
            if (selBanners != null) selBanners.SetActive(p == Page.Banners);
            BuildBanners(); RefreshBanners();
            Refresh();
            RefreshAvatars();
        }

        void BuildBanners()
        {
            if (bannerCards.Count > 0 || bannerList == null || bannerTemplate == null) return;
            foreach (var it in ZombieRush.Cosmetics.CosmeticCatalog.Current.OfKind(ZombieRush.Cosmetics.CosmeticKind.Banner))
            {
                if (it.coinPrice <= 0 && it.gemPrice <= 0) continue;                       // season rewards are not sold
                var go = Instantiate(bannerTemplate, bannerList); go.SetActive(true); go.name = it.id;
                var art = Find<Image>(go, "Art"); if (art != null) art.sprite = it.art;
                var nm = Find<Text>(go, "Name"); if (nm != null) nm.text = it.displayName.ToUpperInvariant();
                var item = it;
                var b = Find<Button>(go, "Button"); if (b != null) b.onClick.AddListener(() =>
                {
                    if (ZombieRush.Cosmetics.Cosmetic.TryBuy(item)) { MenuSounds.Bought(); Say(item.displayName.ToUpperInvariant() + " EQUIPPED"); }
                    else { MenuSounds.Denied(); Say(item.coinPrice > 0 ? "NOT ENOUGH COINS" : "NOT ENOUGH GEMS"); }
                    RefreshBanners();
                });
                bannerCards.Add((it, go));
            }
        }

        void RefreshBanners()
        {
            foreach (var (it, go) in bannerCards)
            {
                bool owned = ZombieRush.Cosmetics.Cosmetic.IsOwned(it.id);
                var price = Find<Text>(go, "Price"); if (price != null) { price.text = (it.coinPrice > 0 ? it.coinPrice : it.gemPrice).ToString("N0"); price.gameObject.SetActive(!owned); }
                var coin = go.transform.Find("PriceRow/Coin"); if (coin != null) coin.gameObject.SetActive(!owned && it.coinPrice > 0);
                var gem = go.transform.Find("PriceRow/Gem"); if (gem != null) gem.gameObject.SetActive(!owned && it.coinPrice <= 0);
                var o = go.transform.Find("Owned"); if (o != null) o.gameObject.SetActive(owned);
            }
        }

        void BuildAvatars()
        {
            if (avatarCards.Count > 0 || avatarList == null || avatarTemplate == null) return;
            var sprites = ZombieRush.Data.ProgressConfig.Current.avatars;
            for (int i = MonetizationConfig.Current.freeAvatars; i < sprites.Length; i++)
            {
                var go = Instantiate(avatarTemplate, avatarList); go.name = "Avatar" + i; go.SetActive(true);
                var icon = Find<Image>(go, "Icon"); if (icon != null) { icon.sprite = sprites[i]; icon.preserveAspect = true; }
                var plate = go.GetComponent<Image>();
                var r = (int)AvatarShop.RarityOf(i);
                if (plate != null && rarityTiles.Length > r && rarityTiles[r] != null) { plate.sprite = rarityTiles[r]; plate.type = Image.Type.Simple; }
                int index = i;
                var b = Find<Button>(go, "Button"); if (b != null) b.onClick.AddListener(() => BuyAvatar(index));
                avatarCards.Add((i, go));
            }
        }

        void RefreshAvatars()
        {
            foreach (var (i, go) in avatarCards)
            {
                bool owned = AvatarShop.IsOwned(i);
                var price = Find<Text>(go, "Price"); if (price != null) { price.gameObject.SetActive(!owned); price.text = AvatarShop.PriceOf(i).ToString("N0"); }
                var coin = Find<Image>(go, "Coin"); if (coin != null) coin.gameObject.SetActive(!owned);
                var o = go.transform.Find("Owned"); if (o != null) o.gameObject.SetActive(owned);
                if (price != null && !owned) price.color = Wallet.Coins >= AvatarShop.PriceOf(i) ? Color.white : new Color(1f, 0.45f, 0.4f);
            }
        }

        void BuyAvatar(int i)
        {
            if (AvatarShop.IsOwned(i)) { ZombieRush.Core.PlayerProfile.Avatar = i; MenuSounds.Item(); Say("AVATAR EQUIPPED"); return; }
            if (AvatarShop.TryBuy(i)) { ZombieRush.Core.PlayerProfile.Avatar = i; MenuSounds.Bought(); Say("NEW AVATAR!"); }
            else { MenuSounds.Denied(); Say($"NEED {AvatarShop.PriceOf(i) - Wallet.Coins:N0} MORE COINS"); }
            RefreshAvatars();
        }

        void BuyBundle()
        {
            var cfg = MonetizationConfig.Current;
            if (buying || StoreService.IsOwned(cfg.starterProductId)) return;
            Begin();
            StoreService.Buy(cfg.starterProductId, ok => End(ok, ok ? "STARTER PACK UNLOCKED!" : FailWord()));
        }

        void BuyBoost()
        {
            var cfg = MonetizationConfig.Current;
            if (!Wallet.TrySpendCoins(cfg.boostCoins)) { MenuSounds.Denied(); Say($"NEED {cfg.boostCoins - Wallet.Coins:N0} MORE COINS"); return; }
            BattlePass.GrantReward(new PassReward { kind = PassRewardKind.XpBoost, amount = cfg.boostMatches });
            MenuSounds.Bought(); Say($"2X XP FOR {cfg.boostMatches} MATCHES!");
            Refresh();
        }

        void Build()
        {
            if (built || list == null || cardTemplate == null) return;
            built = true;
            var packs = MonetizationConfig.Current.gemPacks;
            for (int i = 0; i < packs.Length; i++)
            {
                var pack = packs[i];
                var card = Instantiate(cardTemplate, list);
                card.name = "Pack_" + pack.gems;
                card.SetActive(true);
                var plate = card.GetComponent<Image>();
                if (plate != null && packTiles.Length > 0) { plate.sprite = packTiles[Mathf.Min(i, packTiles.Length - 1)]; plate.type = Image.Type.Simple; plate.color = Color.white; }
                var icon = Find<Image>(card, "Icon");
                if (icon != null)
                {
                    var s = pack.icon != null ? pack.icon : packIcons.Length > 0 ? packIcons[Mathf.Min(i, packIcons.Length - 1)] : null;
                    if (s != null) icon.sprite = s;
                }
                var gems = Find<Text>(card, "Gems");
                if (gems != null) gems.text = string.Format(gemsFormat, pack.gems);
                var badge = Find<Text>(card, "Badge");
                if (badge != null)
                {
                    badge.text = pack.badge;
                    var holder = badge.transform.parent != card.transform ? badge.transform.parent.gameObject : badge.gameObject;
                    holder.SetActive(!string.IsNullOrEmpty(pack.badge));
                }
                var buy = Find<Button>(card, "Buy");
                var price = buy != null ? buy.GetComponentInChildren<Text>(true) : null;
                if (buy != null) buy.onClick.AddListener(() => BuyPack(pack));
                cards.Add((pack, price, buy));
            }
        }

        void Refresh()
        {
            foreach (var c in cards)
                if (c.price != null) c.price.text = IapService.Price(c.pack.productId, c.pack.fallbackPrice);
            var cfg = MonetizationConfig.Current;
            bool noAds = StoreService.NoAds;
            if (removeAdsCard != null) removeAdsCard.SetActive(!string.IsNullOrEmpty(cfg.removeAdsProductId));
            if (removeAdsButton != null) removeAdsButton.gameObject.SetActive(!noAds);
            if (removeAdsOwned != null) removeAdsOwned.SetActive(noAds);
            if (removeAdsPrice != null) removeAdsPrice.text = IapService.Price(cfg.removeAdsProductId, cfg.removeAdsFallbackPrice);
            bool starter = StoreService.IsOwned(cfg.starterProductId);
            if (bundleButton != null) bundleButton.gameObject.SetActive(!starter);
            if (bundleOwned != null) bundleOwned.SetActive(starter);
            if (bundlePrice != null) bundlePrice.text = IapService.Price(cfg.starterProductId, cfg.starterFallbackPrice);
            if (bundleContents != null) bundleContents.text = $"{cfg.starterGems:N0} GEMS  +  RIFLE SKIN  +  LEGENDARY AVATAR";
            if (boostPrice != null) boostPrice.text = cfg.boostCoins.ToString("N0");
            if (boostNote != null) boostNote.text = BattlePass.BoostMatches > 0 ? $"ACTIVE: {BattlePass.BoostMatches} MATCHES LEFT" : $"DOUBLE PASS XP FOR {cfg.boostMatches} MATCHES";
        }

        void BuyPack(MonetizationConfig.GemPack pack)
        {
            if (buying) return;
            Begin();
            IapService.Buy(pack.productId, ok => End(ok, ok ? thanksWord : FailWord()));
        }

        void BuyRemoveAds()
        {
            if (buying) return;
            Begin();
            StoreService.Buy(MonetizationConfig.Current.removeAdsProductId, ok => End(ok, ok ? noAdsWord : FailWord()));
        }

        string FailWord() => IapService.State == IapService.Status.Ready ? failedWord : offlineWord;

        void Begin() { buying = true; if (busy != null) busy.SetActive(true); Say(""); }

        void End(bool ok, string text)
        {
            buying = false;
            if (busy != null) busy.SetActive(false);
            if (ok) MenuSounds.Bought(); else MenuSounds.Denied();
            Say(text);
            Refresh();
        }

        void OnPurchased(string id) => Refresh();

        void Say(string text) { if (message != null) message.text = text; }

        static T Find<T>(GameObject root, string name) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<T>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
