using System;

namespace ZombieRush.UI
{
    /// The results screen's REVIVE button talks to the revive offer through this hook, so the screen and the ads code
    /// don't depend on each other. The monetization side sets all three:
    ///   Ready     - can a revive be offered right now (a rewarded ad is loaded)?
    ///   Show      - show the offer (the rewarded ad); call back true when the player earned the revive
    ///   OnRevived - bring the player back (revive + GameManager back to Playing)
    /// The button shows only while Ready() is true and is used once per match (ResultsScreenUI).
    public static class ReviveHook
    {
        public static Func<bool> Ready;
        public static Action<Action<bool>> Show;
        public static Action OnRevived;

        public static bool Offered => Ready != null && Show != null && OnRevived != null && Ready();
    }
}
