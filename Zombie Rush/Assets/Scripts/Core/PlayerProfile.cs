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
        /// Raised when the player reaches a new level (the new level); its rewards are already paid.
        public static event Action<int> LeveledUp;

        // the editor can enter Play without reloading scripts: read the saved profile fresh each session
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; weaponKills.Clear(); LeveledUp = null; }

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
            int version = PlayerPrefs.GetInt(P + "scoreVersion", 1);
            if (version < 3)
            {
                // older scorings gave far more points: version 1 about 5x version 2, and version 2 is mapped onto
                // today's small score rank by rank, so the player keeps the rank they had
                if (version < 2) highScore = Mathf.RoundToInt(highScore / 5f);
                highScore = FromVersion2(highScore);
                PlayerPrefs.SetInt(P + "highScore", highScore);
                PlayerPrefs.SetInt(P + "scoreVersion", 3);
            }
            turrets = PlayerPrefs.GetInt(P + "turrets", 0);
            // rank points arrived after best scores: a profile starts from its best score, so it keeps its rank
            rankPoints = PlayerPrefs.GetInt(P + "rp", highScore);
            weaponKills.Clear();
            foreach (var w in PlayerPrefs.GetString(P + "weapons", "").Split('|'))
                if (w.Length > 0) weaponKills[w] = PlayerPrefs.GetInt(P + "wk." + w, 0);
        }

        // rank floors of the version-2 score and of today's score (Bronze III .. Legend), to map an old best across
        static readonly int[] V2Floors = { 0, 100, 200, 400, 600, 800, 1200, 1600, 2000, 2600, 3200, 4000, 5000, 6000, 7200, 9000 };
        static readonly int[] V3Floors = { 0, 5, 10, 15, 20, 25, 30, 36, 42, 48, 54, 60, 66, 72, 80, 90 };

        static int FromVersion2(int score)
        {
            if (score <= 0) return 0;
            for (int i = V2Floors.Length - 1; i >= 0; i--)
            {
                if (score < V2Floors[i]) continue;
                if (i == V2Floors.Length - 1) return V3Floors[i] + (score - V2Floors[i]) / 100;
                float k = (score - V2Floors[i]) / (float)(V2Floors[i + 1] - V2Floors[i]);
                return Mathf.RoundToInt(Mathf.Lerp(V3Floors[i], V3Floors[i + 1], k));
            }
            return 0;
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
            get { Load(); int n = ProgressConfig.Current.avatars.Length; int a = n > 0 ? Mathf.Clamp(avatar, 0, n - 1) : 0; return AvatarShop.IsOwned(a) ? a : 0; }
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
        /// Rank points: the rank comes from these (RankConfig), they go up and down match by match.
        public static int RankPoints { get { Load(); return rankPoints; } }
        static int rankPoints;

        /// Moves the rank points by one finished match (RankConfig.ApplyMatch). Returns the RP before.
        public static int ApplyMatchRank(int score)
        {
            Load();
            int before = rankPoints;
            rankPoints = RankConfig.Current.ApplyMatch(rankPoints, score);
            PlayerPrefs.SetInt(P + "rp", rankPoints);
            Changed?.Invoke();
            return before;
        }
        /// Puts the rank points back to `before` (a revived match is ranked again when it really ends).
        public static void UndoMatchRank(int before)
        {
            Load();
            rankPoints = before;
            PlayerPrefs.SetInt(P + "rp", rankPoints);
            Changed?.Invoke();
        }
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

        static void AddXp(int amount)
        {
            int before = Level(out _, out _);
            xp += Mathf.Max(0, amount);
            PlayerPrefs.SetInt(P + "xp", xp);
            int after = Level(out _, out _);
            // rewards are paid once per level (a profile from before rewards existed starts from its level then)
            int paid = PlayerPrefs.GetInt(P + "rewardLevel", before);
            for (int lv = paid + 1; lv <= after; lv++)
            {
                Wallet.AddCoins(ProgressConfig.Current.CoinsFor(lv));
                PlayerPrefs.SetInt(P + "rewardLevel", lv);
                LeveledUp?.Invoke(lv);
            }
            if (!PlayerPrefs.HasKey(P + "rewardLevel")) PlayerPrefs.SetInt(P + "rewardLevel", after);
        }

        /// The player's level now.
        public static int CurrentLevel => Level(out _, out _);

        public static void Save() { PlayerPrefs.Save(); Changed?.Invoke(); }
    }
}
