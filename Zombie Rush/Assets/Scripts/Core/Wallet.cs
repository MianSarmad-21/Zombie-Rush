using System;
using UnityEngine;

namespace ZombieRush.Core
{
    /// The player's lasting money, kept on this device (PlayerPrefs "zr.wallet.*"):
    ///   Coins: earned by playing (MatchRewards pays them at the end of every match), buy common skins;
    ///   Gems:  the premium currency (nothing gives them yet), buy rare skins.
    /// Not the scrap of a match (PlayerCurrency): scrap starts at 0 every match and is spent in it.
    public static class Wallet
    {
        const string CoinsKey = "zr.wallet.coins", GemsKey = "zr.wallet.gems";

        /// Coins or gems changed: (coins, gems).
        public static event Action<int, int> Changed;

        // the editor can enter Play without reloading scripts: drop listeners from the last session
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; }

        public static int Coins => PlayerPrefs.GetInt(CoinsKey, 0);
        public static int Gems => PlayerPrefs.GetInt(GemsKey, 0);

        public static void AddCoins(int amount) { if (amount > 0) Set(CoinsKey, Coins + amount); }
        public static void AddGems(int amount) { if (amount > 0) Set(GemsKey, Gems + amount); }

        /// Takes `amount` coins if the player has them; false (nothing taken) if not.
        public static bool TrySpendCoins(int amount)
        {
            if (amount <= 0) return true;
            if (Coins < amount) return false;
            Set(CoinsKey, Coins - amount);
            return true;
        }

        public static bool TrySpendGems(int amount)
        {
            if (amount <= 0) return true;
            if (Gems < amount) return false;
            Set(GemsKey, Gems - amount);
            return true;
        }

        static void Set(string key, int value)
        {
            PlayerPrefs.SetInt(key, Mathf.Max(0, value));
            PlayerPrefs.Save();
            Changed?.Invoke(Coins, Gems);
        }

        /// For tests: both balances back to 0.
        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(CoinsKey); PlayerPrefs.DeleteKey(GemsKey); PlayerPrefs.Save();
            Changed?.Invoke(0, 0);
        }
    }
}
