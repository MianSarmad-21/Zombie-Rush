using System;
using System.Globalization;
using UnityEngine;

namespace ZombieRush.Data
{
    /// What a battle pass tier gives.
    public enum PassRewardKind { None, Coins, XpBoost, GunSkin, Badge, Banner, TurretSkin, GrenadeSkin, Booster }

    [Serializable]
    public struct PassReward
    {
        public PassRewardKind kind;
        [Tooltip("Gun skin id (pistol.toxicglow) or cosmetic id (badge.gasmask); empty for coins and boosts.")]
        public string id;
        [Tooltip("Coins: how many. XP boost: how many matches of double pass XP.")]
        public int amount;
        public bool IsEmpty => kind == PassRewardKind.None;
    }

    [Serializable]
    public struct PassTier
    {
        public PassReward free;
        public PassReward premium;
    }

    /// One battle pass season: its name and theme, how long it runs, how pass XP is earned, what premium costs in
    /// gems, and the free and premium reward of every tier. The live season is BattlePassConfig.current.
    [CreateAssetMenu(fileName = "Season_", menuName = "Zombie Rush/Battle Pass Season")]
    public class BattlePassSeason : ScriptableObject
    {
        [Tooltip("Saved id (progress is kept per season): s1, s2, ...")]
        public string id = "s1";
        public string title = "TOXIC OUTBREAK";
        public string subtitle = "SEASON 1";
        [Tooltip("UTC start date, yyyy-MM-dd.")]
        public string startDate = "2026-12-20";
        public int days = 60;
        public Sprite headerArt;
        public Color themeColor = new Color(0.55f, 1f, 0.12f);

        [Header("Premium")]
        public int premiumGemPrice = 950;

        [Header("Pass XP (paid at the end of every match)")]
        public int xpPerTier = 1000;
        public int xpPerMatch = 100;
        public int xpPerWave = 60;
        public int xpPerKill = 4;
        public int xpPerHeadshot = 2;
        [Tooltip("A match can never pay more than this (before an XP boost doubles it).")]
        public int maxXpPerMatch = 1500;

        public PassTier[] tiers = new PassTier[50];

        public DateTime Start => DateTime.TryParseExact(startDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : DateTime.UtcNow.Date;
        public DateTime End => Start.AddDays(days);
        public bool Running => DateTime.UtcNow >= Start && DateTime.UtcNow < End;
        public bool Over => DateTime.UtcNow >= End;
        public TimeSpan Left => End - DateTime.UtcNow;
        public int MaxTier => tiers.Length;
    }
}
