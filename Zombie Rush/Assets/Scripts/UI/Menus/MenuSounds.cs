using UnityEngine;
using ZombieRush.Audio;

namespace ZombieRush.UI
{
    /// Short sounds for the lobby's store, battle pass and collection windows, from the game's SoundLibrary.
    public static class MenuSounds
    {
        static SoundLibrary L => SoundManager.Library;
        public static void Open() => SoundManager.PlayUI(L != null ? L.uiClick : null, 0.7f);
        public static void Tap() => SoundManager.Click();
        public static void Coins() => SoundManager.PlayUI(L != null ? L.coin : null, 0.9f);
        public static void Item() => SoundManager.PlayUI(L != null ? L.GearPickup : null, 0.9f);
        public static void Bought() => SoundManager.PlayUI(L != null ? L.purchase : null, 0.9f);
        public static void Denied() => SoundManager.PlayUI(L != null ? L.denied : null, 0.8f);
    }
}
