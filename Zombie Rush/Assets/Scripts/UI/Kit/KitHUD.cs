using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI.Kit
{
    /// The Survivor's Kit HUD: reads the game events and drives the gear on screen.
    ///   vitals dog tag : heartbeat monitor, health number, armour strip;
    ///   pocket chips   : scrap (coins) and kills;
    ///   wave plate     : stencil wave number, slapped on each new wave;
    ///   tape strip     : tally marks + how many zombies are left / INCOMING / CLEARED;
    ///   radar          : the safe zone's size;
    ///   weapon plate   : gun icon and name, magazine as cartridges, rounds left, reserve, reload bar.
    public class KitHUD : MonoBehaviour
    {
        [Header("Vitals")]
        public HeartbeatGraphic heartbeat;
        public Text healthText;
        public Text healthMaxText;
        public Image healthBar;
        public Image armorBar;
        public GameObject armorRoot;
        [Tooltip("Armour points as a number (AP 40).")]
        public Text armorText;
        [Tooltip("Keep the armour bar on screen at 0 armour (shows AP 0) instead of hiding it.")]
        public bool alwaysShowArmor = true;

        [Header("Pockets")]
        public Text scrapText;
        public RectTransform scrapPunch;
        public Text killsText;
        public RectTransform killsPunch;
        [Tooltip("This run's score.")]
        public Text scoreText;
        public RectTransform scorePunch;

        [Header("Text formats")]
        [Tooltip("{0} = score.")]
        public string scoreFormat = "SCORE: {0:N0}";
        [Tooltip("{0} = kills this run.")]
        public string killsFormat = "ZOMBIES KILLED: {0:N0}";
        [Tooltip("{0} = wave number.")]
        public string waveFormat = "WAVE {0:00}";
        [Tooltip("{0} = zombies left in the wave.")]
        public string leftFormat = "{0} ZOMBIES REMAINING";
        [Tooltip("Wave plate title before the first wave starts.")]
        public string preWaveText = "GET READY";
        [Tooltip("Shown while the next wave is on its way.")]
        public string incomingText = "INCOMING";
        [Tooltip("Shown when a wave is cleared.")]
        public string clearedText = "WAVE CLEARED";
        [Tooltip("{0} = rounds in reserve.")]
        public string reserveFormat = "/ {0}";

        [Header("Wave")]
        public Text waveText;
        public SlapIn waveSlap;
        public Text leftText;
        public TallyGraphic tally;
        public SlapIn tapeSlap;

        [Header("Zone")]
        public RadarGraphic radar;
        public Text zoneText;

        [Header("Weapon")]
        public Image weaponIcon;
        public Text weaponName;
        public Text magazineText;
        public Text reserveText;
        public MagazineView magazine;
        public GameObject reloadRoot;
        public Image reloadBar;

        int kills, lastScrap = -1;
        float health01 = 1f;
        float scrapPunchT, killsPunchT, scorePunchT;
        bool reloading; float reloadStart, reloadDuration;

        void Awake()
        {
            GameEvents.OnPlayerHealthChanged += OnHealth;
            GameEvents.OnPlayerArmorChanged += OnArmor;
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnAmmoChanged += OnAmmo;
            GameEvents.OnCoinsChanged += OnScrap;
            GameEvents.OnZombieKilled += OnKill;
            GameEvents.OnZoneChanged += OnZone;
            GameEvents.OnWaveAnnounced += OnWaveAnnounced;
            GameEvents.OnZombiesRemainingChanged += OnRemaining;
            GameEvents.OnWaveCompleted += OnWaveCompleted;
            GameEvents.OnScoreChanged += OnScore;
            if (waveText != null) waveText.text = preWaveText;
            if (leftText != null) leftText.text = "GEAR UP";
            if (tally != null) tally.SetCount(0);
            if (killsText != null) killsText.text = string.Format(killsFormat, 0);
            if (scoreText != null) scoreText.text = string.Format(scoreFormat, 0);
            if (reloadRoot != null) reloadRoot.SetActive(false);
            if (armorRoot != null) armorRoot.SetActive(alwaysShowArmor);
            if (armorText != null) armorText.text = "0";
            SetBar(armorBar, 0f);
            SetBar(healthBar, 1f);
            if (heartbeat != null) heartbeat.SetHealth(1f, false);
        }

        void OnDestroy()
        {
            GameEvents.OnPlayerHealthChanged -= OnHealth;
            GameEvents.OnPlayerArmorChanged -= OnArmor;
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnAmmoChanged -= OnAmmo;
            GameEvents.OnCoinsChanged -= OnScrap;
            GameEvents.OnZombieKilled -= OnKill;
            GameEvents.OnZoneChanged -= OnZone;
            GameEvents.OnWaveAnnounced -= OnWaveAnnounced;
            GameEvents.OnZombiesRemainingChanged -= OnRemaining;
            GameEvents.OnWaveCompleted -= OnWaveCompleted;
            GameEvents.OnScoreChanged -= OnScore;
        }

        static void SetBar(Image bar, float v)
        {
            if (bar == null) return;
            bar.fillAmount = Mathf.Clamp01(v);
        }

        void OnHealth(float current, float max)
        {
            health01 = max > 0f ? current / max : 0f;
            var s = KitStyle.Current;
            if (healthText != null)
            {
                healthText.text = Mathf.CeilToInt(Mathf.Max(0f, current)).ToString();
                healthText.color = health01 <= s.lowHealth ? s.blood : s.bone;
            }
            if (healthMaxText != null) healthMaxText.text = "/" + Mathf.RoundToInt(max);
            SetBar(healthBar, health01);
            if (healthBar != null) healthBar.color = health01 <= s.lowHealth ? s.hpLow : s.hp;
            if (heartbeat != null) heartbeat.SetHealth(health01, current <= 0f);
        }

        void OnDied() { if (heartbeat != null) heartbeat.SetHealth(0f, true); }

        void OnArmor(float current, float max)
        {
            if (armorRoot != null) armorRoot.SetActive(alwaysShowArmor || current > 0f);
            SetBar(armorBar, max > 0f ? current / max : 0f);
            if (armorText != null) armorText.text = Mathf.CeilToInt(Mathf.Max(0f, current)).ToString();
        }

        void OnScrap(int total)
        {
            if (scrapText != null) scrapText.text = total.ToString();
            if (lastScrap >= 0 && total > lastScrap) scrapPunchT = 1f;
            lastScrap = total;
        }

        void OnKill(ZombieKilledInfo info)
        {
            kills++;
            if (killsText != null) killsText.text = string.Format(killsFormat, kills);
            killsPunchT = 1f;
        }

        void OnScore(int score, int runKills)
        {
            if (scoreText != null) scoreText.text = string.Format(scoreFormat, score);
            if (score > 0) scorePunchT = 1f;
        }

        void OnZone(float radius, float max, int nextExpandWave)
        {
            if (radar != null) radar.SetZone(max > 0f ? radius / max : 1f);
            if (zoneText != null) zoneText.text = nextExpandWave > 0 ? $"{radius:0}M  ·  GROWS W{nextExpandWave}" : $"{radius:0}M MAX";
        }

        void OnWaveAnnounced(int wave)
        {
            if (waveText != null) waveText.text = string.Format(waveFormat, wave);
            if (waveSlap != null) waveSlap.Play();
            if (leftText != null) leftText.text = incomingText;
            if (tally != null) tally.SetCount(0);
            if (tapeSlap != null) tapeSlap.Play();
        }

        void OnRemaining(int n)
        {
            if (leftText != null) leftText.text = string.Format(leftFormat, n);
            if (tally != null) tally.SetCount(n);
        }

        void OnWaveCompleted(int wave, float breather)
        {
            if (leftText != null) leftText.text = clearedText;
            if (tally != null) tally.SetCount(0);
            if (tapeSlap != null) tapeSlap.Play();
        }

        void OnAmmo(AmmoInfo info)
        {
            var s = KitStyle.Current;
            if (weaponName != null) weaponName.text = info.WeaponName.ToUpperInvariant();
            if (weaponIcon != null)
            {
                weaponIcon.enabled = info.Icon != null;
                if (info.Icon != null) weaponIcon.sprite = info.Icon;
            }
            if (magazineText != null)
            {
                magazineText.text = info.Unlimited ? "∞" : info.Magazine.ToString();
                bool low = !info.Unlimited && info.Magazine <= Mathf.CeilToInt(info.MagazineSize * 0.25f);
                magazineText.color = info.Magazine == 0 ? s.blood : low ? s.amber : s.bone;
            }
            if (reserveText != null)
            {
                reserveText.text = info.Unlimited ? "" : string.Format(reserveFormat, info.Reserve);
                reserveText.color = info.Reserve == 0 ? s.blood : s.muted;
            }
            if (magazine != null) magazine.Set(info.Unlimited ? 0 : info.Magazine, info.Unlimited ? 0 : info.MagazineSize);
            if (info.IsReloading != reloading)
            {
                reloading = info.IsReloading;
                reloadStart = Time.time; reloadDuration = info.ReloadDuration;
                if (reloadRoot != null) reloadRoot.SetActive(reloading);
                if (magazine != null) magazine.gameObject.SetActive(!reloading);
            }
        }

        void Update()
        {
            if (reloading) SetBar(reloadBar, reloadDuration > 0f ? (Time.time - reloadStart) / reloadDuration : 1f);
            Punch(scrapPunch, ref scrapPunchT);
            Punch(killsPunch, ref killsPunchT);
            Punch(scorePunch, ref scorePunchT);
        }

        static void Punch(RectTransform rt, ref float t)
        {
            if (rt == null || t <= 0f) return;
            t = Mathf.MoveTowards(t, 0f, Time.unscaledDeltaTime * 4f);
            rt.localScale = Vector3.one * (1f + KitStyle.Current.punch * t * t);
        }
    }
}
