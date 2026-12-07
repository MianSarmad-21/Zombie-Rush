using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace ZombieRush.Core
{
    /// Unity Gaming Services sign-in shared by squads (Relay) and the online leaderboard: one anonymous player per
    /// device, kept between runs, so the leaderboard knows the player. Start the game with -freshid for a new player
    /// every run (two copies of the game on one PC playing a squad together).
    public static class PlayerServices
    {
        const string StableProfile = "zrplayer";
        static Task signing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => signing = null;

        public static bool FreshIdPerRun => Array.IndexOf(Environment.GetCommandLineArgs(), "-freshid") >= 0;

        public static bool SignedIn => UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn;

        /// Initialises the services and signs in once; later calls wait on the same sign-in (a failed one is retried).
        public static Task EnsureSignedIn()
        {
            if (signing == null || signing.IsFaulted || signing.IsCanceled) signing = SignIn();
            return signing;
        }

        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                string profile = FreshIdPerRun ? "zr" + Guid.NewGuid().ToString("N").Substring(0, 12) : StableProfile;
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(profile));
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// The name shown for this player online: the profile name, letters, digits and _ only (the service adds a #tag).
        public static async Task SyncPlayerName()
        {
            if (!SignedIn) return;
            string want = Clean(PlayerProfile.Name);
            if (string.IsNullOrEmpty(want)) return;
            string have = StripTag(AuthenticationService.Instance.PlayerName);
            if (have == want) return;
            try { await AuthenticationService.Instance.UpdatePlayerNameAsync(want); }
            catch (Exception e) { Debug.LogWarning("[Zombie Rush] Could not set the online player name: " + e.Message); }
        }

        /// "SARMAD#1234" -> "SARMAD".
        public static string StripTag(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            int i = name.LastIndexOf('#');
            return i > 0 ? name.Substring(0, i) : name;
        }

        static string Clean(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (c == ' ' || c == '_' || c == '-') sb.Append('_');
            return sb.Length > 50 ? sb.ToString(0, 50) : sb.ToString();
        }
    }
}
