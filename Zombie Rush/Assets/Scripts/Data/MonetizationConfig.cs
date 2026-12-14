using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// Everything about money in one place: gem packs and the Remove Ads purchase (Google Play / App Store products),
    /// the ad network's keys and ad units (Unity LevelPlay), and the revive ad. Resources/ZombieRush/Economy/MonetizationConfig.
    /// Product ids must match the ones made in Google Play Console / App Store Connect exactly.
    [CreateAssetMenu(fileName = "MonetizationConfig", menuName = "Zombie Rush/Monetization Config")]
    public class MonetizationConfig : ScriptableObject
    {
        [Serializable]
        public class GemPack
        {
            [Tooltip("Store product id (consumable), e.g. zr.gems.100.")]
            public string productId;
            public int gems;
            [Tooltip("Extra line on the card, e.g. BEST VALUE or +10% (empty = none).")]
            public string badge;
            [Tooltip("Price shown until the store answers with the real local price.")]
            public string fallbackPrice;
            public Sprite icon;
        }

        [Header("Gem packs (consumables)")]
        public GemPack[] gemPacks =
        {
            new GemPack { productId = "zr.gems.100", gems = 100, fallbackPrice = "$0.99" },
            new GemPack { productId = "zr.gems.550", gems = 550, badge = "+10%", fallbackPrice = "$4.99" },
            new GemPack { productId = "zr.gems.1200", gems = 1200, badge = "+20%", fallbackPrice = "$9.99" },
            new GemPack { productId = "zr.gems.2500", gems = 2500, badge = "POPULAR", fallbackPrice = "$19.99" },
            new GemPack { productId = "zr.gems.6500", gems = 6500, badge = "BEST VALUE", fallbackPrice = "$49.99" },
        };

        [Header("Avatars (profile portraits)")]
        [Tooltip("The first N portraits are free.")]
        public int freeAvatars = 5;
        [Tooltip("First portrait index of Common, Rare, Epic, Legendary.")]
        public int[] avatarRarityStarts = { 5, 25, 40, 52 };
        [Tooltip("Coin price by rarity: Common, Rare, Epic, Legendary.")]
        public int[] avatarPrices = { 750, 2000, 4500, 9000 };

        [Header("Store specials")]
        [Tooltip("One-time real-money starter pack (non-consumable).")]
        public string starterProductId = "zr.starter";
        public string starterFallbackPrice = "$4.99";
        public int starterGems = 1200;
        public string starterSkin = "rifle.desertcamo";
        public int starterAvatar = 57;
        [Tooltip("XP boost bought with coins: price and matches of double pass XP.")]
        public int boostCoins = 1500;
        public int boostMatches = 3;

        [Header("Links")]
        [Tooltip("Where the privacy policy is published (Docs/PrivacyPolicy.md); the lobby's more menu opens it. Empty = no link.")]
        public string privacyPolicyUrl = "";

        [Header("Remove Ads (non-consumable)")]
        public string removeAdsProductId = "zr.removeads";
        public string removeAdsFallbackPrice = "$2.99";

        [Header("Unity LevelPlay (keys and ad unit ids from the LevelPlay dashboard)")]
        public string androidAppKey = "";
        public string iosAppKey = "";
        public string androidRewardedAdUnit = "";
        public string iosRewardedAdUnit = "";
        public string androidBannerAdUnit = "";
        public string iosBannerAdUnit = "";
        [Tooltip("Opens LevelPlay's test suite after start (development builds only).")]
        public bool launchTestSuite;

        [Header("Ads in the game")]
        [Tooltip("Small banner in the main menu's ad space (hidden for players who bought Remove Ads).")]
        public bool menuBanner = true;
        [Tooltip("Rewarded ad that brings a solo player back after death (once per match).")]
        public bool reviveAd = true;
        public int revivesPerMatch = 1;
        [Tooltip("Placement name the revive ad reports under in LevelPlay.")]
        public string revivePlacement = "revive";
        [Tooltip("Editor and development builds without keys: pretend ads exist (a rewarded ad 'plays' for this long).")]
        public float testAdSeconds = 1.5f;

        public string AppKey => Application.platform == RuntimePlatform.IPhonePlayer ? iosAppKey : androidAppKey;
        public string RewardedAdUnit => Application.platform == RuntimePlatform.IPhonePlayer ? iosRewardedAdUnit : androidRewardedAdUnit;
        public string BannerAdUnit => Application.platform == RuntimePlatform.IPhonePlayer ? iosBannerAdUnit : androidBannerAdUnit;

        public GemPack PackFor(string productId) => Array.Find(gemPacks, p => p.productId == productId);

        static MonetizationConfig current;
        public static MonetizationConfig Current
        {
            get
            {
                if (current == null) current = Resources.Load<MonetizationConfig>("ZombieRush/Economy/MonetizationConfig");
                if (current == null) current = CreateInstance<MonetizationConfig>();
                return current;
            }
        }
    }
}
