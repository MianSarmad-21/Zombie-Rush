using System;
using System.Collections;
using Unity.Services.LevelPlay;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// Ads through Unity LevelPlay: one rewarded ad unit (the revive) and one banner (the main menu's ad space).
    /// Keys and ad units are in MonetizationConfig. Without keys, editor and development builds pretend: a rewarded
    /// ad "plays" for a moment and pays, the banner space shows its placeholder; release builds then show no ads.
    /// Remove Ads (StoreService.NoAds) turns banners off; rewarded ads stay, since the player asks for them.
    public static class AdsService
    {
        public static bool Initialized { get; private set; }
        static bool Pretend => string.IsNullOrEmpty(MonetizationConfig.Current.AppKey) && (Application.isEditor || Debug.isDebugBuild);

        static LevelPlayRewardedAd rewarded;
        static LevelPlayBannerAd banner;
        static Action<bool> rewardDone;
        static bool rewardEarned, bannerShown, starting;
        static Rect bannerRect;
        static Runner runner;

        /// A rewarded ad is loaded and can be shown now.
        public static bool RewardedReady
        {
            get
            {
                if (Pretend) return true;
                return Initialized && rewarded != null && rewarded.IsAdReady()
                       && !LevelPlayRewardedAd.IsPlacementCapped(MonetizationConfig.Current.revivePlacement);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Initialized = false; rewarded = null; banner = null; rewardDone = null;
            rewardEarned = bannerShown = starting = false; runner = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // with keys the banner fills the menu's ad space; without, the space keeps its editor placeholder
            if (!string.IsNullOrEmpty(MonetizationConfig.Current.AppKey)) ZombieRush.UI.AdSlotUI.Provider = new BannerProvider();
            StoreService.Purchased += id => { if (StoreService.NoAds) HideBanner(); };
            Init();
        }

        static void Init()
        {
            var cfg = MonetizationConfig.Current;
            if (Initialized || starting || string.IsNullOrEmpty(cfg.AppKey)) return;
            starting = true;
            if (cfg.launchTestSuite && Debug.isDebugBuild) LevelPlay.SetMetaData("is_test_suite", "enable");
            LevelPlay.OnInitSuccess += OnInitSuccess;
            LevelPlay.OnInitFailed += OnInitFailed;
            LevelPlay.Init(cfg.AppKey);
        }

        static void OnInitSuccess(LevelPlayConfiguration config)
        {
            Initialized = true; starting = false;
            var cfg = MonetizationConfig.Current;
            if (cfg.launchTestSuite && Debug.isDebugBuild) LevelPlay.LaunchTestSuite();
            if (!string.IsNullOrEmpty(cfg.RewardedAdUnit))
            {
                rewarded = new LevelPlayRewardedAd(cfg.RewardedAdUnit);
                rewarded.OnAdRewarded += (info, reward) => rewardEarned = true;
                rewarded.OnAdClosed += info => Runner.Get().StartCoroutine(FinishReward());
                rewarded.OnAdDisplayFailed += (info, error) => { rewardEarned = false; Runner.Get().StartCoroutine(FinishReward()); };
                rewarded.OnAdLoadFailed += error => Runner.Get().StartCoroutine(RetryLoad());
                rewarded.LoadAd();
            }
            if (bannerShown) ShowBanner(bannerRect);
        }

        static void OnInitFailed(LevelPlayInitError error)
        {
            starting = false;
            Debug.LogWarning($"[Zombie Rush] Ads did not start: {error}");
        }

        static IEnumerator RetryLoad()
        {
            yield return new WaitForSecondsRealtime(20f);
            rewarded?.LoadAd();
        }

        /// Shows a rewarded ad; `done` gets true when the player watched it to the end (reward earned).
        public static void ShowRewarded(string placement, Action<bool> done)
        {
            if (Pretend) { Runner.Get().StartCoroutine(PretendAd(done)); return; }
            if (!RewardedReady) { done?.Invoke(false); return; }
            rewardDone = done; rewardEarned = false;
            rewarded.ShowAd(placement);
        }

        // OnAdRewarded may arrive after OnAdClosed: wait a moment before deciding
        static IEnumerator FinishReward()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            var d = rewardDone; rewardDone = null;
            bool ok = rewardEarned; rewardEarned = false;
            d?.Invoke(ok);
            rewarded?.LoadAd();
        }

        static IEnumerator PretendAd(Action<bool> done)
        {
            Debug.Log("[Zombie Rush] Test rewarded ad (no LevelPlay key set).");
            yield return new WaitForSecondsRealtime(MonetizationConfig.Current.testAdSeconds);
            done?.Invoke(true);
        }

        /// The menu banner, over a rectangle in screen pixels (top-left of the banner at the rectangle's top-left).
        static void ShowBanner(Rect screenRect)
        {
            bannerShown = true; bannerRect = screenRect;
            var cfg = MonetizationConfig.Current;
            if (!cfg.menuBanner || StoreService.NoAds || !Initialized || string.IsNullOrEmpty(cfg.BannerAdUnit)) return;
            float dp = Screen.dpi > 0 ? Screen.dpi / 160f : 1f;
            var pos = new Vector2(screenRect.xMin / dp, (Screen.height - screenRect.yMax) / dp);
            if (banner == null)
            {
                var b = new LevelPlayBannerAd.Config.Builder();
                b.SetSize(LevelPlayAdSize.BANNER);
                b.SetPosition(new LevelPlayBannerPosition(pos));
                b.SetDisplayOnLoad(true);
                b.SetRespectSafeArea(true);
                banner = new LevelPlayBannerAd(cfg.BannerAdUnit, b.Build());
                banner.LoadAd();
            }
            else banner.ShowAd();
        }

        static void HideBanner()
        {
            bannerShown = false;
            banner?.HideAd();
        }

        class BannerProvider : ZombieRush.UI.IAdBannerProvider
        {
            public void ShowBanner(Rect screenRect) => AdsService.ShowBanner(screenRect);
            public void HideBanner() => AdsService.HideBanner();
        }

        /// Runs the ad coroutines (ads keep going across scene loads).
        class Runner : MonoBehaviour
        {
            public static Runner Get()
            {
                if (runner == null)
                {
                    var go = new GameObject("AdsService");
                    DontDestroyOnLoad(go);
                    runner = go.AddComponent<Runner>();
                }
                return runner;
            }
        }
    }
}
