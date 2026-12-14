using UnityEngine;
using ZombieRush.Data;
using ZombieRush.UI;

namespace ZombieRush.Core
{
    /// The solo "watch an ad to come back" offer. Fills ReviveHook for the results screen: offered when a rewarded ad
    /// is ready, the match is solo and this match's revives (MonetizationConfig.revivesPerMatch) aren't used up.
    /// After the ad the player stands up at the base with full health and the match carries on where it was.
    public static class ReviveService
    {
        static int usedThisMatch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => usedThisMatch = 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ReviveHook.Ready = CanOffer;
            ReviveHook.Show = done => AdsService.ShowRewarded(MonetizationConfig.Current.revivePlacement, done);
            ReviveHook.OnRevived = Revive;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => usedThisMatch = 0;
        }

        static bool CanOffer()
        {
            var cfg = MonetizationConfig.Current;
            if (!cfg.reviveAd || usedThisMatch >= cfg.revivesPerMatch) return false;
            if (ZombieRush.Net.NetSession.InSquad) return false;          // squads come back at the next wave anyway
            var gm = GameManager.Instance;
            var hp = ZombieRush.Player.PlayerHealth.Instance;
            return gm != null && gm.State == GameState.GameOver && hp != null && hp.IsDead && AdsService.RewardedReady;
        }

        static void Revive()
        {
            var gm = GameManager.Instance;
            var hp = ZombieRush.Player.PlayerHealth.Instance;
            if (gm == null || hp == null) return;
            usedThisMatch++;
            MatchRewards.Reopen();                                        // coins already paid stay paid; the rest pays at the end
            ScoreKeeper.ReopenAfterRevive();                              // ranked again with the final score
            hp.Revive();
            gm.ContinueAfterRevive();
            Debug.Log("[Zombie Rush] Revived by a rewarded ad.");
        }
    }
}
