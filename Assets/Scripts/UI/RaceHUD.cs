using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RacingGame
{
    /// <summary>
    /// HUD 4 góc gọn gàng, 100% thuần Việt (uGUI + TextMeshPro):
    /// - Góc trên trái: thanh thao tác nhanh & bảng xếp hạng
    /// - Giữa trên: thứ hạng / mức truy nã & thông báo ngắn
    /// - Góc trên phải: bản đồ đường đua thu nhỏ
    /// - Góc dưới trái: đồng hồ vòng tua, tốc độ km/h, cấp số, trạng thái mặt đường
    /// - Góc dưới phải: số vòng / quãng đường, đồng hồ & vòng nhanh nhất
    /// - Trung tâm (ẩn khi không kích hoạt): đếm ngược 3..2..1, cảnh báo ngược chiều, bảng kết quả.
    /// Tuân thủ strict Observer unsubscribe trong OnDisable/OnDestroy và zero-AutoSize trên bộ đếm chạy từng frame.
    /// </summary>
    public class RaceHUD : MonoBehaviour
    {
        private const int RpmSegmentCount = 12;
        private const float MinimapSizePx = 148f;
        private const float SafeMarginX = 24f;
        private const float SafeMarginY = 20f;

        [SerializeField] private float lapMessageDuration = 2.4f;

        private GameManager _gameManager;
        private Car _player;
        private LapCheckpointManager _lapManager;
        private WaypointTrack _track;
        private TrackObstacleSystem _boundObstacleSystem;
        private PoliceChaseController _boundPoliceController;
        private WantedPursuitModeRule _boundWantedRule;
        private VehicleDurabilityModel _boundDurability;
        private bool _isBound;
        private bool _isSubscribed;

        private Canvas _canvas;
        private GameObject _hudRoot;

        // Top-Center Rank / Wanted Pursuit & Flash Banner
        private GameObject _rankShieldPanel;
        private TMP_Text _rankText;
        private Image _rankBadgeBg;
        private TMP_Text _rankStatusText;
        private GameObject _wantedHudPanel;
        private TMP_Text _wantedStarsText;
        private Image _wantedHeatBadgeBg;
        private TMP_Text _wantedHeatBadgeText;
        private GameObject _bustWarningPanel;
        private Image _bustWarningBg;
        private Image _bustBarFill;
        private TMP_Text _bustWarningText;
        private GameObject _flashBannerPanel;
        private Image _flashBannerAccentStrip;
        private TMP_Text _flashBannerText;
        private float _flashUntil;
        private float _flashStartTime;
        private float _policeEngagedBannerUntil;
        private int _cachedWantedLevel = 1;
        private float _cachedBustProgress;
        private int _cachedPoliceHitsTaken;
        private bool _hasPursuitResult;
        private PursuitResult _lastPursuitResult;

        // Bottom-Left Cockpit Cluster
        private RectTransform _needleRect;
        private TMP_Text _lcdSpeedText;
        private TMP_Text _lcdGearText;
        private Image _trackStateBadgeBg;
        private TMP_Text _trackStateText;
        private Image _durabilityBarFill;
        private TMP_Text _durabilityValueText;
        private readonly List<Image> _rpmSegments = new List<Image>(RpmSegmentCount);
        private float _needleAngleSmoothed;

        // Bottom-Right Timer & Lap / Distance
        private TMP_Text _lapCaptionText;
        private TMP_Text _lapBottomText;
        private TMP_Text _timerCaptionText;
        private TMP_Text _timerBottomText;
        private TMP_Text _bestLapLabelText;
        private TMP_Text _bestLapBottomText;

        // Top-Left Leaderboard & Buttons
        private readonly List<TMP_Text> _rankingRows = new List<TMP_Text>();
        private RectTransform _rankingBoxRect;
        private TMP_Text _racerCountText;
        private TMP_Text _muteBtnLabel;

        // Top-Right Minimap
        private RawImage _minimapImg;
        private RectTransform _minimapRect;
        private TMP_Text _minimapTrackLenText;
        private Vector2 _mapMin;
        private float _mapMaxDim = 1f;
        private readonly List<Image> _mapDots = new List<Image>();
        private readonly List<Car> _fallbackCars = new List<Car>();

        // Center Overlays
        private GameObject _countdownPanel;
        private TMP_Text _countdownText;
        private TMP_Text _countdownSubText;
        private GameObject _wrongWayPanel;
        private TMP_Text _wrongWayText;

        // Post-Race Results Panel
        private GameObject _resultsPanel;
        private TMP_Text _resultsTitleText;
        private Image _resultsRecordBadgeBg;
        private TMP_Text _resultsRecordBadgeText;
        private TMP_Text _resultsTableHeaderText;
        private readonly List<Image> _resultRowBgs = new List<Image>();
        private readonly List<TMP_Text> _resultRows = new List<TMP_Text>();
        private TMP_Text _prizeText;
        private Button _resultsRetryBtn;
        private Button _resultsGarageBtn;
        private Button _resultsMenuBtn;

        private static readonly string[] GearLabels = { "Số 1", "Số 2", "Số 3", "Số 4", "Số 5", "Số 6" };
        private static readonly string[] WantedStarStrings = { "★☆☆", "★★☆", "★★★" };
        private static readonly string[] WantedStarRichStrings =
        {
            "★<color=#4A5A70>☆☆</color>",
            "★★<color=#4A5A70>☆</color>",
            "★★★"
        };
        private static readonly string[] WantedLevelLabels = { "Cấp 1", "Cấp 2", "Cấp 3" };
        private static readonly string[] CountdownStrings = { "1", "2", "3", "4", "5" };
        private static readonly string[] RankLabels = BuildRankLabels();
        private static readonly string[] SpeedStrings = BuildSpeedStrings();
        private static readonly string[] PercentStrings = BuildPercentStrings();
        private readonly char[] _timerCharBuffer = new char[8];
        private bool _hasTimerBufferWritten;

        private int _lastCountdownWhole = -1;
        private float _countdownPopTimer;

        // Dirty-check caches preventing per-frame string allocations & Canvas rebuilds
        private int _lastDisplayedKmh = int.MinValue;
        private int _lastDisplayedGear = -1;
        private int _lastTrackStateCode = -1;
        private int _lastLitRpmCount = -1;
        private int _lastDisplayedRank = int.MinValue;
        private int _lastDisplayedLap = -1;
        private int _lastDisplayedTotalLaps = -1;
        private int _lastDisplayedBestLapCentis = -2;
        private int _lastDisplayedTimerCentis = -1;
        private int _lastDisplayedMuteState = -1;
        private int _lastDisplayedRacerCount = -1;
        private int _lastRankingBoxRowCount = -1;
        private int _lastDisplayedModeCode = -1;
        private int _lastDisplayedWantedLevel = -1;
        private int _lastDisplayedDistanceMeters = -1;
        private int _lastDisplayedPoliceHitsTaken = -1;
        private int _lastDisplayedDurabilityPct = -1;
        private int _lastDurabilityColorBand = -1;
        private float _nextLeaderboardRefreshTime = -1f;
        private readonly List<string> _lastRankingRowTexts = new List<string>();

        private bool IsWantedPursuitMode => _gameManager != null && _gameManager.SelectedMode == GameModeType.WantedPursuit;

        public Canvas HudCanvas => _canvas;
        public GameObject HudRoot => _hudRoot;
        public GameObject ResultsPanel => _resultsPanel;
        public bool IsSubscribed => _isSubscribed;
        public string CurrentRankText => _rankText != null ? _rankText.text : string.Empty;
        public string CurrentSpeedText => _lcdSpeedText != null ? _lcdSpeedText.text : string.Empty;
        public string CurrentGearText => _lcdGearText != null ? _lcdGearText.text : string.Empty;
        public string CurrentTrackStateText => _trackStateText != null ? _trackStateText.text : string.Empty;
        public string CurrentLapText => _lapBottomText != null ? _lapBottomText.text : string.Empty;
        public string CurrentTimerText => _timerBottomText != null
            ? (_hasTimerBufferWritten ? new string(_timerCharBuffer) : _timerBottomText.text)
            : string.Empty;
        public string CurrentFlashText => _flashBannerText != null ? _flashBannerText.text : string.Empty;
        public string CurrentPrizeText => _prizeText != null ? _prizeText.text : string.Empty;
        public bool IsWantedHudVisible => _wantedHudPanel != null && _wantedHudPanel.activeSelf;
        public bool IsLeaderboardVisible => _rankingBoxRect != null && _rankingBoxRect.gameObject.activeSelf;
        public string CurrentWantedStarsText => _wantedStarsText != null
            ? WantedStarStrings[Mathf.Clamp(_cachedWantedLevel - 1, 0, WantedStarStrings.Length - 1)]
            : string.Empty;
        public bool IsBustWarningVisible => _bustWarningPanel != null && _bustWarningPanel.activeSelf;
        public string CurrentBustWarningText => _bustWarningText != null ? _bustWarningText.text : string.Empty;
        public string CurrentResultsTitleText => _resultsTitleText != null ? _resultsTitleText.text : string.Empty;
        public bool IsFlashVisible => _flashBannerPanel != null && _flashBannerPanel.activeSelf;
        public bool IsCountdownVisible => _countdownPanel != null && _countdownPanel.activeSelf;
        public bool IsWrongWayVisible => _wrongWayPanel != null && _wrongWayPanel.activeSelf;
        public bool IsResultsVisible => _resultsPanel != null && _resultsPanel.activeSelf;
        public int LeaderboardRowCount => _rankingRows.Count;
        public int ResultRowCount => _resultRows.Count;
        public int MinimapDotCount => _mapDots.Count;
        public Button ResultsRetryButton => _resultsRetryBtn;
        public Button ResultsGarageButton => _resultsGarageBtn;
        public Button ResultsMenuButton => _resultsMenuBtn;
        public float DisplayedDurabilityFill => _durabilityBarFill != null ? _durabilityBarFill.rectTransform.anchorMax.x : 0f;
        public string CurrentDurabilityText => _durabilityValueText != null ? _durabilityValueText.text : string.Empty;
        public bool IsDurabilityBarVisible => _durabilityBarFill != null && _durabilityBarFill.gameObject.activeInHierarchy;
        public bool IsResultsBadgeVisible => _resultsRecordBadgeBg != null && _resultsRecordBadgeBg.gameObject.activeSelf;
        public string CurrentResultsBadgeText => _resultsRecordBadgeText != null ? _resultsRecordBadgeText.text : string.Empty;

        private static string[] BuildRankLabels()
        {
            string[] labels = new string[17];
            labels[0] = "--";
            for (int i = 1; i < labels.Length; i++)
            {
                labels[i] = $"#{i}";
            }
            return labels;
        }

        private static string[] BuildSpeedStrings()
        {
            string[] cache = new string[451];
            for (int i = 0; i < cache.Length; i++)
            {
                cache[i] = i.ToString("000");
            }
            return cache;
        }

        private static string[] BuildPercentStrings()
        {
            string[] cache = new string[101];
            for (int i = 0; i < cache.Length; i++)
            {
                cache[i] = $"{i}%";
            }
            return cache;
        }

        public void Bind(
            GameManager gameManager,
            Car player,
            LapCheckpointManager lapManager,
            WaypointTrack track,
            TrackObstacleSystem obstacleSystemOverride = null)
        {
            Unsubscribe();
            _gameManager = gameManager;
            _player = player;
            _lapManager = lapManager;
            _track = track;
            _boundObstacleSystem = obstacleSystemOverride != null
                ? obstacleSystemOverride
                : (_gameManager != null
                    ? (_gameManager.ObstacleSystem != null
                        ? _gameManager.ObstacleSystem
                        : _gameManager.GetComponent<TrackObstacleSystem>())
                    : null);
            _isBound = true;
            ResetHudDirtyCaches();

            EnsureBuilt();
            if (isActiveAndEnabled)
            {
                Subscribe();
            }

            RebuildMinimapTexture();
            ClearMessage();
        }

        private void ResetHudDirtyCaches()
        {
            _lastDisplayedKmh = int.MinValue;
            _lastDisplayedGear = -1;
            _lastTrackStateCode = -1;
            _lastLitRpmCount = -1;
            _lastDisplayedRank = int.MinValue;
            _lastDisplayedLap = -1;
            _lastDisplayedTotalLaps = -1;
            _lastDisplayedBestLapCentis = -2;
            _lastDisplayedTimerCentis = -1;
            _lastDisplayedMuteState = -1;
            _lastDisplayedRacerCount = -1;
            _lastRankingBoxRowCount = -1;
            _lastDisplayedModeCode = -1;
            _lastDisplayedWantedLevel = -1;
            _lastDisplayedDistanceMeters = -1;
            _lastDisplayedPoliceHitsTaken = -1;
            _lastDisplayedDurabilityPct = -1;
            _lastDurabilityColorBand = -1;
            _nextLeaderboardRefreshTime = -1f;
            _policeEngagedBannerUntil = 0f;
            _cachedWantedLevel = 1;
            _cachedBustProgress = 0f;
            _cachedPoliceHitsTaken = 0;
            _hasPursuitResult = false;
            _lastPursuitResult = default;
            _lastRankingRowTexts.Clear();
        }

        public void ClearMessage()
        {
            _flashUntil = 0f;
            if (_flashBannerPanel != null)
            {
                _flashBannerPanel.SetActive(false);
            }
        }

        public void RefreshHudImmediate(GameFlowState? stateOverride = null)
        {
            EnsureBuilt();
            GameFlowState state = stateOverride ?? (_gameManager != null ? _gameManager.CurrentFlowState : GameFlowState.Racing);
            if (_hudRoot != null)
            {
                bool visible = state != GameFlowState.MainMenu && state != GameFlowState.UpgradeShop;
                if (_hudRoot.activeSelf != visible)
                {
                    _hudRoot.SetActive(visible);
                }
            }
            if (_player != null)
            {
                UpdateDashboardCluster(force: true);
            }
            UpdateTopCenterRank(force: true);
            UpdateWantedHudCluster(force: true);
            UpdateBottomRightStatus(force: true);
            UpdateLeaderboardAndButtons(force: true);
            UpdateMinimapDots();

            UpdateStateOverlays(state);
            if (state == GameFlowState.Finished && _resultsPanel != null && _resultsPanel.activeSelf)
            {
                RefreshResultsPanel();
            }
        }

        private void OnEnable()
        {
            if (_isBound && !_isSubscribed)
            {
                Subscribe();
            }
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            Unsubscribe();
            if (!_isBound) return;

            bool attachedAny = false;

            if (_lapManager != null)
            {
                _lapManager.LapCompleted += HandleLapCompleted;
                _lapManager.RacerFinished += HandleRacerFinished;
                attachedAny = true;
            }

            if (_gameManager != null)
            {
                _gameManager.RacerKicked += HandleRacerKicked;
                _gameManager.PlayerRecoveredToTrack += HandlePlayerRecovered;
                _gameManager.GameModeChanged += HandleGameModeChanged;
                attachedAny = true;
            }

            if (_boundObstacleSystem == null && _gameManager != null && _gameManager.ObstacleSystem != null)
            {
                _boundObstacleSystem = _gameManager.ObstacleSystem;
            }

            if (_boundObstacleSystem != null)
            {
                _boundObstacleSystem.ObstacleHit += HandleObstacleHit;
                attachedAny = true;
            }

            _boundPoliceController = _gameManager != null ? _gameManager.PoliceController : null;
            if (_boundPoliceController != null)
            {
                _boundPoliceController.PoliceEngaged += HandlePoliceEngaged;
                attachedAny = true;
            }

            _boundWantedRule = _gameManager != null ? _gameManager.ActiveModeRule as WantedPursuitModeRule : null;
            if (_boundWantedRule != null)
            {
                _boundWantedRule.WantedLevelChanged += HandleWantedLevelChanged;
                _boundWantedRule.BustProgressChanged += HandleBustProgressChanged;
                _boundWantedRule.PlayerHitByPolice += HandlePlayerHitByPolice;
                _boundWantedRule.PursuitEnded += HandlePursuitEnded;
                _cachedWantedLevel = _boundWantedRule.WantedLevel;
                _cachedBustProgress = _boundWantedRule.BustProgress;
                _cachedPoliceHitsTaken = _boundWantedRule.PoliceHitsTaken;
                attachedAny = true;
            }

            _boundDurability = _player != null ? _player.Durability : null;
            if (_boundDurability != null)
            {
                _boundDurability.DurabilityChanged += HandleDurabilityChanged;
                _boundDurability.VehicleWrecked += HandlePlayerVehicleWrecked;
                attachedAny = true;
            }

            _isSubscribed = attachedAny;
        }

        private void Unsubscribe()
        {
            if (_lapManager != null)
            {
                _lapManager.LapCompleted -= HandleLapCompleted;
                _lapManager.RacerFinished -= HandleRacerFinished;
            }

            if (_gameManager != null)
            {
                _gameManager.RacerKicked -= HandleRacerKicked;
                _gameManager.PlayerRecoveredToTrack -= HandlePlayerRecovered;
                _gameManager.GameModeChanged -= HandleGameModeChanged;
                if (_gameManager.ObstacleSystem != null)
                {
                    _gameManager.ObstacleSystem.ObstacleHit -= HandleObstacleHit;
                }
            }

            if (_boundObstacleSystem != null)
            {
                _boundObstacleSystem.ObstacleHit -= HandleObstacleHit;
            }

            if (_boundPoliceController != null)
            {
                _boundPoliceController.PoliceEngaged -= HandlePoliceEngaged;
                _boundPoliceController = null;
            }

            if (_boundWantedRule != null)
            {
                _boundWantedRule.WantedLevelChanged -= HandleWantedLevelChanged;
                _boundWantedRule.BustProgressChanged -= HandleBustProgressChanged;
                _boundWantedRule.PlayerHitByPolice -= HandlePlayerHitByPolice;
                _boundWantedRule.PursuitEnded -= HandlePursuitEnded;
                _boundWantedRule = null;
            }

            if (_boundDurability != null)
            {
                _boundDurability.DurabilityChanged -= HandleDurabilityChanged;
                _boundDurability.VehicleWrecked -= HandlePlayerVehicleWrecked;
                _boundDurability = null;
            }

            _isSubscribed = false;
        }

        private void HandleObstacleHit(Car car, TrackObstacle obstacle)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (car != _player || obstacle == null) return;
            bool isHazard = obstacle.IsSurfaceHazard ||
                            obstacle.Kind == ObstacleKind.Pothole ||
                            obstacle.Kind == ObstacleKind.OilSlick;
            string msg = isHazard
                ? "Va chạm mặt đường — giảm tốc!"
                : "Va chạm chướng ngại vật!";
            ShowFlash(msg, LobbyUiBuilder.DangerRed, isHazard ? 0.75f : 1.0f);
        }

        private void HandleLapCompleted(RacerProgress progress)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (progress == null || progress.Car != _player || progress.IsFinished || _lapManager == null) return;
            ShowFlash(
                $"Vòng {progress.CompletedLaps}/{_lapManager.TotalLaps} — {FormatTime(progress.LastLapTime)}",
                LobbyUiBuilder.SafetyAmber);
        }

        private void HandleRacerFinished(RacerProgress progress)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (progress == null || progress.Car != _player) return;
            ShowFlash($"Về đích! Hạng {progress.FinishPosition}", LobbyUiBuilder.SuccessGreen);
        }

        private void HandleRacerKicked(Car attacker, Car target, Vector2 hitPos)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (attacker == _player)
            {
                string targetName = target != null ? target.RacerName : "đối thủ";
                ShowFlash($"Đá trúng {targetName}!", LobbyUiBuilder.SafetyAmber, 1.1f);
            }
            else if (target == _player)
            {
                ShowFlash("Bị đối thủ đá!", LobbyUiBuilder.DangerRed, 1.0f);
            }
        }

        private void HandlePlayerRecovered(Car recoveredCar)
        {
            if (this == null || !isActiveAndEnabled) return;
            if (recoveredCar != _player) return;
            ShowFlash("Đã đưa xe về đường đua!", LobbyUiBuilder.ElectricCyan, 1.25f);
        }

        private void HandleGameModeChanged(GameModeType mode)
        {
            if (this == null || !isActiveAndEnabled) return;
            ResetHudDirtyCaches();
            if (_isBound)
            {
                Subscribe();
            }
            UpdateTopCenterRank(force: true);
            UpdateWantedHudCluster(force: true);
            UpdateBottomRightStatus(force: true);
        }

        private void HandlePoliceEngaged(Car copCar)
        {
            if (this == null || !isActiveAndEnabled || copCar == null) return;
            _policeEngagedBannerUntil = Time.unscaledTime + 4.0f;
            if (IsWantedPursuitMode && Time.unscaledTime >= _flashUntil)
            {
                ShowFlash("Cảnh sát đang áp sát!", LobbyUiBuilder.DangerRed, 1.5f);
            }
        }

        private void HandleWantedLevelChanged(int newLevel)
        {
            if (this == null || !isActiveAndEnabled) return;
            _cachedWantedLevel = Mathf.Clamp(newLevel, 1, 3);
            UpdateWantedHudCluster(force: true);
            ShowFlash($"TRUY NÃ CẤP {_cachedWantedLevel}★ — CẢNH SÁT TĂNG VIỆN!", LobbyUiBuilder.DangerRed, 2.6f);
        }

        private void HandleBustProgressChanged(float progress)
        {
            if (this == null || !isActiveAndEnabled) return;
            _cachedBustProgress = Mathf.Clamp01(progress);
            UpdateWantedHudCluster(force: true);
        }

        private void HandlePlayerHitByPolice(int hitsTaken, int maxHits)
        {
            if (this == null || !isActiveAndEnabled) return;
            _cachedPoliceHitsTaken = Mathf.Max(0, hitsTaken);
            UpdateBottomRightStatus(force: true);
            string msg = hitsTaken >= maxHits
                ? $"THẤT BẠI! BỊ CẢNH SÁT ĐÁ {hitsTaken}/{maxHits} LẦN!"
                : $"BỊ CẢNH SÁT ĐÁ! ({hitsTaken}/{maxHits})";
            ShowFlash(msg, LobbyUiBuilder.DangerRed, 2.2f);
        }

        private void HandlePursuitEnded(PursuitResult result)
        {
            if (this == null || !isActiveAndEnabled) return;
            _lastPursuitResult = result;
            _hasPursuitResult = true;
            _cachedBustProgress = result.IsBusted ? 1f : _cachedBustProgress;
            UpdateWantedHudCluster(force: true);
            if (_resultsPanel != null && _resultsPanel.activeSelf)
            {
                RefreshResultsPanel();
            }
        }

        private void HandleDurabilityChanged(float current, float max)
        {
            if (this == null || !isActiveAndEnabled) return;
            UpdateDurabilityGauge(force: true);
        }

        private void HandlePlayerVehicleWrecked()
        {
            if (this == null || !isActiveAndEnabled) return;
            UpdateDurabilityGauge(force: true);
            ShowFlash("XE HỎNG HOÀN TOÀN!", LobbyUiBuilder.DangerRed, 2.5f);
        }

        private void ShowFlash(string msg, Color color, float duration = -1f)
        {
            if (_flashBannerPanel == null || _flashBannerText == null) return;
            _flashBannerText.text = msg;
            _flashBannerText.color = color;
            if (_flashBannerAccentStrip != null)
            {
                _flashBannerAccentStrip.color = color;
            }
            _flashBannerPanel.SetActive(true);
            _flashStartTime = Time.unscaledTime;
            _flashUntil = Time.unscaledTime + (duration > 0f ? duration : lapMessageDuration);
        }

        private void Update()
        {
            if (_hudRoot == null || _gameManager == null || _player == null) return;

            GameFlowState state = _gameManager.CurrentFlowState;
            bool visible = state != GameFlowState.MainMenu && state != GameFlowState.UpgradeShop;
            if (_hudRoot.activeSelf != visible)
            {
                _hudRoot.SetActive(visible);
            }
            if (!visible) return;

            UpdateDashboardCluster(force: false);
            UpdateTopCenterRank(force: false);
            UpdateWantedHudCluster(force: false);
            UpdateBottomRightStatus(force: false);
            UpdateLeaderboardAndButtons(force: false);
            UpdateMinimapDots();
            UpdateStateOverlays(state);
        }

        private void UpdateDashboardCluster(bool force = false)
        {
            if (_player == null || _player.Physics == null) return;

            float absSpeed = Mathf.Abs(_player.Physics.ForwardSpeed);
            int kmh = Mathf.RoundToInt(Mathf.Abs(_player.Physics.SpeedKmh));
            float speedNorm = Mathf.Clamp01(absSpeed / Mathf.Max(1f, _player.Physics.MaxSpeed));

            if (_lcdSpeedText != null && (force || kmh != _lastDisplayedKmh))
            {
                _lastDisplayedKmh = kmh;
                _lcdSpeedText.text = (kmh >= 0 && kmh < SpeedStrings.Length)
                    ? SpeedStrings[kmh]
                    : kmh.ToString("000");
            }

            if (_lcdGearText != null)
            {
                int gear = Mathf.Clamp(1 + Mathf.FloorToInt(speedNorm * 5.9f), 1, 6);
                if (force || gear != _lastDisplayedGear)
                {
                    _lastDisplayedGear = gear;
                    _lcdGearText.text = GearLabels[gear - 1];
                }
            }

            if (_trackStateText != null)
            {
                bool isCountdown = _gameManager != null && _gameManager.CurrentFlowState == GameFlowState.Countdown;
                bool policeNear = !isCountdown &&
                                  (Time.unscaledTime < _policeEngagedBannerUntil || _cachedBustProgress > 0.001f);
                int stateCode = !_player.IsOnTrack ? 1 : (policeNear ? 2 : 0);

                if (force || stateCode != _lastTrackStateCode)
                {
                    _lastTrackStateCode = stateCode;
                    if (stateCode == 1)
                    {
                        _trackStateText.text = "Lệch đường!";
                        _trackStateText.color = Color.white;
                        if (_trackStateBadgeBg != null) _trackStateBadgeBg.color = new Color(0.72f, 0.14f, 0.16f, 0.96f);
                    }
                    else if (stateCode == 2)
                    {
                        _trackStateText.text = "Cảnh sát đuổi!";
                        _trackStateText.color = Color.white;
                    }
                    else
                    {
                        _trackStateText.text = "Trên đường";
                        _trackStateText.color = LobbyUiBuilder.SuccessGreen;
                        if (_trackStateBadgeBg != null) _trackStateBadgeBg.color = LobbyUiBuilder.SurfaceContainer;
                    }
                }

                if (stateCode == 2 && _trackStateBadgeBg != null)
                {
                    bool redPhase = _gameManager != null && _gameManager.PoliceController != null
                        ? _gameManager.PoliceController.IsSirenRedPhase
                        : (Mathf.FloorToInt(Time.unscaledTime * 8f) % 2 == 0);
                    _trackStateBadgeBg.color = redPhase
                        ? new Color(0.72f, 0.13f, 0.16f, 0.96f)
                        : new Color(0.11f, 0.30f, 0.72f, 0.96f);
                }
            }

            float rpmNorm = Mathf.Clamp01((speedNorm * 0.85f) + (_player.LastInput.throttle * 0.15f));
            if (_needleRect != null)
            {
                float targetAngle = Mathf.Lerp(130f, -130f, rpmNorm);
                float dt = Time.deltaTime;
                _needleAngleSmoothed = dt > 0f
                    ? Mathf.Lerp(_needleAngleSmoothed, targetAngle, 1f - Mathf.Exp(-14f * dt))
                    : targetAngle;
                _needleRect.localRotation = Quaternion.Euler(0f, 0f, _needleAngleSmoothed);
            }

            if (_rpmSegments.Count > 0)
            {
                int litCount = Mathf.RoundToInt(rpmNorm * _rpmSegments.Count);
                if (force || litCount != _lastLitRpmCount)
                {
                    _lastLitRpmCount = litCount;
                    for (int i = 0; i < _rpmSegments.Count; i++)
                    {
                        if (i < litCount)
                        {
                            _rpmSegments[i].color = i >= 10
                                ? LobbyUiBuilder.DangerRed
                                : (i >= 7 ? LobbyUiBuilder.SafetyAmber : LobbyUiBuilder.ElectricCyan);
                        }
                        else
                        {
                            _rpmSegments[i].color = LobbyUiBuilder.SurfaceContainer;
                        }
                    }
                }
            }

            UpdateDurabilityGauge(force);
        }

        private void UpdateDurabilityGauge(bool force = false)
        {
            if (_player == null) return;

            float norm = _player.NormalizedDurability;
            int pct = Mathf.Clamp(Mathf.RoundToInt(norm * 100f), 0, 100);
            int colorBand = pct >= 60 ? 0 : (pct >= 30 ? 1 : 2);

            if (_durabilityBarFill != null)
            {
                if (force || pct != _lastDisplayedDurabilityPct)
                {
                    _durabilityBarFill.rectTransform.anchorMax = new Vector2(norm, 1f);
                }

                if (colorBand == 2)
                {
                    float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 10f);
                    Color c = LobbyUiBuilder.DangerRed;
                    c.a = blink;
                    _durabilityBarFill.color = c;
                }
                else if (force || colorBand != _lastDurabilityColorBand)
                {
                    _durabilityBarFill.color = colorBand == 0
                        ? LobbyUiBuilder.ElectricCyan
                        : LobbyUiBuilder.SafetyAmber;
                }
            }

            if (_durabilityValueText != null &&
                (force || pct != _lastDisplayedDurabilityPct || colorBand != _lastDurabilityColorBand))
            {
                _durabilityValueText.text = PercentStrings[pct];
                _durabilityValueText.color = colorBand == 2
                    ? LobbyUiBuilder.DangerRed
                    : (colorBand == 1 ? LobbyUiBuilder.SafetyAmber : LobbyUiBuilder.ElectricCyan);
            }

            _lastDisplayedDurabilityPct = pct;
            _lastDurabilityColorBand = colorBand;
        }

        private void UpdateTopCenterRank(bool force = false)
        {
            bool isWanted = IsWantedPursuitMode;
            if (_rankShieldPanel != null && _rankShieldPanel.activeSelf == isWanted)
            {
                _rankShieldPanel.SetActive(!isWanted);
            }
            if (isWanted) return;

            if (_rankText == null || _lapManager == null) return;
            int pos = _lapManager.GetPosition(_player);
            if (!force && pos == _lastDisplayedRank) return;
            _lastDisplayedRank = pos;

            _rankText.text = FormatRank(pos);
            _rankText.color = pos == 1 ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.SafetyAmber;

            if (_rankStatusText != null && _rankBadgeBg != null)
            {
                if (pos == 1)
                {
                    _rankStatusText.text = "Dẫn đầu";
                    _rankBadgeBg.color = LobbyUiBuilder.SafetyAmber;
                    _rankStatusText.color = LobbyUiBuilder.OnAmber;
                }
                else
                {
                    int totalRacers = _lapManager != null ? _lapManager.GetRanking().Count : 0;
                    _rankStatusText.text = (pos > 0 && totalRacers > 0) ? $"{pos}/{totalRacers}" : "Đang đua";
                    _rankBadgeBg.color = LobbyUiBuilder.SurfaceHigh;
                    _rankStatusText.color = LobbyUiBuilder.TextPrimary;
                }
            }
        }

        private void UpdateWantedHudCluster(bool force = false)
        {
            bool isWanted = IsWantedPursuitMode;
            if (_wantedHudPanel != null && _wantedHudPanel.activeSelf != isWanted)
            {
                _wantedHudPanel.SetActive(isWanted);
            }

            WantedPursuitModeRule rule = ResolveWantedRule();
            int wantedLevel = rule != null ? Mathf.Clamp(rule.WantedLevel, 1, 3) : Mathf.Clamp(_cachedWantedLevel, 1, 3);
            float bustProgress = rule != null ? Mathf.Clamp01(rule.BustProgress) : Mathf.Clamp01(_cachedBustProgress);
            _cachedWantedLevel = wantedLevel;
            _cachedBustProgress = bustProgress;

            if (isWanted && (force || wantedLevel != _lastDisplayedWantedLevel))
            {
                _lastDisplayedWantedLevel = wantedLevel;
                if (_wantedStarsText != null)
                {
                    _wantedStarsText.text = WantedStarRichStrings[wantedLevel - 1];
                    _wantedStarsText.color = wantedLevel >= 3 ? LobbyUiBuilder.DangerRed : LobbyUiBuilder.SafetyAmber;
                }
                if (_wantedHeatBadgeText != null)
                {
                    _wantedHeatBadgeText.text = WantedLevelLabels[wantedLevel - 1];
                }
                if (_wantedHeatBadgeBg != null)
                {
                    _wantedHeatBadgeBg.color = wantedLevel >= 3
                        ? LobbyUiBuilder.DangerRed
                        : (wantedLevel == 2 ? LobbyUiBuilder.SafetyAmber : LobbyUiBuilder.ElectricCyan);
                }
            }

            bool showBustWarning = isWanted && bustProgress > 0.001f;
            if (_bustWarningPanel != null)
            {
                if (_bustWarningPanel.activeSelf != showBustWarning)
                {
                    _bustWarningPanel.SetActive(showBustWarning);
                }
                if (showBustWarning)
                {
                    if (_bustBarFill != null)
                    {
                        _bustBarFill.rectTransform.anchorMax = new Vector2(bustProgress, 1f);
                    }
                    if (_bustWarningBg != null)
                    {
                        bool redPhase = _gameManager != null && _gameManager.PoliceController != null
                            ? _gameManager.PoliceController.IsSirenRedPhase
                            : (Mathf.FloorToInt(Time.unscaledTime * 8f) % 2 == 0);
                        _bustWarningBg.color = redPhase
                            ? new Color(0.50f, 0.08f, 0.11f, 0.96f)
                            : new Color(0.08f, 0.18f, 0.44f, 0.96f);
                    }
                }
            }
        }

        private void UpdateBottomRightStatus(bool force = false)
        {
            bool isWanted = IsWantedPursuitMode;
            int modeCode = isWanted ? 1 : 0;
            if (force || _lastDisplayedModeCode != modeCode)
            {
                _lastDisplayedModeCode = modeCode;
                if (_lapCaptionText != null)
                {
                    _lapCaptionText.text = isWanted ? "Quãng đường" : "Vòng đua";
                }
                if (_timerCaptionText != null)
                {
                    _timerCaptionText.text = isWanted ? "Thời gian thoát" : "Thời gian";
                }
                if (_bestLapLabelText != null)
                {
                    _bestLapLabelText.text = isWanted ? "Bị CS đá" : "Nhanh nhất";
                }
            }

            if (isWanted)
            {
                WantedPursuitModeRule rule = ResolveWantedRule();
                int distMeters = rule != null ? Mathf.FloorToInt(Mathf.Max(0f, rule.DistanceSurvivedMeters)) : 0;
                if (_lapBottomText != null && (force || distMeters != _lastDisplayedDistanceMeters))
                {
                    _lastDisplayedDistanceMeters = distMeters;
                    _lapBottomText.text = $"{distMeters:N0} m";
                }

                float survivalTime = rule != null ? rule.SurvivalTimeSeconds : 0f;
                int timerCentis = Mathf.FloorToInt(Mathf.Max(0f, survivalTime) * 100f);
                if (_timerBottomText != null && (force || timerCentis != _lastDisplayedTimerCentis))
                {
                    _lastDisplayedTimerCentis = timerCentis;
                    SetTimerTextZeroAlloc(survivalTime);
                }

                int hitsTaken = rule != null ? rule.PoliceHitsTaken : _cachedPoliceHitsTaken;
                int maxHits = rule != null ? Mathf.Max(1, rule.MaxPoliceHitsAllowed) : WantedPursuitModeRule.DefaultMaxPoliceHitsTaken;
                if (_bestLapBottomText != null && (force || hitsTaken != _lastDisplayedPoliceHitsTaken))
                {
                    _lastDisplayedPoliceHitsTaken = hitsTaken;
                    _bestLapBottomText.text = $"{hitsTaken} / {maxHits}";
                    _bestLapBottomText.color = hitsTaken > 0 ? LobbyUiBuilder.DangerRed : LobbyUiBuilder.TextPrimary;
                }
                return;
            }

            if (_lapManager == null) return;
            RacerProgress progress = _lapManager.GetProgress(_player);
            if (_lapBottomText != null && progress != null)
            {
                int curLap = Mathf.Min(progress.CompletedLaps + 1, _lapManager.TotalLaps);
                int totalLaps = _lapManager.TotalLaps;
                if (force || curLap != _lastDisplayedLap || totalLaps != _lastDisplayedTotalLaps)
                {
                    _lastDisplayedLap = curLap;
                    _lastDisplayedTotalLaps = totalLaps;
                    _lapBottomText.text = $"Vòng {curLap}/{totalLaps}";
                }
            }
            if (_timerBottomText != null)
            {
                int timerCentis = Mathf.FloorToInt(Mathf.Max(0f, _lapManager.RaceTime) * 100f);
                if (force || timerCentis != _lastDisplayedTimerCentis)
                {
                    _lastDisplayedTimerCentis = timerCentis;
                    SetTimerTextZeroAlloc(_lapManager.RaceTime);
                }
            }
            if (_bestLapBottomText != null)
            {
                int bestCentis = progress != null && progress.HasBestLap
                    ? Mathf.FloorToInt(Mathf.Max(0f, progress.BestLapTime) * 100f)
                    : -1;
                if (force || bestCentis != _lastDisplayedBestLapCentis)
                {
                    _lastDisplayedBestLapCentis = bestCentis;
                    _bestLapBottomText.text = progress != null && progress.HasBestLap
                        ? FormatTime(progress.BestLapTime)
                        : "--:--.--";
                }
            }
        }

        private void UpdateLeaderboardAndButtons(bool force = false)
        {
            if (_muteBtnLabel != null && _gameManager != null && _gameManager.AudioController != null)
            {
                int muteState = _gameManager.AudioController.IsMuted ? 1 : 0;
                if (force || muteState != _lastDisplayedMuteState)
                {
                    _lastDisplayedMuteState = muteState;
                    _muteBtnLabel.text = muteState == 1 ? "Âm: Tắt" : "Âm: Bật";
                }
            }

            if (_rankingBoxRect != null)
            {
                bool showLeaderboard = !IsWantedPursuitMode;
                if (_rankingBoxRect.gameObject.activeSelf != showLeaderboard)
                {
                    _rankingBoxRect.gameObject.SetActive(showLeaderboard);
                }
                if (!showLeaderboard) return;
            }

            if (_lapManager == null) return;
            if (!force && Time.unscaledTime < _nextLeaderboardRefreshTime)
            {
                return;
            }
            _nextLeaderboardRefreshTime = Time.unscaledTime + 0.12f;

            IReadOnlyList<RacerProgress> ranking = _lapManager.GetRanking();
            EnsureRankingRows(ranking.Count);

            if (_racerCountText != null && (force || ranking.Count != _lastDisplayedRacerCount))
            {
                _lastDisplayedRacerCount = ranking.Count;
                _racerCountText.text = $"{ranking.Count} tay đua";
            }

            for (int i = 0; i < _rankingRows.Count; i++)
            {
                bool active = i < ranking.Count;
                if (_rankingRows[i].gameObject.activeSelf != active)
                {
                    _rankingRows[i].gameObject.SetActive(active);
                }
                if (!active) continue;

                RacerProgress r = ranking[i];
                bool isPlayer = r.Car == _player;
                _rankingRows[i].color = isPlayer
                    ? LobbyUiBuilder.SafetyAmber
                    : LobbyUiBuilder.TextPrimary;
                string st = r.IsFinished
                    ? FormatTime(r.FinishTime)
                    : $"V{Mathf.Min(r.CompletedLaps + 1, _lapManager.TotalLaps)}/{_lapManager.TotalLaps}";
                string rowText = $"{i + 1}. {r.RacerName}<pos=72%>{st}";

                while (_lastRankingRowTexts.Count <= i) _lastRankingRowTexts.Add(null);
                if (force || !string.Equals(_lastRankingRowTexts[i], rowText, System.StringComparison.Ordinal))
                {
                    _lastRankingRowTexts[i] = rowText;
                    _rankingRows[i].text = rowText;
                }
            }

            if (_rankingBoxRect != null && (force || ranking.Count != _lastRankingBoxRowCount))
            {
                _lastRankingBoxRowCount = ranking.Count;
                _rankingBoxRect.sizeDelta = new Vector2(292f, 44f + ranking.Count * 24f);
            }
        }

        private void UpdateMinimapDots()
        {
            if (_minimapRect == null) return;

            IReadOnlyList<Car> cars = ResolveMinimapCars();
            while (_mapDots.Count < cars.Count)
            {
                GameObject dotObj = new GameObject($"MapDot_{_mapDots.Count}");
                dotObj.transform.SetParent(_minimapRect, false);
                Image img = dotObj.AddComponent<Image>();
                img.sprite = RoadRashUiSprites.GetDotSprite();
                img.raycastTarget = false;
                _mapDots.Add(img);
            }

            float pad = MinimapSizePx * 0.12f;
            float usable = MinimapSizePx - pad * 2f;

            for (int i = 0; i < _mapDots.Count; i++)
            {
                bool active = i < cars.Count && cars[i] != null;
                _mapDots[i].gameObject.SetActive(active);
                if (!active) continue;

                Car car = cars[i];
                Vector2 norm = (car.Physics.Position - _mapMin) / Mathf.Max(1f, _mapMaxDim);
                Vector2 px = new Vector2(pad + norm.x * usable, pad + norm.y * usable);

                RectTransform rt = _mapDots[i].rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = px;

                bool isPlayer = car == _player;
                float size = isPlayer ? 11f : 8f;
                rt.sizeDelta = new Vector2(size, size);
                _mapDots[i].color = isPlayer
                    ? (car.IsOnTrack ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.DangerRed)
                    : car.BikeColor;
                if (isPlayer && rt.GetSiblingIndex() != _minimapRect.childCount - 1)
                {
                    rt.SetAsLastSibling();
                }
            }
        }

        private IReadOnlyList<Car> ResolveMinimapCars()
        {
            if (_gameManager != null && _gameManager.AllCars != null && _gameManager.AllCars.Count > 0)
            {
                return _gameManager.AllCars;
            }

            _fallbackCars.Clear();
            if (_lapManager != null)
            {
                IReadOnlyList<RacerProgress> ranking = _lapManager.GetRanking();
                for (int i = 0; i < ranking.Count; i++)
                {
                    if (ranking[i].Car != null) _fallbackCars.Add(ranking[i].Car);
                }
            }
            if (_fallbackCars.Count == 0 && _player != null)
            {
                _fallbackCars.Add(_player);
            }
            return _fallbackCars;
        }

        private void UpdateStateOverlays(GameFlowState state)
        {
            RacerProgress progress = _lapManager != null ? _lapManager.GetProgress(_player) : null;

            bool isCountdown = state == GameFlowState.Countdown;
            if (_countdownPanel != null && _countdownPanel.activeSelf != isCountdown)
            {
                _countdownPanel.SetActive(isCountdown);
            }
            if (isCountdown && _countdownText != null && _countdownSubText != null)
            {
                float rem = _gameManager != null ? _gameManager.CountdownRemaining : 3f;
                int whole = Mathf.Max(1, Mathf.CeilToInt(rem));
                if (whole != _lastCountdownWhole)
                {
                    _lastCountdownWhole = whole;
                    _countdownPopTimer = 0.08f;
                    _countdownText.text = (whole >= 1 && whole <= CountdownStrings.Length)
                        ? CountdownStrings[whole - 1]
                        : whole.ToString();
                }
                _countdownPopTimer += Time.deltaTime;
                float s = Mathf.Max(0.45f, EvalOutBack(Mathf.Clamp01(_countdownPopTimer / 0.25f)));
                _countdownText.rectTransform.localScale = Vector3.one * s;
            }
            else
            {
                _lastCountdownWhole = -1;
            }

            bool wrongWay = state == GameFlowState.Racing && progress != null && progress.IsWrongWay;
            if (_wrongWayPanel != null)
            {
                if (_wrongWayPanel.activeSelf != wrongWay)
                {
                    _wrongWayPanel.SetActive(wrongWay);
                }
                if (wrongWay)
                {
                    float pulse = 1f + Mathf.Sin(Time.unscaledTime * 10f) * 0.04f;
                    _wrongWayPanel.transform.localScale = Vector3.one * pulse;
                }
            }

            if (_flashBannerPanel != null && _flashBannerText != null)
            {
                if (state == GameFlowState.Racing && Time.unscaledTime < _flashUntil)
                {
                    _flashBannerPanel.SetActive(true);
                    float t = Mathf.Clamp01((Time.unscaledTime - _flashStartTime) / 0.18f);
                    float s = Mathf.Max(0.75f, EvalOutBack(t));
                    _flashBannerText.rectTransform.localScale = Vector3.one * s;
                }
                else if (state == GameFlowState.Racing && _lapManager != null && _lapManager.RaceTime > 0.001f && _lapManager.RaceTime < 1.1f)
                {
                    if (!_flashBannerPanel.activeSelf)
                    {
                        _flashBannerText.text = "XUẤT PHÁT!";
                        _flashBannerText.color = LobbyUiBuilder.SuccessGreen;
                        if (_flashBannerAccentStrip != null) _flashBannerAccentStrip.color = LobbyUiBuilder.SuccessGreen;
                        _flashBannerPanel.SetActive(true);
                    }
                    _flashBannerText.rectTransform.localScale = Vector3.one * 1.05f;
                }
                else if (_flashBannerPanel.activeSelf)
                {
                    _flashBannerPanel.SetActive(false);
                }
            }

            if (_resultsPanel != null)
            {
                bool showResults = state == GameFlowState.Finished;
                if (_resultsPanel.activeSelf != showResults)
                {
                    _resultsPanel.SetActive(showResults);
                    if (showResults) RefreshResultsPanel();
                }
            }
        }

        private void RefreshResultsPanel()
        {
            if (IsWantedPursuitMode)
            {
                RefreshWantedResultsPanel();
                return;
            }

            if (_lapManager == null) return;
            IReadOnlyList<RacerProgress> ranking = _lapManager.GetRanking();
            EnsureResultRows(ranking.Count);

            if (_resultsTableHeaderText != null)
            {
                _resultsTableHeaderText.text = "Hạng & Tay đua<pos=52%>Thời gian<pos=77%>Nhanh nhất";
            }

            bool isWrecked = _gameManager != null && _gameManager.IsPlayerWrecked;
            int finishPos = _gameManager != null ? _gameManager.LastFinishPosition : 0;
            if (_resultsTitleText != null)
            {
                if (isWrecked)
                {
                    _resultsTitleText.color = LobbyUiBuilder.DangerRed;
                    _resultsTitleText.text = "XE HỎNG HOÀN TOÀN";
                }
                else
                {
                    _resultsTitleText.color = LobbyUiBuilder.TextPrimary;
                    _resultsTitleText.text = finishPos > 0
                        ? $"Hạng {finishPos} — Kết quả chặng đua"
                        : "Kết quả chặng đua";
                }
            }

            for (int i = 0; i < _resultRows.Count; i++)
            {
                bool active = i < ranking.Count;
                if (i < _resultRowBgs.Count && _resultRowBgs[i] != null)
                {
                    _resultRowBgs[i].gameObject.SetActive(active);
                }
                else
                {
                    _resultRows[i].gameObject.SetActive(active);
                }
                if (!active) continue;

                RacerProgress r = ranking[i];
                bool isPlayer = r.Car == _player;
                if (i < _resultRowBgs.Count && _resultRowBgs[i] != null)
                {
                    _resultRowBgs[i].color = isPlayer
                        ? new Color(0.07f, 0.24f, 0.29f, 0.94f)
                        : LobbyUiBuilder.SurfaceContainer;
                }
                _resultRows[i].color = isPlayer ? LobbyUiBuilder.SafetyAmber : LobbyUiBuilder.TextPrimary;
                string finishTime = r.IsFinished ? FormatTime(r.FinishTime) : (isPlayer && isWrecked ? "xe hỏng" : "đang chạy...");
                string best = r.HasBestLap ? FormatTime(r.BestLapTime) : "--:--.--";
                _resultRows[i].text = $"{i + 1}. {r.RacerName}<pos=52%>{finishTime}<pos=77%>{best}";
            }

            if (_prizeText != null && _gameManager != null)
            {
                int totalMoney = _gameManager.UpgradeSystem != null ? _gameManager.UpgradeSystem.Money : 0;
                _prizeText.text = isWrecked
                    ? $"Xe hỏng giữa chặng — +0 xu  •  Tổng: {totalMoney:N0} xu"
                    : $"Thưởng hạng {finishPos}: +{_gameManager.LastPrizeEarned:N0} xu  •  Tổng: {totalMoney:N0} xu";
            }

            UpdateResultsRecordBadge(!isWrecked);
        }

        private void RefreshWantedResultsPanel()
        {
            WantedPursuitModeRule rule = ResolveWantedRule();
            PursuitResult res = _hasPursuitResult
                ? _lastPursuitResult
                : new PursuitResult
                {
                    IsBusted = rule != null && rule.IsPlayerBusted,
                    IsDefeatedByKicks = rule != null && rule.IsDefeatedByPoliceKicks,
                    IsWrecked = rule != null && rule.IsPlayerWrecked,
                    DistanceSurvivedMeters = rule != null ? rule.DistanceSurvivedMeters : 0f,
                    SurvivalTimeSeconds = rule != null ? rule.SurvivalTimeSeconds : 0f,
                    MaxWantedLevel = rule != null ? rule.MaxWantedLevelReached : _cachedWantedLevel,
                    FinalWantedLevel = rule != null ? rule.WantedLevel : _cachedWantedLevel,
                    PoliceKicksCount = rule != null ? rule.PoliceKicksCount : 0,
                    PoliceHitsTaken = rule != null ? rule.PoliceHitsTaken : _cachedPoliceHitsTaken,
                    MaxPoliceHitsAllowed = rule != null ? rule.MaxPoliceHitsAllowed : WantedPursuitModeRule.DefaultMaxPoliceHitsTaken,
                    RewardMoney = _gameManager != null ? _gameManager.LastPrizeEarned : 0
                };

            if (_resultsTableHeaderText != null)
            {
                _resultsTableHeaderText.text = "Thống kê chuyến chạy trốn";
            }
            if (_resultsTitleText != null)
            {
                _resultsTitleText.color = LobbyUiBuilder.DangerRed;
                _resultsTitleText.text = res.IsWrecked
                    ? "XE HỎNG HOÀN TOÀN"
                    : (res.IsDefeatedByKicks ? "THẤT BẠI! (BỊ ĐÁ 3/3)" : "BỊ BẮT!");
            }

            const int summaryRowCount = 4;
            EnsureResultRows(summaryRowCount);

            for (int i = 0; i < _resultRows.Count; i++)
            {
                bool active = i < summaryRowCount;
                if (i < _resultRowBgs.Count && _resultRowBgs[i] != null)
                {
                    _resultRowBgs[i].gameObject.SetActive(active);
                    if (active) _resultRowBgs[i].color = LobbyUiBuilder.SurfaceContainer;
                }
                else
                {
                    _resultRows[i].gameObject.SetActive(active);
                }
            }

            int maxStars = Mathf.Clamp(res.MaxWantedLevel, 1, 3);
            _resultRows[0].color = LobbyUiBuilder.ElectricCyan;
            _resultRows[0].text = $"Quãng đường sống sót<pos=60%>{Mathf.RoundToInt(res.DistanceSurvivedMeters):N0} m";

            _resultRows[1].color = LobbyUiBuilder.SafetyAmber;
            _resultRows[1].text = $"Mức truy nã tối đa<pos=60%>{WantedStarRichStrings[maxStars - 1]}  ({maxStars}★)";

            _resultRows[2].color = LobbyUiBuilder.TextPrimary;
            _resultRows[2].text = $"Số lần đá cảnh sát<pos=60%>{res.PoliceKicksCount} lần";

            _resultRows[3].color = LobbyUiBuilder.TextPrimary;
            _resultRows[3].text = $"Thời gian sống sót<pos=60%>{FormatTime(res.SurvivalTimeSeconds)}";

            if (_prizeText != null)
            {
                int reward = _gameManager != null && _gameManager.LastPrizeEarned > 0
                    ? _gameManager.LastPrizeEarned
                    : res.RewardMoney;
                int totalMoney = _gameManager != null && _gameManager.UpgradeSystem != null
                    ? _gameManager.UpgradeSystem.Money
                    : 0;
                _prizeText.text = $"Thưởng truy nã: +{reward:N0} xu  •  Tổng: {totalMoney:N0} xu";
            }

            UpdateResultsRecordBadge(true);
        }

        private void UpdateResultsRecordBadge(bool allowVisible)
        {
            if (_resultsRecordBadgeBg == null || _resultsRecordBadgeText == null) return;

            LeaderboardRecordResult lb = _gameManager != null ? _gameManager.LastLeaderboardResult : default;
            if (!allowVisible || !lb.Recorded)
            {
                _resultsRecordBadgeBg.gameObject.SetActive(false);
                return;
            }

            _resultsRecordBadgeBg.gameObject.SetActive(true);
            string grade = string.IsNullOrWhiteSpace(lb.Grade) ? "C" : lb.Grade;
            if (lb.IsNewRecord)
            {
                _resultsRecordBadgeBg.color = LobbyUiBuilder.SafetyAmber;
                _resultsRecordBadgeText.color = LobbyUiBuilder.OnAmber;
                _resultsRecordBadgeText.text = $"Hạng {grade}  •  ★ KỶ LỤC MỚI! (#1)";
            }
            else
            {
                _resultsRecordBadgeBg.color = LobbyUiBuilder.SurfaceHigh;
                _resultsRecordBadgeText.color = LobbyUiBuilder.ElectricCyan;
                _resultsRecordBadgeText.text = lb.Rank > 0
                    ? $"Hạng {grade}  •  Top #{lb.Rank}"
                    : $"Hạng {grade}";
            }
        }

        private WantedPursuitModeRule ResolveWantedRule()
        {
            if (_boundWantedRule != null) return _boundWantedRule;
            return _gameManager != null ? _gameManager.ActiveModeRule as WantedPursuitModeRule : null;
        }

        public void RebuildMinimapTexture()
        {
            if (_minimapImg == null || _track == null) return;
            Texture2D tex = RoadRashUiSprites.BuildTrackMinimapTexture(_track, 160, out _mapMin, out _mapMaxDim);
            _minimapImg.texture = tex;
            if (_minimapTrackLenText != null)
            {
                _minimapTrackLenText.text = $"{Mathf.RoundToInt(_track.TotalLength)} m";
            }
        }

        private void EnsureBuilt()
        {
            if (_canvas != null) return;

            _canvas = RoadRashUiSprites.CreateOverlayCanvas("RaceHUDCanvas", 10);
            _hudRoot = new GameObject("HudRoot");
            _hudRoot.transform.SetParent(_canvas.transform, false);
            RectTransform rootRt = _hudRoot.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(rootRt);

            BuildTopLeftLeaderboard();
            BuildTopCenterRank();
            BuildTopRightMinimap();

            // Isolate per-frame volatile gauges (speedometer, RPM needle, live timer) on their own nested Canvas
            // to bound uGUI Canvas rebuilds per Unity TMP optimization best practices.
            GameObject volatileHost = new GameObject("VolatileHudCanvas");
            volatileHost.transform.SetParent(_hudRoot.transform, false);
            RectTransform volatileRt = volatileHost.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(volatileRt);
            Canvas volatileCanvas = volatileHost.AddComponent<Canvas>();
            volatileCanvas.overrideSorting = false;

            BuildBottomLeftCluster(volatileHost.transform);
            BuildBottomRightReadout(volatileHost.transform);
            BuildCenterOverlays();
            BuildResultsPanel();
        }

        private void BuildTopLeftLeaderboard()
        {
            GameObject bar = new GameObject("QuickButtons");
            bar.transform.SetParent(_hudRoot.transform, false);
            RectTransform barRt = bar.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(barRt, SafeMarginX, -SafeMarginY, 292f, 36f);

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button menuBtn = LobbyUiBuilder.CreateCyberButton(
                bar.transform, "MenuBtn", "Tạm dừng",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption);
            menuBtn.onClick.AddListener(() => { if (_gameManager != null) _gameManager.TogglePause(); });

            Button restartBtn = LobbyUiBuilder.CreateCyberButton(
                bar.transform, "RestartBtn", "Đua lại",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption);
            restartBtn.onClick.AddListener(() => { if (_gameManager != null) _gameManager.StartRace(); });

            Button muteBtn = LobbyUiBuilder.CreateCyberButton(
                bar.transform, "MuteBtn", "Âm: Bật",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption);
            _muteBtnLabel = LobbyUiBuilder.GetPrimaryLabel(muteBtn);
            muteBtn.onClick.AddListener(() =>
            {
                if (_gameManager != null && _gameManager.AudioService != null)
                {
                    _gameManager.AudioService.ToggleMute();
                }
            });

            // Live Standings Box
            Image bg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "LeaderboardPanel", new Color(0.063f, 0.086f, 0.133f, 0.86f));
            _rankingBoxRect = bg.rectTransform;
            LobbyUiBuilder.PlaceTopLeft(_rankingBoxRect, SafeMarginX, -(SafeMarginY + 44f), 292f, 168f);

            TMP_Text header = LobbyUiBuilder.CreateTmpText(
                bg.transform, "Header", "Bảng xếp hạng",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(header.rectTransform, 14f, -10f, 170f, 22f);

            _racerCountText = LobbyUiBuilder.CreateTmpText(
                bg.transform, "RacerCountBadge", "0 tay đua",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopRight(_racerCountText.rectTransform, -14f, -10f, 96f, 22f);
        }

        private void EnsureRankingRows(int count)
        {
            if (_rankingBoxRect == null) return;
            while (_rankingRows.Count < count)
            {
                int idx = _rankingRows.Count;
                TMP_Text row = LobbyUiBuilder.CreateTmpText(
                    _rankingBoxRect, $"RankRow_{idx}", "",
                    LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                LobbyUiBuilder.PlaceTopLeft(row.rectTransform, 14f, -38f - idx * 24f, 264f, 22f);
                _rankingRows.Add(row);
            }
        }

        private void BuildTopCenterRank()
        {
            Image shieldBg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "RankShieldPanel", new Color(0.063f, 0.086f, 0.133f, 0.88f));
            _rankShieldPanel = shieldBg.gameObject;
            LobbyUiBuilder.PlaceTop(shieldBg.rectTransform, -SafeMarginY, 252f, 58f);

            TMP_Text rankCaption = LobbyUiBuilder.CreateTmpText(
                shieldBg.transform, "RankCaption", "Hạng",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(rankCaption.rectTransform, 16f, -17f, 52f, 24f);

            _rankText = LobbyUiBuilder.CreateTmpText(
                shieldBg.transform, "RankText", "#1",
                30f, LobbyUiBuilder.ElectricCyan, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_rankText);
            LobbyUiBuilder.PlaceTopLeft(_rankText.rectTransform, 68f, -6f, 76f, 46f);

            _rankBadgeBg = LobbyUiBuilder.CreateCyberPanel(
                shieldBg.transform, "RankStatusPill", LobbyUiBuilder.SafetyAmber);
            LobbyUiBuilder.PlaceTopRight(_rankBadgeBg.rectTransform, -14f, -14f, 92f, 30f);

            _rankStatusText = LobbyUiBuilder.CreateTmpText(
                _rankBadgeBg.transform, "RankStatus", "Dẫn đầu",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.OnAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_rankStatusText.rectTransform, 4f, 2f);

            // Top-Center Wanted Pursuit Panel
            Image wantedBg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "WantedPursuitPanel", new Color(0.063f, 0.086f, 0.133f, 0.90f), LobbyUiBuilder.DangerRed);
            _wantedHudPanel = wantedBg.gameObject;
            LobbyUiBuilder.PlaceTop(wantedBg.rectTransform, -SafeMarginY, 286f, 58f);

            TMP_Text wantedCaption = LobbyUiBuilder.CreateTmpText(
                wantedBg.transform, "WantedCaption", "Truy nã",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(wantedCaption.rectTransform, 14f, -17f, 68f, 24f);

            _wantedStarsText = LobbyUiBuilder.CreateTmpText(
                wantedBg.transform, "WantedStars", "★☆☆",
                26f, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_wantedStarsText);
            LobbyUiBuilder.PlaceTopLeft(_wantedStarsText.rectTransform, 84f, -6f, 108f, 46f);

            _wantedHeatBadgeBg = LobbyUiBuilder.CreateCyberPanel(
                wantedBg.transform, "WantedHeatBadge", LobbyUiBuilder.ElectricCyan);
            LobbyUiBuilder.PlaceTopRight(_wantedHeatBadgeBg.rectTransform, -14f, -14f, 76f, 30f);

            _wantedHeatBadgeText = LobbyUiBuilder.CreateTmpText(
                _wantedHeatBadgeBg.transform, "HeatBadgeTxt", "Cấp 1",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.OnCyan, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_wantedHeatBadgeText.rectTransform, 4f, 2f);
            _wantedHudPanel.SetActive(false);

            // Top-Center Flash Banner
            Image flashBg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "FlashBannerPanel", new Color(0.063f, 0.086f, 0.133f, 0.92f), LobbyUiBuilder.SafetyAmber);
            LobbyUiBuilder.PlaceTop(flashBg.rectTransform, -(SafeMarginY + 66f), 460f, 44f);

            Transform stripTr = flashBg.transform.Find("TopAccentStrip");
            if (stripTr != null)
            {
                _flashBannerAccentStrip = stripTr.GetComponent<Image>();
            }

            _flashBannerText = LobbyUiBuilder.CreateTmpText(
                flashBg.transform, "FlashBanner", "",
                LobbyUiBuilder.FontHeading, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_flashBannerText);
            LobbyUiBuilder.StretchFill(_flashBannerText.rectTransform, 14f, 4f);

            _flashBannerPanel = flashBg.gameObject;
            _flashBannerPanel.SetActive(false);

            // Flashing Busted Progress Alert Bar
            _bustWarningBg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "BustWarningPanel", new Color(0.50f, 0.08f, 0.11f, 0.96f), LobbyUiBuilder.DangerRed);
            _bustWarningPanel = _bustWarningBg.gameObject;
            LobbyUiBuilder.PlaceTop(_bustWarningBg.rectTransform, -(SafeMarginY + 118f), 340f, 40f);

            GameObject barBgObj = new GameObject("BustBarTrack");
            barBgObj.transform.SetParent(_bustWarningBg.transform, false);
            Image barTrackImg = barBgObj.AddComponent<Image>();
            barTrackImg.color = LobbyUiBuilder.SurfaceLowest;
            barTrackImg.raycastTarget = false;
            LobbyUiBuilder.PlaceBottomStretch(barTrackImg.rectTransform, 8f);

            GameObject barFillObj = new GameObject("BustBarFill");
            barFillObj.transform.SetParent(barBgObj.transform, false);
            _bustBarFill = barFillObj.AddComponent<Image>();
            _bustBarFill.color = LobbyUiBuilder.SafetyAmber;
            _bustBarFill.raycastTarget = false;
            RectTransform fillRt = _bustBarFill.rectTransform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            _bustWarningText = LobbyUiBuilder.CreateTmpText(
                _bustWarningBg.transform, "BustWarningText", "⚠ ĐANG BỊ BẮT...",
                LobbyUiBuilder.FontBody, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            RectTransform bustTxtRt = _bustWarningText.rectTransform;
            bustTxtRt.anchorMin = new Vector2(0f, 0.22f);
            bustTxtRt.anchorMax = new Vector2(1f, 1f);
            bustTxtRt.offsetMin = new Vector2(10f, 0f);
            bustTxtRt.offsetMax = new Vector2(-10f, -2f);

            _bustWarningPanel.SetActive(false);
        }

        private void BuildTopRightMinimap()
        {
            Image mapFrame = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "MinimapPanel", new Color(0.063f, 0.086f, 0.133f, 0.86f));
            LobbyUiBuilder.PlaceTopRight(mapFrame.rectTransform, -SafeMarginX, -SafeMarginY, 180f, 212f);

            TMP_Text title = LobbyUiBuilder.CreateTmpText(
                mapFrame.transform, "RadarHeader", "Bản đồ",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(title.rectTransform, 14f, -8f, 100f, 22f);

            GameObject mapObj = new GameObject("Minimap");
            mapObj.transform.SetParent(mapFrame.transform, false);
            _minimapImg = mapObj.AddComponent<RawImage>();
            _minimapImg.raycastTarget = false;
            _minimapRect = _minimapImg.rectTransform;
            LobbyUiBuilder.PlaceTopLeft(_minimapRect, 16f, -34f, MinimapSizePx, MinimapSizePx);

            TMP_Text footerLbl = LobbyUiBuilder.CreateTmpText(
                mapFrame.transform, "TrackLenLabel", "Độ dài",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            LobbyUiBuilder.PlaceTopLeft(footerLbl.rectTransform, 14f, -186f, 70f, 20f);

            _minimapTrackLenText = LobbyUiBuilder.CreateTmpText(
                mapFrame.transform, "TrackLenValue", "-- m",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopRight(_minimapTrackLenText.rectTransform, -14f, -186f, 84f, 20f);
        }

        private void BuildBottomLeftCluster(Transform parent)
        {
            Image dashBg = LobbyUiBuilder.CreateCyberPanel(
                parent, "DashboardCluster", new Color(0.063f, 0.086f, 0.133f, 0.88f));

            RectTransform dashRt = dashBg.rectTransform;
            dashRt.anchorMin = Vector2.zero;
            dashRt.anchorMax = Vector2.zero;
            dashRt.pivot = Vector2.zero;
            dashRt.anchoredPosition = new Vector2(SafeMarginX, SafeMarginY);
            dashRt.sizeDelta = new Vector2(344f, 168f);

            // Analog RPM Dial + Rotating Red Needle
            GameObject dialObj = new GameObject("TachDial");
            dialObj.transform.SetParent(dashBg.transform, false);
            Image dialImg = dialObj.AddComponent<Image>();
            dialImg.sprite = RoadRashUiSprites.GetGaugeDialSprite();
            dialImg.raycastTarget = false;
            RectTransform dialRt = dialImg.rectTransform;
            dialRt.anchorMin = Vector2.zero;
            dialRt.anchorMax = Vector2.zero;
            dialRt.pivot = new Vector2(0.5f, 0.5f);
            dialRt.anchoredPosition = new Vector2(64f, 101f);
            dialRt.sizeDelta = new Vector2(104f, 104f);

            GameObject needleObj = new GameObject("Needle");
            needleObj.transform.SetParent(dialObj.transform, false);
            Image needleImg = needleObj.AddComponent<Image>();
            needleImg.sprite = RoadRashUiSprites.GetNeedleSprite();
            needleImg.raycastTarget = false;
            _needleRect = needleImg.rectTransform;
            _needleRect.anchorMin = new Vector2(0.5f, 0.5f);
            _needleRect.anchorMax = new Vector2(0.5f, 0.5f);
            _needleRect.pivot = new Vector2(0.5f, 0.14f);
            _needleRect.anchoredPosition = Vector2.zero;
            _needleRect.sizeDelta = new Vector2(9f, 42f);

            // Track / Police State Pill
            _trackStateBadgeBg = LobbyUiBuilder.CreateCyberPanel(
                dashBg.transform, "TrackStatePill", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopLeft(_trackStateBadgeBg.rectTransform, 128f, -12f, 136f, 28f);

            _trackStateText = LobbyUiBuilder.CreateTmpText(
                _trackStateBadgeBg.transform, "TrackState", "Trên đường",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.SuccessGreen, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_trackStateText.rectTransform, 6f, 2f);

            // Virtual Gear Capsule (Số 1..Số 6)
            Image gearPill = LobbyUiBuilder.CreateCyberPanel(
                dashBg.transform, "GearCapsule", LobbyUiBuilder.SurfaceHigh);
            LobbyUiBuilder.PlaceTopRight(gearPill.rectTransform, -12f, -12f, 62f, 28f);

            _lcdGearText = LobbyUiBuilder.CreateTmpText(
                gearPill.transform, "LcdGear", "Số 1",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_lcdGearText.rectTransform, 4f, 2f);

            // Digital Speed Readout (fixed size, no per-frame AutoSize)
            _lcdSpeedText = LobbyUiBuilder.CreateTmpText(
                dashBg.transform, "LcdSpeed", "000",
                38f, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_lcdSpeedText);
            LobbyUiBuilder.PlaceTopLeft(_lcdSpeedText.rectTransform, 128f, -46f, 124f, 48f);

            TMP_Text kmhUnit = LobbyUiBuilder.CreateTmpText(
                dashBg.transform, "SpeedUnit", "km/h",
                LobbyUiBuilder.FontBody, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(kmhUnit.rectTransform, 258f, -58f, 70f, 28f);

            // 12-Segment LED RPM Strip
            GameObject rpmStrip = new GameObject("RpmLedStrip");
            rpmStrip.transform.SetParent(dashBg.transform, false);
            RectTransform rpmRt = rpmStrip.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(rpmRt, 128f, -104f, 204f, 14f);

            HorizontalLayoutGroup rpmHlg = rpmStrip.AddComponent<HorizontalLayoutGroup>();
            rpmHlg.spacing = 3f;
            rpmHlg.childControlWidth = true;
            rpmHlg.childControlHeight = true;
            rpmHlg.childForceExpandWidth = true;
            rpmHlg.childForceExpandHeight = true;

            _rpmSegments.Clear();
            for (int i = 0; i < RpmSegmentCount; i++)
            {
                GameObject seg = new GameObject($"RpmSeg_{i}");
                seg.transform.SetParent(rpmStrip.transform, false);
                Image segImg = seg.AddComponent<Image>();
                segImg.raycastTarget = false;
                segImg.color = LobbyUiBuilder.SurfaceContainer;
                _rpmSegments.Add(segImg);
            }

            // Vehicle Durability Gauge Row
            TMP_Text durLbl = LobbyUiBuilder.CreateTmpText(
                dashBg.transform, "DurabilityLabel", "ĐỘ BỀN",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(durLbl.rectTransform, 14f, -132f, 66f, 22f);

            Image durTrack = LobbyUiBuilder.CreateCyberPanel(
                dashBg.transform, "DurabilityBarTrack", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTopLeft(durTrack.rectTransform, 84f, -135f, 196f, 16f);

            GameObject durInner = new GameObject("DurabilityBarInner");
            durInner.transform.SetParent(durTrack.transform, false);
            RectTransform durInnerRt = durInner.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(durInnerRt, 2f, 2f);

            GameObject durFillObj = new GameObject("DurabilityBarFill");
            durFillObj.transform.SetParent(durInner.transform, false);
            _durabilityBarFill = durFillObj.AddComponent<Image>();
            _durabilityBarFill.color = LobbyUiBuilder.ElectricCyan;
            _durabilityBarFill.raycastTarget = false;
            RectTransform durFillRt = _durabilityBarFill.rectTransform;
            durFillRt.anchorMin = Vector2.zero;
            durFillRt.anchorMax = new Vector2(1f, 1f);
            durFillRt.offsetMin = Vector2.zero;
            durFillRt.offsetMax = Vector2.zero;

            _durabilityValueText = LobbyUiBuilder.CreateTmpText(
                dashBg.transform, "DurabilityValue", "100%",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.ElectricCyan, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopRight(_durabilityValueText.rectTransform, -14f, -132f, 48f, 22f);
        }

        private void BuildBottomRightReadout(Transform parent)
        {
            Image brPanel = LobbyUiBuilder.CreateCyberPanel(
                parent, "BottomRightReadout", new Color(0.063f, 0.086f, 0.133f, 0.88f));

            RectTransform rt = brPanel.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-SafeMarginX, SafeMarginY);
            rt.sizeDelta = new Vector2(264f, 134f);

            _lapCaptionText = LobbyUiBuilder.CreateTmpText(
                brPanel.transform, "LapCaption", "Vòng đua",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            LobbyUiBuilder.PlaceTopLeft(_lapCaptionText.rectTransform, 16f, -12f, 112f, 24f);

            _lapBottomText = LobbyUiBuilder.CreateTmpText(
                brPanel.transform, "LapText", "Vòng 1/3",
                20f, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopRight(_lapBottomText.rectTransform, -16f, -10f, 124f, 28f);

            _timerCaptionText = LobbyUiBuilder.CreateTmpText(
                brPanel.transform, "TimerCaption", "Thời gian",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            LobbyUiBuilder.PlaceTopLeft(_timerCaptionText.rectTransform, 16f, -48f, 232f, 20f);

            _timerBottomText = LobbyUiBuilder.CreateTmpText(
                brPanel.transform, "TimerText", "00:00.00",
                26f, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_timerBottomText);
            LobbyUiBuilder.PlaceTopLeft(_timerBottomText.rectTransform, 16f, -66f, 232f, 34f);

            _bestLapLabelText = LobbyUiBuilder.CreateTmpText(
                brPanel.transform, "BestLapLabel", "Nhanh nhất",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            LobbyUiBuilder.PlaceTopLeft(_bestLapLabelText.rectTransform, 16f, -104f, 112f, 22f);

            _bestLapBottomText = LobbyUiBuilder.CreateTmpText(
                brPanel.transform, "BestLapValue", "--:--.--",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopRight(_bestLapBottomText.rectTransform, -16f, -104f, 124f, 22f);
        }

        private void BuildCenterOverlays()
        {
            _countdownPanel = new GameObject("CountdownPanel");
            _countdownPanel.transform.SetParent(_hudRoot.transform, false);
            RectTransform cdRt = _countdownPanel.AddComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0.5f, 0.68f);
            cdRt.anchorMax = new Vector2(0.5f, 0.68f);
            cdRt.pivot = new Vector2(0.5f, 0.5f);
            cdRt.sizeDelta = new Vector2(480f, 150f);

            _countdownText = LobbyUiBuilder.CreateTmpText(
                _countdownPanel.transform, "CountdownNumber", "3",
                76f, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_countdownText);
            _countdownText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _countdownText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _countdownText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _countdownText.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            _countdownText.rectTransform.sizeDelta = new Vector2(240f, 96f);

            _countdownSubText = LobbyUiBuilder.CreateTmpText(
                _countdownPanel.transform, "CountdownSub", "Chuẩn bị xuất phát!",
                LobbyUiBuilder.FontHeading, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_countdownSubText);
            _countdownSubText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _countdownSubText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _countdownSubText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _countdownSubText.rectTransform.anchoredPosition = new Vector2(0f, -48f);
            _countdownSubText.rectTransform.sizeDelta = new Vector2(440f, 34f);
            _countdownPanel.SetActive(false);

            Image wrongBg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "WrongWayPanel", new Color(0.42f, 0.06f, 0.08f, 0.94f), LobbyUiBuilder.DangerRed);
            RectTransform wrt = wrongBg.rectTransform;
            wrt.anchorMin = new Vector2(0.5f, 0.66f);
            wrt.anchorMax = new Vector2(0.5f, 0.66f);
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(360f, 52f);

            _wrongWayText = LobbyUiBuilder.CreateTmpText(
                wrongBg.transform, "WrongWay", "⚠ NGƯỢC CHIỀU!",
                22f, LobbyUiBuilder.SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.ApplyHudTextShadow(_wrongWayText);
            LobbyUiBuilder.StretchFill(_wrongWayText.rectTransform, 14f, 4f);

            _wrongWayPanel = wrongBg.gameObject;
            _wrongWayPanel.SetActive(false);
        }

        private void BuildResultsPanel()
        {
            Image bg = LobbyUiBuilder.CreateCyberPanel(
                _hudRoot.transform, "ResultsPanel", LobbyUiBuilder.SurfaceModal, LobbyUiBuilder.ElectricCyan, raycastTarget: true);
            _resultsPanel = bg.gameObject;

            RectTransform rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(680f, 464f);

            _resultsTitleText = LobbyUiBuilder.CreateTmpText(
                _resultsPanel.transform, "ResultsTitle", "Kết quả chặng đua",
                LobbyUiBuilder.FontModalTitle, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.PlaceTop(_resultsTitleText.rectTransform, -18f, 624f, 34f);

            _resultsRecordBadgeBg = LobbyUiBuilder.CreateCyberPanel(
                _resultsPanel.transform, "ResultsRecordBadge", LobbyUiBuilder.SurfaceHigh);
            LobbyUiBuilder.PlaceTop(_resultsRecordBadgeBg.rectTransform, -56f, 400f, 26f);

            _resultsRecordBadgeText = LobbyUiBuilder.CreateTmpText(
                _resultsRecordBadgeBg.transform, "ResultsRecordBadgeText", "",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.ElectricCyan, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_resultsRecordBadgeText.rectTransform, 10f, 1f);
            _resultsRecordBadgeBg.gameObject.SetActive(false);

            Image tableHeaderBg = LobbyUiBuilder.CreateCyberPanel(
                _resultsPanel.transform, "ResultsTableHeader", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(tableHeaderBg.rectTransform, 28f, -88f, 624f, 28f);

            _resultsTableHeaderText = LobbyUiBuilder.CreateTmpText(
                tableHeaderBg.transform, "HeaderCols",
                "Hạng & Tay đua<pos=52%>Thời gian<pos=77%>Nhanh nhất",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_resultsTableHeaderText.rectTransform, 14f, 2f);

            Image prizeCard = LobbyUiBuilder.CreateCyberPanel(
                _resultsPanel.transform, "PrizeCard", LobbyUiBuilder.SurfaceContainer, LobbyUiBuilder.SuccessGreen);
            LobbyUiBuilder.PlaceTopLeft(prizeCard.rectTransform, 28f, -330f, 624f, 48f);

            _prizeText = LobbyUiBuilder.CreateTmpText(
                prizeCard.transform, "PrizeText", "Thưởng hạng 1: +0 xu  •  Tổng: 0 xu",
                LobbyUiBuilder.FontBody, LobbyUiBuilder.SuccessGreen, TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(_prizeText.rectTransform, 14f, 4f);

            _resultsRetryBtn = LobbyUiBuilder.CreateCyberButton(
                _resultsPanel.transform, "RetryBtn", "↻ Đua lại",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontBody);
            SetAnchoredCenterBottom(_resultsRetryBtn.GetComponent<RectTransform>(), -212f, 22f, 196f, 46f);
            _resultsRetryBtn.onClick.AddListener(() => { if (_gameManager != null) _gameManager.StartRace(); });

            _resultsGarageBtn = LobbyUiBuilder.CreateCyberButton(
                _resultsPanel.transform, "GarageBtn", "Nâng cấp xe",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.SafetyAmber, LobbyUiBuilder.FontBody);
            SetAnchoredCenterBottom(_resultsGarageBtn.GetComponent<RectTransform>(), 0f, 22f, 196f, 46f);
            _resultsGarageBtn.onClick.AddListener(() => { if (_gameManager != null) _gameManager.OpenGarage(); });

            _resultsMenuBtn = LobbyUiBuilder.CreateCyberButton(
                _resultsPanel.transform, "ResultMenuBtn", "Về sảnh chính",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody);
            SetAnchoredCenterBottom(_resultsMenuBtn.GetComponent<RectTransform>(), 212f, 22f, 196f, 46f);
            _resultsMenuBtn.onClick.AddListener(() => { if (_gameManager != null) _gameManager.OpenMenu(); });

            _resultsPanel.SetActive(false);
        }

        private void EnsureResultRows(int count)
        {
            if (_resultsPanel == null) return;
            while (_resultRows.Count < count)
            {
                int idx = _resultRows.Count;
                Image rowBg = LobbyUiBuilder.CreateCyberPanel(
                    _resultsPanel.transform, $"ResRowBg_{idx}", LobbyUiBuilder.SurfaceContainer);
                LobbyUiBuilder.PlaceTopLeft(rowBg.rectTransform, 28f, -122f - idx * 32f, 624f, 28f);

                TMP_Text row = LobbyUiBuilder.CreateTmpText(
                    rowBg.transform, $"ResRow_{idx}", "",
                    LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                LobbyUiBuilder.StretchFill(row.rectTransform, 14f, 2f);

                _resultRowBgs.Add(rowBg);
                _resultRows.Add(row);
            }
        }

        private static void SetAnchoredCenterBottom(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static float EvalOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static string FormatRank(int pos)
        {
            if (pos <= 0) return RankLabels[0];
            if (pos < RankLabels.Length) return RankLabels[pos];
            return $"#{pos}";
        }

        private void SetTimerTextZeroAlloc(float seconds)
        {
            if (_timerBottomText == null) return;
            if (seconds < 0f) seconds = 0f;
            int totalCentis = Mathf.FloorToInt(seconds * 100f);
            int mins = (totalCentis / 6000) % 100;
            int secs = (totalCentis / 100) % 60;
            int centis = totalCentis % 100;

            _timerCharBuffer[0] = (char)('0' + (mins / 10));
            _timerCharBuffer[1] = (char)('0' + (mins % 10));
            _timerCharBuffer[2] = ':';
            _timerCharBuffer[3] = (char)('0' + (secs / 10));
            _timerCharBuffer[4] = (char)('0' + (secs % 10));
            _timerCharBuffer[5] = '.';
            _timerCharBuffer[6] = (char)('0' + (centis / 10));
            _timerCharBuffer[7] = (char)('0' + (centis % 10));
            _hasTimerBufferWritten = true;
            _timerBottomText.SetCharArray(_timerCharBuffer, 0, 8);
        }

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int minutes = (int)(seconds / 60f);
            float rest = seconds - minutes * 60f;
            return $"{minutes:00}:{rest:00.00}";
        }
    }
}
