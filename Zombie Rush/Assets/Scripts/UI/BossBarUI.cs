using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.Zombie;

namespace ZombieRush.UI
{
    /// The boss bar at the top of the HUD (hand-built on HUDCanvas: BossBar with Name and Bar/Fill): shows while a
    /// wave boss is alive, with its name and health. Sits on an always-on object and shows or hides `content`.
    public class BossBarUI : MonoBehaviour
    {
        public GameObject content;
        public Text nameText;
        [Tooltip("The bar's fill: its right edge (anchorMax.x) follows the boss's health.")]
        public RectTransform fill;
        [Tooltip("How fast the bar catches up with the health, per second.")]
        public float followSpeed = 3f;

        ZombieHealth boss;
        float shown;

        void Awake() { if (content != null) content.SetActive(false); }

        void LateUpdate()
        {
            if (boss == null || boss.IsDead || !boss.isActiveAndEnabled || !boss.IsBoss) boss = FindBoss();
            bool show = boss != null;
            if (content != null && content.activeSelf != show)
            {
                content.SetActive(show);
                if (show) { shown = 1f; if (nameText != null) nameText.text = BossWaveConfig.Current.bossName; }
            }
            if (!show || fill == null) return;
            float target = boss.MaxHealth > 0f ? Mathf.Clamp01(boss.CurrentHealth / boss.MaxHealth) : 0f;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * followSpeed);
            fill.anchorMax = new Vector2(shown, fill.anchorMax.y);
        }

        static ZombieHealth FindBoss()
        {
            foreach (var z in ZombieHealth.Active)
                if (z != null && z.IsBoss && !z.IsDead && z.isActiveAndEnabled) return z;
            return null;
        }
    }
}
