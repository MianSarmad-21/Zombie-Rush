using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Cosmetics;

namespace ZombieRush.UI
{
    /// SKINS from the main menu: a hand-built window (LobbyCanvas/Menu/Skins). Weapon tabs along the top; the chosen
    /// weapon's skins as cards in a scrolling list (cloned from `cardTemplate`, kept inside the list's content), the
    /// standard look first; the picked card shows large on the right with its rarity and what it takes, and one button
    /// equips it (or unlocks it at the level it asks for). Skins, ownership and the equipped look come from the
    /// cosmetics side (GunSkinCatalog, GunSkins); a skin with a price is bought with the Wallet's coins (or gems) through
    /// GunSkins.TryBuy and worn at once, the button greyed while the wallet is short.
    /// A skin's look comes in a download pack (SkinPacks): an owned skin whose pack isn't on the device shows
    /// DOWNLOAD with the pack's size, then the progress; a skin bought before its pack is there downloads it, then is worn.
    public class SkinsMenuUI : MonoBehaviour
    {
        [Serializable]
        public class Tab
        {
            [Tooltip("WeaponData key: pistol, rifle, shotgun.")]
            public string weaponKey;
            public Button button;
            [Tooltip("Lit while this tab is picked.")]
            public GameObject selected;
            [Tooltip("The standard look's card picture (the weapon's icon).")]
            public Sprite standardIcon;
        }

        [Tooltip("The whole window (dimmer and panel).")]
        public GameObject root;
        public Button backButton;
        public Tab[] tabs = new Tab[0];

        [Header("List")]
        [Tooltip("The list's content: cards are added here.")]
        public Transform list;
        [Tooltip("One card (Icon, Name, Rarity, State, Selected, Equipped), inside the list, kept hidden.")]
        public GameObject cardTemplate;
        public ScrollRect scroll;

        [Header("Preview")]
        public Image previewIcon;
        public Text previewName;
        public Text previewRarity;
        [Tooltip("Under the name: how this skin is got.")]
        public Text previewNote;
        public Button actionButton;
        public Text actionLabel;
        [Tooltip("Coin / gem mark inside the action button, shown with a price.")]
        public Image actionCoin;
        public Image actionGem;

        [Header("Rarity (colours come from GunSkinCatalog; names by rarity: common, rare, epic, legendary)")]
        public string[] rarityNames = { "COMMON", "RARE", "EPIC", "LEGENDARY" };
        public Color standardColor = new Color(0.66f, 0.63f, 0.58f);

        [Header("Words")]
        public string standardName = "STANDARD";
        public string standardNote = "THE ISSUE LOOK";
        public string equipWord = "EQUIP";
        public string equippedWord = "EQUIPPED";
        public string unlockWord = "UNLOCK";
        [Tooltip("{0} = level.")]
        public string levelLockedFormat = "REACH LEVEL {0}";
        [Tooltip("{0} = level.")]
        public string levelNoteFormat = "UNLOCKS AT LEVEL {0}";
        [Tooltip("{0} = coins.")]
        public string coinNoteFormat = "{0:N0} COINS";
        [Tooltip("{0} = gems.")]
        public string gemNoteFormat = "{0:N0} GEMS";
        public string storeNote = "STORE PACK";
        public string comingSoonWord = "COMING SOON";
        [Tooltip("The buy button with a price. {0} = price.")]
        public string buyFormat = "BUY  {0:N0}";
        public string buyStoreWord = "BUY";
        [Tooltip("Note when the wallet is short. {0} = how many more.")]
        public string needCoinsFormat = "NEED {0:N0} MORE COINS";
        public string needGemsFormat = "NEED {0:N0} MORE GEMS";
        public string storeFailedWord = "PURCHASE DIDN'T GO THROUGH";
        public string notForSaleWord = "NOT FOR SALE";
        public Color shortColor = new Color(1f, 0.35f, 0.3f, 1f);
        public Color noteColor = new Color(0.66f, 0.63f, 0.58f, 1f);
        public string ownedWord = "OWNED";
        public string lockedWord = "LOCKED";

        [Header("Download packs")]
        [Tooltip("{0} = the pack's size, e.g. 14 MB.")]
        public string downloadFormat = "DOWNLOAD  {0}";
        [Tooltip("{0} = percent done.")]
        public string downloadingFormat = "DOWNLOADING  {0:0}%";
        public string checkingWord = "CHECKING...";
        public string retryWord = "TRY AGAIN";
        public string downloadFailedWord = "DOWNLOAD FAILED. CHECK YOUR CONNECTION";
        [Tooltip("Note under the name when the pack isn't on the device. {0} = pack name.")]
        public string packNoteFormat = "IN THE {0} PACK";
        [Tooltip("Card state when the skin is owned but its pack isn't on the device.")]
        public string notDownloadedWord = "DOWNLOAD";

