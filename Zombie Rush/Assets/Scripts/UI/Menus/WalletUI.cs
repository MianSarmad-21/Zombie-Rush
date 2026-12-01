using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// The player's lasting money on screen (lobby top right, the SKINS window): coins and gems from the Wallet, kept
    /// up to date as they change. Big amounts shorten (12.5K, 1.2M) so the pill keeps its size.
    public class WalletUI : MonoBehaviour
    {
        public Text coinsText;
        public Text gemsText;
        [Tooltip("Amounts from this size up are shortened to K / M.")]
        public int shortenFrom = 100000;

        void OnEnable()
        {
            Wallet.Changed += OnChanged;
            OnChanged(Wallet.Coins, Wallet.Gems);
        }

        void OnDisable() => Wallet.Changed -= OnChanged;

        void OnChanged(int coins, int gems)
        {
            if (coinsText != null) coinsText.text = Format(coins);
            if (gemsText != null) gemsText.text = Format(gems);
        }

        string Format(int v)
        {
            if (v < shortenFrom) return v.ToString("N0");
            if (v < 1000000) return (v / 1000f).ToString(v < 1000000 ? "0.#" : "0") + "K";
            return (v / 1000000f).ToString("0.#") + "M";
        }
    }
}
