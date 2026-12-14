using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Audio;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The animated results screen (hand-built on GameOverCanvas/GameOver by Editor/ResultsScreenTools.cs), played
    /// when the match ends, over the painted city backdrop (world sound is paused by GameManager):
    ///   1. the rank stage, big in the middle: the badge pops in over turning light rays and the rank-point bar fills
    ///      from before to after; crossing a tier flashes, swaps the badge and shows RANK UP! (or shakes it red with
    ///      RANK DOWN); it holds a moment;
    ///   2. the rank stage moves to the left while the title comes in (OVERRUN, the wave reached, the difficulty tag,
    ///      NEW BEST! when it is one);
    ///   3. the stat cards slide in one after another and count up (waves, kills, headshots with their points, coins),
    ///      then the total score;
    ///   4. the buttons slide up: REVIVE (live when ReviveHook offers one, once per match; dimmed otherwise), TRY AGAIN,
    ///      MAIN MENU.
    /// A tap anywhere skips to the end. Timing and text in Assets/Data/ResultsScreenConfig.asset; the rank maths are
    /// RankConfig's, the score ScoreKeeper's (it applies the rank change here, once).
    public class ResultsScreenUI : MonoBehaviour
    {
        public ResultsScreenConfig config;

        [Header("Backdrop")]
        public RectTransform backdrop;

        [Header("Title")]
        public RectTransform titleBlock;
        public CanvasGroup titleGroup;
        public Text title;
        public Text subtitle;
        public Image difficultyTag;
        public Text difficultyText;
        public RectTransform newBest;

        [Header("Stat cards (waves, kills, headshots, coins)")]
        public RectTransform[] cards = new RectTransform[0];
        public CanvasGroup[] cardGroups = new CanvasGroup[0];
        public Text[] cardValues = new Text[0];
        public Text[] cardPoints = new Text[0];
        public CanvasGroup totalGroup;
        public Text totalValue;

        [Header("Rank (starts as the big centre stage, ends on the left)")]
        public RectTransform rankStage;
        public Rect stageCentre = new Rect(0.26f, 0.1f, 0.48f, 0.78f);
        public Rect stageSide = new Rect(0.04f, 0.1f, 0.42f, 0.6f);
        public CanvasGroup rankGroup;
        public RectTransform badgeRoot;
        public Image badge;
        public RectTransform rays;
        public Image raysImage;
        public Image glow;
        public Image flash;
        public Text rankName;
        public Image rpFill;
        public Text rpText;
        public Text nextText;
        public RectTransform banner;
        public Text bannerText;

        [Header("Buttons")]
        public RectTransform buttons;
        public CanvasGroup buttonsGroup;
        public Button reviveButton;
        public CanvasGroup reviveGroup;
        public Text skipText;
        [Tooltip("Full-screen invisible button under everything: a tap skips the sequence.")]
        public Button skipCatcher;

        float t0 = -1f, flashAt = -99f, bannerAt = -99f, shakeAt = -99f;
        bool skipped, revived, totalSounded;
        int rpBefore, rpAfter, shownTier = -1, coins;
        int[] finals = new int[4], points = new int[4];
        int score;
        bool tierChanges;
        Vector2[] cardHome;
        Vector2 buttonsHome, badgeHome, badgeRootHome;
        int[] cardLanded = new int[4];

        void Awake()
        {
            GameEvents.OnGameStateChanged += HandleState;
            MatchRewards.Granted += HandleReward;
            if (skipCatcher != null) skipCatcher.onClick.AddListener(() => skipped = true);
            if (reviveButton != null) reviveButton.onClick.AddListener(Revive);
            cardHome = new Vector2[cards.Length];
            for (int i = 0; i < cards.Length; i++) if (cards[i] != null) cardHome[i] = cards[i].anchoredPosition;
            if (buttons != null) buttonsHome = buttons.anchoredPosition;
            if (badge != null) badgeHome = badge.rectTransform.anchoredPosition;
            if (badgeRoot != null) badgeRootHome = badgeRoot.anchoredPosition;
            enabled = false;
        }

        void OnDestroy()
        {
            GameEvents.OnGameStateChanged -= HandleState;
            MatchRewards.Granted -= HandleReward;
        }

        void HandleState(GameState s)
        {
            if (s == GameState.GameOver) Begin();
            else if (s == GameState.Playing) { t0 = -1f; enabled = false; }   // revived: the match goes on
        }

        void HandleReward(MatchRewards.Reward r) { coins = r.Total; finals[3] = coins; }

        void Begin()
        {
            if (config == null) return;
            var gm = GameManager.Instance;
            int wave = gm != null ? gm.ReachedWave : 0;
            var prog = ProgressConfig.Current;
            finals[0] = ScoreKeeper.WavesCleared; points[0] = ScoreKeeper.Scaled(prog.WavePoints(ScoreKeeper.WavesCleared));
            finals[1] = ScoreKeeper.Kills; points[1] = ScoreKeeper.Scaled(prog.KillPoints(ScoreKeeper.Kills));
            finals[2] = ScoreKeeper.Headshots; points[2] = ScoreKeeper.Scaled(prog.HeadshotPoints(ScoreKeeper.Headshots));
            coins = MatchRewards.Current.Total; finals[3] = coins; points[3] = -1;
            score = ScoreKeeper.Score;

            ScoreKeeper.ApplyRank();
            rpAfter = ScoreKeeper.RankApplied ? ScoreKeeper.RankAfter : PlayerProfile.RankPoints;
            rpBefore = ScoreKeeper.RankApplied ? ScoreKeeper.RankBefore : rpAfter;
            tierChanges = RankConfig.Current.IndexFor(rpBefore) != RankConfig.Current.IndexFor(rpAfter);
            shownTier = -1;

            if (title != null) title.text = config.title;
            if (subtitle != null) subtitle.text = string.Format(config.subtitle, wave);
            var diff = DifficultyConfig.Load();
            int li = (int)GameMode.Level;
            if (diff != null && li < diff.levels.Length)
            {
                if (difficultyText != null) difficultyText.text = diff.levels[li].label;
                if (difficultyTag != null) difficultyTag.color = diff.levels[li].accent;
            }
            if (newBest != null) newBest.gameObject.SetActive(gm != null && gm.IsNewBest);
            for (int i = 0; i < cardValues.Length; i++) if (cardValues[i] != null) cardValues[i].text = "0";
            for (int i = 0; i < cardPoints.Length; i++) if (cardPoints[i] != null) cardPoints[i].text = "";
            if (totalValue != null) totalValue.text = "0";
            if (banner != null) banner.gameObject.SetActive(false);
            if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
            if (reviveButton != null) reviveButton.gameObject.SetActive(!revived);
            System.Array.Clear(cardLanded, 0, cardLanded.Length);
            skipped = false; totalSounded = false;
            flashAt = bannerAt = shakeAt = -99f;
            t0 = Time.unscaledTime;
            enabled = true;
            Apply(0f);
        }

        // ---- the timeline: rank stage first, then it moves aside for the title, the stats and the buttons
        float RankStart => config.introDelay;
        float RpStart => RankStart + config.badgePop + config.rpDelay;
        float MoveStart => RpStart + config.rpDuration + (tierChanges ? config.rankHoldAfterChange : config.rankHold);
        float CardStart(int i) => MoveStart + config.rankMove * 0.5f + i * config.cardStagger;
        float CardsEnd => CardStart(Mathf.Max(0, cards.Length - 1)) + config.cardSlide + config.cardCount;
        float TotalStart => CardsEnd + config.totalDelay;
        float ButtonsStart => TotalStart + config.totalCount + config.buttonsDelay;
        float End => ButtonsStart + config.buttonsSlide;

        void Update()
        {
            if (t0 < 0f) return;
            float t = skipped ? End + 1f : Time.unscaledTime - t0;
            Apply(t);
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }

        void Apply(float t)
        {
            var c = config;
            float now = Time.unscaledTime;

            // backdrop push-in (on real time since game over, not the skippable timeline)
            if (backdrop != null) backdrop.localScale = Vector3.one * Mathf.Lerp(1f, c.backdropZoom, Mathf.Clamp01((now - t0) / Mathf.Max(0.01f, c.backdropZoomTime)));

            // 1-2. the rank stage moves from the centre to the left; the title comes in
            float mv = Ease((t - MoveStart) / Mathf.Max(0.01f, c.rankMove));
            if (rankStage != null)
            {
                var r = new Rect(Vector2.Lerp(stageCentre.position, stageSide.position, mv), Vector2.Lerp(stageCentre.size, stageSide.size, mv));
                rankStage.anchorMin = r.min; rankStage.anchorMax = r.max;
            }
            if (titleGroup != null) titleGroup.alpha = mv;
            if (titleBlock != null) titleBlock.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, mv);

            // 2. stat cards
            for (int i = 0; i < cards.Length; i++)
            {
                float s = Ease((t - CardStart(i)) / Mathf.Max(0.01f, c.cardSlide));
                if (cards[i] != null) cards[i].anchoredPosition = cardHome[i] + Vector2.right * (1f - s) * cards[i].rect.width * c.cardSlideShare;
                if (i < cardGroups.Length && cardGroups[i] != null) cardGroups[i].alpha = s;
                float k = Ease((t - CardStart(i) - c.cardSlide * 0.5f) / Mathf.Max(0.01f, c.cardCount));
                if (i < cardValues.Length && cardValues[i] != null && i < finals.Length)
                    cardValues[i].text = i == 3 ? string.Format(c.pointsFormat, Mathf.RoundToInt(finals[i] * k)) : Mathf.RoundToInt(finals[i] * k).ToString();
                if (i < cardPoints.Length && cardPoints[i] != null && points[i] >= 0)
                    cardPoints[i].text = k > 0f ? string.Format(c.pointsFormat, Mathf.RoundToInt(points[i] * k)) : "";
                if (k >= 1f && cardLanded[i] == 0 && !skipped) { cardLanded[i] = 1; Play(Lib?.coin, 0.35f); }
            }

            // 3. total
            float ts = Ease((t - TotalStart) / Mathf.Max(0.01f, c.totalCount));
            if (totalGroup != null) totalGroup.alpha = Mathf.Clamp01((t - TotalStart) / 0.2f);
            if (totalValue != null) totalValue.text = Mathf.RoundToInt(score * ts).ToString("N0");
            if (ts >= 1f && !totalSounded) { totalSounded = true; if (!skipped) Play(Lib?.purchase, 0.6f); }

            // 4. rank
            float ra = Mathf.Clamp01((t - RankStart) / 0.25f);
            if (rankGroup != null) rankGroup.alpha = ra;
            float p = Mathf.Clamp01((t - RankStart) / Mathf.Max(0.01f, c.badgePop));
            float pop = p < 0.6f ? Mathf.Lerp(0f, c.badgePopScale, p / 0.6f) : Mathf.Lerp(c.badgePopScale, 1f, (p - 0.6f) / 0.4f);
            if (badgeRoot != null) badgeRoot.localScale = Vector3.one * pop;
            if (rays != null) rays.Rotate(0f, 0f, -c.raysSpeed * Time.unscaledDeltaTime);
            if (raysImage != null) { var col = raysImage.color; col.a = c.raysAlpha * ra; raysImage.color = col; }
            if (badge != null) badge.rectTransform.anchoredPosition = badgeHome + Vector2.up * Mathf.Sin(now * c.floatSpeed * Mathf.PI * 2f) * c.floatHeight;

            float rk = Ease((t - RpStart) / Mathf.Max(0.01f, c.rpDuration));
            float rp = Mathf.Lerp(rpBefore, rpAfter, rk);
            var rc = RankConfig.Current;
            int tier = rc.IndexFor(Mathf.RoundToInt(rp));
            if (tier != shownTier)
            {
                bool first = shownTier < 0;
                bool upward = tier > shownTier;
                shownTier = tier;
                var tierData = rc.TierFor(Mathf.RoundToInt(rp));
                rc.ApplyBadge(badge, tierData);
                if (glow != null) glow.color = new Color(tierData.color.r, tierData.color.g, tierData.color.b, 0.55f);
                if (rankName != null) { rankName.text = tierData.name; rankName.color = Color.Lerp(tierData.color, Color.white, 0.4f); }
                if (!first)
                {
                    flashAt = now; bannerAt = now;
                    if (bannerText != null) { bannerText.text = upward ? c.rankUp : c.rankDown; bannerText.color = upward ? c.gold : c.down; }
                    if (!upward) shakeAt = now;
                    if (!skipped) Play(upward ? Lib?.waveCleared : Lib?.denied, 0.8f);
                }
            }
            if (rpFill != null) rpFill.fillAmount = Progress(rp);
            int delta = Mathf.RoundToInt((rpAfter - rpBefore) * rk);
            if (rpText != null) { rpText.text = string.Format(c.rpFormat, delta); rpText.color = rpAfter >= rpBefore ? c.up : c.down; }
            if (nextText != null)
                nextText.text = tier + 1 < rc.tiers.Length ? string.Format(rc.nextRankText, rc.tiers[tier + 1].name, rc.tiers[tier + 1].minScore) : rc.topRankText;

            float fa = 1f - Mathf.Clamp01((now - flashAt) / Mathf.Max(0.01f, c.flashTime));
            if (flash != null) { flash.color = new Color(1f, 1f, 1f, fa * 0.9f); flash.rectTransform.localScale = Vector3.one * (1f + (1f - fa) * 0.8f); }
            bool showBanner = now - bannerAt < c.bannerTime;
            if (banner != null)
            {
                if (banner.gameObject.activeSelf != showBanner) banner.gameObject.SetActive(showBanner);
                if (showBanner) banner.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, Ease((now - bannerAt) / 0.25f));
            }
            float sh = 1f - Mathf.Clamp01((now - shakeAt) / Mathf.Max(0.01f, c.shakeTime));
            if (badgeRoot != null) badgeRoot.anchoredPosition = badgeRootHome + (sh > 0f ? Random.insideUnitCircle * c.shake * sh : Vector2.zero);

            // 5. buttons
            float bs = Ease((t - ButtonsStart) / Mathf.Max(0.01f, c.buttonsSlide));
            if (buttonsGroup != null) { buttonsGroup.alpha = bs; buttonsGroup.interactable = bs > 0.5f; buttonsGroup.blocksRaycasts = bs > 0.5f; }
            if (buttons != null) buttons.anchoredPosition = buttonsHome + Vector2.down * (1f - bs) * buttons.rect.height;
            if (skipText != null) skipText.gameObject.SetActive(t < ButtonsStart);
            if (skipCatcher != null) skipCatcher.gameObject.SetActive(t < End);
            bool offerRevive = !revived && ReviveHook.Offered;
            if (reviveButton != null)
            {
                if (reviveButton.gameObject.activeSelf == revived) reviveButton.gameObject.SetActive(!revived);
                reviveButton.interactable = offerRevive;
                if (reviveGroup != null) reviveGroup.alpha = offerRevive ? 1f : c.reviveUnavailableAlpha;
                reviveButton.transform.localScale = Vector3.one * (offerRevive && bs >= 1f
                    ? Mathf.Lerp(1f, c.revivePulse, 0.5f + 0.5f * Mathf.Sin(now * c.revivePulseSpeed * Mathf.PI * 2f)) : 1f);
            }
        }

        /// How far through the current tier `rp` is (1 at the top rank).
        static float Progress(float rp)
        {
            var rc = RankConfig.Current;
            if (rc.tiers.Length == 0) return 0f;
            int i = rc.IndexFor(Mathf.FloorToInt(rp));
            if (i + 1 >= rc.tiers.Length) return 1f;
            float a = rc.tiers[i].minScore, b = rc.tiers[i + 1].minScore;
            return Mathf.Clamp01((rp - a) / Mathf.Max(1f, b - a));
        }

        void Revive()
        {
            if (revived || !ReviveHook.Offered) return;
            ReviveHook.Show(ok =>
            {
                if (!ok) return;
                revived = true;
                if (reviveButton != null) reviveButton.gameObject.SetActive(false);
                ReviveHook.OnRevived?.Invoke();
            });
        }

        static SoundLibrary Lib => SoundManager.Library;
        static void Play(AudioClip clip, float volume) { if (clip != null) SoundManager.PlayUI(clip, volume); }
    }
}
