using UnityEngine;

namespace ZombieRush.Data
{
    /// First-time hints that teach the supply crates and the gun workbench (Resources/ZombieRush/Hints/HintsConfig).
    /// Each hint shows a few times per player (saved on the device) and stops for good once the player has used
    /// the thing it teaches. Text goes to the notice feed (sentence case there); the guide arrow points at the target.
    [CreateAssetMenu(fileName = "HintsConfig", menuName = "Zombie Rush/Hints Config")]
    public class HintsConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Hints/HintsConfig";

        [Header("All hints")]
        [Tooltip("Seconds a hint line stays on screen.")]
        public float lineSeconds = 7f;
        [Tooltip("Seconds the guide arrow keeps pointing at the hint's target.")]
        public float arrowSeconds = 12f;
        [Tooltip("Colour of hint lines.")]
        public Color color = new Color(1f, 0.86f, 0.45f);

        [Header("Supply crate: one has dropped")]
        [Tooltip("Shown the first time a closed crate is out in a match. {0} is the interact key.")]
        public string crateIntro = "A supply crate dropped in the fight zone. Kill zombies for scrap, then hold [{0}] at the crate to open it.";
        [Tooltip("Touch version.")]
        public string crateIntroTouch = "A supply crate dropped in the fight zone. Kill zombies for scrap, then hold the prompt at the crate to open it.";
        [Tooltip("Seconds after the wave starts before the crate hint (crates drop a little after the start).")]
        public float crateIntroDelay = 12f;
        [Tooltip("Times per player this hint shows at most.")]
        public int crateIntroShows = 2;

        [Header("Supply crate: enough scrap")]
        [Tooltip("Shown when the player first has enough scrap for a crate that is out. {0} is the price.")]
        public string crateAfford = "You have {0} scrap: enough to open a supply crate. Follow the arrow.";
        public int crateAffordShows = 3;

        [Header("Workbench")]
        [Tooltip("Shown between waves when the player can pay for a gun upgrade. {0} is the interact key.")]
        public string workbench = "You have scrap for a gun upgrade. Go to the workbench in the base and press [{0}].";
        [Tooltip("Touch version.")]
        public string workbenchTouch = "You have scrap for a gun upgrade. Go to the workbench in the base and tap the prompt.";
        public int workbenchShows = 3;

        [Header("Guide arrow labels")]
        public string crateArrow = "SUPPLY CRATE";
        public string workbenchArrow = "WORKBENCH";

        static HintsConfig current;
        public static HintsConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<HintsConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<HintsConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
