using UnityEngine;

namespace ZombieRush.Data
{
    /// What the CREDITS window lists (Assets/Data/Credits.asset): who made the game, then every credit a licence
    /// asks for (author, work, where it is from, the licence and whether it was changed).
    [CreateAssetMenu(fileName = "Credits", menuName = "Zombie Rush/Credits")]
    public class CreditsConfig : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            [Tooltip("What it is in the game, e.g. FIRST-PERSON SHOTGUN.")]
            public string heading;
            [Tooltip("The work and its author(s), as the licence asks.")]
            [TextArea(2, 6)] public string body;
            [Tooltip("Licence and source, small under the body.")]
            [TextArea(1, 4)] public string license;
        }

        [Tooltip("The first line of the list.")]
        public string madeBy = "A GAME BY SARMAD";
        public Entry[] entries = new Entry[0];

        [Header("Rolling (film credits: up from below the window, out the top, then again)")]
        [Tooltip("How fast the credits roll, in window heights per second.")]
        public float rollSpeed = 0.12f;
        [Tooltip("Seconds after the window opens before the roll starts.")]
        public float rollStartDelay = 0.4f;
        [Tooltip("Seconds of stillness after the player drags the list before the roll carries on.")]
        public float rollResumeAfterDrag = 2f;
        [Tooltip("Gap between the end and the next start, in window heights.")]
        public float rollLoopGap = 0.25f;
    }
}
