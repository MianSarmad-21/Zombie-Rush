using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// The kill feed, top right under the score: "You [AK-47] Runner (headshot)", newest at the top, each line
    /// fading after a few seconds. Hand-built on the HUD canvas: a Lines box with a Line template (kept off),
    /// cloned per kill. Colours come from the style asset.
    public class KillFeedUI : MonoBehaviour
    {
        [Tooltip("The feed's box; lines stack down from its top.")]
        public RectTransform root;
        [Tooltip("One line (Text + CanvasGroup), kept off inside the box and cloned per kill.")]
        public Text template;
        public int maxLines = 4;
        [Tooltip("Seconds a line stays; it fades over the last fadeTime.")]
        public float lifeTime = 4.5f, fadeTime = 0.8f;
        [Tooltip("Seconds a new line takes to fade in.")]
        public float fadeInTime = 0.16f;
        [Tooltip("Who the player is called in the feed.")]
        public string playerName = "You";
        [Tooltip("Added after the zombie's name on a headshot kill.")]
        public string headshotTag = "(headshot)";
        [Tooltip("Shown instead of a zombie's name when it has none.")]
        public string fallbackZombieName = "Zombie";

        class Line { public Text text; public CanvasGroup group; public float age; }
        readonly List<Line> lines = new List<Line>();
        bool playing = true;

        float LineGap => template.rectTransform.rect.height;

        void Awake() => template.gameObject.SetActive(false);

        void OnEnable()
        {
            playing = GameManager.Instance == null || GameManager.Instance.State == GameState.Playing;
            GameEvents.OnZombieKilled += HandleKill;
            GameEvents.OnGameStateChanged += HandleState;
        }

        void OnDisable()
        {
            GameEvents.OnZombieKilled -= HandleKill;
            GameEvents.OnGameStateChanged -= HandleState;
        }

        void HandleState(GameState s) => playing = s == GameState.Playing;

        void HandleKill(ZombieKilledInfo info)
        {
            string weapon = CurrentWeaponName();
            string who = Colour(playerName, UITheme.Bone);
            string with = string.IsNullOrEmpty(weapon) ? "" : " " + Colour("[" + weapon + "]", UITheme.Muted);
            string victim = " " + Colour(string.IsNullOrEmpty(info.ZombieName) ? fallbackZombieName : info.ZombieName, UITheme.Bone);
            string head = info.Headshot ? " " + Colour(headshotTag, UITheme.Gold) : "";
            Add(who + with + victim + head);
        }

        static string Colour(string s, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGBA(c)}>{s}</color>";

        static string CurrentWeaponName()
        {
            var ph = ZombieRush.Player.PlayerHealth.Instance;
            var wc = ph != null ? ph.GetComponent<ZombieRush.Player.PlayerWeaponController>() : null;
            var w = wc != null ? wc.CurrentWeapon : null;
            return w != null && w.data != null ? w.data.weaponName : null;
        }

        void Add(string message)
        {
            if (lines.Count >= maxLines) { Destroy(lines[lines.Count - 1].text.gameObject); lines.RemoveAt(lines.Count - 1); }
            var t = Instantiate(template, root);
            t.name = "Line";
            t.gameObject.SetActive(true);
            t.text = message;
            var g = t.GetComponent<CanvasGroup>();
            g.alpha = 0f;
            lines.Insert(0, new Line { text = t, group = g });   // newest on top; the rest step down a slot
        }

        void Update()
        {
            if (root.gameObject.activeSelf != playing) root.gameObject.SetActive(playing);
            float dt = Time.unscaledDeltaTime;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var l = lines[i];
                l.age += dt;
                if (l.age >= lifeTime) { Destroy(l.text.gameObject); lines.RemoveAt(i); continue; }
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                l.group.alpha = Mathf.Min(Mathf.Clamp01(l.age / Mathf.Max(0.01f, fadeInTime)), 1f - Mathf.Clamp01((l.age - (lifeTime - fadeTime)) / Mathf.Max(0.01f, fadeTime)));
                l.text.rectTransform.anchoredPosition = new Vector2(0f, -i * LineGap);
            }
        }
    }
}
