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
        }

        void OnDestroy()
        {
            IapService.Changed -= Refresh;
            StoreService.Purchased -= OnPurchased;
        }

        public void Open(Action closed = null)
        {
            Build();
            Refresh();
            Say("");
            if (busy != null) busy.SetActive(false);
            if (IapService.State == IapService.Status.Failed || IapService.State == IapService.Status.Off) IapService.Connect();
            window.Open(closed);
            if (scroll != null) scroll.horizontalNormalizedPosition = 0f;
        }

        public void Close() => window.Close();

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
