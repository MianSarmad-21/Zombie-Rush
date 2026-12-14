using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The score added up on the results screen (hand-built rows on the game-over panel): waves cleared, kills and
    /// headshots each show their count and the points they give, one after another, then the total counts up.
    /// The score is ProgressConfig.ScoreFor; nothing about it shows during the run.
    public class ScoreTallyUI : MonoBehaviour
    {
        public Text wavesValue;
        public Text killsValue;
        public Text headshotsValue;
        public Text totalValue;
        [Tooltip("Each row: {0} the count, {1} its points.")]
        public string rowFormat = "{0}   <color=#F0C75E>+{1:N0}</color>";
        [Tooltip("Seconds before the first row, between rows, and for the total to count up.")]
        public float startDelay = 0.6f, rowGap = 0.35f, countTime = 1.2f;
        [Tooltip("Tick sound while the total counts (optional).")]
        public AudioClip tick;

        float shownAt = -1f;
        int total, lastTicked;

        void OnEnable() => GameEvents.OnGameStateChanged += HandleState;
        void OnDisable() => GameEvents.OnGameStateChanged -= HandleState;

        void HandleState(GameState s)
        {
            if (s != GameState.GameOver) return;
            shownAt = Time.unscaledTime;
            total = ScoreKeeper.Score;
            lastTicked = 0;
            foreach (var t in new[] { wavesValue, killsValue, headshotsValue }) if (t != null) t.text = "";
            if (totalValue != null) totalValue.text = "0";
        }

        void Update()
        {
            if (shownAt < 0f) return;
            var cfg = ProgressConfig.Current;
            float t = Time.unscaledTime - shownAt - startDelay;
            Row(wavesValue, t >= 0f, ScoreKeeper.WavesCleared, ScoreKeeper.Scaled(cfg.WavePoints(ScoreKeeper.WavesCleared)));
            Row(killsValue, t >= rowGap, ScoreKeeper.Kills, ScoreKeeper.Scaled(cfg.KillPoints(ScoreKeeper.Kills)));
            Row(headshotsValue, t >= 2f * rowGap, ScoreKeeper.Headshots, ScoreKeeper.Scaled(cfg.HeadshotPoints(ScoreKeeper.Headshots)));
            float k = Mathf.Clamp01((t - 3f * rowGap) / Mathf.Max(0.01f, countTime));
            int shown = Mathf.RoundToInt(total * (1f - (1f - k) * (1f - k)));   // eases out
            if (totalValue != null) totalValue.text = shown.ToString("N0");
            if (tick != null && shown - lastTicked >= Mathf.Max(1, total / 12)) { lastTicked = shown; SoundManager.PlayUI(tick, 0.4f); }
            if (k >= 1f) shownAt = -1f;
        }

        void Row(Text value, bool show, int count, int points)
        {
            if (value == null || !show) return;
            string text = string.Format(rowFormat, count, points);
            if (value.text != text) value.text = text;
        }
    }
}
