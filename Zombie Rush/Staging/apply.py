"""Applies the staged leaderboard / rank / lobby scripts to the project (run once Play has stopped).
Copies Staging/Assets/** into Assets/ and patches the existing files that wire them in."""
import os
import shutil

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STAGE = os.path.join(ROOT, "Staging", "Assets")
ASSETS = os.path.join(ROOT, "Assets")


def edit(rel, old, new):
    p = os.path.join(ASSETS, rel)
    s = open(p, encoding="utf-8").read()
    if new in s:
        return   # already applied
    assert s.count(old) == 1, (rel, old[:60], s.count(old))
    open(p, "w", encoding="utf-8", newline="").write(s.replace(old, new))


for d, _, files in os.walk(STAGE):
    for f in files:
        src = os.path.join(d, f)
        dst = os.path.join(ASSETS, os.path.relpath(src, STAGE))
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.copy2(src, dst)
        print("copied", os.path.relpath(dst, ROOT))

# squads sign in through the shared player services (one player per device; -freshid for a new one per run)
edit("Scripts/Net/NetSession.cs", '''            // a fresh anonymous player per run, so two copies of the game on one PC are two players
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile("zr" + Guid.NewGuid().ToString("N").Substring(0, 12)));
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();''',
     '''            // one anonymous player per device, shared with the online leaderboard (start with -freshid for a new
            // player every run: two copies of the game on one PC playing a squad)
            await ZombieRush.Core.PlayerServices.EnsureSignedIn();''')

# a new best run goes to the online leaderboard
edit("Scripts/Core/ScoreKeeper.cs", '''        static void Submit() { PlayerProfile.SubmitScore(Score); PlayerProfile.Save(); }''',
     '''        static void Submit()
        {
            bool best = Score > PlayerProfile.HighScore;
            PlayerProfile.SubmitScore(Score);
            PlayerProfile.Save();
            if (best) _ = OnlineLeaderboard.SubmitAsync(Score);   // the online leaderboard keeps each player's best
        }''')

# lobby: LEADERBOARD tile and window
edit("Scripts/Net/LobbyView.cs", '''        public Button upgradesButton;''', '''        public Button upgradesButton;
        [Tooltip("LEADERBOARD side tile.")]
        public Button leaderboardButton;''')
edit("Scripts/Net/LobbyView.cs", '''        public UpgradesMenuUI upgrades;''', '''        public UpgradesMenuUI upgrades;

        [Header("Leaderboard")]
        public LeaderboardMenuUI leaderboard;''')
edit("Scripts/Net/NetLobbyUI.cs", '''            On(view.upgradesButton, OpenUpgrades);''', '''            On(view.upgradesButton, OpenUpgrades);
            On(view.leaderboardButton, OpenLeaderboard);''')
edit("Scripts/Net/NetLobbyUI.cs", '''        void OpenUpgrades()''', '''        void OpenLeaderboard()
        {
            if (view.leaderboard == null) return;
            Show(null);
            view.leaderboard.Open(() => Show(view.mainPanel));
        }

        void OpenUpgrades()''')
print("patched")
