using System;
using UnityEngine;
using ZombieRush.Cosmetics;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// Which profile portraits (ProgressConfig.avatars) the player owns. The first MonetizationConfig.freeAvatars are
    /// free; the rest are bought with coins in the STORE, priced by rarity (rarity by position in the list).
    public static class AvatarShop
    {
        const string OwnedPrefix = "zr.avatar.owned.";

        public static event Action<int> Owned;
        /// The profile editor asks the lobby to show the STORE's avatars (the portrait tapped).
        public static Action<int> OpenStoreAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Owned = null; OpenStoreAt = null; }

        static MonetizationConfig Cfg => MonetizationConfig.Current;
        public static int Count => ProgressConfig.Current.avatars.Length;
        public static bool IsFree(int i) => i < Cfg.freeAvatars;
        public static bool IsOwned(int i) => i >= 0 && (IsFree(i) || PlayerPrefs.GetInt(OwnedPrefix + i, 0) == 1);

        public static SkinRarity RarityOf(int i)
        {
            var s = Cfg.avatarRarityStarts;            // first index of Common, Rare, Epic, Legendary
            for (int r = s.Length - 1; r >= 0; r--) if (i >= s[r]) return (SkinRarity)Mathf.Min(r, 3);
            return SkinRarity.Common;
        }

        public static int PriceOf(int i) => IsFree(i) ? 0 : Cfg.avatarPrices[Mathf.Min((int)RarityOf(i), Cfg.avatarPrices.Length - 1)];

        public static void Grant(int i)
        {
            if (i < 0 || IsOwned(i)) return;
            PlayerPrefs.SetInt(OwnedPrefix + i, 1); PlayerPrefs.Save();
            Owned?.Invoke(i);
        }

        /// Buys a portrait with coins; true when it is now owned.
        public static bool TryBuy(int i)
        {
            if (IsOwned(i)) return true;
            if (!Wallet.TrySpendCoins(PriceOf(i))) return false;
            Grant(i);
            return true;
        }
    }
}
