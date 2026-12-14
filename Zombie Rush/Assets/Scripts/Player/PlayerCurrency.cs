using UnityEngine;
using ZombieRush.Core;

namespace ZombieRush.Player
{
    /// Scrap earned from zombie kills, spent on opening loot chests (ChestConfig sets the price).
    public class PlayerCurrency : MonoBehaviour
    {
        public static PlayerCurrency Instance { get; private set; }

        public int Coins { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable() => GameEvents.OnZombieKilled += HandleZombieKilled;
        void OnDisable() => GameEvents.OnZombieKilled -= HandleZombieKilled;

        void Start() => GameEvents.RaiseCoinsChanged(Coins);

        // the workbench's SCAVENGER upgrade and EconomyConfig.scrapMultiplier raise the scrap from kills
        void HandleZombieKilled(ZombieKilledInfo info)
        {
            var up = GetComponent<WeaponUpgrades>() ?? WeaponUpgrades.Local;
            var eco = ZombieRush.Data.EconomyConfig.Current;
            float scale = (up != null ? up.ScrapScale : 1f) * (eco != null ? eco.scrapMultiplier : 1f) * Difficulty.ScrapMultiplier;
            AddCoins(Mathf.RoundToInt(info.Coins * scale));
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            GameEvents.RaiseCoinsChanged(Coins);
        }

        public bool TrySpendCoins(int amount)
        {
            if (amount <= 0) return true;
            if (Coins < amount) return false;
            Coins -= amount;
            GameEvents.RaiseCoinsChanged(Coins);
            return true;
        }
    }
}
