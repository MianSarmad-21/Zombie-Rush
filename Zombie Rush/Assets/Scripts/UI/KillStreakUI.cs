using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// The big call-out above the crosshair for kill streaks ("DOUBLE KILL", "RAMPAGE"): punches in large,
    /// settles, holds, fades. Hand-built on the HUD canvas (KillStreak: Box with Title and Sub).
    public class KillStreakUI : MonoBehaviour
    {
        static KillStreakUI instance;
        public RectTransform box;
        public CanvasGroup group;
        public Text title;
        public Text sub;
        [Tooltip("Seconds the call-out holds, then fades over fadeTime.")]
        public float holdTime = 1.3f, fadeTime = 0.45f;
        [Tooltip("It punches in from this scale over punchTime seconds.")]
        public float punchScale = 1.7f, punchTime = 0.14f;
        [Tooltip("Seconds to fade in.")]
        public float fadeInTime = 0.06f;
        float age = float.MaxValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            instance = this;
            group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            enabled = false;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        public static void Show(string text, string subtitle, Color color)
        {
            if (instance != null) instance.Play(text, subtitle, color);
        }

        void Play(string text, string subtitle, Color color)
        {
            title.text = text;
            title.color = color;
            sub.text = subtitle ?? "";
            sub.color = UITheme.Gold;
            age = 0f;
            enabled = true;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age >= holdTime + fadeTime) { group.alpha = 0f; enabled = false; return; }
            float k = Mathf.Clamp01(age / Mathf.Max(0.01f, punchTime));
            float punch = Mathf.Lerp(punchScale, 1f, 1f - (1f - k) * (1f - k));
            box.localScale = new Vector3(punch, punch, 1f);
            group.alpha = age < fadeInTime ? age / Mathf.Max(0.01f, fadeInTime) : age > holdTime ? 1f - (age - holdTime) / Mathf.Max(0.01f, fadeTime) : 1f;
        }
    }
}