        Action onClosed;
        int tabIndex;
        string pickedId = "";   // "" = the standard look
        readonly List<GameObject> cards = new List<GameObject>();

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (backButton != null) backButton.onClick.AddListener(Close);
            if (actionButton != null) actionButton.onClick.AddListener(Act);
            for (int i = 0; i < tabs.Length; i++)
            {
                int k = i;
                if (tabs[i].button != null) tabs[i].button.onClick.AddListener(() => PickTab(k));
            }
        }

        void OnEnable()
        {
            GunSkins.Changed += OnSkinsChanged;
            Wallet.Changed += OnWalletChanged;
            SkinPacks.Changed += OnPackChanged;
        }

        void OnDisable()
        {
            GunSkins.Changed -= OnSkinsChanged;
            Wallet.Changed -= OnWalletChanged;
            SkinPacks.Changed -= OnPackChanged;
        }

        void OnPackChanged(string packId) { if (IsOpen && tabs.Length > 0) Rebuild(); }

        // the progress on the button while the picked skin's pack downloads
        void Update()
        {
            var s = IsOpen && tabs.Length > 0 ? Picked() : null;
            if (s == null || SkinPacks.StateOf(s.pack) != SkinPacks.State.Downloading || actionLabel == null) return;
            actionLabel.text = string.Format(downloadingFormat, SkinPacks.Progress(s.pack) * 100f);
        }

        void OnWalletChanged(int coins, int gems) { if (IsOpen && tabs.Length > 0) ShowPicked(); }

        void OnSkinsChanged(string weaponKey)
        {
            if (IsOpen && tabs.Length > 0 && weaponKey == tabs[tabIndex].weaponKey) Rebuild();
        }

        public void Open(Action closed = null)
        {
            onClosed = closed;
            if (root != null) root.SetActive(true);
            SkinPacks.CheckAll();
            PickTab(Mathf.Clamp(tabIndex, 0, Mathf.Max(0, tabs.Length - 1)));
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            var c = onClosed; onClosed = null;
            c?.Invoke();
        }

