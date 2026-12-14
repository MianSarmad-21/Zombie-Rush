using System;
using UnityEngine;
using ZombieRush.Cosmetics;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// The live battle pass: pass XP and tier, premium owned, which rewards are claimed, XP boosts. Kept on this device
    /// per season (PlayerPrefs "zr.bp.<season>.*"). Pass XP is paid with the match reward (MatchRewards.Granted).
    /// Premium is bought with gems (Season.premiumGemPrice); tiers reached before buying it can claim their premium
    /// rewards straight away.
    public static class BattlePass
    {
        public enum ClaimState { Locked, Ready, Claimed, NeedsPremium, Empty }

        /// Anything about the pass changed (XP, tier, premium, a claim).
        public static event Action Changed;
        /// A match paid pass XP: (xp gained, tiers gained, boosted).
        public static event Action<int, int, bool> XpGained;

        static BattlePassSeason season;
        static int matchXpPaid;                                   // a revived match pays again at its real end: only the new part
        public static BattlePassSeason Season
        {
            get
            {
                if (season == null) season = Resources.Load<BattlePassSeason>("ZombieRush/BattlePass/CurrentSeason");
                return season;
            }
        }
        public static bool Exists => Season != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; XpGained = null; season = null; matchXpPaid = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Listen()
        {
            MatchRewards.Granted -= OnMatchPaid;
            MatchRewards.Granted += OnMatchPaid;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        }

        static string K(string what) => $"zr.bp.{Season.id}.{what}";

        public static int Xp => Exists ? PlayerPrefs.GetInt(K("xp"), 0) : 0;
        public static bool Premium => Exists && PlayerPrefs.GetInt(K("premium"), 0) == 1;

        /// Tiers reached (0 = none yet, MaxTier = all).
        public static int Tier => Exists ? Mathf.Min(Season.MaxTier, Xp / Mathf.Max(1, Season.xpPerTier)) : 0;
        /// XP into the next tier and what a tier takes.
        public static int XpIntoTier => Exists && Tier < Season.MaxTier ? Xp % Mathf.Max(1, Season.xpPerTier) : 0;

        /// Matches left with double pass XP, and boost tokens not used yet (a token gives `amount` matches when claimed).
        public static int BoostMatches => PlayerPrefs.GetInt("zr.bp.boost", 0);

        public static ClaimState StateOf(int tier, bool premium)
        {
            if (!Exists || tier < 1 || tier > Season.MaxTier) return ClaimState.Empty;
            var t = Season.tiers[tier - 1];
            var r = premium ? t.premium : t.free;
            if (r.IsEmpty) return ClaimState.Empty;
            if (PlayerPrefs.GetInt(K((premium ? "p" : "f") + tier), 0) == 1) return ClaimState.Claimed;
            if (tier > Tier) return ClaimState.Locked;
            if (premium && !Premium) return ClaimState.NeedsPremium;
            return ClaimState.Ready;
        }

        /// The item is a reward of the live season (free or premium).
        public static bool InSeason(string id)
        {
            if (!Exists || string.IsNullOrEmpty(id)) return false;
            foreach (var t in Season.tiers) if (t.free.id == id || t.premium.id == id) return true;
            return false;
        }

        /// Rewards waiting to be claimed (for the menu's red dot).
        public static int Unclaimed
        {
            get
            {
                if (!Exists) return 0;
                int n = 0;
                for (int i = 1; i <= Tier; i++)
                {
                    if (StateOf(i, false) == ClaimState.Ready) n++;
                    if (StateOf(i, true) == ClaimState.Ready) n++;
                }
                return n;
            }
        }

        /// Takes one reward; true when it was ready and is now the player's.
        public static bool Claim(int tier, bool premium)
        {
            if (StateOf(tier, premium) != ClaimState.Ready) return false;
            var t = Season.tiers[tier - 1];
            GrantReward(premium ? t.premium : t.free);
            PlayerPrefs.SetInt(K((premium ? "p" : "f") + tier), 1);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return true;
        }

        /// Claims everything ready; returns how many.
        public static int ClaimAll()
        {
            int n = 0;
            for (int i = 1; i <= Tier; i++)
            {
                if (Claim(i, false)) n++;
                if (Claim(i, true)) n++;
            }
            return n;
        }

        public static void GrantReward(PassReward r)
        {
            switch (r.kind)
            {
                case PassRewardKind.Coins: Wallet.AddCoins(r.amount); break;
                case PassRewardKind.XpBoost:
                    PlayerPrefs.SetInt("zr.bp.boost", BoostMatches + Mathf.Max(1, r.amount)); break;
                case PassRewardKind.GunSkin: GunSkins.Grant(r.id); break;
                case PassRewardKind.Booster: Boosters.Add(r.id, Mathf.Max(1, r.amount)); break;
                case PassRewardKind.Badge:
                case PassRewardKind.Banner:
                case PassRewardKind.TurretSkin:
                case PassRewardKind.GrenadeSkin: Cosmetic.Grant(r.id); break;
            }
        }

        public enum BuyResult { Bought, AlreadyOwned, NotEnoughGems, NoSeason }

        /// Unlocks premium for gems.
        public static BuyResult BuyPremium()
        {
            if (!Exists) return BuyResult.NoSeason;
            if (Premium) return BuyResult.AlreadyOwned;
            if (!Wallet.TrySpendGems(Season.premiumGemPrice)) return BuyResult.NotEnoughGems;
            PlayerPrefs.SetInt(K("premium"), 1);
            PlayerPrefs.Save();
            Debug.Log($"[Zombie Rush] Battle pass {Season.id} premium bought for {Season.premiumGemPrice} gems.");
            Changed?.Invoke();
            return BuyResult.Bought;
        }

        /// Pass XP for a match: a base share, waves, kills and headshots, capped; doubled while a boost lasts.
        public static int XpFor(MatchRewards.Reward r)
        {
            var s = Season;
            if (s == null) return 0;
            int xp = s.xpPerMatch + r.wavesCleared * s.xpPerWave + r.kills * s.xpPerKill + r.headshots * s.xpPerHeadshot;
            return Mathf.Min(xp, s.maxXpPerMatch);
        }

        static void OnMatchPaid(MatchRewards.Reward r)
        {
            if (!Exists || !Season.Running) return;
            if (r.wavesCleared == 0 && r.kills == 0) return;      // a match quit at once earns nothing
            int full = XpFor(r);
            int xp = full - matchXpPaid;
            if (xp <= 0) return;
            bool first = matchXpPaid == 0;
            matchXpPaid = full;
            bool boosted = BoostMatches > 0 || boostThisMatch;
            if (first && BoostMatches > 0) { boostThisMatch = true; PlayerPrefs.SetInt("zr.bp.boost", BoostMatches - 1); }
            if (boostThisMatch) xp *= 2;
            AddXp(xp, boostThisMatch);
        }

        static bool boostThisMatch;
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) { matchXpPaid = 0; boostThisMatch = false; }
        }

        public static void AddXp(int xp, bool boosted = false)
        {
            if (!Exists || xp <= 0) return;
            int before = Tier;
            int cap = Season.MaxTier * Season.xpPerTier;
            PlayerPrefs.SetInt(K("xp"), Mathf.Min(cap, Xp + xp));
            PlayerPrefs.Save();
            XpGained?.Invoke(xp, Tier - before, boosted);
            Changed?.Invoke();
        }

        /// For tests: this season back to nothing.
        public static void ResetSeason()
        {
            if (!Exists) return;
            PlayerPrefs.DeleteKey(K("xp")); PlayerPrefs.DeleteKey(K("premium"));
            for (int i = 1; i <= Season.MaxTier; i++) { PlayerPrefs.DeleteKey(K("f" + i)); PlayerPrefs.DeleteKey(K("p" + i)); }
            PlayerPrefs.DeleteKey("zr.bp.boost");
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
