using System;
using UnityEngine;

namespace ZombieRush.Data
{
    public enum BoosterKind { Damage, Health, Ammo, Scrap }

    /// LOADOUT boosters: the player takes two into a match; each has a bar that fills with the scrap they pick up and,
    /// when full, switches the booster on for a while, then empties and charges again. Resources/ZombieRush/Boosters/BoosterConfig.
    [CreateAssetMenu(fileName = "BoosterConfig", menuName = "Zombie Rush/Booster Config")]
    public class BoosterConfig : ScriptableObject
    {
        [Serializable]
        public class Booster
        {
            public string id;
            public string displayName;
            public BoosterKind kind;
            public Sprite icon;
            [Tooltip("What it does while on, e.g. 1.15 = +15%. Ammo: magazine x this, reload time / this.")]
            public float amount = 1.15f;
            [Tooltip("Scrap picked up to fill the bar.")]
            public int scrapToCharge = 120;
            [Tooltip("Seconds it stays on once the bar is full.")]
            public float activeSeconds = 20f;
            [TextArea] public string description;
        }

        public Booster[] boosters =
        {
            new Booster { id = "damage", displayName = "DAMAGE", kind = BoosterKind.Damage, amount = 1.15f, scrapToCharge = 120, activeSeconds = 20f, description = "+15% DAMAGE WITH EVERY GUN" },
            new Booster { id = "health", displayName = "VITALITY", kind = BoosterKind.Health, amount = 1.25f, scrapToCharge = 150, activeSeconds = 25f, description = "+25% MAX HEALTH" },
            new Booster { id = "ammo", displayName = "QUICK HANDS", kind = BoosterKind.Ammo, amount = 1.3f, scrapToCharge = 100, activeSeconds = 20f, description = "+30% MAGAZINE, FASTER RELOADS" },
            new Booster { id = "scrap", displayName = "SCRAP RUSH", kind = BoosterKind.Scrap, amount = 1.5f, scrapToCharge = 80, activeSeconds = 30f, description = "+50% SCRAP FROM KILLS" },
        };
        public int slots = 2;
        public string[] defaultLoadout = { "damage", "health" };
        [Tooltip("How many of each booster a new player starts with. Each booster taken into a match uses one.")]
        public int startCount = 3;

        public Booster Find(string id) => Array.Find(boosters, b => b.id == id);

        static BoosterConfig current;
        public static BoosterConfig Current
        {
            get
            {
                if (current == null) current = Resources.Load<BoosterConfig>("ZombieRush/Boosters/BoosterConfig");
                if (current == null) current = CreateInstance<BoosterConfig>();
                return current;
            }
        }
    }
}