        void PickTab(int i)
        {
            if (tabs.Length == 0) return;
            tabIndex = i;
            for (int t = 0; t < tabs.Length; t++)
                if (tabs[t].selected != null) tabs[t].selected.SetActive(t == i);
            pickedId = GunSkins.Equipped(tabs[i].weaponKey) ?? "";
            Rebuild();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        GunSkin[] Skins()
        {
            var cat = GunSkinCatalog.Current;
            return cat != null ? cat.ForWeapon(tabs[tabIndex].weaponKey) ?? new GunSkin[0] : new GunSkin[0];
        }

        void Rebuild()
        {
            if (list == null || cardTemplate == null || tabs.Length == 0) return;
            foreach (var c in cards) if (c != null) Destroy(c);
            cards.Clear();
            var tab = tabs[tabIndex];
            string equipped = GunSkins.Equipped(tab.weaponKey) ?? "";
            AddCard("", standardName, tab.standardIcon, standardColor, equipped == "", true);
            foreach (var s in Skins())
                if (s != null) AddCard(s.id, Title(s), s.icon, RarityColor(s), equipped == s.id, GunSkins.IsOwned(s.id));
            ShowPicked();
        }

        void AddCard(string id, string title, Sprite icon, Color rarity, bool equipped, bool owned)
        {
            var go = Instantiate(cardTemplate, list);
            go.name = "Card_" + (id == "" ? "standard" : id);
            Set(go.transform, "Name", title);
            var skin = id == "" ? null : GunSkinCatalog.Current.Find(id);
            bool here = skin == null || SkinPacks.StateOf(skin.pack) == SkinPacks.State.Ready;
            Set(go.transform, "State", equipped ? equippedWord : owned ? (here ? ownedWord : notDownloadedWord) : lockedWord);
            var ic = Find<Image>(go.transform, "Icon");
            if (ic != null) { ic.sprite = icon; ic.enabled = icon != null; ic.preserveAspect = true; }
            var bar = Find<Image>(go.transform, "Rarity");
            if (bar != null) bar.color = rarity;
            var eq = go.transform.Find("Equipped");
            if (eq != null) eq.gameObject.SetActive(equipped);
            var lk = go.transform.Find("Lock");
            if (lk != null) lk.gameObject.SetActive(!owned);
            var sel = go.transform.Find("Selected");
            if (sel != null) sel.gameObject.SetActive(id == pickedId);
            if (go.TryGetComponent(out Button b)) b.onClick.AddListener(() => { pickedId = id; MarkPicked(); ShowPicked(); });
            go.SetActive(true);
            cards.Add(go);
        }

        void MarkPicked()
        {
            foreach (var c in cards)
            {
                var sel = c != null ? c.transform.Find("Selected") : null;
                if (sel != null) sel.gameObject.SetActive(c.name == "Card_" + (pickedId == "" ? "standard" : pickedId));
            }
        }

        GunSkin Picked()
        {
            if (pickedId == "") return null;
            foreach (var s in Skins()) if (s != null && s.id == pickedId) return s;
            return null;
        }

        void ShowPicked()
        {
            var tab = tabs[tabIndex];
            var s = Picked();
            if (s == null) pickedId = "";
            string equipped = GunSkins.Equipped(tab.weaponKey) ?? "";
            if (previewIcon != null) { var sp = s != null ? s.icon : tab.standardIcon; previewIcon.sprite = sp; previewIcon.enabled = sp != null; previewIcon.preserveAspect = true; }
            if (previewName != null) previewName.text = s != null ? Title(s) : standardName;
            if (previewRarity != null)
            {
                previewRarity.text = s != null ? RarityName(s) : "";
                previewRarity.color = s != null ? RarityColor(s) : standardColor;
            }
            if (previewNote != null) { previewNote.text = s != null ? HowToGet(s) : standardNote; previewNote.color = noteColor; }
            if (actionCoin != null) actionCoin.gameObject.SetActive(false);
            if (actionGem != null) actionGem.gameObject.SetActive(false);

            bool owned = s == null || GunSkins.IsOwned(s.id);
            bool isEquipped = pickedId == equipped;
            var pack = s != null ? SkinPacks.StateOf(s.pack) : SkinPacks.State.Ready;
            string label; bool can;
            if (owned && pack != SkinPacks.State.Ready) { DownloadButton(s, pack, out label, out can); }
            else if (owned) { label = isEquipped ? equippedWord : equipWord; can = !isEquipped; }
            else if (s.unlockLevel > 0)
            {
                int level = PlayerProfile.Level(out _, out _);
                can = level >= s.unlockLevel;
                label = can ? unlockWord : string.Format(levelLockedFormat, s.unlockLevel);
            }
            else
            {
                var pay = Payment(s);
                if (pay == SkinPayment.Coins || pay == SkinPayment.Gems)
                {
                    bool coins = pay == SkinPayment.Coins;
                    int price = coins ? s.coinPrice : s.gemPrice;
                    label = string.Format(buyFormat, price);
                    can = GunSkins.CanAfford(s, pay);
                    var mark = coins ? actionCoin : actionGem;
                    if (mark != null) mark.gameObject.SetActive(true);
                    if (!can && previewNote != null)
                    {
                        int have = coins ? Wallet.Coins : Wallet.Gems;
                        previewNote.text = string.Format(coins ? needCoinsFormat : needGemsFormat, price - have);
                        previewNote.color = shortColor;
                    }
                }
                else if (pay == SkinPayment.RealMoney) { label = buyStoreWord; can = true; }
                else { label = comingSoonWord; can = false; }
            }
            if (actionLabel != null) actionLabel.text = label;
            if (actionButton != null) actionButton.interactable = can;
        }

        /// The action button for an owned skin whose pack isn't on the device: its size, the progress, or try again.
        void DownloadButton(GunSkin s, SkinPacks.State pack, out string label, out bool can)
        {
            var info = GunSkinCatalog.Current.Pack(s.pack);
            if (previewNote != null && info != null) previewNote.text = string.Format(packNoteFormat, info.displayName.ToUpperInvariant());
            switch (pack)
            {
                case SkinPacks.State.NotDownloaded:
                    label = string.Format(downloadFormat, SizeText(SkinPacks.SizeOf(s.pack))); can = true; return;
                case SkinPacks.State.Downloading:
                    label = string.Format(downloadingFormat, SkinPacks.Progress(s.pack) * 100f); can = false; return;
                case SkinPacks.State.Failed:
                    label = retryWord; can = true;
                    if (previewNote != null) { previewNote.text = downloadFailedWord; previewNote.color = shortColor; }
                    return;
                default:
                    label = checkingWord; can = false; return;
            }
        }

        static string SizeText(long bytes) =>
            bytes >= 1 << 20 ? $"{bytes / 1048576f:0} MB" : $"{Mathf.Max(1, bytes / 1024)} KB";

        /// Downloads the skin's pack, then puts the skin on.
        void DownloadThenEquip(string key, string id, string packId)
        {
            SkinPacks.Download(packId, ok =>
            {
                if (ok) GunSkins.Equip(key, id);
                if (IsOpen) Rebuild();
            });
            ShowPicked();
        }

        void Act()
        {
            var tab = tabs[tabIndex];
            var s = Picked();
            if (s != null && GunSkins.IsOwned(s.id) && SkinPacks.StateOf(s.pack) != SkinPacks.State.Ready)
            {
                DownloadThenEquip(tab.weaponKey, s.id, s.pack);
                return;
            }
            if (s != null && !GunSkins.IsOwned(s.id))
            {
                if (s.unlockLevel > 0)
                {
                    if (PlayerProfile.Level(out _, out _) < s.unlockLevel) return;
                    GunSkins.Grant(s.id);
                    if (SkinPacks.StateOf(s.pack) != SkinPacks.State.Ready) { DownloadThenEquip(tab.weaponKey, s.id, s.pack); return; }
                }
                else
                {
                    // bought: coins or gems from the wallet (or the store), then worn straight away
                    string id = s.id, key = tab.weaponKey;
                    if (actionButton != null) actionButton.interactable = false;
                    GunSkins.TryBuy(id, result =>
                    {
                        if (result == BuyResult.Bought || result == BuyResult.AlreadyOwned)
                        {
                            if (SkinPacks.StateOf(s.pack) != SkinPacks.State.Ready) { DownloadThenEquip(key, id, s.pack); Rebuild(); return; }
                            GunSkins.Equip(key, id);
                            Rebuild();
                            return;
                        }
                        ShowPicked();
                        if (previewNote == null) return;
                        string msg = result == BuyResult.NotEnoughCoins ? string.Format(needCoinsFormat, Mathf.Max(0, s.coinPrice - Wallet.Coins))
                                   : result == BuyResult.NotEnoughGems ? string.Format(needGemsFormat, Mathf.Max(0, s.gemPrice - Wallet.Gems))
                                   : result == BuyResult.StoreFailed ? storeFailedWord : notForSaleWord;
                        previewNote.text = msg;
                        previewNote.color = shortColor;
                    });
                    return;
                }
            }
            GunSkins.Equip(tab.weaponKey, pickedId);   // Changed rebuilds the list
            Rebuild();
        }

        /// How a skin is paid for, the way GunSkins.TryBuy picks it: coins first, then gems, then the store.
        static SkinPayment Payment(GunSkin s)
        {
            if (s.coinPrice > 0) return SkinPayment.Coins;
            if (s.gemPrice > 0) return SkinPayment.Gems;
            if (!string.IsNullOrEmpty(s.productId)) return SkinPayment.RealMoney;
            return SkinPayment.Auto;
        }

        string HowToGet(GunSkin s)
        {
            if (GunSkins.IsOwned(s.id)) return ownedWord;
            if (s.unlockLevel > 0) return string.Format(levelNoteFormat, s.unlockLevel);
            if (s.coinPrice > 0) return string.Format(coinNoteFormat, s.coinPrice);
            if (s.gemPrice > 0) return string.Format(gemNoteFormat, s.gemPrice);
            if (!string.IsNullOrEmpty(s.productId)) return storeNote;
            return lockedWord;
        }

        /// The kit writes names in capitals.
        static string Title(GunSkin s) => string.IsNullOrEmpty(s.displayName) ? s.id.ToUpperInvariant() : s.displayName.ToUpperInvariant();

        Color RarityColor(GunSkin s)
        {
            var cat = GunSkinCatalog.Current;
            return cat != null ? cat.ColorOf(s.rarity) : standardColor;
        }

        string RarityName(GunSkin s)
        {
            int r = (int)s.rarity;
            return r >= 0 && r < rarityNames.Length ? rarityNames[r] : s.rarity.ToString().ToUpperInvariant();
        }

        static T Find<T>(Transform t, string child) where T : Component
        {
            var c = t.Find(child);
            return c != null ? c.GetComponent<T>() : null;
        }

        static void Set(Transform t, string child, string text)
        {
            var c = Find<Text>(t, child);
            if (c != null) c.text = text;
        }
    }
}
