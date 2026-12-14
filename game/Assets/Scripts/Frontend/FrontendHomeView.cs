using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public enum FrontendDestination
    {
        CharacterSelection,
        SkillUpgrade,
        Settings,
        Codex,
        Help
    }

    public sealed class FrontendHomeView : MonoBehaviour
    {
        public const string CharacterSelectionTitle = "캐릭터 선택";
        public const string SkillUpgradeTitle = "스킬 강화";
        public const string SettingsTitle = "설정";
        public const string CodexTitle = "도감";
        public const string HelpTitle = "도움말";
        public const string PreparationMessage = "다음 작업에서 기능이 연결됩니다.";
        public const string QuitMessage = "게임을 종료합니다.";
        public const string HomeArtworkKey = "home-background"; // home, settings, credits
        public const string LibraryArtworkKey = "menu-library-background"; // character selection, skill upgrade

        [SerializeField] private GameObject homePanel;
        [SerializeField] private TMP_Text welcomeText;
        [SerializeField] private Button gameStartButton;
        [SerializeField] private Button skillUpgradeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private GameObject destinationPanel;
        [SerializeField] private TMP_Text destinationTitle;
        [SerializeField] private TMP_Text destinationMessage;
        [SerializeField] private Button backButton;

        [Header("Settings")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private FrontendSettingsView settingsView;

        [Header("Character Selection")]
        [SerializeField] private GameObject characterSelectionPanel;
        [SerializeField] private FrontendCharacterSelectionView characterSelectionView;

        [Header("Skill Upgrade")]
        [SerializeField] private GameObject skillUpgradePanel;
        [SerializeField] private FrontendSkillUpgradeView skillUpgradeView;

        [Header("Credits")]
        [SerializeField] private Button creditsButton;

        [Header("Codex")]
        [SerializeField] private Button codexButton;
        [SerializeField] private FrontendCodexView codexView;

        [Header("Help")]
        [SerializeField] private Button helpButton;
        [SerializeField] private FrontendHelpView helpView;

        [Header("Feedback")]
        [SerializeField] private Button feedbackButton;

        public GameObject HomePanel => homePanel;
        public TMP_Text WelcomeText => welcomeText;
        public Button GameStartButton => gameStartButton;
        public Button SkillUpgradeButton => skillUpgradeButton;
        public Button SettingsButton => settingsButton;
        public Button QuitButton => quitButton;
        public GameObject DestinationPanel => destinationPanel;
        public TMP_Text DestinationTitle => destinationTitle;
        public Button BackButton => backButton;
        public GameObject SettingsPanel => settingsPanel;
        public FrontendSettingsView SettingsView => settingsView;
        public GameObject CharacterSelectionPanel => characterSelectionPanel;
        public FrontendCharacterSelectionView CharacterSelectionView => characterSelectionView;
        public GameObject SkillUpgradePanel => skillUpgradePanel;
        public FrontendSkillUpgradeView SkillUpgradeView => skillUpgradeView;
        public Button CreditsButton => creditsButton;
        public Button CodexButton => codexButton;
        public FrontendCodexView CodexView => codexView;
        public Button HelpButton => helpButton;
        public FrontendHelpView HelpView => helpView;
        public Button FeedbackButton => feedbackButton;
        public string CurrentNickname { get; private set; }
        public FrontendDestination? CurrentDestination { get; private set; }

        public event Action<FrontendDestination> OnDestinationRequested;
        public event Action OnQuitRequested;
        public event Action<string> OnCharacterConfirmed;
        public event Action OnCreditsRequested;

        public void Configure(
            GameObject home,
            TMP_Text welcome,
            Button gameStart,
            Button skillUpgrade,
            Button settings,
            Button quit,
            GameObject destination,
            TMP_Text destinationHeading,
            TMP_Text message,
            Button back)
        {
            homePanel = home;
            welcomeText = welcome;
            gameStartButton = gameStart;
            skillUpgradeButton = skillUpgrade;
            settingsButton = settings;
            quitButton = quit;
            destinationPanel = destination;
            destinationTitle = destinationHeading;
            destinationMessage = message;
            backButton = back;
        }

        public void ConfigureSettings(GameObject settings, FrontendSettingsView view)
        {
            settingsPanel = settings;
            settingsView = view;
        }

        public void ConfigureCharacterSelection(GameObject panel, FrontendCharacterSelectionView view)
        {
            characterSelectionPanel = panel;
            characterSelectionView = view;
        }

        public void ConfigureSkillUpgrade(GameObject panel, FrontendSkillUpgradeView view)
        {
            skillUpgradePanel = panel;
            skillUpgradeView = view;
        }

        // Codex-0: the 도감 button and screen (Codex setup).
        public void ConfigureCodex(Button button, FrontendCodexView view)
        {
            codexButton = button;
            codexView = view;
        }

        // Help-0: the 도움말 button and screen (Help-0 setup).
        public void ConfigureHelp(Button button, FrontendHelpView view)
        {
            helpButton = button;
            helpView = view;
        }

        public void ConfigureCredits(Button button)
        {
            creditsButton = button;
        }

        // Beta-0: the bottom-right link that opens the site's feedback board.
        public void ConfigureFeedback(Button button)
        {
            feedbackButton = button;
        }

        private void OnEnable()
        {
            ApplyHomeArtwork();
            if (Application.isPlaying) ApplyInlineSkillMenu();
            if (gameStartButton != null) gameStartButton.onClick.AddListener(RequestCharacterSelection);
            if (skillUpgradeButton != null) skillUpgradeButton.onClick.AddListener(RequestSkillUpgrade);
            if (settingsButton != null) settingsButton.onClick.AddListener(RequestSettings);
            if (quitButton != null) quitButton.onClick.AddListener(RequestQuit);
            if (creditsButton != null) creditsButton.onClick.AddListener(RequestCredits);
            if (codexButton != null) codexButton.onClick.AddListener(RequestCodex);
            if (helpButton != null) helpButton.onClick.AddListener(RequestHelp);
            if (helpView != null) helpView.OnBackRequested += ReturnHome;
            if (feedbackButton != null) feedbackButton.onClick.AddListener(RequestFeedback);
            if (codexView != null) codexView.OnBackRequested += ReturnHome;
            if (backButton != null) backButton.onClick.AddListener(ReturnHome);
            if (settingsView != null) settingsView.OnBackRequested += ReturnHomeFromSettings;
            if (characterSelectionView != null)
            {
                characterSelectionView.OnBackRequested += ReturnHomeFromCharacterSelection;
                characterSelectionView.OnCharacterConfirmed += ForwardCharacterConfirmation;
                characterSelectionView.OnUpgradeCharacterConfirmed += ShowSkillUpgrade;
            }
            if (skillUpgradeView != null) skillUpgradeView.OnBackRequested += ReturnToSkillCharacterSelection;
        }

        // Keep the serialized legacy references for older setups. Only hide the separate entry
        // when Menu-3 can actually present skills in character selection.
        public void ApplyInlineSkillMenu()
        {
            if (skillUpgradeButton == null || gameStartButton == null || quitButton == null ||
                characterSelectionView == null || !characterSelectionView.SupportsRunOptions) return;
            skillUpgradeButton.gameObject.SetActive(false);
            var menu = Array.FindAll(new[] { gameStartButton, codexButton, helpButton, settingsButton, quitButton },
                button => button != null);
            var start = (RectTransform)gameStartButton.transform;
            var end = (RectTransform)quitButton.transform;
            Button previous = null;
            for (int index = 0; index < menu.Length; index++)
            {
                var button = menu[index];
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = Vector2.Lerp(start.anchoredPosition, end.anchoredPosition,
                    (float)index / (menu.Length - 1));
                if (previous != null)
                {
                    var down = previous.navigation;
                    down.selectOnDown = button;
                    previous.navigation = down;
                    var up = button.navigation;
                    up.selectOnUp = previous;
                    button.navigation = up;
                }
                previous = button;
            }
        }

        private void ApplyHomeArtwork()
        {
            if (homePanel != null) AddArtwork(homePanel.transform, HomeArtworkKey);
            // Settings opens over the home root, so the root carries the home picture behind it.
            AddArtwork(transform, HomeArtworkKey);
            if (characterSelectionView != null) AddArtwork(characterSelectionView.transform, LibraryArtworkKey);
            if (skillUpgradeView != null) AddArtwork(skillUpgradeView.transform, LibraryArtworkKey);
        }

        // Full-screen artwork placed under the panel's own children, covering the setup-time menu skin.
        public static void AddArtwork(Transform parent, string key)
        {
            if (parent.Find("Home Artwork") != null) return;
            Sprite sprite = UserArtwork.Load(key);
            if (sprite == null) return;
            GameObject background = new("Home Artwork", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            RectTransform rect = (RectTransform)background.transform;
            rect.SetParent(parent, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            Image image = background.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            AspectRatioFitter fit = background.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
        }

        private void OnDisable()
        {
            if (gameStartButton != null) gameStartButton.onClick.RemoveListener(RequestCharacterSelection);
            if (skillUpgradeButton != null) skillUpgradeButton.onClick.RemoveListener(RequestSkillUpgrade);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(RequestSettings);
            if (quitButton != null) quitButton.onClick.RemoveListener(RequestQuit);
            if (creditsButton != null) creditsButton.onClick.RemoveListener(RequestCredits);
            if (codexButton != null) codexButton.onClick.RemoveListener(RequestCodex);
            if (helpButton != null) helpButton.onClick.RemoveListener(RequestHelp);
            if (helpView != null) helpView.OnBackRequested -= ReturnHome;
            if (feedbackButton != null) feedbackButton.onClick.RemoveListener(RequestFeedback);
            if (codexView != null) codexView.OnBackRequested -= ReturnHome;
            if (backButton != null) backButton.onClick.RemoveListener(ReturnHome);
            if (settingsView != null) settingsView.OnBackRequested -= ReturnHomeFromSettings;
            if (characterSelectionView != null)
            {
                characterSelectionView.OnBackRequested -= ReturnHomeFromCharacterSelection;
                characterSelectionView.OnCharacterConfirmed -= ForwardCharacterConfirmation;
                characterSelectionView.OnUpgradeCharacterConfirmed -= ShowSkillUpgrade;
            }
            if (skillUpgradeView != null) skillUpgradeView.OnBackRequested -= ReturnToSkillCharacterSelection;
        }

        public void Show(string nickname)
        {
            gameObject.SetActive(true);
            CurrentDestination = null;
            CurrentNickname = nickname;
            if (homePanel != null) homePanel.SetActive(true);
            if (destinationPanel != null) destinationPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
            if (skillUpgradePanel != null) skillUpgradePanel.SetActive(false);
            if (codexView != null) codexView.Hide();
            if (helpView != null) helpView.Hide();
            if (welcomeText != null) welcomeText.text = $"{nickname} 님, 환영합니다";
            Focus(gameStartButton);
        }

        public void Hide()
        {
            CurrentDestination = null;
            if (characterSelectionView != null) characterSelectionView.Hide();
            if (skillUpgradeView != null) skillUpgradeView.Hide();
            if (codexView != null) codexView.Hide();
            if (helpView != null) helpView.Hide();
            gameObject.SetActive(false);
        }

        public void RequestCharacterSelection()
        {
            CurrentDestination = FrontendDestination.CharacterSelection;
            if (homePanel != null) homePanel.SetActive(false);
            if (destinationPanel != null) destinationPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (skillUpgradeView != null) skillUpgradeView.Hide();
            if (characterSelectionView != null) characterSelectionView.Show(FrontendCharacterSelectionPurpose.StartRun);
            OnDestinationRequested?.Invoke(FrontendDestination.CharacterSelection);
        }
        public void RequestSkillUpgrade()
        {
            CurrentDestination = FrontendDestination.SkillUpgrade;
            if (homePanel != null) homePanel.SetActive(false);
            if (destinationPanel != null) destinationPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (skillUpgradeView != null) skillUpgradeView.Hide();
            if (characterSelectionView != null)
                characterSelectionView.Show(FrontendCharacterSelectionPurpose.UpgradeSkills);
            OnDestinationRequested?.Invoke(FrontendDestination.SkillUpgrade);
        }

        public void RequestSettings()
        {
            if (settingsPanel != null && settingsView != null)
            {
                CurrentDestination = FrontendDestination.Settings;
                if (homePanel != null) homePanel.SetActive(false);
                if (destinationPanel != null) destinationPanel.SetActive(false);
                settingsPanel.SetActive(true);
                settingsView.FocusMasterSlider();
                OnDestinationRequested?.Invoke(FrontendDestination.Settings);
            }
            else
            {
                ShowDestination(FrontendDestination.Settings);
            }
        }

        public void ReturnHome()
        {
            CurrentDestination = null;
            if (homePanel != null) homePanel.SetActive(true);
            if (destinationPanel != null) destinationPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (characterSelectionView != null) characterSelectionView.Hide();
            if (skillUpgradeView != null) skillUpgradeView.Hide();
            if (codexView != null) codexView.Hide();
            if (helpView != null) helpView.Hide();
            Focus(returnFocus != null ? returnFocus : gameStartButton);
            returnFocus = null;
        }

        // Codex-0: the 도감 replaces the home menu; its back button returns here with the 도감 button focused.
        public void RequestCodex()
        {
            if (codexView == null) return;
            CurrentDestination = FrontendDestination.Codex;
            if (homePanel != null) homePanel.SetActive(false);
            if (destinationPanel != null) destinationPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            returnFocus = codexButton;
            codexView.Show();
            OnDestinationRequested?.Invoke(FrontendDestination.Codex);
        }

        // Help-0: the 도움말 replaces the home menu the same way; back returns with the 도움말 button focused.
        public void RequestHelp()
        {
            if (helpView == null) return;
            CurrentDestination = FrontendDestination.Help;
            if (homePanel != null) homePanel.SetActive(false);
            if (destinationPanel != null) destinationPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (codexView != null) codexView.Hide();
            returnFocus = helpButton;
            helpView.Show();
            OnDestinationRequested?.Invoke(FrontendDestination.Help);
        }

        // The home button to focus when a full-screen page (도감, 도움말) returns home.
        private Selectable returnFocus;

        private void ReturnHomeFromSettings()
        {
            ReturnHome();
        }

        private void ReturnHomeFromCharacterSelection() => ReturnHome();
        private void ForwardCharacterConfirmation(string characterId) => OnCharacterConfirmed?.Invoke(characterId);

        private void ShowSkillUpgrade(TrickalFanGame.Character.CharacterDefinition character)
        {
            characterSelectionView.Hide();
            skillUpgradeView.Show(character);
        }

        private void ReturnToSkillCharacterSelection()
        {
            skillUpgradeView.Hide();
            characterSelectionView.Show(FrontendCharacterSelectionPurpose.UpgradeSkills);
        }

        public void RequestCredits()
        {
            OnCreditsRequested?.Invoke();
        }

        // The site fills the write form with this nickname and version; the home menu stays as it is.
        public void RequestFeedback() => BetaSiteLinks.OpenFeedback(CurrentNickname);

        public void RequestQuit()
        {
            if (destinationMessage != null) destinationMessage.text = QuitMessage;
            OnQuitRequested?.Invoke();
            Application.Quit();
        }

        private void ShowDestination(FrontendDestination destination)
        {
            CurrentDestination = destination;
            if (homePanel != null) homePanel.SetActive(false);
            if (destinationPanel != null) destinationPanel.SetActive(true);
            if (characterSelectionPanel != null) characterSelectionPanel.SetActive(false);
            if (skillUpgradePanel != null) skillUpgradePanel.SetActive(false);
            if (destinationTitle != null) destinationTitle.text = GetTitle(destination);
            if (destinationMessage != null) destinationMessage.text = PreparationMessage;
            Focus(backButton);
            OnDestinationRequested?.Invoke(destination);
        }

        private static string GetTitle(FrontendDestination destination)
        {
            return destination switch
            {
                FrontendDestination.CharacterSelection => CharacterSelectionTitle,
                FrontendDestination.SkillUpgrade => SkillUpgradeTitle,
                FrontendDestination.Settings => SettingsTitle,
                FrontendDestination.Codex => CodexTitle,
                FrontendDestination.Help => HelpTitle,
                _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, null)
            };
        }

        private static void Focus(Selectable selectable)
        {
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }
}
