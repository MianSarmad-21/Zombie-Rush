using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// A loading screen built by hand on its own canvas: background art, a SURVIVAL TIP box (a random tip
    /// from BootConfig each time it shows), LOADING... and a bar with a percentage.
    public class LoadingScreenUI : MonoBehaviour
    {
        public CanvasGroup group;
        public Image barFill;
        public Text percentText;
        public Text tipText;

        float shown;

        public bool IsShowing => group != null && group.alpha > 0.001f;

        void Awake()
        {
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
        }

        public void Show()
        {
            StopAllCoroutines();
            if (tipText != null) tipText.text = BootConfig.Current.RandomTip();
            SetProgress(0f);
            shown = 0f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = true; }
        }

        public void SetProgress(float p)
        {
            p = Mathf.Clamp01(p);
            if (barFill != null) barFill.fillAmount = p;
            if (percentText != null) percentText.text = string.Format(BootConfig.Current.percentFormat, Mathf.RoundToInt(p * 100f));
        }

        public void Hide()
        {
            if (!isActiveAndEnabled || group == null) { if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; } return; }
            StopAllCoroutines();
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            float t = BootConfig.Current.fadeOut, from = group.alpha;
            group.blocksRaycasts = false;
            for (float e = 0f; e < t; e += Time.unscaledDeltaTime) { group.alpha = Mathf.Lerp(from, 0f, e / t); yield return null; }
            group.alpha = 0f;
        }

        /// Runs the bar for at least `minSeconds`, following `real` (0..1, or a negative value while still
        /// waiting, which creeps toward BootConfig.waitingCap). Returns when the bar is full.
        public IEnumerator Run(float minSeconds, System.Func<float> real)
        {
            var cfg = BootConfig.Current;
            shown = 0f;
            float bar = 0f;
            while (true)
            {
                shown += Time.unscaledDeltaTime;
                float r = real != null ? real() : 1f;
                float timeShare = minSeconds > 0f ? Mathf.Clamp01(shown / minSeconds) : 1f;
                float target = r < 0f ? Mathf.Min(cfg.waitingCap, timeShare) : Mathf.Min(r, timeShare);
                bar = Mathf.MoveTowards(bar, target, Time.unscaledDeltaTime * 1.5f);
                SetProgress(bar);
                if (r >= 1f && timeShare >= 1f && bar >= 0.999f) yield break;
                yield return null;
            }
        }
    }
}
