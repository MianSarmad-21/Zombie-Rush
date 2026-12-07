using UnityEngine;
using UnityEngine.UI;
using ZombieRush.UI;

namespace ZombieRush.Net
{
    /// The main menu's parts on the LobbyCanvas (built by hand in the scene). NetLobbyUI wires the buttons
    /// and moves between the screens; the squad tag stays on screen during a squad match.
    public class LobbyView : MonoBehaviour
    {
        [Tooltip("Everything of the menu; hidden once a match starts.")]
        public GameObject panel;

        [Header("Main menu")]
        [Tooltip("The lobby's own controls: side tiles, START GAME, QUIT and the ad slot (hidden while SOLO/SQUAD shows).")]
        public GameObject mainPanel;
        public Button startButton;
        public Button settingsButton;
        public Button creditsButton;
        public Button quitButton;
        [Tooltip("SKINS side tile.")]
        public Button skinsButton;
        [Tooltip("LEADERBOARD side tile.")]
        public Button leaderboardButton;

        [Header("Start game: solo or squad")]
        public GameObject modePanel;
        public Button soloButton;
        public Button squadButton;
        public Button modeBackButton;

        [Header("Squad")]
        public GameObject squadPanel;
        public Button quickButton;
        public Button hostButton;
        public Button joinButton;
        public InputField codeField;
        public Button squadBackButton;
        public Text status;

        [Header("Profile")]
        [Tooltip("The full profile (inside the profile window).")]
        public ProfilePanelUI profile;
        public Button editProfileButton;
        public ProfileEditorUI profileEditor;
        [Tooltip("The small banner top left: portrait, name, level, XP. Tapping it opens the profile window.")]
        public ProfilePanelUI profileBanner;
        public Button profileBannerButton;
        public MenuWindowUI profileWindow;

        [Header("Customize HUD")]
        [Tooltip("CUSTOMIZE HUD under the main menu: shown only with touch controls.")]
        public Button customizeHudButton;

        [Header("Loading")]
        [Tooltip("Shown while a match starts (solo or online).")]
        public LoadingScreenUI loading;

        [Header("Settings")]
        public OptionsMenuUI options;

        [Header("Credits")]
        public CreditsUI credits;

        [Header("Skins")]
        public SkinsMenuUI skins;

        [Header("Leaderboard")]
        public LeaderboardMenuUI leaderboard;

        [Header("Leave the game")]
        [Tooltip("The yes / no question before quitting.")]
        public ConfirmDialogUI quitConfirm;
        public string quitQuestion = "LEAVE THE GAME?";

        [Header("Ads")]
        [Tooltip("The small slot kept for a banner ad.")]
        public AdSlotUI adSlot;

        [Tooltip("Shown at the top of the screen during a squad match: the code and how many are in.")]
        public GameObject squadTag;
        public Text squadText;
    }
}
