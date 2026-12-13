using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// The zombie types of a match, in the order they join the horde (Resources/ZombieRush/Waves/ZombieRosterConfig).
    /// The first type is there from firstWave; the second joins on firstNewWave and each next one everyWaves later,
    /// with a NEW ZOMBIE card (portrait, name, one line on how it fights) on every player's screen. Once every type
    /// is in, each type in turn comes back as an ELITE (bigger, tougher, red) every everyWaves waves, with its own card.
    /// WaveManager spawns from this list.
    [CreateAssetMenu(fileName = "ZombieRosterConfig", menuName = "Zombie Rush/Zombie Roster Config")]
    public class ZombieRosterConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Waves/ZombieRosterConfig";

        [Serializable]
        public class Entry
        {
            public GameObject prefab;
            [Tooltip("Name on the NEW ZOMBIE card.")]
            public string displayName = "ZOMBIE";
            [Tooltip("One line on the card: how it fights and how to beat it.")]
            public string description = "";
            [Tooltip("Picture on the card (Zombie Rush > UI > Render Zombie Portraits makes these).")]
            public Sprite portrait;
            [Tooltip("Picture on its ELITE card (rendered with the elite tint by the same menu).")]
            public Sprite elitePortrait;
            [Tooltip("Colour of the card's name, frame line and glow for this zombie.")]
            public Color accent = new Color(1f, 0.22f, 0.16f);
            [Tooltip("How often it is picked against the other open types.")]
            [Min(0f)] public float weight = 1f;
        }

        [Tooltip("In joining order: the first is there from firstWave, the second from firstNewWave, each next one everyWaves later.")]
        public Entry[] zombies = Array.Empty<Entry>();
        [Min(1)] public int firstWave = 1;
        [Tooltip("The wave the second type joins.")]
        [Min(1)] public int firstNewWave = 3;
        [Tooltip("A new zombie type (and later a new elite) joins every this many waves.")]
        [Min(1)] public int everyWaves = 3;
        [Tooltip("On the wave a type joins, its weight is multiplied by this, so the players surely meet it.")]
        [Min(1f)] public float debutWeightMultiplier = 3f;

        [Header("Elites (after the last type has joined, one type a time in roster order)")]
        [Tooltip("Off: no elites, the roster just stops after its last type.")]
        public bool elites = true;
        [Tooltip("Share of a type's spawns that come as its elite once that elite has joined.")]
        [Range(0f, 1f)] public float eliteShare = 0.3f;
        [Tooltip("Share on the wave its elite joins, so the players surely meet it.")]
        [Range(0f, 1f)] public float eliteDebutShare = 0.6f;
        [Min(1f)] public float eliteHealthMultiplier = 2.2f;
        [Min(0.1f)] public float eliteDamageMultiplier = 1.4f;
        [Min(0.1f)] public float eliteSpeedMultiplier = 1.15f;
        [Tooltip("Size compared to the normal zombie.")]
        [Min(0.5f)] public float eliteScale = 1.15f;
        [Tooltip("Scrap it drops compared to the normal zombie.")]
        [Min(1f)] public float eliteCoinMultiplier = 3f;
        [Tooltip("Skin tint of an elite (multiplies its colour).")]
        public Color eliteTint = new Color(1f, 0.62f, 0.56f);
        [Tooltip("Card title, name and colour for an elite: {0} the zombie's name.")]
        public string eliteCardTitle = "ELITE ZOMBIE";
        public string eliteNameFormat = "ELITE {0}";
        public string eliteDescription = "Bigger, faster and twice as tough. Aim for the head.";
        public Color eliteAccent = new Color(1f, 0.22f, 0.16f);

        [Header("NEW ZOMBIE card")]
        public string cardTitle = "NEW ZOMBIE";
        [Tooltip("Small line under the name: {0} the wave.")]
        public string cardWaveFormat = "JOINS THE HORDE  ·  WAVE {0}";
        [Tooltip("Show a card for the first type too (it is there from the first wave).")]
        public bool announceFirst = false;
        [Tooltip("Seconds the card stays fully shown.")]
        [Min(0.5f)] public float cardHoldSeconds = 4.5f;
        [Tooltip("Seconds to slide in and to fade out.")]
        [Min(0.05f)] public float cardFadeSeconds = 0.35f;

        [Header("Portrait render (editor: Zombie Rush > UI > Render Zombie Portraits)")]
        [Tooltip("Portrait PNG size in pixels (square).")]
        public int portraitSize = 512;
        [Tooltip("Share of the body (feet to head bone) shown below the head bone (0.35 = head and chest).")]
        [Range(0.1f, 1f)] public float portraitBust = 0.36f;
        [Tooltip("Room above the head bone, as a share of the body height.")]
        [Range(0f, 0.5f)] public float portraitHeadroom = 0.12f;
        [Tooltip("Animator state the pose is taken from.")]
        public string portraitIdleState = "Idle";
        [Tooltip("Turn of the zombie towards the camera, degrees (0 = straight on).")]
        public float portraitYaw = 18f;
        [Tooltip("Camera field of view, degrees (narrow = flatter, like a long lens).")]
        public float portraitFov = 22f;
        [Tooltip("Time into the idle state the pose is taken from, as a share of its length.")]
        [Range(0f, 1f)] public float portraitPoseTime = 0.3f;
        public Color portraitKeyColor = new Color(1f, 0.93f, 0.85f);
        public float portraitKeyIntensity = 1.25f;
        [Tooltip("Back light that outlines the zombie in the card's red.")]
        public Color portraitRimColor = new Color(1f, 0.25f, 0.15f);
        public float portraitRimIntensity = 1.6f;
        public Color portraitAmbient = new Color(0.32f, 0.33f, 0.36f);

        public bool HasZombies
        {
            get { foreach (var z in zombies) if (z != null && z.prefab != null) return true; return false; }
        }

        /// The wave the type at `index` joins.
        public int WaveFor(int index) => index <= 0 ? firstWave : firstNewWave + (index - 1) * everyWaves;

        /// The wave the elite of the type at `index` joins (int.MaxValue with elites off).
        public int EliteWaveFor(int index) =>
            elites && zombies.Length > 0 ? WaveFor(zombies.Length - 1) + (Mathf.Max(0, index) + 1) * everyWaves : int.MaxValue;

        /// What joins on this wave: a new type, or a type's elite. False when nothing does (or only the first type, with announceFirst off).
        public bool TryIntroducedOn(int wave, out Entry z, out bool elite)
        {
            z = null; elite = false;
            for (int i = 0; i < zombies.Length; i++)
            {
                if (zombies[i] == null || zombies[i].prefab == null) continue;
                if (WaveFor(i) == wave && (i > 0 || announceFirst)) { z = zombies[i]; return true; }
                if (EliteWaveFor(i) == wave) { z = zombies[i]; elite = true; return true; }
            }
            return false;
        }

        /// A type picked by weight among those open on this wave (the one joining now weighs more), and whether this
        /// one comes as its elite.
        public GameObject Pick(int wave, out bool elite)
        {
            elite = false;
            float total = 0f;
            for (int i = 0; i < zombies.Length; i++) total += WeightOn(i, wave);
            if (total > 0f)
            {
                float roll = UnityEngine.Random.value * total;
                for (int i = 0; i < zombies.Length; i++)
                {
                    float w = WeightOn(i, wave);
                    if (w <= 0f) continue;
                    roll -= w;
                    if (roll > 0f) continue;
                    int eliteWave = EliteWaveFor(i);
                    if (wave >= eliteWave) elite = UnityEngine.Random.value < (wave == eliteWave ? eliteDebutShare : eliteShare);
                    return zombies[i].prefab;
                }
            }
            foreach (var z in zombies) if (z != null && z.prefab != null) return z.prefab;
            return null;
        }

        float WeightOn(int i, int wave)
        {
            var z = zombies[i];
            if (z == null || z.prefab == null || wave < WaveFor(i)) return 0f;
            bool debut = (wave == WaveFor(i) && i > 0) || wave == EliteWaveFor(i);
            return z.weight * (debut ? debutWeightMultiplier : 1f);
        }

        static ZombieRosterConfig current;
        public static ZombieRosterConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<ZombieRosterConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<ZombieRosterConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
