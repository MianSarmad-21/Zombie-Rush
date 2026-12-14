using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The lobby LEADERBOARD window (hand-built on LobbyCanvas/Menu/Leaderboard): the top players by best run score
    /// from the online leaderboard (OnlineLeaderboard), each with their rank tier, and this player's own place pinned
    /// under the list. Rows are clones of one hand-built row template kept hidden inside the list.
    public class LeaderboardMenuUI : MonoBehaviour
    {
        public GameObject root;
        [Tooltip("The list's content: rows are added here.")]
        public Transform list;
        [Tooltip("One row, inside the list, kept hidden.")]
        public LeaderboardRowUI rowTemplate;
        [Tooltip("This player's own row, pinned under the list.")]
        public LeaderboardRowUI mine;
        [Tooltip("Podium cards for places 1, 2, 3 (the list then starts at 4). Empty = every place in the list.")]
        public LeaderboardRowUI[] podium = new LeaderboardRowUI[0];
        [Tooltip("Loading / error line over the list.")]
        public Text status;
        public Button backButton;

        [Header("Text")]
        public string loadingText = "LOADING THE TOP SURVIVORS...";
        public string offlineText = "LEADERBOARD OFFLINE  ·  CHECK THE CONNECTION";
        [Tooltip("Shown when the board doesn't exist in the Unity Dashboard yet (RankConfig.leaderboardId).")]
        public string notSetUpText = "LEADERBOARD COMING SOON";
        public string emptyText = "NO SCORES YET  ·  PLAY A MATCH TO BE THE FIRST";
        public string placeFormat = "#{0}";
        public string unrankedPlace = "-";
        public string youSuffix = "  (YOU)";
        [Tooltip("Seconds a loaded list is reused before asking the server again.")]
        public float cacheSeconds = 30f;
        public Color meColor = new Color(0.94f, 0.78f, 0.37f, 1f);

        Action onClosed;
        readonly List<GameObject> built = new List<GameObject>();
        float loadedAt = float.NegativeInfinity;
        bool loading;
        Color rowColor = Color.white;

        public bool IsOpen => root != null && root.activeSelf;

        void Awake()
        {
            if (rowTemplate != null)
            {
                rowTemplate.gameObject.SetActive(false);
                if (rowTemplate.background != null) rowColor = rowTemplate.background.color;
            }
            if (backButton != null) backButton.onClick.AddListener(Close);
        }

        public void Open(Action closed = null)
        {
            onClosed = closed;
            if (root != null) root.SetActive(true);
            MenuSounds.Open();
            if (Time.unscaledTime - loadedAt > cacheSeconds) Load();
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            var cb = onClosed; onClosed = null;
            cb?.Invoke();
        }

        async void Load()
        {
            if (loading) return;
            loading = true;
            Status(loadingText);
            var res = await OnlineLeaderboard.FetchAsync(RankConfig.Current.topCount);
            loading = false;
            if (this == null) return;
            if (res.error != null)
            {
                bool missing = res.error.IndexOf("could not be found", StringComparison.OrdinalIgnoreCase) >= 0;
                Status(missing ? notSetUpText : offlineText);
                foreach (var p in podium) if (p != null) p.gameObject.SetActive(false);   // no board: no empty podium
                FillMine(null);
                return;
            }
            loadedAt = Time.unscaledTime;
            Build(res);
        }

        void Status(string text)
        {
            if (status == null) return;
            status.text = text;
            status.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        void Build(OnlineLeaderboard.Result res)
        {
            foreach (var go in built) if (go != null) Destroy(go);
            built.Clear();
            Status(res.top.Count == 0 ? emptyText : "");
            for (int i = 0; i < podium.Length; i++)                      // places 1-3 stand on the podium
            {
                if (podium[i] == null) continue;
                bool has = i < res.top.Count;
                podium[i].gameObject.SetActive(has);
                if (has) Fill(podium[i], res.top[i].rank, res.top[i].name, res.top[i].score, res.top[i].me);
            }
            int skip = podium.Length;
            foreach (var e in res.top)
            {
                if (skip-- > 0) continue;
                var row = Instantiate(rowTemplate, list);
                row.gameObject.SetActive(true);
                Fill(row, e.rank, e.name, e.score, e.me);
                built.Add(row.gameObject);
            }
            FillMine(res.mine);
        }

        void FillMine(OnlineLeaderboard.Entry? e)
        {
            if (mine == null) return;
            if (e.HasValue) Fill(mine, e.Value.rank, e.Value.name, e.Value.score, true);
            else Fill(mine, 0, PlayerProfile.Name, PlayerProfile.HighScore, true);
        }

        void Fill(LeaderboardRowUI row, int place, string name, int score, bool me)
        {
            var cfg = RankConfig.Current;
            var tier = cfg.TierFor(score);
            if (row.place != null) row.place.text = place > 0 ? string.Format(placeFormat, place) : unrankedPlace;
            if (row.playerName != null) { row.playerName.text = (string.IsNullOrEmpty(name) ? "SURVIVOR" : name.ToUpperInvariant()) + (me ? youSuffix : ""); row.playerName.color = me ? meColor : Color.white; }
            cfg.ApplyBadge(row.rankBadge, tier);
            if (row.rankBadge != null) row.rankBadge.enabled = row.rankBadge.sprite != null;
            if (row.rankName != null) { row.rankName.text = tier.name; row.rankName.color = Color.Lerp(tier.color, Color.white, 0.35f); }
            if (row.score != null) row.score.text = score.ToString("N0");
            if (row.background != null && System.Array.IndexOf(podium, row) < 0) row.background.color = me ? Color.Lerp(rowColor, meColor, 0.35f) : rowColor;
        }
    }
}
