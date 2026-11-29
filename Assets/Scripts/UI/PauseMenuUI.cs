using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RacingGame
{
    /// <summary>
    /// Menu Tạm dừng (sortingOrder = 30) và bảng Hướng dẫn điều khiển 100% thuần Việt.
    /// Phân cấp thị giác gọn gàng, dirty-checked telemetry (zero GC trong Update).
    /// </summary>
    [DisallowMultipleComponent]
    public class PauseMenuUI : MonoBehaviour
    {
        private readonly struct ControlBindingEntry
        {
            public readonly string KeyLabel;
            public readonly string ActionTitle;
            public readonly string Description;

            public ControlBindingEntry(string keyLabel, string actionTitle, string description)
            {
                KeyLabel = keyLabel;
                ActionTitle = actionTitle;
                Description = description;
            }
        }

        private static readonly ControlBindingEntry[] RealControlBindings =
        {
            new ControlBindingEntry("W / ↑", "Tăng ga", "Giữ phím để tăng tốc tối đa trên đường đua"),
            new ControlBindingEntry("S / ↓", "Phanh / Giảm tốc", "Giảm tốc khi vào cua gắt hoặc né vật cản"),
            new ControlBindingEntry("A / D", "Đánh lái trái / phải", "Chuyển làn và nghiêng xe (hỗ trợ ← / →)"),
            new ControlBindingEntry("Phím Cách", "Đá đối thủ", "Tung cước đẩy đối thủ khi áp sát"),
            new ControlBindingEntry("M", "Bật / tắt âm thanh", "Chuyển nhanh âm thanh động cơ và hiệu ứng"),
            new ControlBindingEntry("R", "Đua lại nhanh", "Khởi động lại ngay chặng đua hiện tại"),
            new ControlBindingEntry("Esc / P", "Tạm dừng / Tiếp tục", "Tạm dừng hoặc tiếp tục cuộc đua")
        };

        private GameManager _gameManager;
        private CrtScanlineController _crtController;

        private Canvas _canvas;
        private GameObject _pauseRoot;
        private GameObject _pauseCard;
        private GameObject _controlsModal;

        private TMP_Text _statusSubtitleText;
        private TMP_Text _telemetrySpeedText;
        private TMP_Text _telemetryBikeText;
        private TMP_Text _telemetryLapText;

        private Button _resumeButton;
        private Button _restartButton;
        private Button _lobbyButton;
        private Button _quitButton;
        private Button _crtToggleButton;
        private Image _crtToggleBtnImg;
        private TMP_Text _crtToggleLabel;
        private Button _saveRaceButton;
        private Image _saveRaceBtnImg;
        private TMP_Text _saveRaceLabel;
        private Button _controlsGuideButton;
        private Button _closeControlsModalButton;

        // Dirty-check caches for zero-GC Update loop
        private int _lastPausedSpeed = int.MinValue;
        private int _lastPausedLap = -1;
        private int _lastPausedTotalLaps = -1;
        private string _lastPausedSkin;
        private int _lastCrtState = -1;

        public Canvas PauseCanvas => _canvas;
        public GameObject PauseRoot => _pauseRoot;
        public GameObject PauseCard => _pauseCard;
        public GameObject ControlsModal => _controlsModal;
        public Button ResumeButton => _resumeButton;
        public Button RestartButton => _restartButton;
        public Button LobbyButton => _lobbyButton;
        public Button QuitButton => _quitButton;
        public Button CrtToggleButton => _crtToggleButton;
        public Button SaveRaceButton => _saveRaceButton;
        public Button ControlsGuideButton => _controlsGuideButton;
        public Button CloseControlsModalButton => _closeControlsModalButton;
        public bool IsShowing => _pauseRoot != null && _pauseRoot.activeSelf;
        public bool IsControlsModalOpen => _controlsModal != null && _controlsModal.activeSelf;

        public void Bind(GameManager gameManager)
        {
            _gameManager = gameManager;
            ResetDirtyCaches();
            EnsureBuilt();
            RefreshState();
        }

        private void Awake()
        {
            EnsureBuilt();
        }

        private void Update()
        {
            RefreshState();
        }

        private void ResetDirtyCaches()
        {
            _lastPausedSpeed = int.MinValue;
            _lastPausedLap = -1;
            _lastPausedTotalLaps = -1;
            _lastPausedSkin = null;
            _lastCrtState = -1;
        }

        public void OpenControlsModal()
        {
            EnsureBuilt();
            if (_pauseCard != null)
            {
                _pauseCard.SetActive(false);
            }
            if (_controlsModal != null)
            {
                _controlsModal.SetActive(true);
            }
        }

        public void CloseControlsModal()
        {
            if (_controlsModal != null)
            {
                _controlsModal.SetActive(false);
            }
            if (_pauseCard != null)
            {
                _pauseCard.SetActive(true);
            }
        }

        public bool ToggleCrtFromPause()
        {
            EnsureBuilt();
            CrtScanlineController crt = ResolveCrtController();
            bool enabledState;
            if (crt != null)
            {
                enabledState = crt.ToggleCrt();
            }
            else
            {
                enabledState = PlayerPrefs.GetInt(CrtScanlineController.PlayerPrefsKey, 0) == 0;
                PlayerPrefs.SetInt(CrtScanlineController.PlayerPrefsKey, enabledState ? 1 : 0);
                PlayerPrefs.Save();
            }

            RefreshCrtButtonVisual(enabledState, force: true);
            return enabledState;
        }

        public void RefreshState()
        {
            EnsureBuilt();
            bool shouldShow = _gameManager != null && _gameManager.IsPaused &&
                              (_gameManager.CurrentFlowState == GameFlowState.Racing ||
                               _gameManager.CurrentFlowState == GameFlowState.Countdown);

            if (_pauseRoot.activeSelf != shouldShow)
            {
                _pauseRoot.SetActive(shouldShow);
                if (!shouldShow)
                {
                    CloseControlsModal();
                }
                else
                {
                    ResetDirtyCaches();
                    ResetSaveRaceButtonVisual();
                }
            }

            if (!shouldShow) return;

            RefreshPauseTelemetry();
            RefreshCrtButtonVisual(ReadCurrentCrtState(), force: false);
        }

        private void RefreshPauseTelemetry()
        {
            if (_gameManager == null) return;

            string skinName = "Xanh Điện";
            if (_gameManager.SkinManager != null && _gameManager.SkinManager.SelectedSkin != null)
            {
                skinName = _gameManager.SkinManager.SelectedSkin.DisplayName;
            }

            int currentLap = 1;
            int totalLaps = Mathf.Max(1, _gameManager.TotalLaps);
            if (_gameManager.LapManager != null && _gameManager.PlayerCar != null)
            {
                RacerProgress progress = _gameManager.LapManager.GetProgress(_gameManager.PlayerCar);
                if (progress != null)
                {
                    currentLap = Mathf.Clamp(progress.CompletedLaps + 1, 1, totalLaps);
                }
            }

            int speedKmh = 0;
            if (_gameManager.PlayerCar != null && _gameManager.PlayerCar.Physics != null)
            {
                speedKmh = Mathf.RoundToInt(Mathf.Abs(_gameManager.PlayerCar.Physics.SpeedKmh));
            }

            bool skinOrLapChanged = currentLap != _lastPausedLap ||
                                    totalLaps != _lastPausedTotalLaps ||
                                    !string.Equals(skinName, _lastPausedSkin, System.StringComparison.Ordinal);

            if (skinOrLapChanged)
            {
                _lastPausedLap = currentLap;
                _lastPausedTotalLaps = totalLaps;
                _lastPausedSkin = skinName;

                if (_statusSubtitleText != null)
                {
                    _statusSubtitleText.text = $"{skinName}  •  Vòng {currentLap}/{totalLaps}";
                }
                if (_telemetryBikeText != null)
                {
                    _telemetryBikeText.text = skinName;
                }
                if (_telemetryLapText != null)
                {
                    _telemetryLapText.text = $"Vòng {currentLap}/{totalLaps}";
                }
            }

            if (speedKmh != _lastPausedSpeed)
            {
                _lastPausedSpeed = speedKmh;
                if (_telemetrySpeedText != null)
                {
                    _telemetrySpeedText.text = $"{speedKmh} km/h";
                }
            }
        }

        private CrtScanlineController ResolveCrtController()
        {
            if (_crtController == null)
            {
                _crtController = FindAnyObjectByType<CrtScanlineController>();
            }
            return _crtController;
        }

        private bool ReadCurrentCrtState()
        {
            CrtScanlineController crt = ResolveCrtController();
            if (crt != null) return crt.IsEnabled;
            return PlayerPrefs.GetInt(CrtScanlineController.PlayerPrefsKey, 0) != 0;
        }

        private void RefreshCrtButtonVisual(bool crtEnabled, bool force = false)
        {
            int stateCode = crtEnabled ? 1 : 0;
            if (!force && stateCode == _lastCrtState) return;
            _lastCrtState = stateCode;

            if (_crtToggleLabel != null)
            {
                _crtToggleLabel.text = crtEnabled ? "Màn hình cổ: Bật" : "Màn hình cổ: Tắt";
                _crtToggleLabel.color = crtEnabled ? LobbyUiBuilder.ElectricCyan : LobbyUiBuilder.TextPrimary;
            }
            if (_crtToggleBtnImg != null)
            {
                _crtToggleBtnImg.color = crtEnabled
                    ? new Color(0.08f, 0.24f, 0.28f, 1f)
                    : LobbyUiBuilder.SurfaceHigh;
            }
        }

        private void EnsureBuilt()
        {
            if (_canvas != null) return;

            RoadRashUiSprites.EnsureEventSystem();

            GameObject canvasObj = new GameObject("PauseMenuCanvas");
            canvasObj.transform.SetParent(transform, false);
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject scrimObj = new GameObject("PauseRoot");
            scrimObj.transform.SetParent(canvasObj.transform, false);
            RectTransform scrimRt = scrimObj.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(scrimRt);
            Image scrimImg = scrimObj.AddComponent<Image>();
            scrimImg.color = new Color(0.024f, 0.035f, 0.059f, 0.84f);
            _pauseRoot = scrimObj;

            BuildPauseCard();
            BuildControlsModal();

            RefreshCrtButtonVisual(ReadCurrentCrtState(), force: true);
            _pauseRoot.SetActive(false);
        }

        private void BuildPauseCard()
        {
            Image cardBg = LobbyUiBuilder.CreateCyberPanel(
                _pauseRoot.transform, "PauseCard", LobbyUiBuilder.SurfaceModal, LobbyUiBuilder.ElectricCyan, raycastTarget: true);
            _pauseCard = cardBg.gameObject;

            RectTransform cardRt = cardBg.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(600f, 548f);

            TMP_Text title = LobbyUiBuilder.CreateTmpText(
                _pauseCard.transform, "PauseTitle", "TẠM DỪNG",
                LobbyUiBuilder.FontModalTitle, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.PlaceTop(title.rectTransform, -24f, 540f, 36f);

            _statusSubtitleText = LobbyUiBuilder.CreateTmpText(
                _pauseCard.transform, "StatusSubtitle",
                "Xanh Điện  •  Vòng 1/3",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.Center, FontStyles.Normal);
            LobbyUiBuilder.PlaceTop(_statusSubtitleText.rectTransform, -64f, 540f, 24f);

            // 3-Column Live Telemetry Strip
            GameObject teleRow = new GameObject("TelemetryStrip");
            teleRow.transform.SetParent(_pauseCard.transform, false);
            RectTransform teleRt = teleRow.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(teleRt, 28f, -100f, 544f, 64f);

            HorizontalLayoutGroup teleHlg = teleRow.AddComponent<HorizontalLayoutGroup>();
            teleHlg.spacing = 12f;
            teleHlg.childControlWidth = true;
            teleHlg.childControlHeight = true;
            teleHlg.childForceExpandWidth = true;
            teleHlg.childForceExpandHeight = true;

            _telemetrySpeedText = CreateTelemetryCell(teleRow.transform, "TelemetrySpeed", "Vận tốc", "0 km/h", LobbyUiBuilder.TextPrimary);
            _telemetryBikeText = CreateTelemetryCell(teleRow.transform, "TelemetryBike", "Xe đang đi", "Xanh Điện", LobbyUiBuilder.SafetyAmber);
            _telemetryLapText = CreateTelemetryCell(teleRow.transform, "TelemetryLap", "Tiến độ", "Vòng 1/3", LobbyUiBuilder.ElectricCyan);

            // Utility Row (Classic screen filter, Save mid-race, Controls guide)
            GameObject utilRow = new GameObject("UtilityButtonsRow");
            utilRow.transform.SetParent(_pauseCard.transform, false);
            RectTransform utilRt = utilRow.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(utilRt, 28f, -180f, 544f, 44f);

            HorizontalLayoutGroup utilHlg = utilRow.AddComponent<HorizontalLayoutGroup>();
            utilHlg.spacing = 12f;
            utilHlg.childControlWidth = true;
            utilHlg.childControlHeight = true;
            utilHlg.childForceExpandWidth = true;
            utilHlg.childForceExpandHeight = true;

            _crtToggleButton = LobbyUiBuilder.CreateCyberButton(
                utilRow.transform, "CrtToggleBtn", "Màn hình cổ: Tắt",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption);
            _crtToggleBtnImg = _crtToggleButton.GetComponent<Image>();
            _crtToggleLabel = LobbyUiBuilder.GetPrimaryLabel(_crtToggleButton);
            _crtToggleButton.onClick.AddListener(() => ToggleCrtFromPause());

            _saveRaceButton = LobbyUiBuilder.CreateCyberButton(
                utilRow.transform, "SaveRaceBtn", "Lưu ván đua",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.SafetyAmber, LobbyUiBuilder.FontCaption);
            _saveRaceBtnImg = _saveRaceButton.GetComponent<Image>();
            _saveRaceLabel = LobbyUiBuilder.GetPrimaryLabel(_saveRaceButton);
            _saveRaceButton.onClick.AddListener(OnSaveMidRaceClicked);

            _controlsGuideButton = LobbyUiBuilder.CreateCyberButton(
                utilRow.transform, "ControlsGuideBtn", "Hướng dẫn phím",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption);
            _controlsGuideButton.onClick.AddListener(OpenControlsModal);

            // Core 4 Action Buttons Stack (clear hierarchy: Resume is primary CTA)
            GameObject btnStack = new GameObject("ActionButtonsStack");
            btnStack.transform.SetParent(_pauseCard.transform, false);
            RectTransform stackRt = btnStack.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(stackRt, 28f, -242f, 544f, 240f);

            VerticalLayoutGroup stackVlg = btnStack.AddComponent<VerticalLayoutGroup>();
            stackVlg.spacing = 12f;
            stackVlg.childControlWidth = true;
            stackVlg.childControlHeight = true;
            stackVlg.childForceExpandWidth = true;
            stackVlg.childForceExpandHeight = true;

            _resumeButton = LobbyUiBuilder.CreateCyberButton(
                btnStack.transform, "ResumeBtn", "► Tiếp tục",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontHeading);
            _resumeButton.onClick.AddListener(() =>
            {
                CloseControlsModal();
                if (_gameManager != null) _gameManager.ResumeGame();
            });

            _restartButton = LobbyUiBuilder.CreateCyberButton(
                btnStack.transform, "RestartBtn", "↻ Đua lại",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody);
            _restartButton.onClick.AddListener(() =>
            {
                CloseControlsModal();
                if (_gameManager != null)
                {
                    _gameManager.ResumeGame();
                    _gameManager.StartRace();
                }
            });

            _lobbyButton = LobbyUiBuilder.CreateCyberButton(
                btnStack.transform, "LobbyBtn", "Về sảnh chính",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody);
            _lobbyButton.onClick.AddListener(() =>
            {
                CloseControlsModal();
                if (_gameManager != null)
                {
                    _gameManager.ResumeGame();
                    _gameManager.OpenMenu();
                }
            });

            _quitButton = LobbyUiBuilder.CreateCyberButton(
                btnStack.transform, "QuitGameBtn", "Thoát trò chơi",
                new Color(0.42f, 0.14f, 0.15f, 1f), LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody);
            _quitButton.onClick.AddListener(() =>
            {
                if (_gameManager != null)
                {
                    _gameManager.QuitGame();
                }
                else
                {
                    Application.Quit();
                }
            });

            // Concise bottom hint
            TMP_Text cheatTxt = LobbyUiBuilder.CreateTmpText(
                _pauseCard.transform, "CheatSheetText",
                "Nhấn Esc hoặc P để quay lại đường đua",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.Center, FontStyles.Normal);
            LobbyUiBuilder.PlaceTopLeft(cheatTxt.rectTransform, 28f, -502f, 544f, 26f);
        }

        private void BuildControlsModal()
        {
            Image modalBg = LobbyUiBuilder.CreateCyberPanel(
                _pauseRoot.transform, "ControlsModal", LobbyUiBuilder.SurfaceModal, LobbyUiBuilder.ElectricCyan, raycastTarget: true);
            _controlsModal = modalBg.gameObject;

            RectTransform rt = modalBg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(660f, 560f);

            TMP_Text title = LobbyUiBuilder.CreateTmpText(
                _controlsModal.transform, "ControlsTitle", "Hướng dẫn điều khiển",
                LobbyUiBuilder.FontModalTitle, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            LobbyUiBuilder.PlaceTopLeft(title.rectTransform, 28f, -20f, 520f, 38f);

            Button closeXBtn = LobbyUiBuilder.CreateCyberButton(
                _controlsModal.transform, "CloseControlsXBtn", "×",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontHeading);
            LobbyUiBuilder.PlaceTopRight(closeXBtn.GetComponent<RectTransform>(), -24f, -18f, 44f, 44f);
            closeXBtn.onClick.AddListener(CloseControlsModal);

            GameObject listObj = new GameObject("KeybindingsList");
            listObj.transform.SetParent(_controlsModal.transform, false);
            RectTransform listRt = listObj.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(listRt, 28f, -74f, 604f, 404f);

            VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(0, 0, 2, 2);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            for (int i = 0; i < RealControlBindings.Length; i++)
            {
                BuildControlBindingRow(listObj.transform, i, RealControlBindings[i]);
            }

            _closeControlsModalButton = LobbyUiBuilder.CreateCyberButton(
                _controlsModal.transform, "ConfirmControlsBtn", "✓ Đã hiểu",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontBody);
            RectTransform closeBtnRt = _closeControlsModalButton.GetComponent<RectTransform>();
            closeBtnRt.anchorMin = new Vector2(0.5f, 0f);
            closeBtnRt.anchorMax = new Vector2(0.5f, 0f);
            closeBtnRt.pivot = new Vector2(0.5f, 0f);
            closeBtnRt.anchoredPosition = new Vector2(0f, 20f);
            closeBtnRt.sizeDelta = new Vector2(604f, 46f);
            _closeControlsModalButton.onClick.AddListener(CloseControlsModal);

            _controlsModal.SetActive(false);
        }

        private static void BuildControlBindingRow(Transform parent, int index, ControlBindingEntry entry)
        {
            Image rowBg = LobbyUiBuilder.CreateCyberPanel(
                parent, $"BindingRow_{index}", LobbyUiBuilder.SurfaceLow);

            Image keyBg = LobbyUiBuilder.CreateCyberPanel(
                rowBg.transform, "Keycap", LobbyUiBuilder.SurfaceHigh);
            RectTransform keyRt = keyBg.rectTransform;
            keyRt.anchorMin = new Vector2(0.015f, 0.14f);
            keyRt.anchorMax = new Vector2(0.24f, 0.86f);
            keyRt.offsetMin = Vector2.zero;
            keyRt.offsetMax = Vector2.zero;

            TMP_Text keyTxt = LobbyUiBuilder.CreateTmpText(
                keyBg.transform, "KeyLabel", entry.KeyLabel,
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.Center, FontStyles.Bold);
            LobbyUiBuilder.StretchFill(keyTxt.rectTransform, 6f, 2f);

            TMP_Text actionTxt = LobbyUiBuilder.CreateTmpText(
                rowBg.transform, "ActionTitle", entry.ActionTitle,
                LobbyUiBuilder.FontBody, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            RectTransform actRt = actionTxt.rectTransform;
            actRt.anchorMin = new Vector2(0.27f, 0.48f);
            actRt.anchorMax = new Vector2(0.98f, 0.96f);
            actRt.offsetMin = Vector2.zero;
            actRt.offsetMax = Vector2.zero;

            TMP_Text descTxt = LobbyUiBuilder.CreateTmpText(
                rowBg.transform, "ActionDesc", entry.Description,
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            RectTransform descRt = descTxt.rectTransform;
            descRt.anchorMin = new Vector2(0.27f, 0.04f);
            descRt.anchorMax = new Vector2(0.98f, 0.50f);
            descRt.offsetMin = Vector2.zero;
            descRt.offsetMax = Vector2.zero;
        }

        private static TMP_Text CreateTelemetryCell(
            Transform parent, string name, string caption, string initialValue, Color valueColor)
        {
            Image box = LobbyUiBuilder.CreateCyberPanel(parent, name, LobbyUiBuilder.SurfaceContainer);

            TMP_Text capTxt = LobbyUiBuilder.CreateTmpText(
                box.transform, "Caption", caption,
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.Center, FontStyles.Normal);
            RectTransform crt = capTxt.rectTransform;
            crt.anchorMin = new Vector2(0f, 0.54f);
            crt.anchorMax = new Vector2(1f, 0.94f);
            crt.offsetMin = new Vector2(8f, 0f);
            crt.offsetMax = new Vector2(-8f, 0f);

            TMP_Text valTxt = LobbyUiBuilder.CreateTmpText(
                box.transform, "Value", initialValue,
                LobbyUiBuilder.FontBody, valueColor,
                TextAlignmentOptions.Center, FontStyles.Bold);
            RectTransform vrt = valTxt.rectTransform;
            vrt.anchorMin = new Vector2(0f, 0.06f);
            vrt.anchorMax = new Vector2(1f, 0.54f);
            vrt.offsetMin = new Vector2(8f, 0f);
            vrt.offsetMax = new Vector2(-8f, 0f);
            return valTxt;
        }

        private void OnSaveMidRaceClicked()
        {
            if (_gameManager == null) return;
            bool saved = _gameManager.SaveMidRaceState();
            if (_saveRaceLabel != null)
            {
                _saveRaceLabel.text = saved ? "✓ Đã lưu" : "Lưu thất bại";
                _saveRaceLabel.color = saved ? LobbyUiBuilder.SuccessGreen : LobbyUiBuilder.DangerRed;
            }
            if (_saveRaceBtnImg != null)
            {
                _saveRaceBtnImg.color = saved
                    ? new Color(0.08f, 0.24f, 0.17f, 1f)
                    : new Color(0.34f, 0.13f, 0.14f, 1f);
            }
        }

        private void ResetSaveRaceButtonVisual()
        {
            if (_saveRaceLabel != null)
            {
                _saveRaceLabel.text = "Lưu ván đua";
                _saveRaceLabel.color = LobbyUiBuilder.SafetyAmber;
            }
            if (_saveRaceBtnImg != null)
            {
                _saveRaceBtnImg.color = LobbyUiBuilder.SurfaceHigh;
            }
        }
    }
}
