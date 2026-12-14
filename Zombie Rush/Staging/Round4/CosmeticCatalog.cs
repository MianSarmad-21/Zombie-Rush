using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// Every badge, banner, turret skin and grenade skin in the game (Resources/ZombieRush/Cosmetics/CosmeticCatalog).
    [CreateAssetMenu(fileName = "CosmeticCatalog", menuName = "Zombie Rush/Cosmetic Catalog")]
    public class CosmeticCatalog : ScriptableObject
    {
        public List<CosmeticItem> items = new List<CosmeticItem>();

        public CosmeticItem Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var i in items) if (i != null && i.id == id) return i;
            return null;
        }

        public IEnumerable<CosmeticItem> OfKind(CosmeticKind kind)
        {
            foreach (var i in items) if (i != null && i.kind == kind) yield return i;
        }

        static CosmeticCatalog current;
        public static CosmeticCatalog Current
        {
            get
            {
                if (current == null) current = Resources.Load<CosmeticCatalog>("ZombieRush/Cosmetics/CosmeticCatalog");
                if (current == null) current = CreateInstance<CosmeticCatalog>();
                return current;
            }
        }
    }

    /// Which cosmetics the player owns and wears, kept on this device (PlayerPrefs "zr.cos.*"). One of each kind is worn.
    public static class Cosmetic
    {
        const string OwnedPrefix = "zr.cos.owned.", WornPrefix = "zr.cos.on.";

        /// What the player wears of a kind changed.
        public static event Action<CosmeticKind> Changed;
        /// The player got an item: its id.
        public static event Action<string> Owned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; Owned = null; }

        public static bool IsOwned(string id) => !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(OwnedPrefix + id, 0) == 1;

        public static void Grant(string id)
        {
            if (string.IsNullOrEmpty(id) || IsOwned(id)) return;
            PlayerPrefs.SetInt(OwnedPrefix + id, 1);
            PlayerPrefs.Save();
            Owned?.Invoke(id);
        }

        /// The worn item of a kind, or null (the default look).
        public static CosmeticItem Worn(CosmeticKind kind)
        {
            string id = PlayerPrefs.GetString(WornPrefix + kind, "");
            var item = CosmeticCatalog.Current.Find(id);
            return item != null && IsOwned(id) ? item : null;
        }

        /// Wears an item (null / "" = take the kind's item off). False for an item not owned or of another kind.
        public static bool Wear(CosmeticKind kind, string id)
        {
            id ??= "";
            if (id.Length > 0)
            {
                var item = CosmeticCatalog.Current.Find(id);
                if (item == null || item.kind != kind || !IsOwned(id)) return false;
            }
            PlayerPrefs.SetString(WornPrefix + kind, id);
            PlayerPrefs.Save();
            Changed?.Invoke(kind);
            return true;
        }

        /// Buys an item sold in the STORE (coins first, else gems) and wears it. True when it is now owned.
        public static bool TryBuy(CosmeticItem item)
        {
            if (item == null) return false;
            if (IsOwned(item.id)) { Wear(item.kind, item.id); return true; }
            bool paid = item.coinPrice > 0 ? ZombieRush.Core.Wallet.TrySpendCoins(item.coinPrice)
                      : item.gemPrice > 0 && ZombieRush.Core.Wallet.TrySpendGems(item.gemPrice);
            if (!paid) return false;
            Grant(item.id); Wear(item.kind, item.id);
            return true;
        }

        /// For tests (Zombie Rush > Battle Pass menu).
        public static void RevokeAll()
        {
            foreach (var i in CosmeticCatalog.Current.items)
                if (i != null) PlayerPrefs.DeleteKey(OwnedPrefix + i.id);
            foreach (CosmeticKind k in Enum.GetValues(typeof(CosmeticKind))) PlayerPrefs.DeleteKey(WornPrefix + k);
            PlayerPrefs.Save();
        }
    }
}
