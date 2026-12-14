using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// End-of-run results: "YOU DIED", a 0-5 star rating for the wave reached,
    /// the run's stats (wave, kills, coins earned, best) and Replay / Home.
    /// Shows the auto-restart countdown if GameManager has one.
    public class GameOverUI : MonoBehaviour
    {
        public UIPanel panel;
        public RectTransform titleRoot;
        public Text waveText;
        public Text bestText;
        public Text countdownText;
        public Button restartButton;
        public Button menuButton;

        [Header("Results")]
        public Text killsText;
        public Text coinsText;
        [Tooltip("COINS EARNED: the lasting coins this match paid into the wallet (MatchRewards).")]
        public Text rewardCoinsText;
        [Tooltip("{0} = coins earned.")]
        public string rewardFormat = "+{0:N0}";
        [Tooltip("This run's score (ScoreKeeper).")]
        public Text scoreText;
        public Image[] stars;
        public Sprite starFull;
        public Sprite starEmpty;
        // from the style asset: a new best wave shows in the reward colour
        static Color bestColor => UITheme.Bone;
        static Color newBestColor => UITheme.Gold;
        [Tooltip("Waves CLEARED needed for each star (ascending). Dying in wave 1 clears none, so it earns no star.")]
        public int[] starWaves = { 1, 3, 5, 8, 12 };

        float slam, starClock;
        int lastShown = int.MinValue;
        int kills, coinsEarned, earnedStars;

        // Awake/OnDestroy, not OnEnable/OnDisable: this component disables itself when idle.
        void Awake()
        {
            GameEvents.OnGameStateChanged += HandleGameState;
            GameEvents.OnZombieKilled += HandleZombieKilled;
            MatchRewards.Granted += HandleReward;
            if (restartButton != null) restartButton.onClick.AddListener(Restart);
            if (menuButton != null) menuButton.onClick.AddListener(ToMenu);
            enabled = false;
        }

        void OnDestroy()
        {
            GameEvents.OnGameStateChanged -= HandleGameState;
            GameEvents.OnZombieKilled -= HandleZombieKilled;
            MatchRewards.Granted -= HandleReward;
        }

        // the reward is paid at game over, just before or after the results open: show the paid amount when it lands
        void HandleReward(MatchRewards.Reward r)
        {
            if (rewardCoinsText != null) rewardCoinsText.text = string.Format(rewardFormat, r.Total);
        }

        // The results show when the match is over (solo death, or the whole squad down), not when a squad
        // member is only down until the next wave.
        void HandleGameState(GameState state)
        {
            if (state == GameState.GameOver) ShowResults();
        }

        static void Restart() { if (GameManager.Instance != null) GameManager.Instance.RestartLevel(); }
        static void ToMenu() { if (GameManager.Instance != null) GameManager.Instance.QuitToMenu(); }

        void HandleZombieKilled(ZombieKilledInfo info)
        {
            kills++;
            var eco = ZombieRush.Data.EconomyConfig.Current;   // the same scaling as the scrap the player received
            coinsEarned += Mathf.RoundToInt(info.Coins * (eco != null ? eco.scrapMultiplier : 1f) * Difficulty.ScrapMultiplier);
        }

        void ShowResults()
        {
            var gm = GameManager.Instance;
            int wave = gm != null ? gm.ReachedWave : 0;

            if (waveText != null) waveText.text = wave.ToString();
            if (killsText != null) killsText.text = kills.ToString();
            if (coinsText != null) coinsText.text = coinsEarned.ToString();
            if (rewardCoinsText != null) rewardCoinsText.text = string.Format(rewardFormat, MatchRewards.Current.Total);
            if (scoreText != null) scoreText.text = ScoreKeeper.Score.ToString("N0");
            if (bestText != null)
            {
                bool isNew = gm != null && gm.IsNewBest;
                bestText.text = isNew ? $"{GameSettings.BestWave}  NEW!" : GameSettings.BestWave.ToString();
                bestText.color = isNew ? newBestColor : bestColor;
            }
            if (countdownText != null) countdownText.text = "";

            earnedStars = 0;
            int cleared = Mathf.Max(0, wave - 1);   // the run ends during `wave`, so the waves before it were cleared
            foreach (int w in starWaves) if (cleared >= w) earnedStars++;
            starClock = 0f;
            SetStars(0);

            if (panel != null) panel.Show();
            slam = 1f;
            lastShown = int.MinValue;
            enabled = true;
        }

        void SetStars(int lit)
        {
            if (stars == null) return;
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                bool on = i < lit;
                var sprite = on ? starFull : starEmpty;
                if (sprite != null) stars[i].sprite = sprite;
                stars[i].rectTransform.localScale = Vector3.one;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (slam > 0f)
            {
                slam = Mathf.MoveTowards(slam, 0f, dt * 2.5f);
                if (titleRoot != null) titleRoot.localScale = Vector3.one * (1f + 0.6f * slam * slam);
            }

            // Stars pop in one by one after the title lands.
            if (stars != null && earnedStars > 0)
            {
                starClock += dt;
                for (int i = 0; i < Mathf.Min(earnedStars, stars.Length); i++)
                {
                    if (stars[i] == null) continue;
                    float t = starClock - 0.45f - i * 0.18f;
                    if (t < 0f) continue;
                    if (starFull != null && stars[i].sprite != starFull) stars[i].sprite = starFull;
                    float pop = Mathf.Clamp01(t / 0.22f);
                    stars[i].rectTransform.localScale = Vector3.one * (1f + 0.6f * (1f - pop) * (1f - pop));
                }
            }

            var gm = GameManager.Instance;
            float remaining = gm != null ? gm.RestartCountdown : -1f;
            int shown = remaining < 0f ? -1 : Mathf.CeilToInt(remaining);
            if (shown != lastShown && countdownText != null)
            {
                lastShown = shown;
                countdownText.text = shown < 0 ? (GameSettings.UseTouchControls ? "" : "PRESS R TO RESTART") : $"RESTARTING IN {shown}";
            }
        }
    }
}
