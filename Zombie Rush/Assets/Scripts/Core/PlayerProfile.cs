using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// The player's lasting profile, kept on this device (PlayerPrefs "zr.profile.*"): name, portrait,
    /// XP and lifetime stats. ScoreKeeper feeds it during a run; the main menu shows it.
    public static class PlayerProfile
    {
        const string P = "zr.profile.";
        static bool loaded;
        static string playerName;
        static int avatar, xp, waves, kills, highScore, turrets;
        static readonly Dictionary<string, int> weaponKills = new Dictionary<string, int>();

        public static event Action Changed;

        // the editor can enter Play without reloading scripts: read the saved profile fresh each session
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; weaponKills.Clear(); }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            playerName = PlayerPrefs.GetString(P + "name", "");
            avatar = PlayerPrefs.GetInt(P + "avatar", 0);
            xp = PlayerPrefs.GetInt(P + "xp", 0);
            waves = PlayerPrefs.GetInt(P + "waves", 0);
            kills = PlayerPrefs.GetInt(P + "kills", 0);
            highScore = PlayerPrefs.GetInt(P + "highScore", 0);
            turrets = PlayerPrefs.GetInt(P + "turrets", 0);
            weaponKills.Clear();
            foreach (var w in PlayerPrefs.GetString(P + "weapons", "").Split('|'))
                if (w.Length > 0) weaponKills[w] = PlayerPrefs.GetInt(P + "wk." + w, 0);
        }

        public static string Name
        {
            get { Load(); return string.IsNullOrWhiteSpace(playerName) ? ProgressConfig.Current.defaultName : playerName; }
            set
            {
                Load();
                string v = (value ?? "").Trim().ToUpperInvariant();
                int max = ProgressConfig.Current.maxNameLength;
                if (v.Length > max) v = v.Substring(0, max);
                playerName = v;
                PlayerPrefs.SetString(P + "name", playerName);
                Save();
            }
        }

        /// The player has picked a name (a new player gets the CREATE YOUR SURVIVOR window first).
        public static bool HasName { get { Load(); return !string.IsNullOrWhiteSpace(playerName); } }

        public static int Avatar
        {
            get { Load(); int n = ProgressConfig.Current.avatars.Length; return n > 0 ? Mathf.Clamp(avatar, 0, n - 1) : 0; }
            set { Load(); avatar = Mathf.Max(0, value); PlayerPrefs.SetInt(P + "avatar", avatar); Save(); }
        }

        public static Sprite AvatarSprite
        {
            get { var a = ProgressConfig.Current.avatars; return a.Length > 0 ? a[Avatar] : null; }
        }

        public static int Xp { get { Load(); return xp; } }
        public static int WavesCompleted { get { Load(); return waves; } }
        public static int ZombiesKilled { get { Load(); return kills; } }
        public static int HighScore { get { Load(); return highScore; } }
        public static int TurretsDeployed { get { Load(); return turrets; } }

        /// The weapon with the most kills, or "" before the first kill.
        public static string FavoriteWeapon
        {
            get
            {
                Load();
                string best = ""; int n = 0;
                foreach (var kv in weaponKills) if (kv.Value > n) { best = kv.Key; n = kv.Value; }
                return best;
            }
        }

        /// Level from total XP, plus XP into this level and XP this level needs.
        public static int Level(out int intoLevel, out int levelNeeds)
        {
            Load();
            var cfg = ProgressConfig.Current;
            int level = 1, left = xp;
            while (level < cfg.maxLevel && left >= cfg.XpForLevel(level)) { left -= cfg.XpForLevel(level); level++; }
            intoLevel = left; levelNeeds = cfg.XpForLevel(level);
            return level;
        }

        public static void AddKill(string weapon, bool headshot)
        {
            Load();
            var cfg = ProgressConfig.Current;
            kills++;
            PlayerPrefs.SetInt(P + "kills", kills);
            AddXp(cfg.xpPerKill + (headshot ? cfg.xpPerHeadshot : 0));
            if (!string.IsNullOrEmpty(weapon))
            {
                weapon = weapon.ToUpperInvariant().Replace("|", "");
                weaponKills.TryGetValue(weapon, out int w);
                weaponKills[weapon] = w + 1;
                PlayerPrefs.SetInt(P + "wk." + weapon, w + 1);
                PlayerPrefs.SetString(P + "weapons", string.Join("|", weaponKills.Keys));
            }
            Changed?.Invoke();
        }

        public static void AddWave(int wave)
        {
            Load();
            waves++;
            PlayerPrefs.SetInt(P + "waves", waves);
            AddXp(ProgressConfig.Current.xpPerWavePerWave * Mathf.Max(1, wave));
            Changed?.Invoke();
        }

        public static void AddTurret()
        {
            Load();
            turrets++;
            PlayerPrefs.SetInt(P + "turrets", turrets);
            Changed?.Invoke();
        }

        public static void SubmitScore(int score)
        {
            Load();
            if (score <= highScore) return;
            highScore = score;
            PlayerPrefs.SetInt(P + "highScore", highScore);
            Changed?.Invoke();
        }

        static void AddXp(int amount) { xp += Mathf.Max(0, amount); PlayerPrefs.SetInt(P + "xp", xp); }

        public static void Save() { PlayerPrefs.Save(); Changed?.Invoke(); }
    }
}
