using UnityEngine;

namespace ZombieRush.Data
{
    /// Start-up and loading screens (Resources/ZombieRush/Boot/BootConfig): logo timing, loading times, tips.
    [CreateAssetMenu(fileName = "BootConfig", menuName = "Zombie Rush/Boot Config")]
    public class BootConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Boot/BootConfig";

        [Header("Logo")]
        [Tooltip("Logo fade in, hold and fade out, seconds.")]
        public float logoFadeIn = 0.8f, logoHold = 1.8f, logoFadeOut = 0.6f;

        [Header("Loading")]
        [Tooltip("Scene the start-up loading screen loads.")]
        public string levelScene = "MainLevel";
        [Tooltip("Shortest time the start-up loading screen shows, seconds (so the tip can be read).")]
        public float minBootLoading = 2.5f;
        [Tooltip("Shortest time the loading screen shows before a match, seconds.")]
        public float minMatchLoading = 1.8f;
        [Tooltip("While waiting on the network, the bar creeps up to this share and waits there until connected.")]
        [Range(0f, 1f)] public float waitingCap = 0.85f;
        [Tooltip("Loading screen fade out, seconds.")]
        public float fadeOut = 0.5f;
        [Tooltip("{0} = percent.")]
        public string percentFormat = "{0}%";

        [Header("PC window")]
        [Tooltip("PC builds: open in this screen mode at the monitor's own resolution on every start (a window size or mode " +
                 "Windows remembered from an earlier run, or Alt+Enter, is undone).")]
        public bool forcePcScreenMode = true;
        public FullScreenMode pcScreenMode = FullScreenMode.FullScreenWindow;

        [Header("Tips (one is picked at random each time)")]
        [TextArea] public string[] tips =
        {
            "Use turrets to defend chokepoints and buy yourself time during large wave rushes.",
            "Headshots deal extra damage and earn bonus score.",
            "Crouch to duck under the big zombie's swing.",
            "Scrap from fallen zombies unlocks your turret. Pick it up before the next wave.",
            "The safe zone grows every few waves. Keep room behind you to fall back.",
        };

        public string RandomTip() => tips != null && tips.Length > 0 ? tips[Random.Range(0, tips.Length)] : "";

        static BootConfig current;
        public static BootConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<BootConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<BootConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
