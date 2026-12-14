using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.Net
{
    /// The main menu: a profile banner top left (opens the profile window), side tiles SKINS, SETTINGS, CUSTOMIZE HUD (touch
    /// controls only) and CREDITS, a big START GAME bottom right and a small ad slot (no quit button: phones leave with the home button). START GAME asks SOLO or SQUAD;
    /// SQUAD offers QUICK MATCH (any open squad), CREATE SQUAD (get a code) and JOIN with a friend's code.
    /// Sits on the LobbyCanvas in the level, built by hand (its parts are on the LobbyView); this only wires
    /// the buttons, switches screens and shows the status. Once a match runs only the squad tag stays.
    /// The level is reloaded on every retry / quit, so a fresh lobby comes with it each time.
    /// Test switches on the command line: -zrhost, -zrjoin <ip>, -zrsolo.
    public class NetLobbyUI : MonoBehaviour
    {
        [Tooltip("The lobby screen's parts, on this canvas.")]
        public LobbyView view;

        GameObject panel, corner;
        Text status, cornerText;
        InputField codeField;
        bool busy;

        static bool argsUsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { argsUsed = false; }

        System.Collections.IEnumerator Start()
        {
            Wire();
            NetSession.Status += OnStatus;

            // a solo retry shuts the old local match down just before the reload: let it finish first,
            // or it still looks "running" here and the new solo host can't start
            var nm = Unity.Netcode.NetworkManager.Singleton;
            for (int i = 0; i < 120 && nm != null && nm.ShutdownInProgress; i++) yield return null;

            // already running (the level was restarted inside a match): straight into play
            if (NetSession.IsRunning) { EnterMatch(); yield break; }
            if (!GameManager.StartInLobby) { Solo(); yield break; }

            // a new player names their survivor and picks a portrait before the main menu
            if (!PlayerProfile.HasName && view.profileEditor != null) view.profileEditor.Open(null, true);

            if (argsUsed) yield break;   // the test switches act on the first launch only, not on every reload
            argsUsed = true;
            var args = System.Environment.GetCommandLineArgs();
            foreach (var a in args) if (a.StartsWith("-zr")) { Application.runInBackground = true; break; }   // test runs: several windows at once
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-zrhost") { if (NetSession.StartDirectHost()) EnterMatch(); yield break; }
                if (args[i] == "-zrsolo") { Solo(); yield break; }
                if (args[i] == "-zrjoin" && i + 1 < args.Length) { if (NetSession.JoinDirect(args[i + 1])) EnterMatch(); StartTestShots(args); yield break; }
                if (args[i] == "-zrrelayhost" && i + 1 < args.Length) { RelayHostTest(args[i + 1]); StartTestShots(args); yield break; }
                if (args[i] == "-zrcodefile" && i + 1 < args.Length) { RelayJoinTest(args[i + 1]); StartTestShots(args); yield break; }
            }
        }

        /// Test switches for an online (Relay) squad between two builds: -zrrelayhost <file> hosts and writes
        /// the join code to the file; -zrcodefile <file> waits for that file and joins with its code.
        async void RelayHostTest(string file)
        {
            string code = await NetSession.HostSquadAsync();
            if (code != null) { System.IO.File.WriteAllText(file, code); EnterMatch(); }
        }

        async void RelayJoinTest(string file)
        {
            for (int i = 0; i < 120 && !System.IO.File.Exists(file); i++) await System.Threading.Tasks.Task.Delay(500);
            if (!System.IO.File.Exists(file)) { OnStatus("no code file"); return; }
            if (await NetSession.JoinSquadAsync(System.IO.File.ReadAllText(file).Trim())) EnterMatch();
        }

        /// Test switch: -zrshots <folder> takes a screenshot every 2 s (20 shots) and walks forward a little,
        /// so a test can see what a joined client sees.
        void StartTestShots(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-zrshots") { StartCoroutine(TestShots(args[i + 1])); return; }
        }

        System.Collections.IEnumerator TestShots(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            for (int k = 0; k < 20; k++)
            {
                yield return new WaitForSeconds(2f);
                GameInput.SetTouchMove(k >= 4 && k < 7 ? new Vector2(0f, 1f) : (k >= 9 && k < 11 ? new Vector2(1f, 0f) : Vector2.zero));
                if (k == 12) GameInput.TouchPress(TouchAction.Fire);
                if (k == 13) GameInput.TouchRelease(TouchAction.Fire);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"client_{k:00}.png"));
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "client.log"),
                    $"{k}: running {NetSession.IsRunning} server {NetSession.IsServer} players {NetSession.PlayerCount} netplayers {NetPlayer.All.Count} " +
                    $"copies {string.Join(",", NetPlayer.All.ConvertAll(p => p.Copy != null ? p.Copy.name + "@" + p.Copy.transform.position.ToString("F1") : "-"))} " +
                    $"state {(GameManager.Instance != null ? GameManager.Instance.State.ToString() : "-")}\n");
            }
            GameInput.SetTouchMove(Vector2.zero);
            Application.Quit();
        }

        void OnDestroy()
        {
            NetSession.Status -= OnStatus;
            GameSettings.Changed -= RefreshHudButton;
        }

        void OnStatus(string s) { if (status != null) status.text = s.ToUpperInvariant(); }

        // ---------------------------------------------------------------- actions

        /// A solo match at the chosen difficulty (the CHOOSE DIFFICULTY cards).
        void Play(DifficultyLevel level)
        {
            if (busy) return;
            GameMode.Level = level;
            Solo();
        }

        void Solo()
        {
            if (busy) return;
            busy = true; SetButtons(false);
            StartCoroutine(Loading(null, () => NetSession.StartSolo()));
        }

        void QuickMatch() { if (!busy) StartOnline(NetSession.QuickMatchAsync()); }
        void Host() { if (!busy) StartOnline(HostOk()); }

        static async System.Threading.Tasks.Task<bool> HostOk() => await NetSession.HostSquadAsync() != null;

        void Join()
        {
            if (busy) return;
            string code = codeField != null ? codeField.text.Trim() : "";
            if (code.Length < 4) { OnStatus("Type the squad code first."); return; }
            StartOnline(NetSession.JoinSquadAsync(code));
        }

        void StartOnline(System.Threading.Tasks.Task<bool> task)
        {
            busy = true; SetButtons(false);
            StartCoroutine(Loading(task, null));
        }

        /// The loading screen before a match: covers the connection (online) or a short beat (solo), then the
        /// match starts under it and it fades out as the intro begins.
        System.Collections.IEnumerator Loading(System.Threading.Tasks.Task<bool> online, System.Func<bool> solo)
        {
            var screen = view.loading;
            var cfg = ZombieRush.Data.BootConfig.Current;
            if (screen != null) screen.Show();
            bool ok;
            if (online != null)
            {
                if (screen != null) yield return screen.Run(cfg.minMatchLoading, () => online.IsCompleted ? 1f : -1f);
                else while (!online.IsCompleted) yield return null;
                ok = !online.IsFaulted && online.Result;
            }
            else
            {
                if (screen != null) yield return screen.Run(cfg.minMatchLoading, () => 1f);
                ok = solo == null || solo();
            }
            busy = false;
            if (ok) EnterMatch(); else SetButtons(true);
            if (screen != null) screen.Hide();
        }

        void EnterMatch()
        {
            panel.SetActive(false);
            corner.SetActive(NetSession.InSquad);
            if (GameManager.Instance != null) GameManager.Instance.BeginMatch();
        }

        void Update()
        {
            if (corner != null && corner.activeSelf)
                cornerText.text = $"SQUAD {NetSession.JoinCode}   {NetSession.PlayerCount}/{(NetConfig.Current != null ? NetConfig.Current.maxPlayers : 4)}";
            if (panel != null && panel.activeInHierarchy && Input.GetKeyDown(KeyCode.Escape)) Back();
        }

        void SetButtons(bool on)
        {
            foreach (var b in new[] { view.quickButton, view.hostButton, view.joinButton, view.squadBackButton })
                if (b != null) b.interactable = on;
        }

        // ---------------------------------------------------------------- screens

        void Show(GameObject screen)
        {
            foreach (var g in new[] { view.mainPanel, view.modePanel, view.squadPanel })
                if (g != null) g.SetActive(g == screen);
        }

        void Back()
        {
            if (busy) return;
            if (view.profileEditor != null && view.profileEditor.IsOpen) { view.profileEditor.Close(); return; }
            if (view.store != null && view.store.IsOpen) { view.store.Close(); return; }
            if (view.battlePass != null && view.battlePass.IsOpen) { view.battlePass.Close(); return; }
            if (view.locker != null && view.locker.IsOpen) { view.locker.Close(); return; }
            if (view.loadout != null && view.loadout.IsOpen) { view.loadout.Close(); return; }
            if (view.skins != null && view.skins.IsOpen) { view.skins.Close(); return; }
            if (view.profileWindow != null && view.profileWindow.IsOpen) { view.profileWindow.Close(); return; }
            if (view.credits != null && view.credits.IsOpen) { view.credits.Close(); return; }
            if (view.options != null && view.options.IsOpen) { view.options.Close(); return; }
            if (view.squadPanel != null && view.squadPanel.activeSelf) { Show(view.modePanel); return; }
            if (view.modePanel != null && view.modePanel.activeSelf) Show(view.mainPanel);
        }

        void OpenSettings()
        {
            if (view.options == null) return;
            Show(null);
            view.options.Open(() => Show(view.mainPanel));
        }

        void OpenSkins()
        {
            if (view.skins == null) return;
            Show(null);
            view.skins.Open(() => Show(view.mainPanel));
        }

        void OpenStore() => OpenStore(ZombieRush.UI.StoreMenuUI.Page.Gems);

        void OpenStore(ZombieRush.UI.StoreMenuUI.Page page)
        {
            if (view.store == null) return;
            Show(null);
            view.store.Open(page, () => Show(view.mainPanel));
        }

        // the STORE's GUN SKINS tab: the SKINS window, back to the store when it closes
        void StoreToSkins()
        {
            if (view.skins == null || view.store == null) return;
            view.store.Close();
            Show(null);
            view.skins.Open(() => OpenStore(ZombieRush.UI.StoreMenuUI.Page.Specials));
        }

        void OpenBattlePass()
        {
            if (view.battlePass == null) return;
            Show(null);
            view.battlePass.Open(() => Show(view.mainPanel));
        }

        void OpenLocker()
        {
            if (view.locker == null) return;
            Show(null);
            view.locker.Open(() => Show(view.mainPanel));
        }

        void OpenLoadout()
        {
            if (view.loadout == null) return;
            Show(null);
            view.loadout.Open(() => Show(view.mainPanel));
        }

        void OpenLeaderboard()
        {
            if (view.leaderboard == null) return;
            Show(null);
            view.leaderboard.Open(() => Show(view.mainPanel));
        }

        void OpenProfileWindow()
        {
            if (view.profileWindow == null) return;
            if (view.profile != null) view.profile.Refresh();
            view.profileWindow.Open();
        }

        void OpenCredits()
        {
            if (view.credits == null) return;
            Show(null);
            view.credits.Open(() => Show(view.mainPanel));
        }

        /// CUSTOMIZE HUD: the menu steps aside and the touch controls show over the level to be moved and sized.
        void OpenHudEditor()
        {
            if (busy || panel == null) return;
            panel.SetActive(false);
            ZombieRush.UI.HudEditor.Open(() => { panel.SetActive(true); Show(view.mainPanel); });
        }

        void RefreshHudButton()
        {
            if (view.customizeHudButton != null) view.customizeHudButton.gameObject.SetActive(GameSettings.UseTouchControls);
        }

        void OpenProfileEditor()
        {
            if (view.profileEditor == null) return;
            System.Action refresh = () =>
            {
                if (view.profile != null) view.profile.Refresh();
                if (view.profileBanner != null) view.profileBanner.Refresh();
            };
            // from the profile window: the editor opens beside it, the profile stays in view
            if (view.profileWindow != null && view.profileWindow.IsOpen && view.profile != null)
                view.profileEditor.OpenBeside((RectTransform)view.profile.transform, refresh);
            else view.profileEditor.Open(refresh);
        }

        /// EXIT asks first (a mis-tap on a phone shouldn't close the game).
        void AskQuit()
        {
            if (view.quitConfirm != null) view.quitConfirm.Ask(view.quitQuestion, Quit);
            else Quit();
        }

        static void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- the hand-built screen

        void Wire()
        {
            panel = view.panel; corner = view.squadTag; status = view.status; cornerText = view.squadText; codeField = view.codeField;
            void On(Button b, UnityEngine.Events.UnityAction a) { if (b != null) b.onClick.AddListener(a); }
            On(view.startButton, () => Show(view.modePanel));
            On(view.settingsButton, OpenSettings);
            On(view.creditsButton, OpenCredits);
            On(view.quitButton, AskQuit);
            On(view.soloButton, () => Play(DifficultyLevel.Medium));
            On(view.easyButton, () => Play(DifficultyLevel.Easy));
            On(view.hardButton, () => Play(DifficultyLevel.Hard));
            On(view.squadButton, () => { OnStatus(""); Show(view.squadPanel); });
            On(view.modeBackButton, () => Show(view.mainPanel));
            On(view.quickButton, QuickMatch);
            On(view.hostButton, Host);
            On(view.joinButton, Join);
            On(view.squadBackButton, () => Show(view.modePanel));
            On(view.editProfileButton, OpenProfileEditor);
            On(view.skinsButton, OpenSkins);
            On(view.leaderboardButton, OpenLeaderboard);
            On(view.storeButton, OpenStore);
            On(view.storeTileButton, () => OpenStore(ZombieRush.UI.StoreMenuUI.Page.Specials));
            On(view.rankButton, OpenLeaderboard);
            if (view.store != null) view.store.OpenSkins = StoreToSkins;
            ZombieRush.Core.AvatarShop.OpenStoreAt = _ => { if (view.store != null) view.store.Open(ZombieRush.UI.StoreMenuUI.Page.Avatars); };
            On(view.battlePassButton, OpenBattlePass);
            On(view.lockerButton, OpenLocker);
            On(view.loadoutButton, OpenLoadout);
            On(view.profileBannerButton, OpenProfileWindow);
            On(view.customizeHudButton, OpenHudEditor);
            RefreshHudButton();
            GameSettings.Changed += RefreshHudButton;   // the control scheme can change in SETTINGS
            // there is no "quit" on iOS
            if (view.quitButton != null && Application.platform == RuntimePlatform.IPhonePlayer) view.quitButton.gameObject.SetActive(false);
            if (codeField != null) codeField.onValueChanged.AddListener(t => { string u = t.ToUpperInvariant(); if (u != t) codeField.text = u; });
            corner.SetActive(false);
            Show(view.mainPanel);
        }
    }
}
