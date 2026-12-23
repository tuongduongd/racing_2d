using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RacingGame
{
    /// <summary>
    /// Giao diện Sảnh chính, Chọn xe giao hàng (4 đội), Chọn đường đua, và Xưởng nâng cấp.
    /// Tuân thủ View != Logic: mọi nghiệp vụ tiền/mở khóa/lưu dữ liệu ủy thác cho Manager.
    /// </summary>
    public class GameMenuUI : MonoBehaviour
    {
        [Header("Tiêu đề & Hình nền sảnh chính")]
        [SerializeField] private Sprite customBannerSprite;
        [SerializeField] private Texture2D customBannerTexture;
        [SerializeField] private Sprite lobbyBackgroundSprite;
        [SerializeField] private TMP_FontAsset customTmpFont;
        [SerializeField] private string bannerTitle = "TỐC ĐỘ ĐƯỜNG PHỐ";
        [SerializeField] private string bannerSubtitle = "CHIẾN THẦN GIAO HÀNG";

        [Header("Thiết lập Scene khởi động")]
        [SerializeField] private bool isStandaloneLobbyScene;
        [SerializeField] private string gameplaySceneName = "SampleScene";

        private GameManager _gameManager;
        private SkinManager _skinManager;
        private MapManager _mapManager;
        private CarUpgradeSystem _standaloneUpgradeSystem;
        private MidRaceSaveService _standaloneMidRaceSaveService;
        private ILeaderboardService _standaloneLeaderboardService;
        private IInputProvider _standaloneInputProvider;
        private CrtScanlineController _crtController;

        private Canvas _canvas;
        private GameObject _menuPanel;
        private RectTransform _lobbyHeaderInner;
        private GameObject _skinSelectorPanel;
        private GameObject _garagePanel;
        private GameObject _leaderboardPanel;
        private Button _outerQuitButtonX;
        private Button _playButton;
        private Button _continueSavedRaceButton;
        private Button _leaderboardButton;
        private Image _bannerImage;
        private Image _lobbyBackgroundImg;
        private Sprite _generatedBannerSprite;

        // Lobby Header & Command Column
        private TMP_InputField _lobbyNameInput;
        private Button _lobbySaveNameBtn;
        private TMP_Text _menuStatsText;
        private TMP_Text _menuWinsText;
        private TMP_Text _menuBestTimeText;
        private TMP_Text _lobbyFeedbackText;
        private float _lobbyFeedbackUntil;
        private TMP_Text _menuMuteLabel;
        private TMP_Text _crtBtnLabel;
        private Image _crtBtnImg;
        private TMP_Text _resetBtnLabel;
        private bool _confirmResetPending;

        // Dirty-check caches for zero-GC RefreshMenuDynamic()
        private int _lastMuteState = -1;
        private int _lastHasSavedState = -1;
        private int _lastCrtState = -1;
        private int _lastResetPendingState = -1;

        private int _selectedLaps = 3;
        private DifficultyLevel _selectedDifficulty = DifficultyLevel.Normal;
        private GameModeType _selectedGameMode = GameModeType.ClassicRace;
        private Button _classicModeBtn;
        private Image _classicModeBtnImg;
        private TMP_Text _classicModeBtnLabel;
        private Button _wantedModeBtn;
        private Image _wantedModeBtnImg;
        private TMP_Text _wantedModeBtnLabel;
        private GameObject _lapButtonsRow;
        private GameObject _survivalModeBadge;
        private TMP_Text _survivalModeBadgeText;
        private TMP_Text _lapSectionHeader;
        private readonly Dictionary<DifficultyLevel, Image> _diffBtnImgs = new Dictionary<DifficultyLevel, Image>();
        private readonly Dictionary<DifficultyLevel, TMP_Text> _diffBtnLabels = new Dictionary<DifficultyLevel, TMP_Text>();
        private readonly Dictionary<int, Image> _lapBtnImgs = new Dictionary<int, Image>();
        private readonly Dictionary<int, TMP_Text> _lapBtnLabels = new Dictionary<int, TMP_Text>();

        // Lobby Right Top: Active Bike Showcase
        private TMP_Text _selectedSkinStatusText;
        private TMP_Text _activeBikeTaglineText;
        private Image _activeBikeAccentBar;
        private Image _activeBikePreviewImage;

        // Lobby Right Bottom: Track Selector
        private Image _mapBannerImage;
        private Image _mapAccentStrip;
        private TMP_Text _mapStatusBadgeText;
        private Image _mapStatusBadgeBg;
        private TMP_Text _mapNameText;
        private TMP_Text _mapMetaText;
        private TMP_Text _mapDescText;
        private Button _mapActionButton;
        private Image _mapActionBtnImg;
        private TMP_Text _mapActionBtnLabel;
        private RectTransform _mapTabsContainer;
        private readonly List<MapTabWidgets> _mapTabs = new List<MapTabWidgets>();
        private int _browsedMapIndex;
        private string _mapFeedbackMsg;
        private Color _mapFeedbackColor;
        private float _mapFeedbackUntil;

        // Dedicated Bike Selector Modal (4 Fleets)
        private readonly List<SkinCardWidgets> _skinCards = new List<SkinCardWidgets>();
        private Image _skinModalPreviewImage;
        private Image _skinModalAccentBar;
        private TMP_Text _skinModalBrandTitle;
        private TMP_Text _skinModalBrandTagline;
        private TMP_Text _skinModalWalletText;

        // Garage Workshop Tuning elements
        private GaragePanelWidgets _garageWidgets;
        private float _shopFeedbackUntil;
        private float _dispSpeedBar;
        private float _dispPowerBar;
        private float _dispBrakeBar;
        private float _dispGripBar;

        // Leaderboard Modal elements
        private LeaderboardModalWidgets _leaderboardWidgets;
        private LeaderboardMode _selectedLeaderboardMode = LeaderboardMode.ClassicRace;
        private string _selectedLeaderboardMapId = string.Empty;
        private int _activeLeaderboardRowCount;

        private static readonly UpgradeType[] AllUpgradeTypes =
        {
            UpgradeType.Engine,
            UpgradeType.Brakes,
            UpgradeType.Grip,
            UpgradeType.WeightReduction
        };

        private static readonly DriverBrandSkin[] AllBrandOrder =
        {
            DriverBrandSkin.XanhSM,
            DriverBrandSkin.ShopeeFood,
            DriverBrandSkin.Grab,
            DriverBrandSkin.Ahamove
        };

        private static readonly int[] LapChoices = { 1, 2, 3, 5 };

        public Canvas MenuCanvas => _canvas;
        public Button OuterQuitButton => _outerQuitButtonX;
        public Button ContinueSavedRaceButton => _continueSavedRaceButton;
        public bool HasSavedMidRace
        {
            get
            {
                MidRaceSaveService svc = ResolveMidRaceSaveService();
                return svc != null && svc.HasSavedRace();
            }
        }
        public int SkinCardCount => _skinCards.Count;
        public int MapCount => ResolveMapManager() != null ? _mapManager.MapCount : 0;
        public TrackDefinition SelectedMap => ResolveMapManager() != null ? _mapManager.SelectedMap : null;
        public int SelectedMapIndex => ResolveMapManager() != null ? _mapManager.SelectedIndex : 0;
        public TrackDefinition BrowsedMap
        {
            get
            {
                MapManager mm = ResolveMapManager();
                if (mm == null) return null;
                TrackDefinition atIdx = mm.GetMapAt(_browsedMapIndex);
                return atIdx != null ? atIdx : mm.SelectedMap;
            }
        }
        public int BrowsedMapIndex => _browsedMapIndex;
        public int MapTabCount => _mapTabs.Count;
        public Button MapActionButton => _mapActionButton;
        public string MapActionButtonLabel => _mapActionBtnLabel != null ? _mapActionBtnLabel.text : string.Empty;
        public string MapNameDisplayText => _mapNameText != null ? _mapNameText.text : string.Empty;
        public int SelectedLaps => _gameManager != null ? _gameManager.TotalLaps : _selectedLaps;
        public DifficultyLevel SelectedDifficulty => _gameManager != null ? _gameManager.Difficulty : _selectedDifficulty;
        public GameModeType SelectedGameMode => _gameManager != null ? _gameManager.SelectedMode : _selectedGameMode;
        public Button ClassicModeButton => _classicModeBtn;
        public Button WantedPursuitModeButton => _wantedModeBtn;
        public bool IsLapButtonsVisible => _lapButtonsRow != null && _lapButtonsRow.activeSelf;
        public bool IsSurvivalModeBadgeVisible => _survivalModeBadge != null && _survivalModeBadge.activeSelf;
        public string SurvivalModeBadgeText => _survivalModeBadgeText != null ? _survivalModeBadgeText.text : string.Empty;
        public bool IsSkinSelectorOpen => _skinSelectorPanel != null && _skinSelectorPanel.activeSelf;
        public int UpgradeCardCount => _garageWidgets != null ? _garageWidgets.UpgradeCards.Count : 0;
        public bool IsGarageOpen => _garagePanel != null && _garagePanel.activeSelf;
        public bool IsLeaderboardOpen => _leaderboardPanel != null && _leaderboardPanel.activeSelf;
        public Button LeaderboardButton => _leaderboardButton;
        public TMP_InputField PlayerNameInputField => _lobbyNameInput;
        public TMP_InputField LeaderboardPlayerNameInputField => _leaderboardWidgets != null ? _leaderboardWidgets.PlayerNameInput : null;
        public string CurrentPlayerName => ResolvePlayerName();
        public LeaderboardMode SelectedLeaderboardMode => _selectedLeaderboardMode;
        public string SelectedLeaderboardMapId => _selectedLeaderboardMapId;
        public int LeaderboardRowCount => _activeLeaderboardRowCount;
        public string CurrentLeaderboardRankTitle => _leaderboardWidgets != null && _leaderboardWidgets.RankTitleText != null
            ? _leaderboardWidgets.RankTitleText.text
            : string.Empty;
        public string CurrentLeaderboardRankPointsText => _leaderboardWidgets != null && _leaderboardWidgets.RankPointsText != null
            ? _leaderboardWidgets.RankPointsText.text
            : string.Empty;

        public string GetLeaderboardRowText(int index)
        {
            if (_leaderboardWidgets == null || index < 0 || index >= _leaderboardWidgets.Rows.Count) return string.Empty;
            LeaderboardRowWidgets row = _leaderboardWidgets.Rows[index];
            string main = row.RowText != null ? row.RowText.text : string.Empty;
            string grade = row.GradeBadgeText != null ? row.GradeBadgeText.text : string.Empty;
            return string.IsNullOrEmpty(grade) ? main : $"{main}  [{grade}]";
        }

        public bool IsLeaderboardRowHighlighted(int index)
        {
            if (_leaderboardWidgets == null || index < 0 || index >= _leaderboardWidgets.Rows.Count) return false;
            LeaderboardRowWidgets row = _leaderboardWidgets.Rows[index];
            return row.RowBg != null && row.RowBg.gameObject.activeSelf &&
                   row.NewBadgeText != null && row.NewBadgeText.gameObject.activeSelf;
        }

        public bool IsBrowsedMapLocked
        {
            get
            {
                MapManager mm = ResolveMapManager();
                TrackDefinition browsed = BrowsedMap;
                return mm != null && browsed != null && !mm.IsMapUnlocked(browsed.MapId);
            }
        }

        private void OnDestroy()
        {
            if (_generatedBannerSprite != null)
            {
                if (_generatedBannerSprite.texture != null)
                {
                    DestroyUnityObject(_generatedBannerSprite.texture);
                }
                DestroyUnityObject(_generatedBannerSprite);
                _generatedBannerSprite = null;
            }
        }

        public void BindStandaloneSaveSystem(CarUpgradeSystem saveSystem)
        {
            _standaloneUpgradeSystem = saveSystem;
            if (_mapManager != null && saveSystem != null)
            {
                _mapManager.BindSaveSystem(saveSystem);
                _browsedMapIndex = _mapManager.SelectedIndex;
                RefreshMenu();
            }
        }

        public void BindStandaloneMidRaceSaveService(MidRaceSaveService service)
        {
            _standaloneMidRaceSaveService = service;
            if (_canvas != null)
            {
                RefreshMenuDynamic(force: true);
            }
        }

        public void BindStandaloneLeaderboardService(ILeaderboardService service)
        {
            _standaloneLeaderboardService = service;
            if (_canvas != null && IsLeaderboardOpen)
            {
                RefreshLeaderboardModal();
            }
        }

        private ILeaderboardService ResolveLeaderboardService()
        {
            if (_gameManager != null)
            {
                return _gameManager.LeaderboardService;
            }

            if (_standaloneLeaderboardService == null)
            {
                string path = (isStandaloneLobbyScene || Application.isPlaying)
                    ? Path.Combine(Application.persistentDataPath, "leaderboard.json")
                    : string.Empty;
                var svc = new LeaderboardService(
                    new FileSaveStorageAdapter(),
                    new UnityJsonCodec(),
                    path,
                    Debug.LogWarning);
                if (!string.IsNullOrEmpty(path))
                {
                    svc.Load();
                }
                _standaloneLeaderboardService = svc;
            }

            return _standaloneLeaderboardService;
        }

        private MidRaceSaveService ResolveMidRaceSaveService()
        {
            if (_gameManager != null)
            {
                return _gameManager.MidRaceSaveService;
            }

            if (_standaloneMidRaceSaveService == null)
            {
                string path = (isStandaloneLobbyScene || Application.isPlaying)
                    ? Path.Combine(Application.persistentDataPath, "midrace_save.json")
                    : string.Empty;
                _standaloneMidRaceSaveService = new MidRaceSaveService(
                    new FileSaveStorageAdapter(),
                    new UnityJsonCodec(),
                    path,
                    Debug.LogWarning);
            }

            return _standaloneMidRaceSaveService;
        }

        private IInputProvider ResolveInputProvider()
        {
            if (_gameManager != null && _gameManager.InputProvider != null)
            {
                return _gameManager.InputProvider;
            }

            if (_standaloneInputProvider == null)
            {
                InputHandler handler = GetComponent<InputHandler>();
                if (handler == null) handler = FindAnyObjectByType<InputHandler>();
                if (handler == null && (isStandaloneLobbyScene || Application.isPlaying))
                {
                    handler = gameObject.AddComponent<InputHandler>();
                }
                _standaloneInputProvider = handler;
            }

            return _standaloneInputProvider;
        }

        private CarUpgradeSystem ResolveUpgradeSystem()
        {
            if (_gameManager != null && _gameManager.UpgradeSystem != null)
            {
                return _gameManager.UpgradeSystem;
            }

            if (_standaloneUpgradeSystem == null)
            {
                if (isStandaloneLobbyScene || Application.isPlaying)
                {
                    _standaloneUpgradeSystem = new CarUpgradeSystem();
                    _standaloneUpgradeSystem.Load();
                }
                else
                {
                    _standaloneUpgradeSystem = new CarUpgradeSystem(null);
                }
            }

            return _standaloneUpgradeSystem;
        }

        private MapManager ResolveMapManager()
        {
            if (_mapManager == null)
            {
                _mapManager = _gameManager != null ? _gameManager.MapManager : FindAnyObjectByType<MapManager>();
                if (_mapManager == null && _gameManager != null)
                {
                    _mapManager = _gameManager.GetComponent<MapManager>();
                    if (_mapManager == null) _mapManager = _gameManager.gameObject.AddComponent<MapManager>();
                }
            }
            if (_mapManager != null)
            {
                CarUpgradeSystem upg = ResolveUpgradeSystem();
                if (upg != null && _mapManager.SaveSystem != upg)
                {
                    _mapManager.BindSaveSystem(upg);
                }
                else
                {
                    _mapManager.EnsureInitialized();
                }
            }
            return _mapManager;
        }

        private CrtScanlineController ResolveCrtController()
        {
            if (_crtController == null)
            {
                _crtController = FindAnyObjectByType<CrtScanlineController>();
            }
            return _crtController;
        }

        private void Start()
        {
            if (_gameManager == null)
            {
                _gameManager = FindAnyObjectByType<GameManager>();
                if (_gameManager == null)
                {
                    InitializeStandaloneLobby();
                }
            }
        }

        public void InitializeStandaloneLobby()
        {
            _skinManager = FindAnyObjectByType<SkinManager>();
            if (_skinManager == null)
            {
                _skinManager = gameObject.AddComponent<SkinManager>();
            }
            _skinManager.EnsureInitialized();
            Car previewCar = FindAnyObjectByType<Car>();
            if (previewCar != null)
            {
                _skinManager.ApplyToCar(previewCar);
            }

            if (ResolveMapManager() == null)
            {
                _mapManager = gameObject.AddComponent<MapManager>();
                CarUpgradeSystem upg = ResolveUpgradeSystem();
                if (upg != null) _mapManager.BindSaveSystem(upg);
                else _mapManager.EnsureInitialized();
            }
            _browsedMapIndex = _mapManager != null ? _mapManager.SelectedIndex : 0;

            WaypointTrack track = FindAnyObjectByType<WaypointTrack>();
            EnvironmentDecorator env = FindAnyObjectByType<EnvironmentDecorator>();
            if (track != null)
            {
                _mapManager.ApplySelectedMapToTrack(track, env);
            }

            _selectedLaps = GameManager.LoadSavedTotalLaps(3);
            _selectedDifficulty = GameManager.LoadSavedDifficulty(DifficultyLevel.Normal);
            _selectedGameMode = GameManager.LoadSavedGameMode(GameModeType.ClassicRace);

            EnsureBuilt();
            RefreshMenu();
        }

        public void Bind(GameManager gameManager)
        {
            _gameManager = gameManager;
            _skinManager = gameManager != null ? gameManager.SkinManager : FindAnyObjectByType<SkinManager>();
            if (_skinManager == null && gameManager != null)
            {
                _skinManager = gameManager.GetComponent<SkinManager>();
                if (_skinManager == null) _skinManager = gameManager.gameObject.AddComponent<SkinManager>();
            }
            if (_skinManager != null) _skinManager.EnsureInitialized();
            ResolveMapManager();
            _browsedMapIndex = _mapManager != null ? _mapManager.SelectedIndex : 0;

            if (_gameManager != null)
            {
                _selectedLaps = _gameManager.TotalLaps;
                _selectedDifficulty = _gameManager.Difficulty;
                _selectedGameMode = _gameManager.SelectedMode;
            }

            _confirmResetPending = false;
            _shopFeedbackUntil = 0f;
            _mapFeedbackMsg = null;
            EnsureBuilt();
            RefreshMenu();
            RefreshGarage(true);
        }

        public void SetCustomBanner(Sprite bannerSprite, Texture2D bannerTexture = null)
        {
            customBannerSprite = bannerSprite;
            customBannerTexture = bannerTexture;
            if (_bannerImage != null)
            {
                _bannerImage.sprite = ResolveBannerSprite();
            }
        }

        public bool SelectSkinFromLobby(DriverBrandSkin brand)
        {
            bool changed;
            if (_gameManager != null)
            {
                changed = _gameManager.SelectPlayerSkin(brand);
            }
            else
            {
                if (_skinManager == null)
                {
                    _skinManager = GetComponent<SkinManager>();
                    if (_skinManager == null) _skinManager = gameObject.AddComponent<SkinManager>();
                }
                Car previewCar = FindAnyObjectByType<Car>();
                changed = _skinManager.SelectSkin(brand, previewCar);
            }

            RefreshSkinCards();
            return changed;
        }

        public void OpenSkinSelector()
        {
            EnsureBuilt();
            if (_skinSelectorPanel != null)
            {
                _skinSelectorPanel.SetActive(true);
                if (_outerQuitButtonX != null) _outerQuitButtonX.gameObject.SetActive(false);
                RefreshSkinCards();
            }
        }

        public void CloseSkinSelector()
        {
            if (_skinSelectorPanel != null)
            {
                _skinSelectorPanel.SetActive(false);
                if (_outerQuitButtonX != null)
                {
                    bool shouldShowQuit = !IsGarageOpen && !IsLeaderboardOpen && (_menuPanel == null || _menuPanel.activeSelf);
                    _outerQuitButtonX.gameObject.SetActive(shouldShowQuit);
                }
                RefreshSkinCards();
                if (IsGarageOpen)
                {
                    RefreshGarage(false);
                }
            }
        }

        public void OpenLeaderboardModal()
        {
            EnsureBuilt();
            if (_leaderboardPanel == null) return;

            CommitPendingPlayerNameInputIfDirty(_lobbyNameInput);
            _selectedLeaderboardMode = SelectedGameMode == GameModeType.WantedPursuit
                ? LeaderboardMode.WantedPursuit
                : LeaderboardMode.ClassicRace;

            MapManager mm = ResolveMapManager();
            if (string.IsNullOrWhiteSpace(_selectedLeaderboardMapId) && mm != null && mm.SelectedMap != null)
            {
                _selectedLeaderboardMapId = mm.SelectedMap.MapId;
            }
            else if (string.IsNullOrWhiteSpace(_selectedLeaderboardMapId))
            {
                _selectedLeaderboardMapId = "city_morning";
            }

            _leaderboardPanel.SetActive(true);
            if (_outerQuitButtonX != null) _outerQuitButtonX.gameObject.SetActive(false);
            RefreshLeaderboardModal();
        }

        public void CloseLeaderboardModal()
        {
            if (_leaderboardPanel == null) return;
            _leaderboardPanel.SetActive(false);
            if (_outerQuitButtonX != null)
            {
                bool shouldShowQuit = !IsGarageOpen && !IsSkinSelectorOpen && (_menuPanel == null || _menuPanel.activeSelf);
                _outerQuitButtonX.gameObject.SetActive(shouldShowQuit);
            }
        }

        public void SelectLeaderboardMode(LeaderboardMode mode)
        {
            _selectedLeaderboardMode = mode;
            if (IsLeaderboardOpen)
            {
                RefreshLeaderboardModal();
            }
        }

        public void SelectLeaderboardMap(string mapId)
        {
            if (!string.IsNullOrWhiteSpace(mapId))
            {
                _selectedLeaderboardMapId = mapId.Trim();
            }
            if (IsLeaderboardOpen)
            {
                RefreshLeaderboardModal();
            }
        }

        public void OpenGarageFromLobby()
        {
            EnsureBuilt();
            CommitPendingPlayerNameInputIfDirty(_lobbyNameInput);
            _confirmResetPending = false;
            if (_gameManager != null)
            {
                _gameManager.OpenGarage();
                return;
            }

            if (_menuPanel != null) _menuPanel.SetActive(false);
            if (_outerQuitButtonX != null) _outerQuitButtonX.gameObject.SetActive(false);
            if (_garagePanel != null) _garagePanel.SetActive(true);
            RefreshGarage(true);
        }

        public void CloseGarageToLobby()
        {
            if (_gameManager != null)
            {
                _gameManager.OpenMenu();
                return;
            }

            if (_garagePanel != null) _garagePanel.SetActive(false);
            if (_menuPanel != null) _menuPanel.SetActive(true);
            if (_outerQuitButtonX != null) _outerQuitButtonX.gameObject.SetActive(true);
            RefreshMenu();
        }

        public bool TryBuyUpgradeFromGarage(UpgradeType type)
        {
            CarUpgradeSystem upg = ResolveUpgradeSystem();
            if (upg == null) return false;

            if (upg.IsMaxLevel(type))
            {
                SetShopFeedback("Đã đạt cấp tối đa!", LobbyUiBuilder.SafetyAmber);
                return false;
            }

            int cost = upg.GetUpgradeCost(type);
            bool bought = _gameManager != null ? _gameManager.TryBuyUpgrade(type) : upg.BuyUpgrade(type);
            if (bought)
            {
                SetShopFeedback(
                    $"Đã nâng {upg.GetUpgradeDisplayName(type)} lên cấp {upg.GetLevel(type)}!",
                    LobbyUiBuilder.SuccessGreen);
                RefreshGarage(false);
                RefreshMenu();
                return true;
            }

            SetShopFeedback($"Không đủ xu! Cần {cost:N0} xu.", LobbyUiBuilder.DangerRed);
            return false;
        }

        public bool SetPlayerNameFromLobby(string rawName)
        {
            bool changed;
            if (_gameManager != null)
            {
                changed = _gameManager.SetPlayerName(rawName);
            }
            else
            {
                CarUpgradeSystem upg = ResolveUpgradeSystem();
                changed = upg != null && upg.SetPlayerName(rawName, true);
            }

            string activeName = ResolvePlayerName();
            SyncNameInputFields(activeName);
            SetLobbyFeedback($"Đã lưu tên tay đua: {activeName}", LobbyUiBuilder.SuccessGreen);
            if (IsLeaderboardOpen)
            {
                RefreshLeaderboardModal();
            }
            return changed;
        }

        private string ResolvePlayerName()
        {
            if (_gameManager != null)
            {
                return _gameManager.PlayerName;
            }
            CarUpgradeSystem upg = ResolveUpgradeSystem();
            return upg != null ? upg.PlayerName : ProgressionRuleEngine.DefaultPlayerName;
        }

        private void SyncNameInputFields(string activeName)
        {
            if (_lobbyNameInput != null && !_lobbyNameInput.isFocused)
            {
                _lobbyNameInput.SetTextWithoutNotify(activeName);
            }
            if (_leaderboardWidgets != null && _leaderboardWidgets.PlayerNameInput != null && !_leaderboardWidgets.PlayerNameInput.isFocused)
            {
                _leaderboardWidgets.PlayerNameInput.SetTextWithoutNotify(activeName);
            }
        }

        private void SubmitPlayerNameFromInput(TMP_InputField sourceField)
        {
            string raw = sourceField != null ? sourceField.text : string.Empty;
            SetPlayerNameFromLobby(raw);
        }

        private void CommitPendingPlayerNameInputIfDirty(TMP_InputField sourceField)
        {
            if (sourceField == null) return;
            string current = ResolvePlayerName();
            string typed = ProgressionRuleEngine.SanitizePlayerName(sourceField.text);
            if (!string.Equals(typed, current, System.StringComparison.Ordinal))
            {
                SetPlayerNameFromLobby(sourceField.text);
            }
        }

        public void SelectLapsFromLobby(int laps)
        {
            _selectedLaps = Mathf.Clamp(laps, 1, 10);
            if (_gameManager != null)
            {
                _gameManager.SetTotalLaps(_selectedLaps);
            }
            else
            {
                GameManager.SaveTotalLapsPreference(_selectedLaps);
            }
            RefreshMenu();
        }

        public void SelectDifficultyFromLobby(DifficultyLevel level)
        {
            _selectedDifficulty = level;
            if (_gameManager != null)
            {
                _gameManager.SetDifficulty(level);
            }
            else
            {
                GameManager.SaveDifficultyPreference(level);
            }
            RefreshMenu();
        }

        public void SelectGameModeFromLobby(GameModeType mode)
        {
            _selectedGameMode = mode;
            if (_gameManager != null)
            {
                _gameManager.SetGameMode(mode);
            }
            else
            {
                GameManager.SaveGameModePreference(mode);
            }

            if (mode == GameModeType.WantedPursuit)
            {
                SuggestNightMapForWantedPursuit();
                SetLobbyFeedback("Gợi ý đường đêm • Có thể chọn mọi đường đua đã mở", LobbyUiBuilder.SafetyAmber);
            }
            else if (_lobbyFeedbackText != null)
            {
                _lobbyFeedbackText.gameObject.SetActive(false);
            }

            RefreshMenu();
        }

        private void SuggestNightMapForWantedPursuit()
        {
            MapManager mm = ResolveMapManager();
            if (mm == null) return;

            TrackDefinition current = mm.SelectedMap;
            if (current != null && (current.MapId == "neon_night" || current.MapId == "city_district"))
            {
                return;
            }

            if (mm.IsMapUnlocked("neon_night"))
            {
                SelectMapFromLobby("neon_night");
            }
            else if (mm.IsMapUnlocked("city_district"))
            {
                SelectMapFromLobby("city_district");
            }
        }

        public bool ToggleCrtFromLobby()
        {
            CrtScanlineController crt = ResolveCrtController();
            bool result = crt != null && crt.ToggleCrt();
            RefreshMenuDynamic(force: true);
            return result;
        }

        public TrackDefinition StepMapFromLobby(int delta)
        {
            MapManager mm = ResolveMapManager();
            if (mm == null || mm.MapCount == 0) return null;

            _mapFeedbackMsg = null;
            int count = mm.MapCount;
            int current = Mathf.Clamp(_browsedMapIndex, 0, count - 1);
            int nextIdx = ((current + delta) % count + count) % count;
            return FocusOrSelectMapIndex(nextIdx);
        }

        public bool SelectMapFromLobby(string mapId)
        {
            MapManager mm = ResolveMapManager();
            if (mm == null) return false;

            _mapFeedbackMsg = null;
            int idx = mm.GetMapIndex(mapId);
            if (idx >= 0)
            {
                _browsedMapIndex = idx;
            }

            bool changed;
            if (_gameManager != null)
            {
                changed = _gameManager.SelectPlayerMap(mapId);
                _mapManager = _gameManager.MapManager;
            }
            else
            {
                WaypointTrack track = FindAnyObjectByType<WaypointTrack>();
                EnvironmentDecorator env = FindAnyObjectByType<EnvironmentDecorator>();
                changed = mm.SelectMap(mapId, track, env);
            }

            RefreshMapCarousel();
            return changed;
        }

        public bool TryUnlockMapFromLobby(string mapId)
        {
            MapManager mm = ResolveMapManager();
            if (mm == null) return false;

            TrackDefinition target = mm.GetMap(mapId);
            if (target == null) return false;

            if (mm.IsMapUnlocked(target.MapId))
            {
                return SelectMapFromLobby(target.MapId);
            }

            int cost = mm.GetMapUnlockCost(target.MapId);
            bool unlocked;
            if (_gameManager != null)
            {
                unlocked = _gameManager.TryUnlockPlayerMap(target.MapId);
                _mapManager = _gameManager.MapManager;
            }
            else
            {
                unlocked = mm.TryPurchaseMapUnlock(target.MapId);
                if (unlocked)
                {
                    WaypointTrack track = FindAnyObjectByType<WaypointTrack>();
                    EnvironmentDecorator env = FindAnyObjectByType<EnvironmentDecorator>();
                    mm.SelectMap(target.MapId, track, env);
                }
            }

            int idx = mm.GetMapIndex(target.MapId);
            if (idx >= 0) _browsedMapIndex = idx;

            if (unlocked)
            {
                SetMapFeedback($"Đã mở khóa {target.DisplayName}!", LobbyUiBuilder.SuccessGreen);
                RefreshMenu();
            }
            else
            {
                SetMapFeedback($"Không đủ xu! Cần {cost:N0} xu để mở khóa.", LobbyUiBuilder.DangerRed);
                RefreshMapCarousel();
            }

            return unlocked;
        }

        private TrackDefinition FocusOrSelectMapIndex(int index)
        {
            MapManager mm = ResolveMapManager();
            if (mm == null || mm.MapCount == 0) return null;

            int safeIdx = ((index % mm.MapCount) + mm.MapCount) % mm.MapCount;
            _browsedMapIndex = safeIdx;
            TrackDefinition candidate = mm.GetMapAt(safeIdx);
            if (candidate == null) return null;

            if (mm.IsMapUnlocked(candidate.MapId))
            {
                if (_gameManager != null)
                {
                    _gameManager.SelectPlayerMap(candidate.MapId);
                    _mapManager = _gameManager.MapManager;
                }
                else
                {
                    WaypointTrack track = FindAnyObjectByType<WaypointTrack>();
                    EnvironmentDecorator env = FindAnyObjectByType<EnvironmentDecorator>();
                    mm.SelectMap(candidate.MapId, track, env);
                }
            }

            RefreshMapCarousel();
            return candidate;
        }

        private void OnMapActionButtonClicked()
        {
            TrackDefinition browsed = BrowsedMap;
            if (browsed == null) return;

            MapManager mm = ResolveMapManager();
            if (mm == null) return;

            if (mm.IsMapUnlocked(browsed.MapId))
            {
                SelectMapFromLobby(browsed.MapId);
            }
            else
            {
                TryUnlockMapFromLobby(browsed.MapId);
            }
        }

        private void OnPlayButtonClicked()
        {
            CommitPendingPlayerNameInputIfDirty(_lobbyNameInput);
            if (IsBrowsedMapLocked)
            {
                TrackDefinition browsed = BrowsedMap;
                int cost = ResolveMapManager() != null && browsed != null
                    ? _mapManager.GetMapUnlockCost(browsed.MapId)
                    : 0;
                SetMapFeedback($"Đường đua đang khóa! Mở khóa ({cost:N0} xu) hoặc chọn đường khác.", LobbyUiBuilder.DangerRed);
                RefreshMapCarousel();
                return;
            }

            TriggerPlay();
        }

        private void SetMapFeedback(string msg, Color color)
        {
            _mapFeedbackMsg = msg;
            _mapFeedbackColor = color;
            _mapFeedbackUntil = Time.unscaledTime + 2.5f;
        }

        private void SetLobbyFeedback(string msg, Color color)
        {
            if (_lobbyFeedbackText == null) return;
            _lobbyFeedbackText.text = msg;
            _lobbyFeedbackText.color = color;
            _lobbyFeedbackText.gameObject.SetActive(true);
            _lobbyFeedbackUntil = Time.unscaledTime + 2.5f;
        }

        public void TriggerPlay()
        {
            CommitPendingPlayerNameInputIfDirty(_lobbyNameInput);
            _confirmResetPending = false;
            if (_gameManager == null)
            {
                GameManager.SaveTotalLapsPreference(_selectedLaps);
                GameManager.SaveDifficultyPreference(_selectedDifficulty);
                GameManager.SaveGameModePreference(_selectedGameMode);
            }

            if (_gameManager != null && !isStandaloneLobbyScene)
            {
                _gameManager.StartRace();
                return;
            }

            SkinManager.AutoStartRaceOnGameplayLoad = true;
            if (!string.IsNullOrWhiteSpace(gameplaySceneName))
            {
                SceneManager.LoadScene(gameplaySceneName);
            }
        }

        public void TriggerQuit()
        {
            if (_gameManager != null)
            {
                _gameManager.QuitGame();
                return;
            }

            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void Update()
        {
            if (_canvas == null) return;

            IInputProvider input = ResolveInputProvider();
            bool escPressed = input != null && input.WasPausePressed();

            if (_skinSelectorPanel != null && _skinSelectorPanel.activeSelf && escPressed)
            {
                CloseSkinSelector();
                return;
            }

            if (_leaderboardPanel != null && _leaderboardPanel.activeSelf && escPressed)
            {
                CloseLeaderboardModal();
                return;
            }

            if (_garagePanel != null && _garagePanel.activeSelf && escPressed)
            {
                CloseGarageToLobby();
                return;
            }

            if (_lobbyFeedbackText != null && _lobbyFeedbackText.gameObject.activeSelf &&
                Time.unscaledTime > _lobbyFeedbackUntil)
            {
                _lobbyFeedbackText.gameObject.SetActive(false);
            }

            if (_garageWidgets != null && _garageWidgets.FeedbackPanelBg != null &&
                _garageWidgets.FeedbackPanelBg.gameObject.activeSelf && Time.unscaledTime > _shopFeedbackUntil)
            {
                _garageWidgets.FeedbackPanelBg.gameObject.SetActive(false);
            }

            if (_gameManager == null)
            {
                bool showStandaloneGarage = IsGarageOpen;
                bool showOuterQuit = !showStandaloneGarage && !IsSkinSelectorOpen && !IsLeaderboardOpen;
                if (_menuPanel != null && _menuPanel.activeSelf == showStandaloneGarage)
                {
                    _menuPanel.SetActive(!showStandaloneGarage);
                }
                if (_outerQuitButtonX != null && _outerQuitButtonX.gameObject.activeSelf != showOuterQuit)
                {
                    _outerQuitButtonX.gameObject.SetActive(showOuterQuit);
                }
                if (showStandaloneGarage)
                {
                    AnimateGarageBars(Time.unscaledDeltaTime);
                }
                else if (!string.IsNullOrEmpty(_mapFeedbackMsg) && Time.unscaledTime > _mapFeedbackUntil)
                {
                    _mapFeedbackMsg = null;
                    RefreshMapCarousel();
                }
                return;
            }

            GameFlowState state = _gameManager.CurrentFlowState;
            bool showMenu = state == GameFlowState.MainMenu;
            bool showGarage = state == GameFlowState.UpgradeShop;

            bool showQuitBtn = showMenu && !IsSkinSelectorOpen && !IsLeaderboardOpen;
            if (_outerQuitButtonX != null && _outerQuitButtonX.gameObject.activeSelf != showQuitBtn)
            {
                _outerQuitButtonX.gameObject.SetActive(showQuitBtn);
            }

            if (_menuPanel.activeSelf != showMenu)
            {
                _menuPanel.SetActive(showMenu);
                if (!showMenu && _skinSelectorPanel != null && _skinSelectorPanel.activeSelf)
                {
                    _skinSelectorPanel.SetActive(false);
                }
                if (!showMenu && _leaderboardPanel != null && _leaderboardPanel.activeSelf)
                {
                    _leaderboardPanel.SetActive(false);
                }
                if (showMenu)
                {
                    _confirmResetPending = false;
                    _mapFeedbackMsg = null;
                    if (_mapManager != null)
                    {
                        _browsedMapIndex = _mapManager.SelectedIndex;
                    }
                    RefreshMenu();
                }
            }

            if (_garagePanel.activeSelf != showGarage)
            {
                _garagePanel.SetActive(showGarage);
                if (showGarage) RefreshGarage(true);
            }

            if (showMenu)
            {
                if (!string.IsNullOrEmpty(_mapFeedbackMsg) && Time.unscaledTime > _mapFeedbackUntil)
                {
                    _mapFeedbackMsg = null;
                    RefreshMapCarousel();
                }
                RefreshMenuDynamic(force: false);
            }
            else if (showGarage)
            {
                AnimateGarageBars(Time.unscaledDeltaTime);
            }
        }

        private void RefreshMenu()
        {
            CarUpgradeSystem upg = ResolveUpgradeSystem();
            int money = upg != null ? upg.Money : 200;
            int won = upg != null ? upg.RacesWon : 0;
            int played = upg != null ? upg.RacesPlayed : 0;
            string best = (upg != null && upg.BestRaceTime > 0f) ? RaceHUD.FormatTime(upg.BestRaceTime) : "--:--.--";

            if (_menuStatsText != null)
            {
                _menuStatsText.text = $"{money:N0} xu";
            }
            if (_menuWinsText != null)
            {
                _menuWinsText.text = $"<color=#A5B6C9>Thắng</color>  {won}/{played}";
            }
            if (_menuBestTimeText != null)
            {
                _menuBestTimeText.text = $"<color=#A5B6C9>Kỷ lục</color>  {best}";
            }
            if (_skinModalWalletText != null)
            {
                _skinModalWalletText.text = $"{money:N0} xu";
            }
            SyncNameInputFields(ResolvePlayerName());

            GameModeType activeMode = SelectedGameMode;
            bool isWantedMode = activeMode == GameModeType.WantedPursuit;

            if (_classicModeBtnImg != null && _classicModeBtnLabel != null)
            {
                bool selClassic = !isWantedMode;
                _classicModeBtnImg.color = selClassic ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.SurfaceHigh;
                _classicModeBtnLabel.color = selClassic ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary;
            }
            if (_wantedModeBtnImg != null && _wantedModeBtnLabel != null)
            {
                bool selWanted = isWantedMode;
                _wantedModeBtnImg.color = selWanted ? LobbyUiBuilder.DangerRed : LobbyUiBuilder.SurfaceHigh;
                _wantedModeBtnLabel.color = selWanted ? Color.white : LobbyUiBuilder.TextPrimary;
            }

            if (_lapSectionHeader != null)
            {
                _lapSectionHeader.text = isWantedMode ? "Luật chơi" : "Số vòng";
            }
            if (_lapButtonsRow != null && _lapButtonsRow.activeSelf == isWantedMode)
            {
                _lapButtonsRow.SetActive(!isWantedMode);
            }
            if (_survivalModeBadge != null && _survivalModeBadge.activeSelf != isWantedMode)
            {
                _survivalModeBadge.SetActive(isWantedMode);
            }

            DifficultyLevel activeDiff = SelectedDifficulty;
            foreach (KeyValuePair<DifficultyLevel, Image> kv in _diffBtnImgs)
            {
                bool sel = activeDiff == kv.Key;
                kv.Value.color = sel ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.SurfaceHigh;
                if (_diffBtnLabels.TryGetValue(kv.Key, out TMP_Text lbl) && lbl != null)
                {
                    lbl.color = sel ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary;
                }
            }

            int activeLaps = SelectedLaps;
            foreach (KeyValuePair<int, Image> kv in _lapBtnImgs)
            {
                bool sel = activeLaps == kv.Key;
                kv.Value.color = sel ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.SurfaceHigh;
                if (_lapBtnLabels.TryGetValue(kv.Key, out TMP_Text lbl) && lbl != null)
                {
                    lbl.color = sel ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary;
                }
            }

            RefreshSkinCards();
            RefreshMapCarousel();
            RefreshMenuDynamic(force: true);
        }

        private void RefreshMapCarousel()
        {
            MapManager mm = ResolveMapManager();
            if (mm == null || mm.MapCount == 0) return;

            EnsureMapTabsSynced(mm);

            _browsedMapIndex = Mathf.Clamp(_browsedMapIndex, 0, mm.MapCount - 1);
            TrackDefinition atIdx = mm.GetMapAt(_browsedMapIndex);
            TrackDefinition displayMap = atIdx != null ? atIdx : mm.SelectedMap;
            if (displayMap == null) return;

            bool isUnlocked = mm.IsMapUnlocked(displayMap.MapId);
            bool isSelected = mm.SelectedMap != null && mm.SelectedMap.MapId == displayMap.MapId;
            int idx = _browsedMapIndex + 1;
            int total = mm.MapCount;

            if (_mapBannerImage != null)
            {
                _mapBannerImage.sprite = displayMap.PreviewBannerSprite;
                _mapBannerImage.color = displayMap.PreviewBannerSprite != null
                    ? (isUnlocked ? Color.white : new Color(0.55f, 0.44f, 0.44f, 1f))
                    : new Color(0.08f, 0.10f, 0.14f, 1f);
            }

            if (_mapAccentStrip != null)
            {
                _mapAccentStrip.color = isUnlocked ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.DangerRed;
            }

            if (_mapStatusBadgeText != null && _mapStatusBadgeBg != null)
            {
                if (!isUnlocked)
                {
                    _mapStatusBadgeText.text = $"Khóa • {mm.GetMapUnlockCost(displayMap.MapId):N0} xu";
                    _mapStatusBadgeBg.color = LobbyUiBuilder.DangerRed;
                    _mapStatusBadgeText.color = Color.white;
                }
                else if (isSelected)
                {
                    _mapStatusBadgeText.text = "Đang chọn";
                    _mapStatusBadgeBg.color = LobbyUiBuilder.ElectricCyan;
                    _mapStatusBadgeText.color = LobbyUiBuilder.OnCyan;
                }
                else
                {
                    _mapStatusBadgeText.text = "Đã mở";
                    _mapStatusBadgeBg.color = LobbyUiBuilder.SurfaceHigh;
                    _mapStatusBadgeText.color = LobbyUiBuilder.TextPrimary;
                }
            }

            if (_mapNameText != null)
            {
                _mapNameText.text = isUnlocked
                    ? $"{idx}/{total} • {displayMap.DisplayName}"
                    : $"[Khóa] {displayMap.DisplayName}";
                _mapNameText.color = isUnlocked ? LobbyUiBuilder.TextPrimary : new Color(1f, 0.76f, 0.72f, 1f);
            }

            if (_mapMetaText != null)
            {
                string stars = LobbyUiBuilder.FormatDifficultyStarsRich(displayMap.DifficultyStars, 5);
                float best = mm.GetBestTime(displayMap.MapId);
                string bestStr = best > 0f ? RaceHUD.FormatTime(best) : "--:--.--";
                _mapMetaText.text =
                    $"{displayMap.LaneCount} làn  •  {stars}  •  Thưởng ×{displayMap.RewardMultiplier:0.0}  •  Kỷ lục {bestStr}";
            }

            if (_mapDescText != null)
            {
                if (!string.IsNullOrEmpty(_mapFeedbackMsg))
                {
                    _mapDescText.text = _mapFeedbackMsg;
                    _mapDescText.color = _mapFeedbackColor;
                }
                else
                {
                    _mapDescText.text = displayMap.Description;
                    _mapDescText.color = new Color(0.85f, 0.90f, 0.96f, 1f);
                }
            }

            if (_mapActionButton != null && _mapActionBtnImg != null && _mapActionBtnLabel != null)
            {
                if (!isUnlocked)
                {
                    int cost = mm.GetMapUnlockCost(displayMap.MapId);
                    bool canAfford = mm.CanAffordMapUnlock(displayMap.MapId);
                    _mapActionBtnLabel.text = $"MỞ KHÓA ({cost:N0} xu)";
                    _mapActionBtnImg.color = canAfford ? LobbyUiBuilder.SuccessGreen : LobbyUiBuilder.DangerRed;
                    _mapActionBtnLabel.color = canAfford ? LobbyUiBuilder.OnCyan : Color.white;
                }
                else if (isSelected)
                {
                    _mapActionBtnLabel.text = "✓ Đang chọn";
                    _mapActionBtnImg.color = LobbyUiBuilder.ElectricCyan;
                    _mapActionBtnLabel.color = LobbyUiBuilder.OnCyan;
                }
                else
                {
                    _mapActionBtnLabel.text = "Chọn đường";
                    _mapActionBtnImg.color = LobbyUiBuilder.SafetyAmber;
                    _mapActionBtnLabel.color = LobbyUiBuilder.OnAmber;
                }
            }

            for (int i = 0; i < _mapTabs.Count; i++)
            {
                MapTabWidgets tab = _mapTabs[i];
                TrackDefinition tabDef = mm.GetMapAt(i);
                if (tabDef == null) continue;

                bool tabUnlocked = mm.IsMapUnlocked(tabDef.MapId);
                bool tabSelected = mm.SelectedMap != null && mm.SelectedMap.MapId == tabDef.MapId;
                bool tabBrowsed = i == _browsedMapIndex;

                string shortName = tabDef.DisplayName;
                if (shortName.Length > 14) shortName = shortName.Substring(0, 13) + "…";

                if (!tabUnlocked)
                {
                    tab.Label.text = $"Khóa • {shortName}";
                    tab.Bg.color = tabBrowsed ? new Color(0.42f, 0.18f, 0.19f) : new Color(0.18f, 0.14f, 0.16f);
                    tab.Label.color = new Color(0.95f, 0.76f, 0.74f);
                }
                else if (tabSelected)
                {
                    tab.Label.text = shortName;
                    tab.Bg.color = LobbyUiBuilder.ElectricCyan;
                    tab.Label.color = LobbyUiBuilder.OnCyan;
                }
                else
                {
                    tab.Label.text = shortName;
                    tab.Bg.color = tabBrowsed ? LobbyUiBuilder.OutlineVariant : LobbyUiBuilder.SurfaceHigh;
                    tab.Label.color = LobbyUiBuilder.TextPrimary;
                }
            }
        }

        private void EnsureMapTabsSynced(MapManager mm)
        {
            if (_mapTabsContainer == null || mm == null) return;

            bool needsRebuild = _mapTabs.Count != mm.MapCount;
            if (!needsRebuild)
            {
                for (int i = 0; i < _mapTabs.Count; i++)
                {
                    TrackDefinition def = mm.GetMapAt(i);
                    if (def == null || _mapTabs[i].MapId != def.MapId)
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (!needsRebuild) return;

            for (int i = _mapTabsContainer.childCount - 1; i >= 0; i--)
            {
                DestroyUnityObject(_mapTabsContainer.GetChild(i).gameObject);
            }
            _mapTabs.Clear();

            int count = mm.MapCount;
            if (count <= 0) return;

            const float totalWidth = 592f;
            const float gap = 8f;
            float tabWidth = (totalWidth - gap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                TrackDefinition def = mm.GetMapAt(i);
                if (def == null) continue;

                MapTabWidgets tab = LobbyUiBuilder.CreateMapTab(
                    _mapTabsContainer,
                    i,
                    def.MapId,
                    def.DisplayName,
                    i * (tabWidth + gap),
                    tabWidth,
                    38f,
                    idx => FocusOrSelectMapIndex(idx),
                    customTmpFont);
                _mapTabs.Add(tab);
            }
        }

        private void RefreshSkinCards()
        {
            if (_skinManager == null)
            {
                _skinManager = _gameManager != null ? _gameManager.SkinManager : FindAnyObjectByType<SkinManager>();
            }
            if (_skinManager == null) return;

            DriverBrandSkin activeBrand = _skinManager.SelectedBrand;
            BikeSkinData activeData = _skinManager.SelectedSkin;

            if (activeData != null)
            {
                Sprite activePreview = ResolveSkinPreviewSprite(activeData);

                if (_selectedSkinStatusText != null)
                {
                    _selectedSkinStatusText.text = activeData.DisplayName;
                    _selectedSkinStatusText.color = LobbyUiBuilder.TextPrimary;
                }
                if (_activeBikeTaglineText != null)
                {
                    _activeBikeTaglineText.text = activeData.Tagline;
                }
                if (_activeBikeAccentBar != null)
                {
                    _activeBikeAccentBar.color = activeData.PrimaryColor;
                }
                if (_activeBikePreviewImage != null)
                {
                    _activeBikePreviewImage.sprite = activePreview;
                    _activeBikePreviewImage.color = activePreview != null ? Color.white : LobbyUiBuilder.SurfaceLowest;
                }

                if (_skinModalPreviewImage != null)
                {
                    _skinModalPreviewImage.sprite = activePreview;
                }
                if (_skinModalAccentBar != null)
                {
                    _skinModalAccentBar.color = activeData.PrimaryColor;
                }
                if (_skinModalBrandTitle != null)
                {
                    _skinModalBrandTitle.text = activeData.DisplayName;
                    _skinModalBrandTitle.color = LobbyUiBuilder.TextPrimary;
                }
                if (_skinModalBrandTagline != null)
                {
                    _skinModalBrandTagline.text = activeData.Tagline;
                }
            }

            for (int i = 0; i < _skinCards.Count; i++)
            {
                SkinCardWidgets card = _skinCards[i];
                BikeSkinData data = _skinManager.GetSkin(card.Brand);
                bool isSelected = card.Brand == activeBrand;

                if (data != null)
                {
                    card.NameText.text = data.DisplayName;
                    card.TaglineText.text = data.Tagline;
                    card.HeaderStrip.color = data.PrimaryColor;
                    card.PreviewIcon.sprite = ResolveSkinPreviewSprite(data);
                }

                card.CardBg.color = isSelected
                    ? new Color(0.11f, 0.21f, 0.27f, 0.98f)
                    : LobbyUiBuilder.SurfaceLow;
                card.SelectBtnLabel.text = isSelected ? "✓ Đang chọn" : "Chọn xe";
                card.SelectBtnImg.color = isSelected
                    ? LobbyUiBuilder.ElectricCyan
                    : LobbyUiBuilder.SurfaceHigh;
                card.SelectBtnLabel.color = isSelected ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary;
            }
        }

        private static Sprite ResolveSkinPreviewSprite(BikeSkinData data)
        {
            if (data == null) return null;
            if (data.CustomLogoSprite != null) return data.CustomLogoSprite;
            Sprite ov = data.GetOverrideSprite();
            if (ov != null) return ov;
            return BikePaletteSwapper.GetOrCreateSet(data).Upright0;
        }

        private void RefreshMenuDynamic(bool force = false)
        {
            if (_menuMuteLabel != null && _gameManager != null && _gameManager.AudioService != null)
            {
                int muteState = _gameManager.AudioService.IsMuted ? 1 : 0;
                if (force || muteState != _lastMuteState)
                {
                    _lastMuteState = muteState;
                    _menuMuteLabel.text = muteState == 1 ? "Âm thanh: Tắt" : "Âm thanh: Bật";
                }
            }

            int savedState = HasSavedMidRace ? 1 : 0;
            if (force || savedState != _lastHasSavedState)
            {
                _lastHasSavedState = savedState;
                bool hasSavedRace = savedState == 1;
                if (_continueSavedRaceButton != null)
                {
                    _continueSavedRaceButton.gameObject.SetActive(hasSavedRace);
                }
                if (_playButton != null)
                {
                    RectTransform playRt = _playButton.GetComponent<RectTransform>();
                    if (playRt != null)
                    {
                        playRt.sizeDelta = new Vector2(hasSavedRace ? 344f : 548f, 56f);
                    }
                }
            }

            if (_crtBtnLabel != null)
            {
                CrtScanlineController crt = ResolveCrtController();
                int crtState = (crt != null && crt.IsEnabled) ? 1 : 0;
                if (force || crtState != _lastCrtState)
                {
                    _lastCrtState = crtState;
                    bool crtOn = crtState == 1;
                    _crtBtnLabel.text = crtOn ? "Màn hình cổ: Bật" : "Màn hình cổ: Tắt";
                    _crtBtnLabel.color = crtOn ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.TextPrimary;
                    if (_crtBtnImg != null)
                    {
                        _crtBtnImg.color = crtOn ? new Color(0.08f, 0.24f, 0.28f, 1f) : LobbyUiBuilder.SurfaceHigh;
                    }
                }
            }

            int resetState = _confirmResetPending ? 1 : 0;
            if (_resetBtnLabel != null && (force || resetState != _lastResetPendingState))
            {
                _lastResetPendingState = resetState;
                _resetBtnLabel.text = _confirmResetPending ? "Bấm lại để xóa" : "Đặt lại";
            }
        }

        private void RefreshGarage(bool snapBars)
        {
            if (_garageWidgets == null) return;

            CarUpgradeSystem upg = ResolveUpgradeSystem();
            if (upg == null) return;

            if (_garageWidgets.MoneyText != null)
            {
                _garageWidgets.MoneyText.text = $"{upg.Money:N0} xu";
            }

            BikeSkinData activeSkin = _skinManager != null ? _skinManager.SelectedSkin : null;
            if (activeSkin != null)
            {
                if (_garageWidgets.BikeBrandTitleText != null)
                {
                    _garageWidgets.BikeBrandTitleText.text = activeSkin.DisplayName;
                    _garageWidgets.BikeBrandTitleText.color = LobbyUiBuilder.TextPrimary;
                }
                if (_garageWidgets.BikeTaglineText != null)
                {
                    _garageWidgets.BikeTaglineText.text = activeSkin.Tagline;
                }
                if (_garageWidgets.BikeAccentBar != null)
                {
                    _garageWidgets.BikeAccentBar.color = activeSkin.PrimaryColor;
                }
                if (_garageWidgets.BikePreviewImage != null)
                {
                    _garageWidgets.BikePreviewImage.sprite = ResolveSkinPreviewSprite(activeSkin);
                }
            }

            ReadGarageTelemetry(upg, out float maxSpeed, out float enginePower, out float brakePower, out float grip, out float mass);
            int maxKmh = Mathf.RoundToInt(maxSpeed * 3.6f);

            if (_garageWidgets.SpeedValueText != null) _garageWidgets.SpeedValueText.text = $"{maxKmh} km/h";
            if (_garageWidgets.PowerValueText != null) _garageWidgets.PowerValueText.text = $"{enginePower:F0} W";
            if (_garageWidgets.BrakeValueText != null) _garageWidgets.BrakeValueText.text = $"{brakePower:F0} N";
            if (_garageWidgets.GripValueText != null) _garageWidgets.GripValueText.text = $"{grip:F1}";
            if (_garageWidgets.StatsSummaryText != null)
            {
                _garageWidgets.StatsSummaryText.text = $"Tối đa {maxKmh} km/h  •  Khối lượng {mass:F0} kg";
            }

            if (snapBars)
            {
                _dispSpeedBar = Mathf.InverseLerp(180f, 340f, maxKmh);
                _dispPowerBar = Mathf.InverseLerp(5000f, 11500f, enginePower);
                _dispBrakeBar = Mathf.InverseLerp(7500f, 15500f, brakePower);
                _dispGripBar = Mathf.InverseLerp(7f, 16f, grip);
                ApplyBarFills();
            }

            for (int i = 0; i < _garageWidgets.UpgradeCards.Count; i++)
            {
                UpgradeCardWidgets card = _garageWidgets.UpgradeCards[i];
                int level = upg.GetLevel(card.Type);
                bool isMax = upg.IsMaxLevel(card.Type);
                bool canAfford = upg.CanAfford(card.Type);
                int cost = upg.GetUpgradeCost(card.Type);

                card.TitleText.text = upg.GetUpgradeDisplayName(card.Type);
                card.LevelBadgeText.text = isMax ? "Tối đa" : $"Cấp {level}/{CarUpgradeSystem.MaxUpgradeLevel}";
                card.LevelBadgeBg.color = isMax ? LobbyUiBuilder.SuccessGreen : LobbyUiBuilder.SurfaceContainer;
                card.LevelBadgeText.color = isMax ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.SafetyAmber;
                card.EffectText.text = upg.GetUpgradeEffectText(card.Type);
                card.CostText.text = isMax ? "Đã đạt tối đa" : $"Giá: {cost:N0} xu";
                card.CostText.color = isMax
                    ? LobbyUiBuilder.SuccessGreen
                    : (canAfford ? LobbyUiBuilder.SafetyAmber : LobbyUiBuilder.DangerRed);
                card.ButtonLabel.text = isMax ? "✓ Hoàn tất" : $"Nâng lên cấp {level + 1}";
                card.ButtonImg.color = isMax
                    ? LobbyUiBuilder.SurfaceContainer
                    : (canAfford ? LobbyUiBuilder.ElectricCyan : new Color(0.36f, 0.16f, 0.17f, 1f));
                card.ButtonLabel.color = isMax
                    ? LobbyUiBuilder.TextMuted
                    : (canAfford ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary);

                for (int p = 0; p < card.LevelPips.Count; p++)
                {
                    card.LevelPips[p].color = p < level ? LobbyUiBuilder.SafetyAmber : LobbyUiBuilder.SurfaceContainer;
                }
            }
        }

        private void ReadGarageTelemetry(
            CarUpgradeSystem upg,
            out float maxSpeed,
            out float enginePower,
            out float brakePower,
            out float grip,
            out float mass)
        {
            VehiclePhysics phys = _gameManager != null && _gameManager.PlayerCar != null
                ? _gameManager.PlayerCar.Physics
                : null;
            if (phys != null)
            {
                maxSpeed = phys.MaxSpeed;
                enginePower = phys.EnginePower;
                brakePower = phys.BrakePower;
                grip = phys.Grip;
                mass = phys.Mass;
                return;
            }

            VehicleStats computed = upg != null ? upg.ComputeUpgradedStats() : VehicleStats.Default;
            maxSpeed = computed.maxSpeed;
            enginePower = computed.enginePower;
            brakePower = computed.brakePower;
            grip = computed.grip;
            mass = computed.mass;
        }

        private void AnimateGarageBars(float dt)
        {
            CarUpgradeSystem upg = ResolveUpgradeSystem();
            ReadGarageTelemetry(upg, out float maxSpeed, out float enginePower, out float brakePower, out float grip, out _);

            int maxKmh = Mathf.RoundToInt(maxSpeed * 3.6f);
            float tSpeed = Mathf.InverseLerp(180f, 340f, maxKmh);
            float tPower = Mathf.InverseLerp(5000f, 11500f, enginePower);
            float tBrake = Mathf.InverseLerp(7500f, 15500f, brakePower);
            float tGrip = Mathf.InverseLerp(7f, 16f, grip);

            float lerp = 1f - Mathf.Exp(-10f * dt);
            _dispSpeedBar = Mathf.Lerp(_dispSpeedBar, tSpeed, lerp);
            _dispPowerBar = Mathf.Lerp(_dispPowerBar, tPower, lerp);
            _dispBrakeBar = Mathf.Lerp(_dispBrakeBar, tBrake, lerp);
            _dispGripBar = Mathf.Lerp(_dispGripBar, tGrip, lerp);
            ApplyBarFills();
        }

        private void ApplyBarFills()
        {
            if (_garageWidgets == null) return;
            if (_garageWidgets.SpeedBarFill != null) _garageWidgets.SpeedBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_dispSpeedBar), 1f);
            if (_garageWidgets.PowerBarFill != null) _garageWidgets.PowerBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_dispPowerBar), 1f);
            if (_garageWidgets.BrakeBarFill != null) _garageWidgets.BrakeBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_dispBrakeBar), 1f);
            if (_garageWidgets.GripBarFill != null) _garageWidgets.GripBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_dispGripBar), 1f);
        }

        private void SetShopFeedback(string msg, Color color)
        {
            if (_garageWidgets == null || _garageWidgets.FeedbackText == null || _garageWidgets.FeedbackPanelBg == null) return;
            _garageWidgets.FeedbackText.text = msg;
            _garageWidgets.FeedbackText.color = color;
            _garageWidgets.FeedbackPanelBg.gameObject.SetActive(true);
            _shopFeedbackUntil = Time.unscaledTime + 2.2f;
        }

        private void EnsureBuilt()
        {
            if (_canvas != null) return;

            _canvas = RoadRashUiSprites.CreateOverlayCanvas("GameMenuCanvas", 20);
            BuildMainMenuPanel();
            BuildSkinSelectorPanel();
            BuildLeaderboardModalPanel();
            BuildGaragePanel();
            BuildOuterQuitButton();
        }

        private void BuildOuterQuitButton()
        {
            Transform parent = _lobbyHeaderInner != null ? (Transform)_lobbyHeaderInner : _canvas.transform;
            _outerQuitButtonX = LobbyUiBuilder.CreateCyberButton(
                parent,
                "QuitButtonX",
                "Thoát",
                new Color(0.45f, 0.15f, 0.16f, 1f),
                LobbyUiBuilder.TextPrimary,
                LobbyUiBuilder.FontCaption,
                null,
                customTmpFont);

            RectTransform rt = _outerQuitButtonX.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-32f, -11f);
            rt.sizeDelta = new Vector2(92f, 40f);

            _outerQuitButtonX.onClick.AddListener(TriggerQuit);
        }

        private void BuildMainMenuPanel()
        {
            _menuPanel = new GameObject("MainMenuPanel");
            _menuPanel.transform.SetParent(_canvas.transform, false);
            RectTransform rootRt = _menuPanel.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(rootRt);

            // 1. Background + calm dark gradient scrim
            GameObject bgObj = new GameObject("LobbyBackground");
            bgObj.transform.SetParent(_menuPanel.transform, false);
            _lobbyBackgroundImg = bgObj.AddComponent<Image>();
            _lobbyBackgroundImg.sprite = lobbyBackgroundSprite;
            _lobbyBackgroundImg.color = lobbyBackgroundSprite != null
                ? Color.white
                : LobbyUiBuilder.BgAsphalt;
            _lobbyBackgroundImg.preserveAspect = false;
            _lobbyBackgroundImg.raycastTarget = false;
            LobbyUiBuilder.StretchFill(_lobbyBackgroundImg.rectTransform);

            GameObject scrimObj = new GameObject("LobbyScrim");
            scrimObj.transform.SetParent(_menuPanel.transform, false);
            Image scrimImg = scrimObj.AddComponent<Image>();
            scrimImg.sprite = LobbyUiBuilder.GetSoftDarkScrimSprite();
            scrimImg.color = new Color(1f, 1f, 1f, 0.92f);
            scrimImg.raycastTarget = false;
            LobbyUiBuilder.StretchFill(scrimImg.rectTransform);

            // 2. Top Header Bar (62px full-bleed with centered 1280px inner controls)
            Image headerBar = LobbyUiBuilder.CreateCyberPanel(
                _menuPanel.transform, "LobbyHeaderBar", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTop(headerBar.rectTransform, 0f, 1280f, 62f);
            headerBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerBar.rectTransform.sizeDelta = new Vector2(0f, 62f);

            _lobbyHeaderInner = LobbyUiBuilder.CreateHeaderInnerContainer(headerBar.transform, "LobbyHeaderInner", 1280f, 62f);

            GameObject bannerObj = new GameObject("LobbyBanner");
            bannerObj.transform.SetParent(_lobbyHeaderInner, false);
            _bannerImage = bannerObj.AddComponent<Image>();
            _bannerImage.sprite = ResolveBannerSprite();
            _bannerImage.preserveAspect = true;
            _bannerImage.raycastTarget = false;
            LobbyUiBuilder.PlaceTopLeft(_bannerImage.rectTransform, 32f, -15f, 108f, 32f);

            _leaderboardButton = LobbyUiBuilder.CreateCyberButton(
                _lobbyHeaderInner, "LeaderboardBtn", "Bảng xếp hạng",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.SafetyAmber, LobbyUiBuilder.FontCaption, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_leaderboardButton.GetComponent<RectTransform>(), 156f, -11f, 156f, 40f);
            _leaderboardButton.onClick.AddListener(OpenLeaderboardModal);

            Image walletPill = LobbyUiBuilder.CreateCyberPanel(_lobbyHeaderInner, "WalletPill", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(walletPill.rectTransform, -740f, -11f, 146f, 40f);
            _menuStatsText = LobbyUiBuilder.CreateWalletContent(
                walletPill, "Stats", "200 xu", LobbyUiBuilder.FontCaption, customTmpFont);

            Image winsBox = LobbyUiBuilder.CreateCyberPanel(_lobbyHeaderInner, "WinsStatBox", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(winsBox.rectTransform, -612f, -11f, 116f, 40f);
            _menuWinsText = LobbyUiBuilder.CreateTmpText(
                winsBox.transform, "WinsStat", "<color=#A5B6C9>Thắng</color>  0/0", LobbyUiBuilder.FontCaption,
                LobbyUiBuilder.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.StretchFill(_menuWinsText.rectTransform, 8f, 2f);

            Image bestTimeBox = LobbyUiBuilder.CreateCyberPanel(_lobbyHeaderInner, "BestTimeStatBox", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(bestTimeBox.rectTransform, -450f, -11f, 152f, 40f);
            _menuBestTimeText = LobbyUiBuilder.CreateTmpText(
                bestTimeBox.transform, "BestTimeStat", "<color=#A5B6C9>Kỷ lục</color>  --:--.--", LobbyUiBuilder.FontCaption,
                LobbyUiBuilder.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.StretchFill(_menuBestTimeText.rectTransform, 8f, 2f);

            Button muteBtn = LobbyUiBuilder.CreateCyberButton(
                _lobbyHeaderInner, "MuteBtn", "Âm thanh: Bật",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption, null, customTmpFont);
            LobbyUiBuilder.PlaceTopRight(muteBtn.GetComponent<RectTransform>(), -298f, -11f, 140f, 40f);
            _menuMuteLabel = LobbyUiBuilder.GetPrimaryLabel(muteBtn);
            muteBtn.onClick.AddListener(() =>
            {
                if (_gameManager != null && _gameManager.AudioService != null)
                {
                    _gameManager.AudioService.ToggleMute();
                }
                RefreshMenuDynamic(force: true);
            });

            Button crtBtn = LobbyUiBuilder.CreateCyberButton(
                _lobbyHeaderInner, "CrtToggleBtn", "Màn hình cổ: Bật",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption, null, customTmpFont);
            LobbyUiBuilder.PlaceTopRight(crtBtn.GetComponent<RectTransform>(), -134f, -11f, 154f, 40f);
            _crtBtnImg = crtBtn.GetComponent<Image>();
            _crtBtnLabel = LobbyUiBuilder.GetPrimaryLabel(crtBtn);
            crtBtn.onClick.AddListener(() => ToggleCrtFromLobby());

            // Centered 1280x720 safe content container (prevents overlap/clipping on ultrawide & 4:3)
            RectTransform safeContent = LobbyUiBuilder.CreateCenteredSafeFrame(_menuPanel.transform, "LobbySafeContent", 1280f, 720f);

            // 3. Left Command Column (x = 36, w = 548)
            TMP_Text heroTitle = LobbyUiBuilder.CreateTmpText(
                safeContent, "HeroTitle", bannerTitle, LobbyUiBuilder.FontDisplay, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(heroTitle.rectTransform, 36f, -76f, 548f, 42f);

            TMP_Text heroSub = LobbyUiBuilder.CreateTmpText(
                safeContent, "HeroSubtitle", bannerSubtitle, LobbyUiBuilder.FontHeading, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(heroSub.rectTransform, 36f, -120f, 548f, 24f);

            Image nameCard = LobbyUiBuilder.CreateCyberPanel(
                safeContent, "PlayerNameCard", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(nameCard.rectTransform, 36f, -152f, 548f, 42f);

            TMP_Text nameCardLbl = LobbyUiBuilder.CreateTmpText(
                nameCard.transform, "PlayerNameLabel", "Tên tay đua", LobbyUiBuilder.FontCaption,
                LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(nameCardLbl.rectTransform, 14f, -9f, 104f, 24f);

            _lobbyNameInput = LobbyUiBuilder.CreateCyberInputField(
                nameCard.transform,
                "PlayerNameInput",
                ResolvePlayerName(),
                "Nhập tên tay đua...",
                LobbyUiBuilder.FontBody,
                ProgressionRuleEngine.MaxPlayerNameLength,
                customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_lobbyNameInput.GetComponent<RectTransform>(), 122f, -5f, 304f, 32f);
            _lobbyNameInput.onSubmit.AddListener(_ => SubmitPlayerNameFromInput(_lobbyNameInput));

            _lobbySaveNameBtn = LobbyUiBuilder.CreateCyberButton(
                nameCard.transform, "SavePlayerNameBtn", "Lưu tên",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontCaption, null, customTmpFont);
            LobbyUiBuilder.PlaceTopRight(_lobbySaveNameBtn.GetComponent<RectTransform>(), -8f, -5f, 104f, 32f);
            _lobbySaveNameBtn.onClick.AddListener(() => SubmitPlayerNameFromInput(_lobbyNameInput));

            _playButton = LobbyUiBuilder.CreateCyberButton(
                safeContent,
                "PlayBtn",
                "► VÀO ĐUA",
                LobbyUiBuilder.ElectricCyan,
                LobbyUiBuilder.OnCyan,
                21f,
                null,
                customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_playButton.GetComponent<RectTransform>(), 36f, -204f, 548f, 56f);
            _playButton.onClick.AddListener(OnPlayButtonClicked);

            _continueSavedRaceButton = LobbyUiBuilder.CreateCyberButton(
                safeContent,
                "ContinueSavedRaceBtn",
                "► TIẾP TỤC",
                LobbyUiBuilder.SuccessGreen,
                LobbyUiBuilder.OnCyan,
                17f,
                null,
                customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_continueSavedRaceButton.GetComponent<RectTransform>(), 392f, -204f, 192f, 56f);
            _continueSavedRaceButton.onClick.AddListener(OnContinueSavedRaceClicked);
            _continueSavedRaceButton.gameObject.SetActive(false);

            const float actionBtnY = -270f;
            const float actionBtnW = 174f;
            const float actionBtnGap = 13f;

            Button skinModalBtn = LobbyUiBuilder.CreateCyberButton(
                safeContent, "OpenSkinsBtn", "Chọn xe",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(skinModalBtn.GetComponent<RectTransform>(), 36f, actionBtnY, actionBtnW, 46f);
            skinModalBtn.onClick.AddListener(OpenSkinSelector);

            Button garageBtn = LobbyUiBuilder.CreateCyberButton(
                safeContent, "GarageBtn", "Nâng cấp",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.SafetyAmber, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(garageBtn.GetComponent<RectTransform>(), 36f + (actionBtnW + actionBtnGap), actionBtnY, actionBtnW, 46f);
            garageBtn.onClick.AddListener(OpenGarageFromLobby);

            Button resetBtn = LobbyUiBuilder.CreateCyberButton(
                safeContent, "ResetBtn", "Đặt lại",
                new Color(0.28f, 0.14f, 0.15f, 1f), LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(resetBtn.GetComponent<RectTransform>(), 36f + 2f * (actionBtnW + actionBtnGap), actionBtnY, actionBtnW, 46f);
            _resetBtnLabel = LobbyUiBuilder.GetPrimaryLabel(resetBtn);
            resetBtn.onClick.AddListener(OnResetSaveClicked);

            // Race Settings Card (cleanly grouped Mode + Difficulty + Laps)
            Image settingsPanel = LobbyUiBuilder.CreateCyberPanel(
                safeContent, "RaceSettingsBox", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(settingsPanel.rectTransform, 36f, -326f, 548f, 336f);

            TMP_Text modeHeader = LobbyUiBuilder.CreateTmpText(
                settingsPanel.transform, "ModeLabel", "Chế độ", LobbyUiBuilder.FontCaption,
                LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(modeHeader.rectTransform, 20f, -14f, 240f, 22f);

            _classicModeBtn = LobbyUiBuilder.CreateCyberButton(
                settingsPanel.transform, "ModeBtn_ClassicRace", "Đua cổ điển",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_classicModeBtn.GetComponent<RectTransform>(), 20f, -40f, 248f, 42f);
            _classicModeBtnImg = _classicModeBtn.GetComponent<Image>();
            _classicModeBtnLabel = LobbyUiBuilder.GetPrimaryLabel(_classicModeBtn);
            _classicModeBtn.onClick.AddListener(() => SelectGameModeFromLobby(GameModeType.ClassicRace));

            _wantedModeBtn = LobbyUiBuilder.CreateCyberButton(
                settingsPanel.transform, "ModeBtn_WantedPursuit", "Truy nã đêm",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_wantedModeBtn.GetComponent<RectTransform>(), 280f, -40f, 248f, 42f);
            _wantedModeBtnImg = _wantedModeBtn.GetComponent<Image>();
            _wantedModeBtnLabel = LobbyUiBuilder.GetPrimaryLabel(_wantedModeBtn);
            _wantedModeBtn.onClick.AddListener(() => SelectGameModeFromLobby(GameModeType.WantedPursuit));

            TMP_Text diffHeader = LobbyUiBuilder.CreateTmpText(
                settingsPanel.transform, "DiffLabel", "Độ khó", LobbyUiBuilder.FontCaption,
                LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(diffHeader.rectTransform, 20f, -96f, 240f, 22f);

            _diffBtnImgs.Clear();
            _diffBtnLabels.Clear();
            AddDifficultyButton(settingsPanel.transform, 20f, -122f, 162f, 42f, DifficultyLevel.Easy, "Dễ");
            AddDifficultyButton(settingsPanel.transform, 193f, -122f, 162f, 42f, DifficultyLevel.Normal, "Vừa");
            AddDifficultyButton(settingsPanel.transform, 366f, -122f, 162f, 42f, DifficultyLevel.Hard, "Khó");

            _lapSectionHeader = LobbyUiBuilder.CreateTmpText(
                settingsPanel.transform, "LapLabel", "Số vòng", LobbyUiBuilder.FontCaption,
                LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_lapSectionHeader.rectTransform, 20f, -178f, 240f, 22f);

            _lapButtonsRow = new GameObject("LapButtonsRow");
            _lapButtonsRow.transform.SetParent(settingsPanel.transform, false);
            RectTransform lapRowRt = _lapButtonsRow.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(lapRowRt, 20f, -204f, 508f, 42f);

            _lapBtnImgs.Clear();
            _lapBtnLabels.Clear();
            for (int i = 0; i < LapChoices.Length; i++)
            {
                int laps = LapChoices[i];
                Button btn = LobbyUiBuilder.CreateCyberButton(
                    _lapButtonsRow.transform, $"LapBtn_{laps}", $"{laps} vòng",
                    LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, customTmpFont);
                LobbyUiBuilder.PlaceTopLeft(btn.GetComponent<RectTransform>(), i * 130f, 0f, 118f, 42f);
                _lapBtnImgs[laps] = btn.GetComponent<Image>();
                _lapBtnLabels[laps] = LobbyUiBuilder.GetPrimaryLabel(btn);
                btn.onClick.AddListener(() => SelectLapsFromLobby(laps));
            }

            Image survivalBadgeBg = LobbyUiBuilder.CreateCyberPanel(
                settingsPanel.transform, "SurvivalModeBadge", new Color(0.24f, 0.09f, 0.11f, 0.98f), LobbyUiBuilder.DangerRed);
            _survivalModeBadge = survivalBadgeBg.gameObject;
            LobbyUiBuilder.PlaceTopLeft(survivalBadgeBg.rectTransform, 20f, -204f, 508f, 42f);
            _survivalModeBadgeText = LobbyUiBuilder.CreateTmpText(
                survivalBadgeBg.transform, "SurvivalBadgeText", "CHẾ ĐỘ SINH TỒN (∞)", LobbyUiBuilder.FontBody,
                LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.StretchFill(_survivalModeBadgeText.rectTransform, 10f, 2f);
            _survivalModeBadge.SetActive(false);

            _lobbyFeedbackText = LobbyUiBuilder.CreateTmpText(
                settingsPanel.transform, "LobbyFeedback", "", LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, customTmpFont, wrap: true);
            LobbyUiBuilder.PlaceTopLeft(_lobbyFeedbackText.rectTransform, 20f, -260f, 508f, 60f);
            _lobbyFeedbackText.gameObject.SetActive(false);

            // 4. Right Column: Active Bike Showcase + Track Selector
            BuildRightActiveBikeCard(safeContent);
            BuildRightMapCarouselCard(safeContent);

            // 5. Bottom Controls Strip (36px)
            Image bottomBar = LobbyUiBuilder.CreateCyberPanel(
                _menuPanel.transform, "BottomControlsBar", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceBottomStretch(bottomBar.rectTransform, 36f);

            TMP_Text controlsHint = LobbyUiBuilder.CreateTmpText(
                bottomBar.transform, "ControlsHint",
                "W/↑ Ga  •  S/↓ Phanh  •  A/D Lái  •  Phím Cách: Đá  •  M: Âm thanh  •  Esc: Tạm dừng",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.Center, FontStyles.Normal, customTmpFont);
            LobbyUiBuilder.StretchFill(controlsHint.rectTransform, 16f, 2f);
        }

        private void BuildRightActiveBikeCard(Transform container)
        {
            Image card = LobbyUiBuilder.CreateCyberPanel(
                container, "ActiveBikeCard", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(card.rectTransform, 612f, -80f, 632f, 258f);

            TMP_Text badge = LobbyUiBuilder.CreateTmpText(
                card.transform, "EquippedHeader", "Xe đang chọn", LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(badge.rectTransform, 20f, -14f, 220f, 22f);

            Button swapSkinBtn = LobbyUiBuilder.CreateCyberButton(
                card.transform, "QuickChangeSkinBtn", "Đổi xe",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption, null, customTmpFont);
            LobbyUiBuilder.PlaceTopRight(swapSkinBtn.GetComponent<RectTransform>(), -20f, -14f, 112f, 38f);
            swapSkinBtn.onClick.AddListener(OpenSkinSelector);

            _selectedSkinStatusText = LobbyUiBuilder.CreateTmpText(
                card.transform, "ActiveSkinName", "Xanh Điện", 22f, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_selectedSkinStatusText.rectTransform, 20f, -38f, 440f, 30f);

            _activeBikeTaglineText = LobbyUiBuilder.CreateTmpText(
                card.transform, "ActiveSkinTagline", "Thuần điện xanh ngọc", LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_activeBikeTaglineText.rectTransform, 20f, -68f, 440f, 22f);

            Image previewFrame = LobbyUiBuilder.CreateCyberPanel(card.transform, "ActivePreviewStage", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTopLeft(previewFrame.rectTransform, 20f, -98f, 592f, 146f);

            GameObject previewImgObj = new GameObject("ActiveBikePreviewImg");
            previewImgObj.transform.SetParent(previewFrame.transform, false);
            _activeBikePreviewImage = previewImgObj.AddComponent<Image>();
            _activeBikePreviewImage.preserveAspect = true;
            _activeBikePreviewImage.raycastTarget = false;
            LobbyUiBuilder.StretchFill(_activeBikePreviewImage.rectTransform, 6f, 6f);

            GameObject accentBarObj = new GameObject("ActiveBikeAccent");
            accentBarObj.transform.SetParent(previewFrame.transform, false);
            _activeBikeAccentBar = accentBarObj.AddComponent<Image>();
            _activeBikeAccentBar.raycastTarget = false;
            _activeBikeAccentBar.color = LobbyUiBuilder.ElectricCyan;
            LobbyUiBuilder.PlaceBottomStretch(_activeBikeAccentBar.rectTransform, 4f);
        }

        private void BuildRightMapCarouselCard(Transform container)
        {
            Image mapBox = LobbyUiBuilder.CreateCyberPanel(
                container, "MapSelectorBox", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(mapBox.rectTransform, 612f, -356f, 632f, 306f);

            GameObject stripObj = new GameObject("MapAccentStrip");
            stripObj.transform.SetParent(mapBox.transform, false);
            _mapAccentStrip = stripObj.AddComponent<Image>();
            _mapAccentStrip.raycastTarget = false;
            _mapAccentStrip.color = LobbyUiBuilder.ElectricCyan;
            LobbyUiBuilder.PlaceTopLeft(_mapAccentStrip.rectTransform, 8f, -2f, 616f, 3f);

            TMP_Text header = LobbyUiBuilder.CreateTmpText(
                mapBox.transform, "MapBoxHeader", "Đường đua", LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(header.rectTransform, 20f, -14f, 220f, 24f);

            _mapStatusBadgeBg = LobbyUiBuilder.CreateCyberPanel(mapBox.transform, "MapStatusBadge", LobbyUiBuilder.ElectricCyan);
            LobbyUiBuilder.PlaceTopRight(_mapStatusBadgeBg.rectTransform, -20f, -12f, 152f, 28f);
            _mapStatusBadgeText = LobbyUiBuilder.CreateTmpText(
                _mapStatusBadgeBg.transform, "BadgeTxt", "Đang chọn", LobbyUiBuilder.FontCaption, LobbyUiBuilder.OnCyan,
                TextAlignmentOptions.Center, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.StretchFill(_mapStatusBadgeText.rectTransform, 6f, 1f);

            // Banner stage with dark scrim for readable map info
            Image bannerStage = LobbyUiBuilder.CreateCyberPanel(mapBox.transform, "MapBannerStage", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTopLeft(bannerStage.rectTransform, 20f, -48f, 592f, 186f);

            GameObject bannerImgObj = new GameObject("MapBannerImg");
            bannerImgObj.transform.SetParent(bannerStage.transform, false);
            _mapBannerImage = bannerImgObj.AddComponent<Image>();
            _mapBannerImage.preserveAspect = false;
            _mapBannerImage.raycastTarget = false;
            LobbyUiBuilder.StretchFill(_mapBannerImage.rectTransform, 2f, 2f);

            GameObject bannerScrimObj = new GameObject("MapBannerScrim");
            bannerScrimObj.transform.SetParent(bannerStage.transform, false);
            Image bannerScrim = bannerScrimObj.AddComponent<Image>();
            bannerScrim.color = new Color(0.031f, 0.047f, 0.082f, 0.72f);
            bannerScrim.raycastTarget = false;
            LobbyUiBuilder.StretchFill(bannerScrim.rectTransform, 2f, 2f);

            Button prevMapBtn = LobbyUiBuilder.CreateCyberButton(
                bannerStage.transform, "PrevMapBtn", "◀", LobbyUiBuilder.SurfaceLowest, Color.white, 18f, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(prevMapBtn.GetComponent<RectTransform>(), 10f, -64f, 42f, 56f);
            prevMapBtn.onClick.AddListener(() => StepMapFromLobby(-1));

            Button nextMapBtn = LobbyUiBuilder.CreateCyberButton(
                bannerStage.transform, "NextMapBtn", "►", LobbyUiBuilder.SurfaceLowest, Color.white, 18f, null, customTmpFont);
            LobbyUiBuilder.PlaceTopRight(nextMapBtn.GetComponent<RectTransform>(), -10f, -64f, 42f, 56f);
            nextMapBtn.onClick.AddListener(() => StepMapFromLobby(1));

            _mapNameText = LobbyUiBuilder.CreateTmpText(
                bannerStage.transform, "MapNameText", "1/4 • Phố Sáng Ban Mai", 21f, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.ApplyHudTextShadow(_mapNameText);
            LobbyUiBuilder.PlaceTopLeft(_mapNameText.rectTransform, 64f, -18f, 464f, 30f);

            _mapMetaText = LobbyUiBuilder.CreateTmpText(
                bannerStage.transform, "MapMetaText", "4 làn  •  ★★☆☆☆  •  Thưởng ×1.0", LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.ApplyHudTextShadow(_mapMetaText);
            LobbyUiBuilder.PlaceTopLeft(_mapMetaText.rectTransform, 64f, -54f, 464f, 24f);

            _mapDescText = LobbyUiBuilder.CreateTmpText(
                bannerStage.transform, "MapDescText", "Đường phố 4 làn thoáng rộng, dễ làm quen.", LobbyUiBuilder.FontCaption, new Color(0.85f, 0.90f, 0.96f, 1f),
                TextAlignmentOptions.TopLeft, FontStyles.Normal, customTmpFont, wrap: true);
            LobbyUiBuilder.PlaceTopLeft(_mapDescText.rectTransform, 64f, -86f, 300f, 84f);

            _mapActionButton = LobbyUiBuilder.CreateCyberButton(
                bannerStage.transform, "MapActionBtn", "✓ Đang chọn",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontCaption, null, customTmpFont);
            LobbyUiBuilder.PlaceTopRight(_mapActionButton.GetComponent<RectTransform>(), -64f, -124f, 152f, 44f);
            _mapActionBtnImg = _mapActionButton.GetComponent<Image>();
            _mapActionBtnLabel = LobbyUiBuilder.GetPrimaryLabel(_mapActionButton);
            _mapActionButton.onClick.AddListener(OnMapActionButtonClicked);

            // Track quick-select tabs row
            GameObject tabsObj = new GameObject("MapTabsRow");
            tabsObj.transform.SetParent(mapBox.transform, false);
            _mapTabsContainer = tabsObj.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(_mapTabsContainer, 20f, -248f, 592f, 40f);
            _mapTabs.Clear();
        }

        private void BuildSkinSelectorPanel()
        {
            _skinSelectorPanel = new GameObject("SkinSelectorPanel");
            _skinSelectorPanel.transform.SetParent(_canvas.transform, false);
            RectTransform rootRt = _skinSelectorPanel.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(rootRt);

            Image modalBackdrop = _skinSelectorPanel.AddComponent<Image>();
            modalBackdrop.color = new Color(0.043f, 0.059f, 0.090f, 0.98f);

            Image headerBar = LobbyUiBuilder.CreateCyberPanel(
                _skinSelectorPanel.transform, "SkinModalHeader", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTop(headerBar.rectTransform, 0f, 1280f, 64f);
            headerBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerBar.rectTransform.sizeDelta = new Vector2(0f, 64f);

            RectTransform headerInner = LobbyUiBuilder.CreateHeaderInnerContainer(headerBar.transform, "SkinHeaderInner", 1280f, 64f);

            Button backBtn = LobbyUiBuilder.CreateCyberButton(
                headerInner, "SkinBackBtn", "← Quay lại",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(backBtn.GetComponent<RectTransform>(), 32f, -11f, 156f, 42f);
            backBtn.onClick.AddListener(CloseSkinSelector);

            TMP_Text headerTitle = LobbyUiBuilder.CreateTmpText(
                headerInner, "SkinModalTitle", "Chọn xe giao hàng", LobbyUiBuilder.FontModalTitle, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(headerTitle.rectTransform, 212f, -12f, 520f, 40f);

            Image walletPill = LobbyUiBuilder.CreateCyberPanel(headerInner, "SkinWalletPill", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(walletPill.rectTransform, -32f, -11f, 180f, 42f);
            _skinModalWalletText = LobbyUiBuilder.CreateWalletContent(
                walletPill, "WalletTxt", "0 xu", LobbyUiBuilder.FontBody, customTmpFont);

            RectTransform skinSafeContent = LobbyUiBuilder.CreateCenteredSafeFrame(_skinSelectorPanel.transform, "SkinSafeContent", 1280f, 720f);

            // Left Featured Bike Stage
            Image stagePanel = LobbyUiBuilder.CreateCyberPanel(
                skinSafeContent, "SkinFeaturedStage", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(stagePanel.rectTransform, 32f, -84f, 496f, 604f);

            _skinModalBrandTitle = LobbyUiBuilder.CreateTmpText(
                stagePanel.transform, "StageBrandTitle", "Xanh Điện", LobbyUiBuilder.FontModalTitle, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_skinModalBrandTitle.rectTransform, 24f, -22f, 448f, 36f);

            _skinModalBrandTagline = LobbyUiBuilder.CreateTmpText(
                stagePanel.transform, "StageBrandTagline", "Thuần điện xanh ngọc", LobbyUiBuilder.FontBody, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(_skinModalBrandTagline.rectTransform, 24f, -64f, 448f, 26f);

            Image previewBox = LobbyUiBuilder.CreateCyberPanel(stagePanel.transform, "StagePreviewBox", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTopLeft(previewBox.rectTransform, 24f, -104f, 448f, 364f);

            GameObject stageImgObj = new GameObject("StagePreviewImg");
            stageImgObj.transform.SetParent(previewBox.transform, false);
            _skinModalPreviewImage = stageImgObj.AddComponent<Image>();
            _skinModalPreviewImage.preserveAspect = true;
            _skinModalPreviewImage.raycastTarget = false;
            LobbyUiBuilder.StretchFill(_skinModalPreviewImage.rectTransform, 8f, 8f);

            GameObject stageAccent = new GameObject("StageAccent");
            stageAccent.transform.SetParent(previewBox.transform, false);
            _skinModalAccentBar = stageAccent.AddComponent<Image>();
            _skinModalAccentBar.raycastTarget = false;
            _skinModalAccentBar.color = LobbyUiBuilder.ElectricCyan;
            LobbyUiBuilder.PlaceBottomStretch(_skinModalAccentBar.rectTransform, 5f);

            TMP_Text stageHint = LobbyUiBuilder.CreateTmpText(
                stagePanel.transform, "StageHint",
                "Lựa chọn được lưu tự động",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.Center, FontStyles.Normal, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(stageHint.rectTransform, 24f, -486f, 448f, 26f);

            Button confirmBtn = LobbyUiBuilder.CreateCyberButton(
                stagePanel.transform, "ConfirmSkinBtn", "✓ Xác nhận",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontHeading, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(confirmBtn.GetComponent<RectTransform>(), 24f, -528f, 448f, 52f);
            confirmBtn.onClick.AddListener(CloseSkinSelector);

            // Right Fleet List (4 Bike Cards)
            _skinCards.Clear();
            const float cardW = 696f;
            const float cardH = 138f;
            const float cardGap = 17f;

            for (int i = 0; i < AllBrandOrder.Length; i++)
            {
                DriverBrandSkin brand = AllBrandOrder[i];
                float cardY = -84f - i * (cardH + cardGap);
                SkinCardWidgets card = LobbyUiBuilder.CreateSkinCard(
                    skinSafeContent,
                    brand,
                    552f,
                    cardY,
                    cardW,
                    cardH,
                    b => SelectSkinFromLobby(b),
                    customTmpFont);
                _skinCards.Add(card);
            }

            _skinSelectorPanel.SetActive(false);
        }

        private void OnContinueSavedRaceClicked()
        {
            _confirmResetPending = false;
            if (_gameManager != null && !isStandaloneLobbyScene)
            {
                if (!_gameManager.LoadMidRaceState())
                {
                    SetLobbyFeedback("Không tìm thấy dữ liệu ván đua hợp lệ!", LobbyUiBuilder.DangerRed);
                    RefreshMenuDynamic(force: true);
                }
                return;
            }

            SkinManager.AutoResumeSavedRaceOnGameplayLoad = true;
            if (!string.IsNullOrWhiteSpace(gameplaySceneName))
            {
                SceneManager.LoadScene(gameplaySceneName);
            }
        }

        private void OnResetSaveClicked()
        {
            if (_confirmResetPending)
            {
                if (_gameManager != null)
                {
                    _gameManager.ResetSaveData();
                }
                else
                {
                    CarUpgradeSystem upg = ResolveUpgradeSystem();
                    if (upg != null) upg.ResetProgress();
                    MidRaceSaveService mid = ResolveMidRaceSaveService();
                    if (mid != null) mid.ClearSavedRace();
                    ILeaderboardService lb = ResolveLeaderboardService();
                    if (lb != null) lb.ClearAll();
                    MapManager mm = ResolveMapManager();
                    if (mm != null) mm.ResetProgress();
                }
                _browsedMapIndex = _mapManager != null ? _mapManager.SelectedIndex : 0;
                _confirmResetPending = false;
                _mapFeedbackMsg = null;
                SetLobbyFeedback("Đã đặt lại toàn bộ dữ liệu lưu!", LobbyUiBuilder.SuccessGreen);
                RefreshMenu();
            }
            else
            {
                _confirmResetPending = true;
                RefreshMenuDynamic(force: true);
            }
        }

        private void AddDifficultyButton(Transform parent, float x, float y, float w, float h, DifficultyLevel level, string label)
        {
            Button btn = LobbyUiBuilder.CreateCyberButton(
                parent, $"Diff_{level}", label,
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, customTmpFont);
            LobbyUiBuilder.PlaceTopLeft(btn.GetComponent<RectTransform>(), x, y, w, h);
            _diffBtnImgs[level] = btn.GetComponent<Image>();
            _diffBtnLabels[level] = LobbyUiBuilder.GetPrimaryLabel(btn);
            btn.onClick.AddListener(() => SelectDifficultyFromLobby(level));
        }

        private Sprite ResolveBannerSprite()
        {
            if (customBannerSprite != null) return customBannerSprite;

            if (customBannerTexture != null)
            {
                return Sprite.Create(
                    customBannerTexture,
                    new Rect(0f, 0f, customBannerTexture.width, customBannerTexture.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
            }

            if (_generatedBannerSprite != null) return _generatedBannerSprite;

            const int bw = 128;
            const int bh = 32;
            Texture2D tex = new Texture2D(bw, bh, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] brandColors =
            {
                new Color(0.00f, 0.72f, 0.71f),
                new Color(0.93f, 0.30f, 0.18f),
                new Color(0.00f, 0.69f, 0.31f),
                new Color(0.96f, 0.50f, 0.13f)
            };

            for (int y = 0; y < bh; y++)
            {
                float v = y / (float)(bh - 1);
                for (int x = 0; x < bw; x++)
                {
                    float u = x / (float)(bw - 1);
                    int stripe = Mathf.Clamp(Mathf.FloorToInt(u * 4f), 0, 3);
                    Color baseDark = Color.Lerp(new Color(0.04f, 0.06f, 0.09f), new Color(0.10f, 0.13f, 0.18f), v);
                    Color accent = brandColors[stripe];
                    bool border = y < 3 || y >= bh - 3;
                    tex.SetPixel(x, y, border ? accent : Color.Lerp(baseDark, accent, 0.28f));
                }
            }

            tex.Apply();
            _generatedBannerSprite = Sprite.Create(tex, new Rect(0, 0, bw, bh), new Vector2(0.5f, 0.5f), 100f);
            return _generatedBannerSprite;
        }

        private void BuildGaragePanel()
        {
            _garageWidgets = GarageUiBuilder.BuildGaragePanel(
                _canvas.transform,
                AllUpgradeTypes,
                CloseGarageToLobby,
                TriggerPlay,
                OpenSkinSelector,
                type => TryBuyUpgradeFromGarage(type),
                customTmpFont);
            _garagePanel = _garageWidgets.RootPanel;
        }

        private void BuildLeaderboardModalPanel()
        {
            _leaderboardWidgets = LobbyUiBuilder.BuildLeaderboardPanel(
                _canvas.transform,
                CloseLeaderboardModal,
                SelectLeaderboardMode,
                customTmpFont);
            _leaderboardPanel = _leaderboardWidgets.RootPanel;

            if (_leaderboardWidgets.PlayerNameInput != null)
            {
                _leaderboardWidgets.PlayerNameInput.onSubmit.AddListener(_ =>
                    SubmitPlayerNameFromInput(_leaderboardWidgets.PlayerNameInput));
            }
            if (_leaderboardWidgets.SavePlayerNameBtn != null)
            {
                _leaderboardWidgets.SavePlayerNameBtn.onClick.AddListener(() =>
                    SubmitPlayerNameFromInput(_leaderboardWidgets.PlayerNameInput));
            }
        }

        private void EnsureLeaderboardMapTabsSynced(MapManager mm)
        {
            if (_leaderboardWidgets == null || _leaderboardWidgets.MapTabsContainer == null || mm == null) return;

            bool needsRebuild = _leaderboardWidgets.MapTabs.Count != mm.MapCount;
            if (!needsRebuild)
            {
                for (int i = 0; i < _leaderboardWidgets.MapTabs.Count; i++)
                {
                    TrackDefinition def = mm.GetMapAt(i);
                    if (def == null || _leaderboardWidgets.MapTabs[i].MapId != def.MapId)
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }

            if (!needsRebuild) return;

            for (int i = _leaderboardWidgets.MapTabsContainer.childCount - 1; i >= 0; i--)
            {
                DestroyUnityObject(_leaderboardWidgets.MapTabsContainer.GetChild(i).gameObject);
            }
            _leaderboardWidgets.MapTabs.Clear();

            int count = mm.MapCount;
            if (count <= 0) return;

            const float totalWidth = 800f;
            const float gap = 8f;
            float tabWidth = (totalWidth - gap * (count - 1)) / count;

            for (int i = 0; i < count; i++)
            {
                TrackDefinition def = mm.GetMapAt(i);
                if (def == null) continue;

                string mapId = def.MapId;
                string cleanLabel = LobbyUiBuilder.FormatCleanMapTabLabel(def.DisplayName);
                MapTabWidgets tab = LobbyUiBuilder.CreateMapTab(
                    _leaderboardWidgets.MapTabsContainer,
                    i,
                    mapId,
                    cleanLabel,
                    i * (tabWidth + gap),
                    tabWidth,
                    42f,
                    _ => SelectLeaderboardMap(mapId),
                    customTmpFont);
                _leaderboardWidgets.MapTabs.Add(tab);
            }
        }

        private void RefreshLeaderboardModal()
        {
            if (_leaderboardWidgets == null) return;

            SyncNameInputFields(ResolvePlayerName());
            MapManager mm = ResolveMapManager();
            EnsureLeaderboardMapTabsSynced(mm);

            if (string.IsNullOrWhiteSpace(_selectedLeaderboardMapId) && mm != null && mm.SelectedMap != null)
            {
                _selectedLeaderboardMapId = mm.SelectedMap.MapId;
            }
            else if (string.IsNullOrWhiteSpace(_selectedLeaderboardMapId))
            {
                _selectedLeaderboardMapId = "city_morning";
            }

            bool isClassic = _selectedLeaderboardMode == LeaderboardMode.ClassicRace;
            if (_leaderboardWidgets.ClassicModeBtnImg != null && _leaderboardWidgets.ClassicModeBtnLabel != null)
            {
                _leaderboardWidgets.ClassicModeBtnImg.color = isClassic ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.SurfaceHigh;
                _leaderboardWidgets.ClassicModeBtnLabel.color = isClassic ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary;
            }
            if (_leaderboardWidgets.PursuitModeBtnImg != null && _leaderboardWidgets.PursuitModeBtnLabel != null)
            {
                _leaderboardWidgets.PursuitModeBtnImg.color = !isClassic ? LobbyUiBuilder.DangerRed : LobbyUiBuilder.SurfaceHigh;
                _leaderboardWidgets.PursuitModeBtnLabel.color = !isClassic ? Color.white : LobbyUiBuilder.TextPrimary;
            }

            for (int i = 0; i < _leaderboardWidgets.MapTabs.Count; i++)
            {
                MapTabWidgets tab = _leaderboardWidgets.MapTabs[i];
                bool selected = string.Equals(tab.MapId, _selectedLeaderboardMapId, System.StringComparison.OrdinalIgnoreCase);
                tab.Bg.color = selected ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.SurfaceHigh;
                tab.Label.color = selected ? LobbyUiBuilder.OnCyan : LobbyUiBuilder.TextPrimary;
            }

            ILeaderboardService lb = ResolveLeaderboardService();
            CarUpgradeSystem upg = ResolveUpgradeSystem();
            ShipperRankInfo rankInfo = ShipperRankCalculator.CalculateCareerRank(
                upg != null ? upg.RacesWon : 0,
                upg != null ? upg.RacesPlayed : 0,
                lb != null ? lb.TotalRecordedRaces : 0,
                lb != null ? lb.TotalSGradeCount : 0,
                lb != null ? lb.BestPursuitDistanceMeters : 0f);

            if (_leaderboardWidgets.RankTitleText != null)
            {
                _leaderboardWidgets.RankTitleText.text = rankInfo.Title;
            }
            if (_leaderboardWidgets.RankPointsText != null)
            {
                _leaderboardWidgets.RankPointsText.text = $"{rankInfo.CareerPoints:N0} điểm";
            }

            if (_leaderboardWidgets.TableHeaderText != null)
            {
                _leaderboardWidgets.TableHeaderText.text = isClassic
                    ? "#<pos=6%>Tay đua<pos=34%>Tổng thời gian<pos=58%>Vòng nhanh<pos=89%>Xếp hạng"
                    : "#<pos=6%>Tay đua<pos=34%>Quãng đường<pos=58%>Truy nã • Đá<pos=89%>Xếp hạng";
            }

            IReadOnlyList<HighScoreEntry> entries = lb != null
                ? lb.GetTopEntries(_selectedLeaderboardMode, _selectedLeaderboardMapId, LeaderboardService.MaxEntriesPerMap)
                : System.Array.Empty<HighScoreEntry>();
            string latestId = lb != null ? lb.LatestEntryId : string.Empty;

            _activeLeaderboardRowCount = Mathf.Min(entries.Count, _leaderboardWidgets.Rows.Count);
            if (_leaderboardWidgets.EmptyStateText != null)
            {
                _leaderboardWidgets.EmptyStateText.gameObject.SetActive(_activeLeaderboardRowCount == 0);
            }

            for (int i = 0; i < _leaderboardWidgets.Rows.Count; i++)
            {
                LeaderboardRowWidgets row = _leaderboardWidgets.Rows[i];
                bool active = i < _activeLeaderboardRowCount;
                row.RowBg.gameObject.SetActive(active);
                if (!active) continue;

                HighScoreEntry entry = entries[i];
                bool isLatest = !string.IsNullOrEmpty(latestId) &&
                                string.Equals(entry.entryId, latestId, System.StringComparison.Ordinal);

                row.RowBg.color = isLatest
                    ? new Color(0.08f, 0.25f, 0.30f, 0.98f)
                    : (i == 0 ? new Color(0.14f, 0.19f, 0.27f, 0.98f) : LobbyUiBuilder.SurfaceContainer);

                if (isClassic)
                {
                    string totalStr = RaceHUD.FormatTime(entry.finishTime);
                    string bestStr = entry.bestLapTime > 0f ? RaceHUD.FormatTime(entry.bestLapTime) : "--:--.--";
                    row.RowText.text = $"{i + 1}.<pos=6%>{entry.racerName}<pos=34%>{totalStr}<pos=58%>{bestStr}";
                }
                else
                {
                    int distMeters = Mathf.RoundToInt(Mathf.Max(0f, entry.distanceSurvivedMeters));
                    int stars = Mathf.Clamp(entry.maxWantedStars, 1, 3);
                    row.RowText.text = $"{i + 1}.<pos=6%>{entry.racerName}<pos=34%>{distMeters:N0} m<pos=58%>{stars}★ • {entry.policeKicksCount} đá";
                }

                row.RowText.color = isLatest
                    ? LobbyUiBuilder.SafetyAmber
                    : (i == 0 ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.TextPrimary);

                if (row.NewBadgeText != null)
                {
                    row.NewBadgeText.gameObject.SetActive(isLatest);
                }

                string grade = string.IsNullOrWhiteSpace(entry.grade) ? "C" : entry.grade.Trim();
                if (row.GradeBadgeText != null && row.GradeBadgeBg != null)
                {
                    row.GradeBadgeText.text = $"Hạng {grade}";
                    if (grade == "S")
                    {
                        row.GradeBadgeBg.color = LobbyUiBuilder.SafetyAmber;
                        row.GradeBadgeText.color = LobbyUiBuilder.OnAmber;
                    }
                    else if (grade == "A")
                    {
                        row.GradeBadgeBg.color = LobbyUiBuilder.ElectricCyan;
                        row.GradeBadgeText.color = LobbyUiBuilder.OnCyan;
                    }
                    else if (grade == "B")
                    {
                        row.GradeBadgeBg.color = LobbyUiBuilder.SuccessGreen;
                        row.GradeBadgeText.color = LobbyUiBuilder.OnCyan;
                    }
                    else
                    {
                        row.GradeBadgeBg.color = LobbyUiBuilder.SurfaceHigh;
                        row.GradeBadgeText.color = LobbyUiBuilder.TextPrimary;
                    }
                }
            }
        }

        private static void DestroyUnityObject(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
