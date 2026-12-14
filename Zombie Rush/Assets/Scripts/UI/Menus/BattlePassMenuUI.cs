using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Cosmetics;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// BATTLE PASS (LobbyCanvas/Menu/BattlePass): the season's name, time left, tier and XP bar; every tier as a column in
    /// a sideways scrolling list (cloned from `tierTemplate`, kept inside the list) with its free reward on top and its
    /// premium reward below; tapping a ready reward claims it. UNLOCK PREMIUM asks to spend the season's gem price
    /// (ConfirmDialogUI); short of gems, it offers the GEMS store instead.
    public class BattlePassMenuUI : MonoBehaviour
    {
        public MenuWindowUI window;

        [Header("Header")]
        public Text seasonTitle;
        public Text seasonSubtitle;
        public Text timeLeft;
        public Text tierText;
        [Tooltip("The tier number inside the big disc.")]
        public Text tierNumber;
        public Image xpFill;
        public Text xpText;
        public Text boostText;

        [Header("Premium")]
        public Button premiumButton;
        public Text premiumPrice;
        public GameObject premiumOwned;
        public Button claimAllButton;
        public ConfirmDialogUI confirm;
        [Tooltip("Opened when the player is short of gems.")]
        public StoreMenuUI store;

        [Header("Tiers")]
        public Transform list;
        [Tooltip("One tier column: Number, Free (card), Premium (card); a card has Icon, Name, Amount, Lock, Check, Glow, Claim (button). Kept hidden inside the list.")]
        public GameObject tierTemplate;
        public ScrollRect scroll;
        [Tooltip("Marks the tier the player is on.")]
        public Color reachedColor = new Color(0.55f, 1f, 0.12f);
        public Color lockedColor = new Color(1f, 1f, 1f, 0.35f);

        [Header("Reward pictures (kinds without their own icon)")]
        public Sprite coinsIcon;
        [Tooltip("Coin rewards of 1,000 or more.")]
        public Sprite coinsBigIcon;
        [Tooltip("Tint for the coin picture (the lobby wallet's coin is a white shape tinted gold).")]
        public Color coinsTint = Color.white;
        public Sprite boostIcon;

        [Header("Card art (Tools/UI/make_pass_art.py)")]
        [Tooltip("Card by rarity: Common, Rare, Epic, Legendary.")]
        public Sprite[] rarityTiles = new Sprite[4];
        [Tooltip("Coins / boosts: the free row's card and the premium row's card.")]
        public Sprite freeTile, premiumTile;
        public Sprite nodeOn, nodeOff;
        public Color trackOn = new Color(1f, 0.78f, 0.25f), trackOff = new Color(1f, 1f, 1f, 0.15f);
        [Tooltip("Claimable cards' gold frame pulses between these alphas.")]
        public float pulseMin = 0.45f, pulseMax = 1f, pulseSpeed = 2.2f;

        [Header("Words")]
        [Tooltip("{0} = days, {1} = hours.")]
        public string timeLeftFormat = "ENDS IN {0}D {1}H";
        public string seasonOverWord = "SEASON OVER";
        public string startsWord = "STARTS SOON";
        [Tooltip("{0} = tier, {1} = last tier.")]
        public string tierFormat = "TIER {0}/{1}";
        [Tooltip("{0} = xp into the tier, {1} = xp a tier takes.")]
        public string xpFormat = "{0:N0} / {1:N0} XP";
        public string maxedWord = "PASS COMPLETE";
        [Tooltip("{0} = matches.")]
        public string boostFormat = "DOUBLE XP: {0} MATCHES";
        [Tooltip("{0} = gems.")]
        public string confirmFormat = "UNLOCK THE PREMIUM PASS FOR {0:N0} GEMS?";
        [Tooltip("{0} = gems still needed.")]
        public string shortFormat = "YOU NEED {0:N0} MORE GEMS. GET GEMS?";
        [Tooltip("{0} = matches.")]
        public string boostAmountFormat = "x2 XP · {0}";

        class Card { public Color tint = Color.white; public GameObject root; public Image icon; public Text name, amount; public GameObject lockMark, check, glow, dim; public Button claim; }
        class Column { public int tier; public GameObject root; public Text number; public Image node, track; public Card free, premium; }
        readonly List<Image> pulsing = new List<Image>();
        readonly List<Column> columns = new List<Column>();
        bool built;

        public bool IsOpen => window != null && window.IsOpen;

        void Awake()
        {
            if (tierTemplate != null) tierTemplate.SetActive(false);
            if (premiumButton != null) premiumButton.onClick.AddListener(AskPremium);
            if (claimAllButton != null) claimAllButton.onClick.AddListener(() => { if (BattlePass.ClaimAll() > 0) MenuSounds.Coins(); Refresh(); });
            BattlePass.Changed += Refresh;
            Wallet.Changed += OnWallet;
        }

        void OnDestroy()
        {
            BattlePass.Changed -= Refresh;
            Wallet.Changed -= OnWallet;
        }

        void OnWallet(int coins, int gems) { if (IsOpen) Refresh(); }

        public void Open(Action closed = null)
        {
            Build();
            Refresh();
            window.Open(closed);
            MenuSounds.Open();
            ScrollToCurrent();
        }

        public void Close() => window.Close();

        void Update()
        {
            if (!IsOpen) return;
            if (timeLeft != null && Time.frameCount % 60 == 0) RefreshTime();
            float a = Mathf.Lerp(pulseMin, pulseMax, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed * Mathf.PI));
            foreach (var g in pulsing) if (g != null && g.gameObject.activeInHierarchy) { var col = g.color; col.a = a; g.color = col; }
        }

        void Build()
        {
            var s = BattlePass.Season;
            if (built || s == null || list == null || tierTemplate == null) return;
            built = true;
            for (int i = 1; i <= s.MaxTier; i++)
            {
                var go = Instantiate(tierTemplate, list);
                go.name = "Tier_" + i;
                go.SetActive(true);
                var col = new Column { tier = i, root = go, number = Find<Text>(go, "Number"), node = Find<Image>(go, "Node"), track = Find<Image>(go, "Track") };
                col.free = MakeCard(Child(go, "Free"), s.tiers[i - 1].free, i, false);
                col.premium = MakeCard(Child(go, "Premium"), s.tiers[i - 1].premium, i, true);
                if (col.number != null) col.number.text = i.ToString();
                columns.Add(col);
            }
        }

        Card MakeCard(GameObject root, PassReward r, int tier, bool premium)
        {
            if (root == null) return null;
            var c = new Card
            {
                root = root, icon = Find<Image>(root, "Icon"), name = Find<Text>(root, "Name"), amount = Find<Text>(root, "Amount"),
                lockMark = Child(root, "Lock"), check = Child(root, "Check"), glow = Child(root, "Glow"), dim = Child(root, "Dim"), claim = Find<Button>(root, "Claim")
            };
            Describe(r, out var sprite, out var label, out var amount, out var rarity);
            if (r.kind == PassRewardKind.Coins) c.tint = coinsTint;
            if (c.icon != null) { c.icon.sprite = sprite; c.icon.enabled = sprite != null; c.icon.preserveAspect = true; c.icon.color = c.tint; }
            if (c.name != null) c.name.text = label;
            if (c.amount != null) c.amount.text = amount;
            if (c.claim != null) c.claim.onClick.AddListener(() =>
            {
                if (BattlePass.Claim(tier, premium)) { if (r.kind == PassRewardKind.Coins) MenuSounds.Coins(); else MenuSounds.Item(); Refresh(); }
                else MenuSounds.Tap();
            });
            var frame = root.GetComponent<Image>();
            if (frame != null)
            {
                var tile = rarity.HasValue && rarityTiles.Length > (int)rarity.Value ? rarityTiles[(int)rarity.Value] : premium ? premiumTile : freeTile;
                if (tile != null) { frame.sprite = tile; frame.color = Color.white; frame.type = Image.Type.Simple; }
            }
            if (c.glow != null) { var g = c.glow.GetComponent<Image>(); if (g != null) pulsing.Add(g); }
            root.SetActive(!r.IsEmpty);
            return c;
        }

        void Describe(PassReward r, out Sprite sprite, out string label, out string amount, out SkinRarity? rarity)
        {
            sprite = null; label = ""; amount = ""; rarity = null;
            switch (r.kind)
            {
                case PassRewardKind.Coins: sprite = r.amount >= 1000 && coinsBigIcon != null ? coinsBigIcon : coinsIcon; label = r.amount.ToString("N0"); amount = "COINS"; break;
                case PassRewardKind.Booster:
                    var bo = BoosterConfig.Current.Find(r.id);
                    if (bo != null) { sprite = bo.icon; label = bo.displayName + " X" + r.amount; amount = "BOOSTER"; }
                    break;
                case PassRewardKind.XpBoost: sprite = boostIcon; label = "2X XP"; amount = r.amount == 1 ? "1 MATCH" : r.amount + " MATCHES"; break;
                case PassRewardKind.GunSkin:
                    var skin = GunSkinCatalog.Current.Find(r.id);
                    if (skin != null) { sprite = skin.icon; label = skin.displayName.ToUpperInvariant(); amount = skin.weaponKey.ToUpperInvariant(); rarity = skin.rarity; }
                    break;
                default:
                    var item = CosmeticCatalog.Current.Find(r.id);
                    if (item != null) { sprite = item.icon; label = item.displayName.ToUpperInvariant(); amount = KindWord(item.kind); rarity = item.rarity; }
                    break;
            }
        }

        static string KindWord(CosmeticKind k) => k switch
        {
            CosmeticKind.Badge => "BADGE", CosmeticKind.Banner => "BANNER",
            CosmeticKind.TurretSkin => "TURRET SKIN", _ => "GRENADE SKIN"
        };

        void Refresh()
        {
            var s = BattlePass.Season;
            if (s == null) return;
            if (seasonTitle != null) seasonTitle.text = s.title;
            if (seasonSubtitle != null) seasonSubtitle.text = s.subtitle;
            RefreshTime();
            int tier = BattlePass.Tier;
            if (tierText != null) tierText.text = string.Format(tierFormat, tier, s.MaxTier);
            if (tierNumber != null) tierNumber.text = tier.ToString();
            bool maxed = tier >= s.MaxTier;
            if (xpFill != null) xpFill.fillAmount = maxed ? 1f : BattlePass.XpIntoTier / (float)Mathf.Max(1, s.xpPerTier);
            if (xpText != null) xpText.text = maxed ? maxedWord : string.Format(xpFormat, BattlePass.XpIntoTier, s.xpPerTier);
            if (boostText != null)
            {
                boostText.text = BattlePass.BoostMatches > 0 ? string.Format(boostFormat, BattlePass.BoostMatches) : "";
            }
            bool premium = BattlePass.Premium;
            if (premiumButton != null) premiumButton.gameObject.SetActive(!premium);
            if (premiumOwned != null) premiumOwned.SetActive(premium);
            if (premiumPrice != null) premiumPrice.text = s.premiumGemPrice.ToString("N0");
            if (claimAllButton != null) claimAllButton.gameObject.SetActive(BattlePass.Unclaimed > 0);

            foreach (var c in columns)
            {
                if (c.number != null) c.number.color = c.tier <= tier ? new Color(0.1f, 0.07f, 0.02f) : lockedColor;
                if (c.node != null) c.node.sprite = c.tier <= tier ? nodeOn : nodeOff;
                if (c.track != null) c.track.color = c.tier <= tier ? trackOn : trackOff;
                Show(c.free, BattlePass.StateOf(c.tier, false));
                Show(c.premium, BattlePass.StateOf(c.tier, true));
            }
        }

        static void Show(Card c, BattlePass.ClaimState st)
        {
            if (c == null) return;
            if (c.lockMark != null) c.lockMark.SetActive(st == BattlePass.ClaimState.Locked || st == BattlePass.ClaimState.NeedsPremium);
            if (c.check != null) c.check.SetActive(st == BattlePass.ClaimState.Claimed);
            if (c.glow != null) c.glow.SetActive(st == BattlePass.ClaimState.Ready);
            if (c.dim != null)
            {
                bool claimed = st == BattlePass.ClaimState.Claimed;
                c.dim.SetActive(claimed || st == BattlePass.ClaimState.Locked || st == BattlePass.ClaimState.NeedsPremium);
                var di = c.dim.GetComponent<Image>(); if (di != null) di.color = new Color(1f, 1f, 1f, claimed ? 0.5f : 1f);
            }
            if (c.claim != null) c.claim.interactable = st == BattlePass.ClaimState.Ready;
            if (c.icon != null) c.icon.color = c.tint;
        }

        void RefreshTime()
        {
            var s = BattlePass.Season;
            if (s == null || timeLeft == null) return;
            if (s.Over) timeLeft.text = seasonOverWord;
            else if (!s.Running) timeLeft.text = startsWord;
            else { var l = s.Left; timeLeft.text = string.Format(timeLeftFormat, l.Days, l.Hours); }
        }

        void ScrollToCurrent()
        {
            var s = BattlePass.Season;
            if (scroll == null || s == null || s.MaxTier <= 1) return;
            Canvas.ForceUpdateCanvases();
            scroll.horizontalNormalizedPosition = Mathf.Clamp01((BattlePass.Tier - 2) / (float)(s.MaxTier - 1));
        }

        void AskPremium()
        {
            var s = BattlePass.Season;
            if (s == null || confirm == null) return;
            int need = s.premiumGemPrice - Wallet.Gems;
            if (need > 0)
            {
                MenuSounds.Denied();
                confirm.Ask(string.Format(shortFormat, need), () => { if (store != null) store.Open(); });
                return;
            }
            confirm.Ask(string.Format(confirmFormat, s.premiumGemPrice), () => { if (BattlePass.BuyPremium() == BattlePass.BuyResult.Bought) MenuSounds.Bought(); Refresh(); });
        }

        static GameObject Child(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.gameObject != root) return t.gameObject;
            return null;
        }

        static T Find<T>(GameObject root, string name) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<T>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
