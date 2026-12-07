using UnityEngine;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// Teaches the supply crates and the gun workbench (HintsConfig): a line in the notice feed and the guide arrow
    /// on the target, at the moment the feature is useful. Each hint has a lifetime cap per player
    /// (PlayerPrefs zr.hint.*) and stops for good once the player has opened a crate / bought an upgrade.
    /// Also announces level-ups and what they unlocked (ProgressConfig). Sits on the HUD next to the notice feed.
    public class FeatureHints : MonoBehaviour
    {
        const string P = "zr.hint.";
        const string CrateIntro = "crateIntro", CrateAfford = "crateAfford", Bench = "workbench";
        const string CrateDone = "crateDone", BenchDone = "workbenchDone";

        static HintsConfig Cfg => HintsConfig.Current;

        float crateIntroAt = -1f;
        bool crateIntroThisMatch, crateAffordThisMatch;
        WeaponUpgrades hookedUpgrades;

        void OnEnable()
        {
            GameEvents.OnWaveStarted += HandleWaveStarted;
            GameEvents.OnWaveCompleted += HandleWaveCompleted;
            GameEvents.OnCoinsChanged += HandleScrap;
            LootChest.AnyOpened += HandleCrateOpened;
            PlayerProfile.LeveledUp += HandleLevelUp;
            WaveUnlocks.Opened += HandleOpened;
        }

        void OnDisable()
        {
            GameEvents.OnWaveStarted -= HandleWaveStarted;
            GameEvents.OnWaveCompleted -= HandleWaveCompleted;
            GameEvents.OnCoinsChanged -= HandleScrap;
            LootChest.AnyOpened -= HandleCrateOpened;
            PlayerProfile.LeveledUp -= HandleLevelUp;
            WaveUnlocks.Opened -= HandleOpened;
            if (hookedUpgrades != null) hookedUpgrades.Changed -= HandleUpgradeBought;
        }

        void Update()
        {
            // the local player's upgrades appear with the player: listen once they exist
            var up = WeaponUpgrades.Local;
            if (up != hookedUpgrades)
            {
                if (hookedUpgrades != null) hookedUpgrades.Changed -= HandleUpgradeBought;
                hookedUpgrades = up;
                if (hookedUpgrades != null) hookedUpgrades.Changed += HandleUpgradeBought;
            }
            if (crateIntroAt >= 0f && Time.time >= crateIntroAt)
            {
                crateIntroAt = -1f;
                var chest = NearestClosedChest();
                if (chest != null && Show(CrateIntro, Cfg.crateIntroShows, CrateDone,
                        GameSettings.UseTouchControls ? Cfg.crateIntroTouch : string.Format(Cfg.crateIntro, GameInput.InteractKey)))
                {
                    crateIntroThisMatch = true;
                    GuideMarkerUI.PointAt(chest.transform, Cfg.crateArrow, Cfg.arrowSeconds);
                }
            }
        }

        void HandleWaveStarted(int wave)
        {
            if (wave <= 1) crateIntroThisMatch = crateAffordThisMatch = false;   // a new match
            if (!crateIntroThisMatch) crateIntroAt = Time.time + Cfg.crateIntroDelay;
        }

        void HandleScrap(int scrap)
        {
            if (crateAffordThisMatch || !Playing() || scrap < LootChest.Cost) return;
            var chest = NearestClosedChest();
            if (chest == null) return;
            if (Show(CrateAfford, Cfg.crateAffordShows, CrateDone, string.Format(Cfg.crateAfford, LootChest.Cost)))
            {
                crateAffordThisMatch = true;
                GuideMarkerUI.PointAt(chest.transform, Cfg.crateArrow, Cfg.arrowSeconds);
            }
        }

        void HandleWaveCompleted(int wave, float breather)
        {
            if (!WorkbenchUI.AnyAffordable()) return;
            var bench = Object.FindAnyObjectByType<Workbench>();
            if (bench == null) return;
            if (Show(Bench, Cfg.workbenchShows, BenchDone,
                    GameSettings.UseTouchControls ? Cfg.workbenchTouch : string.Format(Cfg.workbench, GameInput.InteractKey)))
                GuideMarkerUI.PointAt(bench.transform, Cfg.workbenchArrow, Mathf.Max(Cfg.arrowSeconds, breather));
        }

        /// "Level 3 reached · Rifle unlocked · +100 coins" in the feed.
        static void HandleLevelUp(int level)
        {
            var pc = ProgressConfig.Current;
            string text = string.Format(pc.levelUpText, level);
            int coins = pc.CoinsFor(level);
            if (coins > 0) text += "  ·  " + string.Format(pc.coinsText, coins);
            PickupToast.ShowFor(text, Cfg.color, Cfg.lineSeconds);
        }

        /// A gun or the grenades opened on the base wall: a notice, and the arrow on the rack.
        static void HandleOpened(WeaponData weapon)
        {
            var uc = UnlockConfig.Current;
            PickupToast.ShowFor(weapon != null ? string.Format(uc.gunOpenedText, weapon.weaponName) : uc.grenadesOpenedText, Cfg.color, Cfg.lineSeconds);
            var player = PlayerHealth.Instance;
            BasePickup best = null; float bestD = float.MaxValue;
            foreach (var p in Object.FindObjectsByType<BasePickup>())
            {
                bool match = weapon != null ? p.kind == PickupKind.Weapon && p.weapon == weapon : p.kind == PickupKind.Grenade;
                if (!match || !p.isActiveAndEnabled) continue;
                float d = player != null ? (p.transform.position - player.transform.position).sqrMagnitude : 0f;
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best != null) GuideMarkerUI.PointAt(best.transform, weapon != null ? uc.rackArrow : uc.grenadeArrow, Cfg.arrowSeconds);
        }

        void HandleCrateOpened() { PlayerPrefs.SetInt(P + CrateDone, 1); GuideMarkerUI.ClearPoint(); }
        void HandleUpgradeBought() { PlayerPrefs.SetInt(P + BenchDone, 1); GuideMarkerUI.ClearPoint(); }

        /// Shows the hint if the player hasn't used the feature and it is under its cap. True when shown.
        static bool Show(string id, int cap, string doneKey, string text)
        {
            if (PlayerPrefs.GetInt(P + doneKey, 0) != 0) return false;
            int shown = PlayerPrefs.GetInt(P + id, 0);
            if (shown >= cap) return false;
            PlayerPrefs.SetInt(P + id, shown + 1);
            PickupToast.ShowFor(text, Cfg.color, Cfg.lineSeconds);
            return true;
        }

        static bool Playing() => GameManager.Instance == null || GameManager.Instance.State == GameState.Playing;

        static LootChest NearestClosedChest()
        {
            var player = PlayerHealth.Instance;
            if (player == null) return null;
            LootChest best = null; float bestD = float.MaxValue;
            foreach (var c in LootChest.All)
            {
                if (c == null || c.Opened) continue;
                float d = (c.transform.position - player.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// Clears every hint counter (testing).
        public static void ResetAll()
        {
            foreach (var k in new[] { CrateIntro, CrateAfford, Bench, CrateDone, BenchDone }) PlayerPrefs.DeleteKey(P + k);
        }
    }
}
