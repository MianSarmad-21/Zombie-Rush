using System;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// How a skin purchase ended.
    public enum BuyResult { Bought, AlreadyOwned, NotEnoughCoins, NotEnoughGems, StoreFailed, NotForSale, Unknown }
    /// What to pay a skin with: Auto = its coin price if it has one, else gems, else real money.
    public enum SkinPayment { Auto, Coins, Gems, RealMoney }

    /// Which gun skins the player owns and has on, kept on this device (PlayerPrefs "zr.skins.*").
    /// The default look of every gun is always owned; an equipped id of "" means the default look.
    public static class GunSkins
    {
        const string OwnedPrefix = "zr.skins.owned.";
        const string EquippedPrefix = "zr.skins.on.";

        /// A gun's equipped skin changed (the weapon key).
        public static event Action<string> Changed;
        /// The player got a skin (bought or granted): its id.
        public static event Action<string> Owned;

        // the editor can enter Play without reloading scripts: drop listeners from the last session
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; Owned = null; }

        public static bool IsOwned(string id)
        {
            if (string.IsNullOrEmpty(id)) return true;
            if (PlayerPrefs.GetInt(OwnedPrefix + id, 0) == 1) return true;
            var s = GunSkinCatalog.Current.Find(id);
            return s != null && s.unlockLevel > 0 && ZombieRush.Core.PlayerProfile.Level(out _, out _) >= s.unlockLevel;
        }

        public static void Grant(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            PlayerPrefs.SetInt(OwnedPrefix + id, 1);
            PlayerPrefs.Save();
            Owned?.Invoke(id);
        }

        /// Buys a skin: takes its price from the Wallet (coins or gems) or goes through the store (real money), then the
        /// skin is owned (not equipped: call Equip). `done` gets the result (at once, or when the store answers).
        public static void TryBuy(string id, Action<BuyResult> done, SkinPayment pay = SkinPayment.Auto)
        {
            var s = GunSkinCatalog.Current.Find(id);
            if (s == null) { done?.Invoke(BuyResult.Unknown); return; }
            if (IsOwned(id)) { done?.Invoke(BuyResult.AlreadyOwned); return; }
            if (pay == SkinPayment.Auto)
                pay = s.coinPrice > 0 ? SkinPayment.Coins : s.gemPrice > 0 ? SkinPayment.Gems
                    : !string.IsNullOrEmpty(s.productId) ? SkinPayment.RealMoney : SkinPayment.Auto;
            switch (pay)
            {
                case SkinPayment.Coins when s.coinPrice > 0:
                    if (!ZombieRush.Core.Wallet.TrySpendCoins(s.coinPrice)) { done?.Invoke(BuyResult.NotEnoughCoins); return; }
                    Grant(id); done?.Invoke(BuyResult.Bought); return;
                case SkinPayment.Gems when s.gemPrice > 0:
                    if (!ZombieRush.Core.Wallet.TrySpendGems(s.gemPrice)) { done?.Invoke(BuyResult.NotEnoughGems); return; }
                    Grant(id); done?.Invoke(BuyResult.Bought); return;
                case SkinPayment.RealMoney when !string.IsNullOrEmpty(s.productId):
                    ZombieRush.Core.StoreService.Buy(s.productId, ok =>
                    {
                        if (ok) Grant(id);
                        done?.Invoke(ok ? BuyResult.Bought : BuyResult.StoreFailed);
                    });
                    return;
                default:
                    done?.Invoke(BuyResult.NotForSale); return;
            }
        }

        /// The player has enough coins / gems for a skin's price in that currency (false when it has no such price).
        public static bool CanAfford(GunSkin s, SkinPayment pay)
        {
            if (s == null) return false;
            if (pay == SkinPayment.Coins) return s.coinPrice > 0 && ZombieRush.Core.Wallet.Coins >= s.coinPrice;
            if (pay == SkinPayment.Gems) return s.gemPrice > 0 && ZombieRush.Core.Wallet.Gems >= s.gemPrice;
            return pay == SkinPayment.RealMoney && !string.IsNullOrEmpty(s.productId);
        }

        /// The equipped skin id for a gun, "" for its default look (also when the saved skin no longer exists or isn't owned).
        public static string Equipped(string weaponKey)
        {
            string id = PlayerPrefs.GetString(EquippedPrefix + Key(weaponKey), "");
            return id.Length > 0 && GunSkinCatalog.Current.Find(id) != null && IsOwned(id) ? id : "";
        }

        /// Puts a skin on (id "" = the default look). Ignored for a skin the player doesn't own or that is for another gun.
        public static bool Equip(string weaponKey, string id)
        {
            id ??= "";
            if (id.Length > 0)
            {
                var s = GunSkinCatalog.Current.Find(id);
                if (s == null || !IsOwned(id) || !string.Equals(s.weaponKey, weaponKey, StringComparison.OrdinalIgnoreCase)) return false;
            }
            PlayerPrefs.SetString(EquippedPrefix + Key(weaponKey), id);
            PlayerPrefs.Save();
            Changed?.Invoke(Key(weaponKey));
            return true;
        }

        /// A gun's skin look arrived (its download pack loaded): guns wearing it put it on.
        internal static void RaiseChanged(string weaponKey) => Changed?.Invoke(Key(weaponKey));

        /// The equipped skin for a gun, or null for its default look.
        public static GunSkin EquippedSkin(string weaponKey) => GunSkinCatalog.Current.Find(Equipped(weaponKey));

        static string Key(string weaponKey) => (weaponKey ?? "").ToLowerInvariant();
    }
}
