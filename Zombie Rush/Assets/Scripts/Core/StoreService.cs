using System;
using UnityEngine;

namespace ZombieRush.Core
{
    /// One-time paid unlocks the player owns (Remove Ads, and any other non-consumable), kept in PlayerPrefs so they
    /// stay unlocked offline. Real purchases go through IapService (Unity IAP); gem packs are consumables and go
    /// straight to the Wallet there, never through here.
    /// TestMode (editor and development builds) grants a purchase at once when the store isn't connected, so paid
    /// items can be tried without a store account.
    public static class StoreService
    {
        public const string Turret = "zr.turret";

        public static bool TestMode = Application.isEditor || Debug.isDebugBuild;

        public static event Action<string> Purchased;

        const string OwnedPrefix = "zr.owned.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Purchased = null; TestMode = Application.isEditor || Debug.isDebugBuild; }

        public static bool IsOwned(string productId) => PlayerPrefs.GetInt(OwnedPrefix + productId, 0) == 1;

        /// The player bought Remove Ads: no banners (rewarded ads the player chooses to watch stay).
        public static bool NoAds => IsOwned(ZombieRush.Data.MonetizationConfig.Current.removeAdsProductId);

        public static string PriceLabel(string productId, string fallback = "") => IapService.Price(productId, fallback);

        public static void Buy(string productId, Action<bool> done)
        {
            if (IsOwned(productId)) { done?.Invoke(true); return; }
            if (IapService.HasProduct(productId)) { IapService.Buy(productId, done); return; }
            if (!TestMode)
            {
                Debug.LogWarning($"[Zombie Rush] Store not connected - cannot buy {productId}.");
                done?.Invoke(false);
                return;
            }
            Debug.Log($"[Zombie Rush] Test purchase of {productId} granted - no money charged.");
            var cfg = ZombieRush.Data.MonetizationConfig.Current;
            if (productId == cfg.starterProductId && !IsOwned(productId))
            {
                Wallet.AddGems(cfg.starterGems); ZombieRush.Cosmetics.GunSkins.Grant(cfg.starterSkin); AvatarShop.Grant(cfg.starterAvatar);
            }
            Grant(productId);
            done?.Invoke(true);
        }

        public static void Grant(string productId)
        {
            if (IsOwned(productId)) return;
            PlayerPrefs.SetInt(OwnedPrefix + productId, 1);
            PlayerPrefs.Save();
            Purchased?.Invoke(productId);
        }

        /// For testing the locked state again (Editor menu Zombie Rush > Store).
        public static void Revoke(string productId)
        {
            PlayerPrefs.DeleteKey(OwnedPrefix + productId);
            PlayerPrefs.Save();
        }
    }
}
