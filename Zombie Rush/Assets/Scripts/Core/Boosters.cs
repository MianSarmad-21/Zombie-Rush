using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// The match side of LOADOUT boosters: the two picked boosters (PlayerPrefs "zr.loadout.N") charge from the scrap
    /// the local player picks up; a full bar switches its booster on for activeSeconds, then it charges again.
    /// Gameplay reads the multipliers below (1 while off): WeaponUpgrades (damage, magazine, reload, health, scrap).
    /// Boosters are used up: the player holds a count of each ("zr.boost.count.<id>", starts at BoosterConfig.startCount),
    /// each equipped booster costs one when a match starts, and Battle Pass tiers give more (Add).
    public static class Boosters
    {
        public class Slot { public BoosterConfig.Booster booster; public float charge; public float activeUntil; public bool Active => Time.time < activeUntil; }

        public static readonly Slot[] Slots = new Slot[4];
        /// A booster switched on (slot) or off.
        public static event Action<int, bool> Toggled;
        /// The lobby loadout changed, or a count did.
        public static event Action LoadoutChanged;

        public static int Count(string id) => string.IsNullOrEmpty(id) ? 0 : PlayerPrefs.GetInt("zr.boost.count." + id, BoosterConfig.Current.startCount);
        public static void Add(string id, int n)
        {
            if (BoosterConfig.Current.Find(id) == null || n == 0) return;
            PlayerPrefs.SetInt("zr.boost.count." + id, Mathf.Max(0, Count(id) + n)); PlayerPrefs.Save();
            LoadoutChanged?.Invoke();
        }

        static GameState lastState = GameState.Lobby;

        /// A match starts (Lobby -> Playing): each equipped booster with one left uses it up; ones with none sit out.
        /// Back in the lobby, boosters with none left come off the loadout.
        static void OnState(GameState s)
        {
            if (s == GameState.Playing && lastState == GameState.Lobby)
            {
                Reset();
                for (int i = 0; i < Slots.Length; i++)
                    if (Slots[i] != null) { var id = Slots[i].booster.id; PlayerPrefs.SetInt("zr.boost.count." + id, Count(id) - 1); }
                PlayerPrefs.Save();
            }
            if (s == GameState.Lobby && lastState != GameState.Lobby)
            {
                for (int i = 0; i < BoosterConfig.Current.slots; i++) if (Count(Equipped(i)) <= 0) PlayerPrefs.SetString("zr.loadout." + i, "");
                PlayerPrefs.Save(); Reset(); LoadoutChanged?.Invoke();
            }
            lastState = s;
        }

        static int lastScrap = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Toggled = null; LoadoutChanged = null; lastScrap = -1; lastState = GameState.Lobby; for (int i = 0; i < Slots.Length; i++) Slots[i] = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            GameEvents.OnCoinsChanged -= OnScrap; GameEvents.OnCoinsChanged += OnScrap;
            GameEvents.OnGameStateChanged -= OnState; GameEvents.OnGameStateChanged += OnState;
            SceneManager.sceneLoaded += (s, m) => Reset();
            for (int i = 0; i < BoosterConfig.Current.slots; i++) if (Count(Equipped(i)) <= 0) PlayerPrefs.SetString("zr.loadout." + i, "");   // none left: off the loadout
            Reset();
            var go = new GameObject("Boosters"); UnityEngine.Object.DontDestroyOnLoad(go); go.AddComponent<Ticker>();
        }

        public static string Equipped(int slot)
        {
            var cfg = BoosterConfig.Current;
            string def = slot < cfg.defaultLoadout.Length ? cfg.defaultLoadout[slot] : "";
            return PlayerPrefs.GetString("zr.loadout." + slot, def);
        }

        /// Puts a booster in a slot (the other slot gives it up if it had it).
        public static void Equip(int slot, string id)
        {
            for (int i = 0; i < BoosterConfig.Current.slots; i++) if (i != slot && Equipped(i) == id) PlayerPrefs.SetString("zr.loadout." + i, Equipped(slot));
            PlayerPrefs.SetString("zr.loadout." + slot, id); PlayerPrefs.Save();
            Reset();
        }

        public static bool IsEquipped(string id)
        {
            for (int i = 0; i < BoosterConfig.Current.slots; i++) if (Equipped(i) == id) return true;
            return false;
        }

        /// Tap a booster in the LOADOUT: on if it was off (into a free slot, else it pushes out the oldest), off if it was on.
        /// A booster with none left cannot go on: false.
        public static bool ToggleEquip(string id)
        {
            int n = BoosterConfig.Current.slots;
            for (int i = 0; i < n; i++)
                if (Equipped(i) == id) { PlayerPrefs.SetString("zr.loadout." + i, ""); PlayerPrefs.Save(); Reset(); LoadoutChanged?.Invoke(); return true; }
            if (Count(id) <= 0) return false;
            for (int i = 0; i < n; i++)
                if (string.IsNullOrEmpty(Equipped(i)) || BoosterConfig.Current.Find(Equipped(i)) == null)
                { PlayerPrefs.SetString("zr.loadout." + i, id); PlayerPrefs.Save(); Reset(); LoadoutChanged?.Invoke(); return true; }
            for (int i = 0; i < n - 1; i++) PlayerPrefs.SetString("zr.loadout." + i, Equipped(i + 1));
            PlayerPrefs.SetString("zr.loadout." + (n - 1), id); PlayerPrefs.Save(); Reset(); LoadoutChanged?.Invoke();
            return true;
        }

        static void Reset()
        {
            lastScrap = -1;
            var cfg = BoosterConfig.Current;
            for (int i = 0; i < Slots.Length; i++)
                Slots[i] = i < cfg.slots && cfg.Find(Equipped(i)) != null && Count(Equipped(i)) > 0 ? new Slot { booster = cfg.Find(Equipped(i)), activeUntil = -1f } : null;
        }

        static void OnScrap(int scrap)
        {
            if (lastScrap >= 0 && scrap > lastScrap)
            {
                int gained = scrap - lastScrap;
                for (int i = 0; i < Slots.Length; i++)
                {
                    var s = Slots[i]; if (s == null || s.Active) continue;
                    s.charge = Mathf.Min(1f, s.charge + gained / (float)Mathf.Max(1, s.booster.scrapToCharge));
                }
            }
            lastScrap = scrap;
        }

        static float Mult(BoosterKind k)
        {
            float m = 1f;
            foreach (var s in Slots) if (s != null && s.Active && s.booster.kind == k) m *= s.booster.amount;
            return m;
        }
        public static float Damage => Mult(BoosterKind.Damage);
        public static float Health => Mult(BoosterKind.Health);
        public static float Magazine => Mult(BoosterKind.Ammo);
        public static float Reload => 1f / Mult(BoosterKind.Ammo);
        public static float Scrap => Mult(BoosterKind.Scrap);

        class Ticker : MonoBehaviour
        {
            readonly bool[] was = new bool[4];
            void Update()
            {
                for (int i = 0; i < Slots.Length; i++)
                {
                    var s = Slots[i]; if (s == null) { was[i] = false; continue; }
                    if (!s.Active && s.charge >= 1f && GameManager.IsWorldRunning)   // full: switch on
                    {
                        s.charge = 0f; s.activeUntil = Time.time + s.booster.activeSeconds;
                    }
                    if (s.Active != was[i])
                    {
                        was[i] = s.Active;
                        if (s.booster.kind == BoosterKind.Health) ZombieRush.Player.PlayerHealth.Instance?.RefreshMaxHealth();
                        if (s.Active) GameEvents.RaiseNotice(s.booster.displayName + " ON", s.booster.description);
                        Toggled?.Invoke(i, s.Active);
                    }
                }
            }
        }
    }
}
