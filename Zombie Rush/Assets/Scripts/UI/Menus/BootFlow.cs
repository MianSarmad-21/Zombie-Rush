using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The Boot scene: the studio logo fades in and out, then the loading screen loads the level.
    public class BootFlow : MonoBehaviour
    {
        public CanvasGroup logo;
        public LoadingScreenUI loading;

        IEnumerator Start()
        {
            var cfg = BootConfig.Current;

            // logo
            if (logo != null)
            {
                logo.alpha = 0f;
                yield return Fade(logo, 1f, cfg.logoFadeIn);
                yield return new WaitForSecondsRealtime(cfg.logoHold);
                yield return Fade(logo, 0f, cfg.logoFadeOut);
            }

            // loading: the bar follows the real scene load and shows for at least minBootLoading
            var op = SceneManager.LoadSceneAsync(cfg.levelScene);
            if (op == null) yield break;
            op.allowSceneActivation = false;
            if (loading != null)
            {
                loading.Show();
                yield return loading.Run(cfg.minBootLoading, () => op.progress >= 0.9f ? 1f : op.progress / 0.9f);
            }
            else while (op.progress < 0.9f) yield return null;
            op.allowSceneActivation = true;
        }

        static IEnumerator Fade(CanvasGroup g, float to, float seconds)
        {
            float from = g.alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            g.alpha = to;
        }
    }
}
