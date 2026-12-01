using UnityEditor;
using UnityEngine;
using ZombieRush.Core;
using ZombieRush.Cosmetics;

namespace ZombieRush.EditorTools
{
    /// Test helpers for the lasting money and skins (Zombie Rush > Economy): fill or empty the Wallet, take back every
    /// skin. They change this computer's saved data only (PlayerPrefs), in or out of Play mode.
    public static class WalletTestTools
    {
        [MenuItem("Zombie Rush/Economy/Add 5000 Coins")]
        static void AddCoins() { Wallet.AddCoins(5000); Report(); }

        [MenuItem("Zombie Rush/Economy/Add 1000 Gems")]
        static void AddGems() { Wallet.AddGems(1000); Report(); }

        [MenuItem("Zombie Rush/Economy/Empty Wallet")]
        static void Empty() { Wallet.ResetAll(); Report(); }

        [MenuItem("Zombie Rush/Economy/Take Back All Skins")]
        static void TakeBackSkins()
        {
            foreach (var s in GunSkinCatalog.Current.skins)
                if (s != null) PlayerPrefs.DeleteKey("zr.skins.owned." + s.id);
            foreach (var gun in new[] { "pistol", "rifle", "shotgun" }) GunSkins.Equip(gun, "");
            PlayerPrefs.Save();
            Debug.Log("Zombie Rush: every skin taken back, default looks on.");
        }

        static void Report() => Debug.Log($"Zombie Rush: wallet {Wallet.Coins} coins, {Wallet.Gems} gems.");
    }
}
