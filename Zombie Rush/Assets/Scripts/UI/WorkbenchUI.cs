using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;
using ZombieRush.Player;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// The base workbench, hand-built on WorkbenchCanvas: a prompt while the player stands at the bench
    /// ("[E] UPGRADE GUNS", a button on touch), and the upgrade panel: a big picture of the gun (arrows step through
    /// the guns the player carries), its stat bars (WeaponStatBarUI), the scrap they have, and one card per upgrade
    /// line (UpgradeRowUI). Sits on the always-on canvas root and shows or hides `prompt` and `panel`.
    public class WorkbenchUI : MonoBehaviour
    {
        static WorkbenchUI instance;
        public static bool IsOpen => instance != null && instance.open;

        [Header("Prompt")]
        public GameObject prompt;
        public Text promptLabel;
        public Button promptButton;
        [Tooltip("Prompt with a keyboard; {0} is the interact key.")]
        public string keyText = "PRESS  [{0}]  TO UPGRADE YOUR GUNS";
        [Tooltip("Prompt on touch controls.")]
        public string touchText = "TAP TO UPGRADE YOUR GUNS";

        [Header("Panel")]
        public GameObject panel;
        public Text gunName;
        public Image gunIcon;
        [Tooltip("The big gun picture (WeaponData.picture, else its icon), kept to the picture's shape.")]
        public Image gunPicture;
        [Tooltip("Upgrades bought on the gun shown; {0} bought, {1} all its levels.")]
        public Text gunLevelText;
        public string gunLevelFormat = "UPGRADES {0}/{1}";
        [Tooltip("Which gun of how many is shown; {0} this one, {1} how many. Hidden with one gun.")]
        public Text gunCountText;
        public string gunCountFormat = "{0} / {1}";
        public WeaponStatBarUI[] statBars;
        public Text scrapText;
        [Tooltip("{0} is the scrap the player has.")]
        public string scrapFormat = "{0} SCRAP";
        public Button prevGun, nextGun, closeButton;
        public UpgradeRowUI[] rows;

        bool open;
        int gunIndex;
        readonly List<ZombieRush.Weapons.WeaponBase> guns = new List<ZombieRush.Weapons.WeaponBase>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            instance = this;
            if (prompt != null) prompt.SetActive(false);
            if (panel != null) panel.SetActive(false);
            if (promptButton != null) promptButton.onClick.AddListener(Open);
            if (closeButton != null) closeButton.onClick.AddListener(GameInput.CloseMenu);
            if (prevGun != null) prevGun.onClick.AddListener(() => StepGun(-1));
            if (nextGun != null) nextGun.onClick.AddListener(() => StepGun(1));
            if (rows != null) foreach (var row in rows) if (row != null) row.Bind(this);
        }

        void OnEnable() => GameEvents.OnCoinsChanged += HandleCoins;
        void OnDisable() => GameEvents.OnCoinsChanged -= HandleCoins;
        void OnDestroy() { if (instance == this) instance = null; }

        void HandleCoins(int _) { if (open) Refresh(); }

        /// Opens the upgrade panel on the gun in hand.
        public static void Open()
        {
            var ui = instance;
            if (ui == null || ui.open || ui.panel == null) return;
            ui.CollectGuns();
            if (ui.guns.Count == 0) return;
            var wc = PlayerWeapons;
            ui.gunIndex = Mathf.Max(0, wc != null ? ui.guns.IndexOf(wc.CurrentWeapon) : 0);
            ui.open = true;
            ui.panel.SetActive(true);
            GameInput.OpenMenu(ui.Close);
            SoundManager.Click();
            ui.Refresh();
        }

        void Close()
        {
            open = false;
            if (panel != null) panel.SetActive(false);
        }

        static PlayerWeaponController PlayerWeapons =>
            PlayerHealth.Instance != null ? PlayerHealth.Instance.GetComponent<PlayerWeaponController>() : null;

        void CollectGuns()
        {
            guns.Clear();
            var wc = PlayerWeapons;
            if (wc == null || wc.weapons == null) return;
            foreach (var w in wc.weapons)
                if (w != null && w.data != null && !w.data.unlimitedUses && wc.IsUnlocked(w.data)) guns.Add(w);
        }

        void StepGun(int dir)
        {
            if (guns.Count == 0) return;
            gunIndex = (gunIndex + dir + guns.Count) % guns.Count;
            SoundManager.Click();
            Refresh();
        }

        ZombieRush.Weapons.WeaponBase GunShown => guns.Count > 0 ? guns[Mathf.Clamp(gunIndex, 0, guns.Count - 1)] : null;
        public WeaponData Gun => GunShown != null ? GunShown.data : null;

        /// A row's buy button: pay for the next level of `stat` on the gun shown.
        public void Buy(UpgradeStat stat)
        {
            var up = WeaponUpgrades.Local;
            var lib = SoundManager.Library;
            if (up != null && up.TryBuy(Gun, stat))
            {
                if (lib != null) SoundManager.PlayUI(lib.purchase, 0.8f);
                Haptics.Pulse();
                // say what it did: "Pistol damage +50% · level 2/4"
                var eco = EconomyConfig.Current;
                int level = up.Level(Gun, stat);
                string who = EconomyConfig.IsPlayerStat(stat) ? "" : Gun.weaponName;
                PickupToast.Show(string.Format(eco.boughtText, who, eco.Track(stat).label, eco.EffectText(stat, level), level, eco.Track(stat).maxLevel).Trim(),
                                 new Color(0.94f, 0.78f, 0.37f));
            }
            else if (lib != null) SoundManager.PlayUI(lib.denied, 0.8f);
            Refresh();
        }

        void Refresh()
        {
            var gun = Gun;
            if (gunName != null) gunName.text = gun != null ? gun.weaponName.ToUpperInvariant() : "";
            if (gunIcon != null) { gunIcon.sprite = gun != null ? gun.icon : null; gunIcon.enabled = gunIcon.sprite != null; }
            if (gunPicture != null)
            {
                gunPicture.sprite = gun == null ? null : gun.picture != null ? gun.picture : gun.icon;
                gunPicture.enabled = gunPicture.sprite != null;
                gunPicture.preserveAspect = true;
            }
            if (gunLevelText != null)
            {
                int bought = 0, all = 0;
                var up = WeaponUpgrades.Local;
                foreach (var s in AllStats)
                {
                    if (EconomyConfig.IsPlayerStat(s)) continue;
                    all += EconomyConfig.Current.Track(s).maxLevel;
                    if (up != null && gun != null) bought += up.Level(gun, s);
                }
                gunLevelText.text = string.Format(gunLevelFormat, bought, all);
            }
            if (gunCountText != null)
            {
                gunCountText.gameObject.SetActive(guns.Count > 1);
                gunCountText.text = string.Format(gunCountFormat, Mathf.Clamp(gunIndex, 0, guns.Count - 1) + 1, guns.Count);
            }
            if (statBars != null) foreach (var bar in statBars) if (bar != null) bar.Refresh(GunShown);
            int coins = PlayerCurrency.Instance != null ? PlayerCurrency.Instance.Coins : 0;
            if (scrapText != null) scrapText.text = string.Format(scrapFormat, coins);
            bool many = guns.Count > 1;
            if (prevGun != null) prevGun.gameObject.SetActive(many);
            if (nextGun != null) nextGun.gameObject.SetActive(many);
            if (rows != null) foreach (var row in rows) if (row != null) row.Refresh(gun, coins);
        }

        void LateUpdate()
        {
            if (prompt == null) return;
            bool show = Workbench.Near != null && !GameInput.MenuOpen;
            if (prompt.activeSelf != show) prompt.SetActive(show);
            if (show && promptLabel != null)
                promptLabel.text = GameSettings.UseTouchControls ? touchText : string.Format(keyText, GameInput.InteractKey);
        }

        static readonly UpgradeStat[] AllStats = (UpgradeStat[])System.Enum.GetValues(typeof(UpgradeStat));

        /// True when the local player could buy at least one upgrade on a gun they carry (the bench glows).
        public static bool AnyAffordable()
        {
            var up = WeaponUpgrades.Local;
            var wc = PlayerWeapons;
            if (up == null || wc == null || wc.weapons == null || PlayerCurrency.Instance == null) return false;
            int coins = PlayerCurrency.Instance.Coins;
            foreach (var s in AllStats)
                if (EconomyConfig.IsPlayerStat(s)) { int c = up.NextCost(null, s); if (c >= 0 && c <= coins) return true; }
            foreach (var w in wc.weapons)
            {
                if (w == null || w.data == null || w.data.unlimitedUses || !wc.IsUnlocked(w.data)) continue;
                foreach (var s in AllStats)
                {
                    if (EconomyConfig.IsPlayerStat(s)) continue;
                    int cost = up.NextCost(w.data, s);
                    if (cost >= 0 && cost <= coins) return true;
                }
            }
            return false;
        }
    }
}
