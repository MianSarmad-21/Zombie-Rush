using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// The online high-score leaderboard (Unity Leaderboards, the board named RankConfig.leaderboardId in the Unity
    /// Dashboard, sorted high to low, keeping each player's best). A new best run is sent at game over; the lobby's
    /// LEADERBOARD window reads the top entries and this player's own place.
    public static class OnlineLeaderboard
    {
        public struct Entry
        {
            public int rank;        // 1 = top
            public string name;
            public int score;
            public bool me;
        }

        public class Result
        {
            public readonly List<Entry> top = new List<Entry>();
            public Entry? mine;
            public string error;    // null when it worked
        }

        static string BoardId => RankConfig.Current.leaderboardId;

        /// Sends `score` if it is above zero (the board keeps the best, so sending a lower one changes nothing).
        public static async Task SubmitAsync(int score)
        {
            if (score <= 0) return;
            try
            {
                await PlayerServices.EnsureSignedIn();
                await PlayerServices.SyncPlayerName();
                await LeaderboardsService.Instance.AddPlayerScoreAsync(BoardId, score);
            }
            catch (Exception e) { Debug.LogWarning("[Zombie Rush] Leaderboard: score not sent: " + e.Message); }
        }

        /// The top `count` players and this player's own entry.
        public static async Task<Result> FetchAsync(int count)
        {
            var r = new Result();
            try
            {
                await PlayerServices.EnsureSignedIn();
                await PlayerServices.SyncPlayerName();
                // this device's best goes up first, so a best from before the board existed shows too
                int best = PlayerProfile.HighScore;
                if (best > 0) await LeaderboardsService.Instance.AddPlayerScoreAsync(BoardId, best);
                string myId = AuthenticationService.Instance.PlayerId;
                var page = await LeaderboardsService.Instance.GetScoresAsync(BoardId, new GetScoresOptions { Limit = count });
                foreach (var e in page.Results) r.top.Add(Make(e, myId));
                try { r.mine = Make(await LeaderboardsService.Instance.GetPlayerScoreAsync(BoardId), myId); }
                catch (Exception) { r.mine = null; }   // no score on the board yet
            }
            catch (Exception e)
            {
                r.error = e.Message;
                Debug.LogWarning("[Zombie Rush] Leaderboard: " + e.Message);
            }
            return r;
        }

        static Entry Make(LeaderboardEntry e, string myId) => new Entry
        {
            rank = e.Rank + 1,
            name = PlayerServices.StripTag(e.PlayerName),
            score = (int)Math.Round(e.Score),
            me = e.PlayerId == myId,
        };
    }
}
