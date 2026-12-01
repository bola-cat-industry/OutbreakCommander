using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Networking;
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.UI
{
    /// <summary>
    /// Authentic Context-Sensitive Supreme Commander 2120 HUD:
    /// - Start Screen with Logo, Live 600m 3D Outbreak Backdrop & 3 Faction Cards with Indie Portraits
    /// - Top Bar: Mass & Energy Streaming Meters, Stall Warning, Civilians, Hive Goal, Breed Evolutions
    /// - Dynamic Context-Sensitive Bottom Command Deck:
    ///     * ACU Selected -> T1 (or T2/T3) Build Buttons + 3 ACU Self-Upgrades + Overcharge + Reclaim
    ///     * T1/T2/T3 Engineer Selected -> Exact tier-appropriate Build Buttons + Reclaim
    ///     * Factory Selected -> Domain & Tier-appropriate Units + T1/T2/T3 Engineers + Factory T2/T3 Upgrade + Repeat
    ///     * Mass Extractor Selected -> T2/T3 Upgrade + Adjacency Storage Bonus readout
    ///     * Bridge / City Selected -> C4 Blow/Rebuild or Evacuate
    /// - 600m x 600m Interactive Tactical Minimap (150x150 live pixels, click to jump camera!)
    /// </summary>
    public class GameHudController : MonoBehaviour
    {
        public static GameHudController Instance { get; private set; }

        private Canvas _canvas;
        private Sprite _whiteSprite;
        private Sprite _logoSprite;

        // Screens
        private GameObject _titleScreen;
        private GameObject _hudRoot;
        private GameObject _controlsHelpPanel;
        private GameObject _pauseScreen;
        private GameObject _endScreen;
        private UnityEngine.UI.Image _fadeOverlay;

        public bool IsControlsHelpOpen => _controlsHelpPanel != null && _controlsHelpPanel.activeSelf;

        public void ToggleControlsHelp()
        {
            if (_controlsHelpPanel == null) return;
            _controlsHelpPanel.SetActive(!_controlsHelpPanel.activeSelf);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void CloseControlsHelp()
        {
            if (_controlsHelpPanel != null && _controlsHelpPanel.activeSelf)
                _controlsHelpPanel.SetActive(false);
        }

        // Title Faction Cards & Online Co-op Lobby
        private readonly UnityEngine.UI.Image[] _factionCardBorders = new UnityEngine.UI.Image[3];
        private TextMeshProUGUI _titlePromptText;
        private GameObject _titleIdleRow;
        private GameObject _titleLanSubRow;
        private GameObject _titleLobbyRow;
        private TMP_InputField _joinCodeInput;
        private TMP_InputField _lanIpInput;
        private TextMeshProUGUI _lobbyCodeText;
        private TextMeshProUGUI _lobbyPlayersText;
        private UnityEngine.UI.Button _lobbyStartMatchBtn;
        private GameObject _lobbyClientWaitLabel;
        private UnityEngine.UI.Image[] _startSpotImgs;
        private TextMeshProUGUI[] _startSpotLabels;

        // Top Bar
        private UnityEngine.UI.Image _energyFill;
        private UnityEngine.UI.Image _massFill;
        private UnityEngine.UI.Image _hiveFill;
        private TextMeshProUGUI _energyText;
        private TextMeshProUGUI _massText;
        private TextMeshProUGUI _civiliansText;
        private TextMeshProUGUI _hiveText;
        private TextMeshProUGUI _evolutionText;
        private TextMeshProUGUI _zoomModeText;

        // Commander Radio Feed
        private GameObject _radioPanel;
        private UnityEngine.UI.Image _radioPortrait;
        private TextMeshProUGUI _radioNameText;
        private TextMeshProUGUI _radioQuoteText;
        private float _radioTimer;

        // Interactive 1000m Minimap + Quick-Finder Bar
        private UnityEngine.UI.RawImage _minimapImage;
        private Texture2D _minimapTex;
        private Color32[] _minimapPixels;
        private float _minimapRefreshTimer;
        private TextMeshProUGUI _idleTechBtnText;
        private UnityEngine.UI.Image _idleTechBtnImg;
        private TextMeshProUGUI _idleFacBtnText;
        private UnityEngine.UI.Image _idleFacBtnImg;
        private TextMeshProUGUI _acuBtnText;
        private UnityEngine.UI.Image _acuBtnImg;
        private TextMeshProUGUI _iconsToggleText;
        private UnityEngine.UI.Image _iconsToggleImg;
        public bool AlwaysShowStrategicIcons { get; set; } = true;

        // Context-Sensitive Bottom Command Deck
        private TextMeshProUGUI _selectionTitleText;
        private UnityEngine.UI.Image _selectionTierBadgeBg;
        private TextMeshProUGUI _selectionTierBadgeText;
        private GameObject _selHpRoot;
        private UnityEngine.UI.Image _selHpFill;
        private TextMeshProUGUI _selHpText;
        private GameObject _selShieldRoot;
        private UnityEngine.UI.Image _selShieldFill;
        private TextMeshProUGUI _selShieldText;
        private TextMeshProUGUI _selectionInfoText;
        private GameObject _singleProgressRoot;
        private UnityEngine.UI.Image _singleProgressFill;
        private TextMeshProUGUI _singleProgressLabel;
        private RectTransform _multiSelectGrid;
        private readonly List<GameObject> _multiSelectTiles = new List<GameObject>();
        private string _lastMultiSelectSig = string.Empty;

        private RectTransform _queueStripRoot;
        private readonly List<GameObject> _queueChips = new List<GameObject>();
        private string _lastQueueSig = string.Empty;

        private TextMeshProUGUI _contextHeaderText;
        private GameObject _techTabBarRoot;
        private readonly UnityEngine.UI.Image[] _techTabImgs = new UnityEngine.UI.Image[5];
        private readonly TextMeshProUGUI[] _techTabLabels = new TextMeshProUGUI[5];
        private int _activeTechTab = 1; // 1=T1, 2=T2, 3=T3, 4=T4, 5=UPGRADES
        private RectTransform _dynamicActionGrid;
        private readonly List<GameObject> _dynamicButtons = new List<GameObject>();
        private string _lastContextSignature = string.Empty;
        private string _lastModeBanner = string.Empty;

        // Pooled 2D Screen-Space SupCom Strategic Icons
        private readonly List<UnityEngine.UI.Image> _strategicIconPool = new List<UnityEngine.UI.Image>();
        private RectTransform _strategicIconLayer;

        // Floating World-Space Progress Bars (Blueprints, Upgrades, Factories!)
        private struct WorldProgressBar
        {
            public GameObject Root;
            public RectTransform Rect;
            public UnityEngine.UI.Image Fill;
            public TextMeshProUGUI Label;
        }
        private readonly List<WorldProgressBar> _worldBars = new List<WorldProgressBar>();

        // Selection Drag Box
        private RectTransform _selectionBoxRect;

        // Milestone Banner & Flash
        private RectTransform _milestonePanel;
        private TextMeshProUGUI _milestoneText;
        private UnityEngine.UI.Image _flashOverlay;
        private Coroutine _milestoneRoutine;

        // End Screen
        private TextMeshProUGUI _endTitleText;
        private TextMeshProUGUI _endSummaryText;

        private float _displayEnergyRatio = 1f;
        private float _displayMassRatio = 1f;
        private float _displayHiveRatio = 1f;

        private void Awake()
        {
            Instance = this;
            CreateWhiteSprite();
            _logoSprite = Resources.Load<Sprite>("Art/Outbreak2120_Icon");
            EnsureEventSystem();
            BuildCanvasHierarchy();
        }

        private void Start()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged += OnStateChanged;
                ApplyScreenVisibility(GameLoop.Instance.State);
            }
            if (MatchSimulation.Instance != null)
            {
                MatchSimulation.Instance.MilestoneAnnouncement += ShowMilestoneBanner;
                MatchSimulation.Instance.CommanderRadioQuote += ShowCommanderQuote;
            }
            HighlightSelectedFactionCard();
        }

        private void OnDestroy()
        {
            if (GameLoop.Instance != null) GameLoop.Instance.StateChanged -= OnStateChanged;
            if (MatchSimulation.Instance != null)
            {
                MatchSimulation.Instance.MilestoneAnnouncement -= ShowMilestoneBanner;
                MatchSimulation.Instance.CommanderRadioQuote -= ShowCommanderQuote;
            }
        }

        private void CreateWhiteSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var w = new Color(1f, 1f, 1f, 1f);
            tex.SetPixels(new[] { w, w, w, w });
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private void EnsureEventSystem()
        {
            var existing = FindObjectsByType<EventSystem>();
            EventSystem es = existing.Length == 0 ? new GameObject("EventSystem").AddComponent<EventSystem>() : existing[0];
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                var legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) Destroy(legacy);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("OutbreakHudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0f; // Match Width so 16:10 MacBooks & narrow windows NEVER clip the right HUD edge!

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildHudRoot(canvasGo.transform);
            BuildControlsHelpPanel(canvasGo.transform);
            BuildTitleScreen(canvasGo.transform);
            BuildPauseScreen(canvasGo.transform);
            BuildEndScreen(canvasGo.transform);
            BuildFlashAndFadeOverlays(canvasGo.transform);
        }

        private void BuildTitleScreen(Transform root)
        {
            _titleScreen = new GameObject("TitleScreen");
            var rect = _titleScreen.AddComponent<RectTransform>();
            rect.SetParent(root, false);
            Stretch(rect);

            var header = CreatePanel("TitleHeader", rect, Palette.UiTitleCard, Palette.UiBorder);
            header.anchorMin = new Vector2(0.5f, 1f);
            header.anchorMax = new Vector2(0.5f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -26f);
            header.sizeDelta = new Vector2(1080f, 136f);

            if (_logoSprite != null)
            {
                var logoGo = new GameObject("GameLogo");
                var lRect = logoGo.AddComponent<RectTransform>();
                lRect.SetParent(header, false);
                lRect.anchorMin = new Vector2(0f, 0.5f);
                lRect.anchorMax = new Vector2(0f, 0.5f);
                lRect.pivot = new Vector2(0f, 0.5f);
                lRect.anchoredPosition = new Vector2(20f, 0f);
                lRect.sizeDelta = new Vector2(104f, 104f);
                var lImg = logoGo.AddComponent<UnityEngine.UI.Image>();
                lImg.sprite = _logoSprite;
                lImg.preserveAspect = true;
            }

            var title = CreateLabel(header, "GameTitle", new Vector2(146f, -16f), new Vector2(910f, 64f), "OUTBREAK COMMANDER 2120", 50, Palette.PlayerPrimary, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;

            CreateLabel(header, "Subtitle", new Vector2(148f, -82f), new Vector2(910f, 36f),
                "600m 3D-ARCHIPEL  •  ECHTE SUPCOM T1–T3 TECHNIKER & FABRIK-UPGRADES  •  MASSE, ENERGIE & SPEICHER",
                15, Palette.UiTextLight, TextAlignmentOptions.Left);

            var dock = CreatePanel("FactionDock", rect, Palette.UiTitleCard, Palette.UiBorder);
            dock.anchorMin = new Vector2(0.5f, 0f);
            dock.anchorMax = new Vector2(0.5f, 0f);
            dock.pivot = new Vector2(0.5f, 0f);
            dock.anchoredPosition = new Vector2(0f, 20f);
            dock.sizeDelta = new Vector2(1520f, 472f);

            CreateLabel(dock, "ChooseFactionTitle", new Vector2(24f, -12f), new Vector2(900f, 30f),
                "WÄHLE DEINE MENSCHEN-FRAKTION (STARTET MIT T1 ACU COMMANDER):", 19, Palette.EnergyAccent, TextAlignmentOptions.Left);

            for (int i = 0; i < 3; i++)
            {
                var fac = FactionDefinitions.All[i];
                int capturedIdx = i;
                var card = CreatePanel($"FactionCard_{fac.Id}", dock, Palette.UiPanelAlt, fac.PrimaryColor);
                card.anchorMin = new Vector2(0f, 1f);
                card.anchorMax = new Vector2(0f, 1f);
                card.pivot = new Vector2(0f, 1f);
                card.anchoredPosition = new Vector2(24f + i * 498f, -52f);
                card.sizeDelta = new Vector2(478f, 230f);

                _factionCardBorders[i] = card.GetComponent<UnityEngine.UI.Image>();
                var cardBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                cardBtn.targetGraphic = _factionCardBorders[i];
                cardBtn.onClick.AddListener(() =>
                {
                    FactionDefinitions.SelectedFaction = (FactionId)capturedIdx;
                    SynthAudioManager.Instance?.PlayUiClick();
                    HighlightSelectedFactionCard();
                    CoopNetworkBridge.Instance?.RequestLocalFactionChange((byte)capturedIdx);
                });

                var portGo = new GameObject("Portrait");
                var pRect = portGo.AddComponent<RectTransform>();
                pRect.SetParent(card, false);
                pRect.anchorMin = new Vector2(0f, 1f);
                pRect.anchorMax = new Vector2(0f, 1f);
                pRect.pivot = new Vector2(0f, 1f);
                pRect.anchoredPosition = new Vector2(14f, -14f);
                pRect.sizeDelta = new Vector2(114f, 114f);
                var pImg = portGo.AddComponent<UnityEngine.UI.Image>();
                var pSprite = Resources.Load<Sprite>(fac.PortraitResourcePath);
                pImg.sprite = pSprite != null ? pSprite : _whiteSprite;
                pImg.color = pSprite != null ? Palette.UiTextLight : fac.PrimaryColor;
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;

                var fName = CreateLabel(card, "FacName", new Vector2(140f, -12f), new Vector2(326f, 30f), fac.Name.ToUpper(), 19, fac.PrimaryColor, TextAlignmentOptions.Left);
                fName.fontStyle = FontStyles.Bold;
                CreateLabel(card, "CmdName", new Vector2(140f, -42f), new Vector2(326f, 22f), fac.CommanderName, 15, Palette.UiTextLight, TextAlignmentOptions.Left);
                CreateLabel(card, "CmdTrait", new Vector2(140f, -66f), new Vector2(326f, 44f), fac.CommanderTrait, 13, Palette.UiTextMuted, TextAlignmentOptions.TopLeft);
                CreateLabel(card, "FacBonus", new Vector2(14f, -132f), new Vector2(450f, 38f), fac.BonusSummary, 13, fac.AccentColor, TextAlignmentOptions.TopLeft);
                CreateLabel(card, "FacExcl", new Vector2(14f, -170f), new Vector2(450f, 24f), fac.ExclusiveSummary, 12, Palette.EnergyAccent, TextAlignmentOptions.Left);
                CreateLabel(card, "FacExp", new Vector2(14f, -196f), new Vector2(450f, 24f), $"Signatur-Experimental (T4): {fac.ExperimentalName}", 13, Palette.UiTextLight, TextAlignmentOptions.Left);
            }

            BuildStartSpotRow(dock);

            // Default Solo + Online Host/Join Strip
            var idleGo = new GameObject("TitleIdleRow");
            _titleIdleRow = idleGo;
            var idleRect = idleGo.AddComponent<RectTransform>();
            idleRect.SetParent(dock, false);
            idleRect.anchorMin = new Vector2(0f, 0f);
            idleRect.anchorMax = new Vector2(1f, 0f);
            idleRect.pivot = new Vector2(0.5f, 0f);
            idleRect.anchoredPosition = new Vector2(0f, 44f);
            idleRect.sizeDelta = new Vector2(-48f, 76f);

            var deployBtn = CreateButton(idleRect, "DeployButton", "SOLO STARTEN", Palette.PlayerPrimary, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
            });
            PlaceButton(deployBtn, new Vector2(0f, 14f), new Vector2(240f, 52f));

            var hostOnlineBtn = CreateButton(idleRect, "HostOnlineBtn", "ONLINE HOSTEN (CODE)", Palette.CivilianAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                _ = MultiplayerSessionManager.Instance?.HostOnlineAsync();
            });
            PlaceButton(hostOnlineBtn, new Vector2(256f, 14f), new Vector2(270f, 52f));

            _joinCodeInput = CreateInputField(idleRect, "JoinCodeInput", "CODE (Z.B. K7P9X)", new Vector2(548f, 14f), new Vector2(230f, 52f));

            var joinOnlineBtn = CreateButton(idleRect, "JoinOnlineBtn", "BEITRETEN", Palette.EnergyAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                _ = MultiplayerSessionManager.Instance?.JoinOnlineByCodeAsync(_joinCodeInput != null ? _joinCodeInput.text : string.Empty);
            });
            PlaceButton(joinOnlineBtn, new Vector2(790f, 14f), new Vector2(170f, 52f));

            var lanToggleBtn = CreateButton(idleRect, "LanToggleBtn", "LAN / DIREKT-IP", Palette.PlayerDark, Palette.UiTextLight, () =>
            {
                if (_titleLanSubRow != null) _titleLanSubRow.SetActive(!_titleLanSubRow.activeSelf);
                SynthAudioManager.Instance?.PlayUiClick();
            });
            PlaceButton(lanToggleBtn, new Vector2(982f, 14f), new Vector2(180f, 52f));

            // Optional Direct LAN / IP sub-row tucked neatly inside right edge of Idle Row
            var lanGo = new GameObject("TitleLanSubRow");
            _titleLanSubRow = lanGo;
            var lanRect = lanGo.AddComponent<RectTransform>();
            lanRect.SetParent(idleRect, false);
            lanRect.anchorMin = new Vector2(1f, 0f);
            lanRect.anchorMax = new Vector2(1f, 0f);
            lanRect.pivot = new Vector2(1f, 0f);
            lanRect.anchoredPosition = new Vector2(0f, 14f);
            lanRect.sizeDelta = new Vector2(292f, 52f);

            var lanHostBtn = CreateButton(lanRect, "LanHostBtn", "HOST", Palette.PlayerPrimary, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                MultiplayerSessionManager.Instance?.HostDirectLan();
            });
            PlaceButton(lanHostBtn, new Vector2(0f, 0f), new Vector2(72f, 52f));

            _lanIpInput = CreateInputField(lanRect, "LanIpInput", "127.0.0.1", new Vector2(80f, 0f), new Vector2(132f, 52f));
            if (_lanIpInput != null) _lanIpInput.text = "127.0.0.1";

            var lanJoinBtn = CreateButton(lanRect, "LanJoinBtn", "JOIN", Palette.EnergyAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                MultiplayerSessionManager.Instance?.JoinDirectLan(_lanIpInput != null ? _lanIpInput.text : "127.0.0.1");
            });
            PlaceButton(lanJoinBtn, new Vector2(220f, 0f), new Vector2(72f, 52f));
            lanGo.SetActive(false);

            // Active Online / LAN Co-op Lobby Row
            var lobGo = new GameObject("TitleLobbyRow");
            _titleLobbyRow = lobGo;
            var lobRect = lobGo.AddComponent<RectTransform>();
            lobRect.SetParent(dock, false);
            lobRect.anchorMin = new Vector2(0f, 0f);
            lobRect.anchorMax = new Vector2(1f, 0f);
            lobRect.pivot = new Vector2(0.5f, 0f);
            lobRect.anchoredPosition = new Vector2(0f, 44f);
            lobRect.sizeDelta = new Vector2(-48f, 76f);

            var codeBox = CreatePanel("LobbyCodeBox", lobRect, Palette.ShadowDeep, Palette.EnergyAccent);
            codeBox.anchorMin = Vector2.zero;
            codeBox.anchorMax = Vector2.zero;
            codeBox.pivot = Vector2.zero;
            codeBox.anchoredPosition = new Vector2(0f, 10f);
            codeBox.sizeDelta = new Vector2(310f, 56f);
            _lobbyCodeText = CreateLabel(codeBox, "LobbyCodeText", new Vector2(10f, -6f), new Vector2(205f, 44f), "CODE: ...", 20, Palette.EnergyAccent, TextAlignmentOptions.Left);
            _lobbyCodeText.fontStyle = FontStyles.Bold;

            var copyBtn = CreateButton(codeBox, "CopyCodeBtn", "KOPIEREN", Palette.PlayerDark, Palette.UiTextLight, () =>
            {
                string c = MultiplayerSessionManager.Instance?.JoinCode ?? string.Empty;
                if (!string.IsNullOrEmpty(c)) GUIUtility.systemCopyBuffer = c;
                SynthAudioManager.Instance?.PlayUiClick();
            });
            PlaceButton(copyBtn, new Vector2(216f, 8f), new Vector2(86f, 40f));

            var playersBox = CreatePanel("LobbyPlayersBox", lobRect, Palette.UiPanelAlt, Palette.UiBorder);
            playersBox.anchorMin = Vector2.zero;
            playersBox.anchorMax = Vector2.zero;
            playersBox.pivot = Vector2.zero;
            playersBox.anchoredPosition = new Vector2(326f, 10f);
            playersBox.sizeDelta = new Vector2(720f, 56f);
            _lobbyPlayersText = CreateLabel(playersBox, "LobbyPlayersText", new Vector2(12f, -6f), new Vector2(696f, 44f), "Warte auf Spieler...", 14, Palette.UiTextLight, TextAlignmentOptions.Left);

            _lobbyStartMatchBtn = CreateButton(lobRect, "LobbyStartBtn", "KOOP-MATCH STARTEN", Palette.CivilianAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                CoopNetworkBridge.Instance?.HostStartMatch();
            });
            PlaceButton(_lobbyStartMatchBtn, new Vector2(1062f, 10f), new Vector2(250f, 56f));

            var waitGo = new GameObject("LobbyClientWaitLabel");
            _lobbyClientWaitLabel = waitGo;
            var wRect = waitGo.AddComponent<RectTransform>();
            wRect.SetParent(lobRect, false);
            wRect.anchorMin = Vector2.zero;
            wRect.anchorMax = Vector2.zero;
            wRect.pivot = Vector2.zero;
            wRect.anchoredPosition = new Vector2(1062f, 10f);
            wRect.sizeDelta = new Vector2(250f, 56f);
            var wTmp = waitGo.AddComponent<TextMeshProUGUI>();
            wTmp.text = "WARTE AUF HOST...";
            wTmp.fontSize = 15;
            wTmp.fontStyle = FontStyles.Bold;
            wTmp.color = Palette.EnergyAccent;
            wTmp.alignment = TextAlignmentOptions.Center;
            waitGo.SetActive(false);

            var leaveBtn = CreateButton(lobRect, "LobbyLeaveBtn", "TRENNEN", Palette.UiDanger, Palette.UiTextLight, () =>
            {
                SynthAudioManager.Instance?.PlayUiClick();
                MultiplayerSessionManager.Instance?.LeaveSession();
            });
            PlaceButton(leaveBtn, new Vector2(1328f, 10f), new Vector2(144f, 56f));
            lobGo.SetActive(false);

            _titlePromptText = CreateLabel(dock, "PromptText", new Vector2(0f, 8f), new Vector2(1440f, 26f),
                "LIVE-AUSBRUCH AUF DEM 1000m-KONTINENT  •  SOLO ODER BIS ZU 4 SPIELER IM ONLINE-KOOP",
                14, Palette.UiTextMuted, TextAlignmentOptions.Center);
            _titlePromptText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _titlePromptText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _titlePromptText.rectTransform.pivot = new Vector2(0.5f, 0f);
        }

        /// <summary>Zeile mit den wählbaren Startplätzen unter den Fraktionskarten (Solo und Lobby).</summary>
        private void BuildStartSpotRow(RectTransform dock)
        {
            var title = CreateLabel(dock, "StartSpotTitle", new Vector2(24f, -296f), new Vector2(150f, 46f),
                "STARTPUNKT:", 17, Palette.EnergyAccent, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;

            int n = StartLocations.Count;
            _startSpotImgs = new UnityEngine.UI.Image[n];
            _startSpotLabels = new TextMeshProUGUI[n];
            for (int i = 0; i < n; i++)
            {
                int captured = i;
                var btn = CreateButton(dock, $"StartSpotBtn_{i}", StartLocations.All[i].Name, Palette.UiPanelAlt, Palette.UiTextLight, () => SelectStartSpot(captured));
                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(180f + i * 264f, -296f);
                r.sizeDelta = new Vector2(254f, 46f);
                _startSpotImgs[i] = btn.GetComponent<UnityEngine.UI.Image>();
                _startSpotLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                _startSpotLabels[i].fontSize = 14;
            }
        }

        private void SelectStartSpot(int spot)
        {
            StartLocations.SelectedIndex = StartLocations.Clamp(spot);
            SynthAudioManager.Instance?.PlayUiClick();
            CoopNetworkBridge.Instance?.RequestLocalStartSpotChange(spot);

            // Kamera schwenkt zum gewählten Platz, damit man sieht, wo man landet.
            var sim = MatchSimulation.Instance;
            if (sim != null && sim.MapGrid != null)
            {
                Vector2 p = StartLocations.Get(spot).Position;
                StrategicCameraController.Instance?.SetTitlePreview(new Vector3(p.x, sim.MapGrid.SampleHeight(p.x, p.y), p.y));
            }
        }

        /// <summary>Hebt den eigenen Startplatz hervor; im Koop zeigt sie belegte Plätze mit Spielernamen.</summary>
        private void UpdateStartSpotRow()
        {
            if (_startSpotImgs == null) return;
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = bridge != null && bridge.IsSpawned;
            int mine = inLobby ? bridge.GetLocalStartSpot() : StartLocations.SelectedIndex;
            if (mine < 0) mine = StartLocations.SelectedIndex;

            for (int i = 0; i < _startSpotImgs.Length; i++)
            {
                var loc = StartLocations.All[i];
                string owner = null;
                if (inLobby)
                {
                    int slotIdx = bridge.GetSlotIndexAtStartSpot(i);
                    if (slotIdx >= 0 && i != mine) owner = bridge.LobbySlots[slotIdx].PlayerName.ToString();
                }

                bool isMine = i == mine;
                var img = _startSpotImgs[i];
                img.color = isMine ? Palette.PlayerDark : (owner != null ? Palette.ShadowDeep : Palette.UiPanelAlt);
                var ol = img.GetComponent<UnityEngine.UI.Outline>();
                if (ol != null)
                {
                    ol.effectColor = isMine ? Palette.EnergyAccent : Palette.UiBorder;
                    ol.effectDistance = isMine ? new Vector2(3f, -3f) : new Vector2(1f, -1f);
                }

                var lbl = _startSpotLabels[i];
                lbl.text = owner != null
                    ? $"{loc.Name}\n<size=11>belegt: {owner}</size>"
                    : $"{loc.Name}\n<size=11>{loc.ShortName}{(isMine ? "  •  DEIN START" : string.Empty)}</size>";
                lbl.color = owner != null ? Palette.UiTextMuted : (isMine ? Palette.EnergyAccent : Palette.UiTextLight);
            }
        }

        private void HighlightSelectedFactionCard()
        {
            int sel = (int)FactionDefinitions.SelectedFaction;
            for (int i = 0; i < 3; i++)
            {
                if (_factionCardBorders[i] == null) continue;
                var fac = FactionDefinitions.All[i];
                _factionCardBorders[i].color = (i == sel) ? Palette.PlayerDark : Palette.UiPanelAlt;
                var ol = _factionCardBorders[i].GetComponent<UnityEngine.UI.Outline>();
                if (ol != null)
                {
                    ol.effectColor = (i == sel) ? fac.AccentColor : Palette.UiBorder;
                    ol.effectDistance = (i == sel) ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
                }
            }
        }

        private void BuildHudRoot(Transform root)
        {
            _hudRoot = new GameObject("GameplayHud");
            var hudRect = _hudRoot.AddComponent<RectTransform>();
            hudRect.SetParent(root, false);
            Stretch(hudRect);

            // Pooled Screen-Space SupCom Strategic Icon Layer (behind top/bottom bars)
            var iconLayerGo = new GameObject("StrategicIconLayer");
            _strategicIconLayer = iconLayerGo.AddComponent<RectTransform>();
            _strategicIconLayer.SetParent(hudRect, false);
            Stretch(_strategicIconLayer);
            for (int i = 0; i < 260; i++)
            {
                var ig = new GameObject($"StratIcon_{i}");
                var ir = ig.AddComponent<RectTransform>();
                ir.SetParent(_strategicIconLayer, false);
                ir.anchorMin = Vector2.zero;
                ir.anchorMax = Vector2.zero;
                ir.pivot = new Vector2(0.5f, 0.5f);
                ir.sizeDelta = new Vector2(22f, 22f);
                var img = ig.AddComponent<UnityEngine.UI.Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                ig.SetActive(false);
                _strategicIconPool.Add(img);
            }

            // Selection Drag Box
            var selGo = new GameObject("SelectionBox");
            _selectionBoxRect = selGo.AddComponent<RectTransform>();
            _selectionBoxRect.SetParent(hudRect, false);
            _selectionBoxRect.anchorMin = Vector2.zero;
            _selectionBoxRect.anchorMax = Vector2.zero;
            _selectionBoxRect.pivot = Vector2.zero;
            var selImg = selGo.AddComponent<UnityEngine.UI.Image>();
            selImg.sprite = _whiteSprite;
            selImg.color = Palette.WithAlpha(Palette.SelectionRing, 0.22f);
            selImg.raycastTarget = false;
            selGo.SetActive(false);

            // TOP ECONOMY & INTEL BAR
            var topBar = CreatePanel("TopCommandBar", hudRect, Palette.UiPanel, Palette.UiBorder);
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.anchoredPosition = new Vector2(0f, -8f);
            topBar.sizeDelta = new Vector2(-24f, 84f);

            BuildResourceMeter(topBar, "MassMeter", new Vector2(16f, -12f), new Vector2(290f, 60f), Palette.CivilianAccent, out _massFill, out _massText);
            BuildResourceMeter(topBar, "EnergyMeter", new Vector2(318f, -12f), new Vector2(310f, 60f), Palette.EnergyAccent, out _energyFill, out _energyText);
            _civiliansText = CreateLabel(topBar, "CiviliansLabel", new Vector2(644f, -10f), new Vector2(226f, 64f), "STADT-EINWOHNER\n510 / 510", 17, Palette.CivilianAccent, TextAlignmentOptions.Left);
            BuildResourceMeter(topBar, "HiveMeter", new Vector2(880f, -12f), new Vector2(290f, 60f), Palette.HiveCore, out _hiveFill, out _hiveText);
            _evolutionText = CreateLabel(topBar, "EvolutionLabel", new Vector2(1186f, -10f), new Vector2(304f, 64f), "BREED-MUTATION IN 68s", 14, Palette.UiWarning, TextAlignmentOptions.Left);
            _zoomModeText = CreateLabel(topBar, "ZoomModeLabel", new Vector2(1498f, -12f), new Vector2(88f, 60f), "3D ANSICHT\n68m", 12, Palette.UiTextMuted, TextAlignmentOptions.Center);

            var iconsBtn = CreateButton(topBar, "IconsToggleButton", "ICONS: AN", Palette.PlayerPrimary, Palette.ShadowDeep, () =>
            {
                AlwaysShowStrategicIcons = !AlwaysShowStrategicIcons;
                if (_iconsToggleText != null) _iconsToggleText.text = AlwaysShowStrategicIcons ? "ICONS: AN" : "ICONS: ZOOM";
                if (_iconsToggleImg != null) _iconsToggleImg.color = AlwaysShowStrategicIcons ? Palette.PlayerPrimary : Palette.PlayerDark;
                if (_iconsToggleText != null) _iconsToggleText.color = AlwaysShowStrategicIcons ? Palette.ShadowDeep : Palette.UiTextLight;
                SynthAudioManager.Instance?.PlayUiClick();
            });
            var icRect = iconsBtn.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(1f, 0.5f);
            icRect.anchorMax = new Vector2(1f, 0.5f);
            icRect.pivot = new Vector2(1f, 0.5f);
            icRect.anchoredPosition = new Vector2(-218f, 0f);
            icRect.sizeDelta = new Vector2(94f, 46f);
            _iconsToggleImg = iconsBtn.GetComponent<UnityEngine.UI.Image>();
            _iconsToggleText = iconsBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (_iconsToggleText != null) { _iconsToggleText.enableAutoSizing = true; _iconsToggleText.fontSizeMin = 9f; _iconsToggleText.fontSizeMax = 12f; }

            var helpBtn = CreateButton(topBar, "HelpButton", "HILFE [F1]", Palette.PlayerDark, Palette.EnergyAccent, ToggleControlsHelp);
            var hRect = helpBtn.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(1f, 0.5f);
            hRect.anchorMax = new Vector2(1f, 0.5f);
            hRect.pivot = new Vector2(1f, 0.5f);
            hRect.anchoredPosition = new Vector2(-116f, 0f);
            hRect.sizeDelta = new Vector2(96f, 46f);

            var pauseBtn = CreateButton(topBar, "PauseButton", "PAUSE", Palette.UiPanelAlt, Palette.UiTextLight, () => GameLoop.Instance?.TogglePause());
            var pRect = pauseBtn.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(1f, 0.5f);
            pRect.anchorMax = new Vector2(1f, 0.5f);
            pRect.pivot = new Vector2(1f, 0.5f);
            pRect.anchoredPosition = new Vector2(-14f, 0f);
            pRect.sizeDelta = new Vector2(94f, 46f);

            // INDIE COMMANDER RADIO FEED
            var radioRect = CreatePanel("CommanderRadio", hudRect, Palette.UiPanel, Palette.PlayerPrimary);
            radioRect.anchorMin = new Vector2(0f, 1f);
            radioRect.anchorMax = new Vector2(0f, 1f);
            radioRect.pivot = new Vector2(0f, 1f);
            radioRect.anchoredPosition = new Vector2(12f, -102f);
            radioRect.sizeDelta = new Vector2(490f, 92f);
            _radioPanel = radioRect.gameObject;

            var rPortGo = new GameObject("RadioPortrait");
            var rpRect = rPortGo.AddComponent<RectTransform>();
            rpRect.SetParent(radioRect, false);
            rpRect.anchorMin = new Vector2(0f, 0.5f);
            rpRect.anchorMax = new Vector2(0f, 0.5f);
            rpRect.pivot = new Vector2(0f, 0.5f);
            rpRect.anchoredPosition = new Vector2(10f, 0f);
            rpRect.sizeDelta = new Vector2(72f, 72f);
            _radioPortrait = rPortGo.AddComponent<UnityEngine.UI.Image>();
            _radioPortrait.preserveAspect = true;

            _radioNameText = CreateLabel(radioRect, "RadioName", new Vector2(94f, -8f), new Vector2(384f, 24f), "COMMANDER", 15, Palette.EnergyAccent, TextAlignmentOptions.Left);
            _radioQuoteText = CreateLabel(radioRect, "RadioQuote", new Vector2(94f, -32f), new Vector2(384f, 54f), "", 14, Palette.UiTextLight, TextAlignmentOptions.TopLeft);
            _radioPanel.SetActive(false);

            // MILESTONE BANNER
            _milestonePanel = CreatePanel("MilestoneBanner", hudRect, Palette.UiPanelAlt, Palette.EnergyAccent);
            _milestonePanel.anchorMin = new Vector2(0.5f, 1f);
            _milestonePanel.anchorMax = new Vector2(0.5f, 1f);
            _milestonePanel.pivot = new Vector2(0.5f, 1f);
            _milestonePanel.anchoredPosition = new Vector2(0f, -104f);
            _milestonePanel.sizeDelta = new Vector2(880f, 54f);
            _milestoneText = CreateLabel(_milestonePanel, "MilestoneText", Vector2.zero, Vector2.zero, "", 19, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_milestoneText.rectTransform);
            _milestonePanel.gameObject.SetActive(false);

            // SUBTLE SLEEK WORLD-SPACE PROGRESS BAR POOL (64x6px slim bars over active Blueprints, Factories & Upgrades!)
            var worldBarsHost = new GameObject("WorldProgressBars");
            var wbHostRect = worldBarsHost.AddComponent<RectTransform>();
            wbHostRect.SetParent(hudRect, false);
            Stretch(wbHostRect);
            for (int i = 0; i < 20; i++)
            {
                var barPanel = CreatePanel($"WorldBar_{i}", wbHostRect, Palette.WithAlpha(Palette.ShadowDeep, 0.85f), Palette.WithAlpha(Palette.UiBorder, 0.7f));
                barPanel.anchorMin = Vector2.zero;
                barPanel.anchorMax = Vector2.zero;
                barPanel.pivot = new Vector2(0.5f, 0f);
                barPanel.sizeDelta = new Vector2(64f, 6f);

                var fillGo = new GameObject("Fill");
                var fRect = fillGo.AddComponent<RectTransform>();
                fRect.SetParent(barPanel, false);
                fRect.anchorMin = Vector2.zero;
                fRect.anchorMax = Vector2.one;
                fRect.offsetMin = new Vector2(1f, 1f);
                fRect.offsetMax = new Vector2(-1f, -1f);
                var fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
                fillImg.sprite = _whiteSprite;
                fillImg.type = UnityEngine.UI.Image.Type.Filled;
                fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fillImg.color = Palette.CivilianAccent;
                fillImg.raycastTarget = false;

                var lbl = CreateLabel(barPanel, "Lbl", new Vector2(0f, 14f), new Vector2(110f, 15f), "", 10, Palette.UiTextLight, TextAlignmentOptions.Center);
                lbl.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                lbl.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                lbl.gameObject.SetActive(false);

                barPanel.gameObject.SetActive(false);
                _worldBars.Add(new WorldProgressBar { Root = barPanel.gameObject, Rect = barPanel, Fill = fillImg, Label = lbl });
            }

            // 1000m x 1000m INTERACTIVE TACTICAL MINIMAP + QUICK-FINDER BAR
            BuildTacticalMinimap(hudRect);

            // BOTTOM CONTEXT-SENSITIVE SUPCOM COMMAND DECK (v6.3 Compact 8x2 Icon-Tile Layout, 182px height)
            var deck = CreatePanel("BottomCommandDeck", hudRect, Palette.UiPanel, Palette.PlayerPrimary);
            deck.anchorMin = new Vector2(0f, 0f);
            deck.anchorMax = new Vector2(1f, 0f);
            deck.pivot = new Vector2(0.5f, 0f);
            deck.anchoredPosition = new Vector2(0f, 8f);
            deck.sizeDelta = new Vector2(-24f, 182f);

            // ZONE 1 (Left, 364px): Compact Selection Header + Tier Badge + HP/Shield Bars + Info + 6 Tactical Orders
            var infoPanel = CreatePanel("SelectionPanel", deck, Palette.UiPanelAlt, Palette.UiBorder);
            infoPanel.anchorMin = new Vector2(0f, 0f);
            infoPanel.anchorMax = new Vector2(0f, 1f);
            infoPanel.pivot = new Vector2(0f, 0.5f);
            infoPanel.anchoredPosition = new Vector2(8f, 0f);
            infoPanel.sizeDelta = new Vector2(364f, -14f);

            _selectionTitleText = CreateLabel(infoPanel, "SelectionTitle", new Vector2(10f, -6f), new Vector2(282f, 22f),
                "BEREIT", 14, Palette.UiTextLight, TextAlignmentOptions.Left);
            _selectionTitleText.fontStyle = FontStyles.Bold;

            var badgeRect = CreatePanel("TierBadge", infoPanel, Palette.PlayerDark, Palette.PlayerPrimary);
            badgeRect.anchorMin = new Vector2(1f, 1f);
            badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(1f, 1f);
            badgeRect.anchoredPosition = new Vector2(-8f, -6f);
            badgeRect.sizeDelta = new Vector2(54f, 20f);
            _selectionTierBadgeBg = badgeRect.GetComponent<UnityEngine.UI.Image>();
            _selectionTierBadgeText = CreateLabel(badgeRect, "BadgeTxt", Vector2.zero, Vector2.zero, "T1", 11, Palette.CivilianAccent, TextAlignmentOptions.Center);
            _selectionTierBadgeText.fontStyle = FontStyles.Bold;
            Stretch(_selectionTierBadgeText.rectTransform);

            // Compact Visual HP Bar
            var hpBarRect = CreatePanel("SelHpBar", infoPanel, Palette.ShadowDeep, Palette.UiBorder);
            hpBarRect.anchorMin = new Vector2(0f, 1f);
            hpBarRect.anchorMax = new Vector2(0f, 1f);
            hpBarRect.pivot = new Vector2(0f, 1f);
            hpBarRect.anchoredPosition = new Vector2(10f, -30f);
            hpBarRect.sizeDelta = new Vector2(168f, 16f);
            _selHpRoot = hpBarRect.gameObject;
            var hpFillGo = new GameObject("Fill");
            var hpFillRect = hpFillGo.AddComponent<RectTransform>();
            hpFillRect.SetParent(hpBarRect, false);
            Stretch(hpFillRect);
            hpFillRect.offsetMin = new Vector2(2f, 2f);
            hpFillRect.offsetMax = new Vector2(-2f, -2f);
            _selHpFill = hpFillGo.AddComponent<UnityEngine.UI.Image>();
            _selHpFill.sprite = _whiteSprite;
            _selHpFill.type = UnityEngine.UI.Image.Type.Filled;
            _selHpFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _selHpFill.color = Palette.CivilianAccent;
            _selHpFill.raycastTarget = false;
            _selHpText = CreateLabel(hpBarRect, "HpTxt", Vector2.zero, Vector2.zero, "HP", 10, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_selHpText.rectTransform);

            // Compact Visual Shield Bar (right of HP bar)
            var shBarRect = CreatePanel("SelShieldBar", infoPanel, Palette.ShadowDeep, Palette.PlayerPrimary);
            shBarRect.anchorMin = new Vector2(0f, 1f);
            shBarRect.anchorMax = new Vector2(0f, 1f);
            shBarRect.pivot = new Vector2(0f, 1f);
            shBarRect.anchoredPosition = new Vector2(184f, -30f);
            shBarRect.sizeDelta = new Vector2(170f, 16f);
            _selShieldRoot = shBarRect.gameObject;
            var shFillGo = new GameObject("Fill");
            var shFillRect = shFillGo.AddComponent<RectTransform>();
            shFillRect.SetParent(shBarRect, false);
            Stretch(shFillRect);
            shFillRect.offsetMin = new Vector2(2f, 2f);
            shFillRect.offsetMax = new Vector2(-2f, -2f);
            _selShieldFill = shFillGo.AddComponent<UnityEngine.UI.Image>();
            _selShieldFill.sprite = _whiteSprite;
            _selShieldFill.type = UnityEngine.UI.Image.Type.Filled;
            _selShieldFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _selShieldFill.color = Palette.PlayerPrimary;
            _selShieldFill.raycastTarget = false;
            _selShieldText = CreateLabel(shBarRect, "ShTxt", Vector2.zero, Vector2.zero, "SCHILD", 10, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_selShieldText.rectTransform);

            _selectionInfoText = CreateLabel(infoPanel, "SelectionInfo", new Vector2(10f, -50f), new Vector2(344f, 40f),
                "Wähle ACU [,] oder Techniker [.]", 11, Palette.UiTextMuted, TextAlignmentOptions.TopLeft);

            // Single-Unit Build / Upgrade / Production Progress Bar inside SelectionPanel
            var spBar = CreatePanel("SingleProgressBar", infoPanel, Palette.ShadowDeep, Palette.CivilianAccent);
            spBar.anchorMin = new Vector2(0f, 0f);
            spBar.anchorMax = new Vector2(1f, 0f);
            spBar.pivot = new Vector2(0.5f, 0f);
            spBar.anchoredPosition = new Vector2(0f, 42f);
            spBar.sizeDelta = new Vector2(-18f, 26f);
            _singleProgressRoot = spBar.gameObject;

            var spFillGo = new GameObject("Fill");
            var spFillRect = spFillGo.AddComponent<RectTransform>();
            spFillRect.SetParent(spBar, false);
            spFillRect.anchorMin = new Vector2(0f, 0f);
            spFillRect.anchorMax = new Vector2(1f, 0f);
            spFillRect.pivot = new Vector2(0f, 0f);
            spFillRect.anchoredPosition = new Vector2(2f, 2f);
            spFillRect.sizeDelta = new Vector2(-4f, 6f);
            _singleProgressFill = spFillGo.AddComponent<UnityEngine.UI.Image>();
            _singleProgressFill.sprite = _whiteSprite;
            _singleProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _singleProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _singleProgressFill.color = Palette.CivilianAccent;
            _singleProgressFill.raycastTarget = false;

            _singleProgressLabel = CreateLabel(spBar, "ProgressLbl", new Vector2(6f, -1f), new Vector2(332f, 16f), "BAU 0% · 00:00", 10, Palette.EnergyAccent, TextAlignmentOptions.Left);
            _singleProgressRoot.SetActive(false);

            // Multi-Select Grouped Unit Tile Grid (visible when >1 unit selected!)
            var msGo = new GameObject("MultiSelectGrid");
            _multiSelectGrid = msGo.AddComponent<RectTransform>();
            _multiSelectGrid.SetParent(infoPanel, false);
            _multiSelectGrid.anchorMin = new Vector2(0f, 0f);
            _multiSelectGrid.anchorMax = new Vector2(1f, 1f);
            _multiSelectGrid.offsetMin = new Vector2(8f, 42f);
            _multiSelectGrid.offsetMax = new Vector2(-8f, -50f);
            msGo.SetActive(false);

            // Bottom 6 Proportional Tactical Order Buttons (authentic SupCom hotkeys inside 364px!)
            void AddOrderBtn(int idx, string name, string label, Color textCol, UnityEngine.Events.UnityAction onClick, Color? bgCol = null)
            {
                var btn = CreateButton(infoPanel, name, label, bgCol ?? Palette.PlayerDark, textCol, onClick);
                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(idx / 6f, 0f);
                r.anchorMax = new Vector2((idx + 1) / 6f, 0f);
                r.pivot = new Vector2(0.5f, 0f);
                r.offsetMin = new Vector2(idx == 0 ? 6f : 2f, 6f);
                r.offsetMax = new Vector2(idx == 5 ? -6f : -2f, 36f);
                var t = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (t != null) { t.enableAutoSizing = true; t.fontSizeMin = 7.5f; t.fontSizeMax = 10f; t.textWrappingMode = TextWrappingModes.NoWrap; }
            }

            AddOrderBtn(0, "AtkMoveBtn", "ANGR [A]", Palette.UiTextLight, () => RtsPlayerController.Instance?.BeginAttackMoveMode());
            AddOrderBtn(1, "PatrolBtn", "PATR [P]", Palette.PlayerPrimary, () => RtsPlayerController.Instance?.BeginPatrolMode());
            AddOrderBtn(2, "AssistBtn", "HELF [I]", Palette.PlayerPrimary, () => RtsPlayerController.Instance?.BeginAssistMode());
            AddOrderBtn(3, "ReclaimBtn", "RECL [E]", Palette.CivilianAccent, () => RtsPlayerController.Instance?.BeginReclaimMode());
            AddOrderBtn(4, "StopBtn", "STOP [S]", Palette.UiWarning, () => RtsPlayerController.Instance?.StopSelectedUnits());
            AddOrderBtn(5, "ScuttleBtn", "ABR [K]", Palette.UiTextLight, () => RtsPlayerController.Instance?.ScuttleSelectedUnits(), Palette.UiDanger);

            // ZONE 2 (Right): Compact Left Tech-Tab Header + 8x2 Icon-Tile Grid + Right Clickable Order Queue Strip
            var ctxPanel = CreatePanel("ContextCommandArea", deck, Palette.UiPanelAlt, Palette.UiBorder);
            ctxPanel.anchorMin = new Vector2(0f, 0f);
            ctxPanel.anchorMax = new Vector2(1f, 1f);
            ctxPanel.pivot = new Vector2(0f, 0.5f);
            ctxPanel.anchoredPosition = new Vector2(380f, 0f);
            ctxPanel.sizeDelta = new Vector2(-388f, -14f);

            // Tech Tabs anchored cleanly on the LEFT of the Context header!
            var tabGo = new GameObject("TechTabBar");
            var tabRect = tabGo.AddComponent<RectTransform>();
            tabRect.SetParent(ctxPanel, false);
            tabRect.anchorMin = new Vector2(0f, 1f);
            tabRect.anchorMax = new Vector2(0f, 1f);
            tabRect.pivot = new Vector2(0f, 1f);
            tabRect.anchoredPosition = new Vector2(10f, -5f);
            tabRect.sizeDelta = new Vector2(390f, 24f);
            _techTabBarRoot = tabGo;

            string[] tabTitles = { "T1", "T2", "T3", "T4", "UPGRADES" };
            float[] tabWidths = { 62f, 62f, 62f, 62f, 114f };
            float tx = 0f;
            for (int t = 0; t < 5; t++)
            {
                int tabId = t + 1;
                var tb = CreateButton(tabRect, $"TechTab_{tabId}", tabTitles[t], Palette.PlayerDark, Palette.UiTextLight, () =>
                {
                    _activeTechTab = tabId;
                    _lastContextSignature = string.Empty;
                    SynthAudioManager.Instance?.PlayUiClick();
                });
                var tr = tb.GetComponent<RectTransform>();
                tr.anchorMin = new Vector2(0f, 0.5f);
                tr.anchorMax = new Vector2(0f, 0.5f);
                tr.pivot = new Vector2(0f, 0.5f);
                tr.anchoredPosition = new Vector2(tx, 0f);
                tr.sizeDelta = new Vector2(tabWidths[t], 22f);
                _techTabImgs[t] = tb.GetComponent<UnityEngine.UI.Image>();
                _techTabLabels[t] = tb.GetComponentInChildren<TextMeshProUGUI>();
                if (_techTabLabels[t] != null) _techTabLabels[t].fontSize = 11;
                tx += tabWidths[t] + 5f;
            }

            _contextHeaderText = CreateLabel(ctxPanel, "ContextHeader", new Vector2(408f, -6f), new Vector2(560f, 22f),
                "SUPREME COMMANDER BAUMENÜ", 12, Palette.EnergyAccent, TextAlignmentOptions.Left);

            // Live Clickable Builder/Factory Order Queue Strip on top-right of ContextCommandArea
            var qGo = new GameObject("QueueStrip");
            _queueStripRoot = qGo.AddComponent<RectTransform>();
            _queueStripRoot.SetParent(ctxPanel, false);
            _queueStripRoot.anchorMin = new Vector2(1f, 1f);
            _queueStripRoot.anchorMax = new Vector2(1f, 1f);
            _queueStripRoot.pivot = new Vector2(1f, 1f);
            _queueStripRoot.anchoredPosition = new Vector2(-10f, -4f);
            _queueStripRoot.sizeDelta = new Vector2(520f, 28f);

            var gridGo = new GameObject("DynamicActionGrid");
            _dynamicActionGrid = gridGo.AddComponent<RectTransform>();
            _dynamicActionGrid.SetParent(ctxPanel, false);
            _dynamicActionGrid.anchorMin = new Vector2(0f, 0f);
            _dynamicActionGrid.anchorMax = new Vector2(1f, 1f);
            _dynamicActionGrid.offsetMin = new Vector2(8f, 6f);
            _dynamicActionGrid.offsetMax = new Vector2(-8f, -34f);
        }

        private void BuildTacticalMinimap(RectTransform hudRect)
        {
            // QUICK-FINDER BAR right above the 1000m Minimap!
            var finderPanel = CreatePanel("QuickFinderBar", hudRect, Palette.UiPanel, Palette.UiBorder);
            finderPanel.anchorMin = new Vector2(1f, 0f);
            finderPanel.anchorMax = new Vector2(1f, 0f);
            finderPanel.pivot = new Vector2(1f, 0f);
            finderPanel.anchoredPosition = new Vector2(-14f, 450f);
            finderPanel.sizeDelta = new Vector2(236f, 68f);

            var acuBtn = CreateButton(finderPanel, "FindAcuBtn", "ACU [,]", Palette.PlayerDark, Palette.PlayerPrimary, () => RtsPlayerController.Instance?.SelectCommander());
            PlaceButton(acuBtn, new Vector2(6f, 36f), new Vector2(108f, 26f));
            _acuBtnImg = acuBtn.GetComponent<UnityEngine.UI.Image>();
            _acuBtnText = acuBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (_acuBtnText != null) { _acuBtnText.enableAutoSizing = true; _acuBtnText.fontSizeMin = 8.5f; _acuBtnText.fontSizeMax = 11.5f; }

            var armyBtn = CreateButton(finderPanel, "FindArmyBtn", "ARMEE [TAB]", Palette.PlayerDark, Palette.UiTextLight, () => RtsPlayerController.Instance?.SelectAllCombatUnits());
            PlaceButton(armyBtn, new Vector2(122f, 36f), new Vector2(108f, 26f));

            var idleTechBtn = CreateButton(finderPanel, "FindIdleTechBtn", "IDLE TECH [.] (0)", Palette.PlayerDark, Palette.AlloyAccent, () => RtsPlayerController.Instance?.SelectIdleEngineer());
            PlaceButton(idleTechBtn, new Vector2(6f, 6f), new Vector2(108f, 26f));
            _idleTechBtnImg = idleTechBtn.GetComponent<UnityEngine.UI.Image>();
            _idleTechBtnText = idleTechBtn.GetComponentInChildren<TextMeshProUGUI>();

            var idleFacBtn = CreateButton(finderPanel, "FindIdleFacBtn", "IDLE FAB [/] (0)", Palette.PlayerDark, Palette.EnergyAccent, () => RtsPlayerController.Instance?.SelectIdleFactory());
            PlaceButton(idleFacBtn, new Vector2(122f, 6f), new Vector2(108f, 26f));
            _idleFacBtnImg = idleFacBtn.GetComponent<UnityEngine.UI.Image>();
            _idleFacBtnText = idleFacBtn.GetComponentInChildren<TextMeshProUGUI>();

            var mapPanel = CreatePanel("TacticalMinimap", hudRect, Palette.ShadowDeep, Palette.PlayerPrimary);
            mapPanel.anchorMin = new Vector2(1f, 0f);
            mapPanel.anchorMax = new Vector2(1f, 0f);
            mapPanel.pivot = new Vector2(1f, 0f);
            mapPanel.anchoredPosition = new Vector2(-14f, 200f);
            mapPanel.sizeDelta = new Vector2(236f, 244f);

            CreateLabel(mapPanel, "MapTitle", new Vector2(8f, -4f), new Vector2(220f, 20f), "1000m KONTINENT-RADAR (KLICK)", 11, Palette.UiTextMuted, TextAlignmentOptions.Center);

            var rawGo = new GameObject("MinimapImage");
            var rRect = rawGo.AddComponent<RectTransform>();
            rRect.SetParent(mapPanel, false);
            rRect.anchorMin = new Vector2(0.5f, 0f);
            rRect.anchorMax = new Vector2(0.5f, 0f);
            rRect.pivot = new Vector2(0.5f, 0f);
            rRect.anchoredPosition = new Vector2(0f, 8f);
            rRect.sizeDelta = new Vector2(216f, 216f);

            _minimapImage = rawGo.AddComponent<UnityEngine.UI.RawImage>();
            _minimapTex = new Texture2D(250, 250, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            _minimapPixels = new Color32[250 * 250];
            _minimapImage.texture = _minimapTex;

            var trigger = rawGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(ev =>
            {
                var pe = ev as PointerEventData;
                if (pe != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rRect, pe.position, pe.pressEventCamera, out var local))
                {
                    float nx = Mathf.Clamp01((local.x / rRect.rect.width) + 0.5f);
                    float nz = Mathf.Clamp01((local.y / rRect.rect.height) + 0.5f);
                    float half = TerrainBuilder2120.MapSize * 0.5f;
                    Vector3 world = new Vector3(Mathf.Lerp(-half, half, nx), 0f, Mathf.Lerp(-half, half, nz));
                    StrategicCameraController.Instance?.FocusOn(world);
                }
            });
            trigger.triggers.Add(entry);
        }

        private void RebuildContextButtonsIfNeeded()
        {
            var ctrl = RtsPlayerController.Instance;
            var sim = MatchSimulation.Instance;
            if (ctrl == null || sim == null) return;

            string sig = ComputeContextSignature(ctrl, sim);
            if (sig == _lastContextSignature) return;
            _lastContextSignature = sig;

            for (int i = 0; i < _dynamicButtons.Count; i++) Destroy(_dynamicButtons[i]);
            _dynamicButtons.Clear();

            int col = 0;
            int row = 0;
            void AddSlot(string title, string sub, Color bg, Color accent, UnityEngine.Events.UnityAction act, Sprite icon = null)
            {
                if (row >= 2) return;
                const int cols = 8;
                var btn = CreateButton(_dynamicActionGrid, $"CtxBtn_{col}_{row}", "", bg, accent, act);
                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(col / (float)cols, row == 0 ? 0.515f : 0f);
                r.anchorMax = new Vector2((col + 1) / (float)cols, row == 0 ? 1f : 0.485f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.offsetMin = new Vector2(3f, 2f);
                r.offsetMax = new Vector2(-3f, -2f);

                // Top category accent bar (clean SupCom card header)
                var stripe = new GameObject("AccentStripe");
                var sRect = stripe.AddComponent<RectTransform>();
                sRect.SetParent(r, false);
                sRect.anchorMin = new Vector2(0f, 1f);
                sRect.anchorMax = new Vector2(1f, 1f);
                sRect.pivot = new Vector2(0.5f, 1f);
                sRect.anchoredPosition = Vector2.zero;
                sRect.sizeDelta = new Vector2(0f, 3f);
                var sImg = stripe.AddComponent<UnityEngine.UI.Image>();
                sImg.sprite = _whiteSprite;
                sImg.color = accent;
                sImg.raycastTarget = false;

                float textLeft = 8f;
                if (icon != null)
                {
                    var icGo = new GameObject("CardIcon");
                    var icRect = icGo.AddComponent<RectTransform>();
                    icRect.SetParent(r, false);
                    icRect.anchorMin = new Vector2(0f, 0.5f);
                    icRect.anchorMax = new Vector2(0f, 0.5f);
                    icRect.pivot = new Vector2(0f, 0.5f);
                    icRect.anchoredPosition = new Vector2(6f, -1f);
                    icRect.sizeDelta = new Vector2(36f, 36f);
                    var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                    icImg.sprite = icon;
                    icImg.color = accent;
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;
                    textLeft = 46f;
                }

                var titleColor = (bg == Palette.PlayerPrimary || bg == Palette.CivilianAccent || bg == Palette.AlloyAccent || bg == Palette.SelectionRing || bg == Palette.UiWarning)
                    ? Palette.ShadowDeep : Palette.UiTextLight;
                var subColor = (bg == Palette.PlayerPrimary || bg == Palette.CivilianAccent || bg == Palette.AlloyAccent || bg == Palette.SelectionRing || bg == Palette.UiWarning)
                    ? Palette.ShadowDeep : accent;

                var tLbl = CreateLabel(r, "Title", Vector2.zero, Vector2.zero, title, 11, titleColor, TextAlignmentOptions.Left);
                tLbl.fontStyle = FontStyles.Bold;
                tLbl.enableAutoSizing = true;
                tLbl.fontSizeMin = 8.5f;
                tLbl.fontSizeMax = 12f;
                tLbl.overflowMode = TextOverflowModes.Ellipsis;
                tLbl.rectTransform.anchorMin = new Vector2(0f, 0.50f);
                tLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                tLbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tLbl.rectTransform.offsetMin = new Vector2(textLeft, 1f);
                tLbl.rectTransform.offsetMax = new Vector2(-4f, -5f);

                var sLbl = CreateLabel(r, "Sub", Vector2.zero, Vector2.zero, sub, 10, subColor, TextAlignmentOptions.TopLeft);
                sLbl.enableAutoSizing = true;
                sLbl.fontSizeMin = 7.5f;
                sLbl.fontSizeMax = 10f;
                sLbl.overflowMode = TextOverflowModes.Ellipsis;
                sLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                sLbl.rectTransform.anchorMax = new Vector2(1f, 0.52f);
                sLbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                sLbl.rectTransform.offsetMin = new Vector2(textLeft, 3f);
                sLbl.rectTransform.offsetMax = new Vector2(-4f, -1f);

                _dynamicButtons.Add(btn.gameObject);

                col++;
                if (col >= cols) { col = 0; row++; }
            }

            void SetHeaderPos(bool tabsVisible)
            {
                if (_techTabBarRoot != null) _techTabBarRoot.SetActive(tabsVisible);
                _contextHeaderText.rectTransform.anchoredPosition = tabsVisible ? new Vector2(408f, -6f) : new Vector2(12f, -6f);
            }

            if (ctrl.SelectedBridge != null)
            {
                SetHeaderPos(false);
                var b = ctrl.SelectedBridge;
                _contextHeaderText.text = $"BRÜCKEN-KONTROLLE: {b.DisplayName.ToUpper()}";
                AddSlot(b.IsIntact ? "C4 SPRENGEN [B]" : "PONTON BAUEN [B]", b.IsIntact ? "600E · 120M" : "1200E · 350M",
                    b.IsIntact ? Palette.UiDanger : Palette.PlayerPrimary, Palette.UiTextLight, () => ctrl.ToggleSelectedBridge());
                return;
            }

            if (ctrl.SelectedDistrict != null)
            {
                SetHeaderPos(false);
                var d = ctrl.SelectedDistrict;
                _contextHeaderText.text = $"STADT-SEKTOR: {d.DistrictName.ToUpper()}";
                if (!d.IsEvacuated && !d.IsFallen)
                    AddSlot("LUFT-EVAKUIERUNG", "1200E · 220M", Palette.CivilianAccent, Palette.ShadowDeep, () => ctrl.EvacuateSelectedDistrict());
                return;
            }

            // 1. Builder (ACU or T1/T2/T3 Engineer) Selected -> Tabbed SupCom Build Menu (T1 | T2 | T3 | T4 | UPGRADES)!
            int bTier = ctrl.GetHighestSelectedBuilderTier();
            if (bTier >= 1)
            {
                bool hasAcu = ctrl.SelectedUnits.Exists(u => u.Archetype == UnitArchetype.Commander);
                bool anyUpgrading = ctrl.SelectedUnits.Exists(u => u.IsUpgrading);
                SetHeaderPos(true);
                RefreshTechTabVisuals(maxTier: bTier, showT4: true, showUpgrades: hasAcu);

                _contextHeaderText.text = hasAcu
                    ? $"ACU TECH {bTier}  ·  SHIFT/STRG/⌘ = BAUKETTE"
                    : $"TECHNIKER TECH {bTier}  ·  SHIFT/STRG/⌘ = BAUKETTE";

                if (anyUpgrading)
                    AddSlot("ABBRECHEN", "Upgrade stoppen", Palette.UiDanger, Palette.UiTextLight, () => ctrl.CancelSelectedUpgrades(), BuildCardIconAtlas.GetActionIcon("cancel"));

                void AddBuildCard(string title, string sub, UnitArchetype arch, Color bg, Color accent, int iconTier = 1)
                {
                    AddSlot(title, sub, bg, accent, () => ctrl.BeginBuildPlacement(arch), BuildCardIconAtlas.GetArchetypeIcon(arch));
                }

                if (_activeTechTab == 1)
                {
                    AddBuildCard("1 MASSE-EXTR.", "3×3m · 36M · 360E", UnitArchetype.AlloyExtractor, Palette.UiPanel, Palette.CivilianAccent, 1);
                    AddBuildCard("2 ENERGIE-GEN", "3×3m · 75M · 750E", UnitArchetype.PowerGenerator, Palette.UiPanel, Palette.EnergyAccent, 1);
                    AddBuildCard("T1 MASSE-KONV.", "+1.2M/-18E · 45M", UnitArchetype.MassFabricatorT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                    AddBuildCard("3 MASSESPEICHER", "+12.5% Adj · 180M", UnitArchetype.MassStorage, Palette.UiPanel, Palette.AlloyAccent, 1);
                    AddBuildCard("4 ENERGIESP.", "+12.5% Adj · 200M", UnitArchetype.EnergyStorage, Palette.UiPanel, Palette.EnergyAccent, 1);
                    AddBuildCard("5 LAND-FABRIK", "9×9m · 220M · 1.8kE", UnitArchetype.LandFactory, Palette.UiPanel, Palette.PlayerPrimary, 1);
                    AddBuildCard("6 LUFT-FABRIK", "9×9m · 240M · 2.1kE", UnitArchetype.AirFactory, Palette.UiPanel, Palette.SelectionRing, 1);
                    AddBuildCard("7 MARINE-WERFT", "Küste · 280M", UnitArchetype.NavalShipyard, Palette.UiPanel, Palette.BuildingGlass, 1);
                    AddBuildCard("8 PUNKT-ABWEHR", "Boden 34m · 190M", UnitArchetype.DefenseTurret, Palette.UiPanel, Palette.PlayerSecondary, 1);
                    AddBuildCard("MAUER T1", "1800 HP · 20M", UnitArchetype.WallSegment, Palette.UiPanel, Palette.AlloyAccent, 1);
                    AddBuildCard("FLAK (AA)", "Land/See · 165M", UnitArchetype.AntiAirTurret, Palette.UiPanel, Palette.EnergyAccent, 1);
                    AddBuildCard("TORPEDO", "Wasser · 210M", UnitArchetype.TorpedoLauncher, Palette.UiPanel, Palette.BuildingGlass, 1);
                    AddBuildCard("BIO-RADAR", "Intel · 110M", UnitArchetype.BioScanner, Palette.UiPanel, Palette.CivilianAccent, 1);
                    if (hasAcu)
                        AddSlot("OVERCH. [O]", "Plasma · 2kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BeginOverchargeTargeting(), BuildCardIconAtlas.GetActionIcon("overcharge"));
                }
                else if (_activeTechTab == 2)
                {
                    if (bTier < 2)
                    {
                        AddSlot("T2 GESPERRT", "ACU T2 oder T2 Tech", Palette.ShadowDeep, Palette.UiWarning, () => { if (hasAcu) { _activeTechTab = 5; _lastContextSignature = string.Empty; } });
                    }
                    else
                    {
                        AddBuildCard("T2 KRAFTWERK", "6×6m · +260E · 620M", UnitArchetype.PowerGeneratorT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                        AddBuildCard("T2 MASSE-FAB", "+3.0M / -150E · 260M", UnitArchetype.MassFabricatorT2, Palette.PlayerDark, Palette.CivilianAccent, 2);
                        AddBuildCard("T2 SCHILD", "26m Kuppel · 480M", UnitArchetype.ShieldGenerator, Palette.PlayerDark, Palette.SelectionRing, 2);
                        AddBuildCard("T2 PLASMA-TURM", "48m Flächen · 460M", UnitArchetype.HeavyDefenseT2, Palette.PlayerDark, Palette.PlayerSecondary, 2);
                        AddBuildCard("T2 FLAK-BATT.", "Luft 68m · 240M", UnitArchetype.FlakTurretT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                        AddBuildCard("T2 TORPEDO-PL.", "Wasser 58m · 280M", UnitArchetype.TorpedoDefenseT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                        AddBuildCard("T2 HAUBITZE", "140m Arty · 1.25kM", UnitArchetype.ArtilleryT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                        AddBuildCard("T2 TML-WERFER", "175m Rakete · 1.1kM", UnitArchetype.TacticalMissileLauncher, Palette.PlayerDark, Palette.UiWarning, 2);
                        if (sim.LocalFaction.Id == FactionId.Directorate)
                            AddBuildCard("★ THERMOBAR", "Bunker +800S · 720M", UnitArchetype.RavagerBunker, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                        else if (sim.LocalFaction.Id == FactionId.Helix)
                            AddBuildCard("★ NANO-STATION", "25 BP Auto 36m · 380M", UnitArchetype.NanoHiveStation, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                        else if (sim.LocalFaction.Id == FactionId.Solaris)
                            AddBuildCard("★ AEGIS-TURM", "Turm +1.8kS · 340M", UnitArchetype.SolarAegisTower, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                    }
                }
                else if (_activeTechTab == 3)
                {
                    if (bTier < 3)
                    {
                        AddSlot("T3 GESPERRT", "ACU T3 oder T3 Tech", Palette.ShadowDeep, Palette.UiWarning, () => { if (hasAcu) { _activeTechTab = 5; _lastContextSignature = string.Empty; } });
                    }
                    else
                    {
                        AddBuildCard("T3 FUSION", "12×12m · +1.2kE", UnitArchetype.PowerGeneratorT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddBuildCard("T3 MASSE-REPL.", "+18M / -950E · 1.6kM", UnitArchetype.MassFabricatorT3, Palette.PlayerDark, Palette.CivilianAccent, 3);
                        AddBuildCard("T3 SCHILD", "42m Kuppel · 1.65kM", UnitArchetype.ShieldGeneratorT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                        AddBuildCard("T3 SAM-FLAK", "95m Luft · 950M", UnitArchetype.SamLauncherT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        AddBuildCard("T3 SCHW. ARTY", "290m Arty · 2.6kM", UnitArchetype.HeavyArtilleryT3, Palette.PlayerDark, Palette.AlloyAccent, 3);
                        AddBuildCard("T3 OMNI-RADAR", "+10% Turm 90m · 1.1kM", UnitArchetype.OmniRadarT3, Palette.PlayerDark, Palette.CivilianAccent, 3);
                        AddBuildCard("QUANTEN-PORTAL", "Baut SACUs · 1.9kM", UnitArchetype.SupportCommandGate, Palette.PlayerDark, Palette.SelectionRing, 3);
                        AddBuildCard("T3 NUKE-SILO", "12kM · 180kE", UnitArchetype.NukeSilo, Palette.PlayerDark, Palette.UiDanger, 3);
                        AddBuildCard("T3 ANTI-NUKE", "90m Schutz · 2.4kM", UnitArchetype.AntiNukeDefense, Palette.PlayerDark, Palette.CivilianAccent, 3);
                    }
                }
                else if (_activeTechTab == 4)
                {
                    if (bTier < 3)
                    {
                        AddSlot("T4 GESPERRT", "Benötigt T3 Tech", Palette.ShadowDeep, Palette.UiWarning, () => { if (hasAcu) { _activeTechTab = 5; _lastContextSignature = string.Empty; } });
                    }
                    else
                    {
                        var sigExp = sim.LocalFaction.SignatureExperimental;
                        AddBuildCard($"★ {sim.LocalFaction.ExperimentalName}", "Fraktions-T4", sigExp, Palette.PlayerDark, sim.LocalFaction.AccentColor, 4);
                        AddBuildCard("T4 HELLFIRE", "115m · 3.8kM", UnitArchetype.ExpHellfire, Palette.PlayerDark, Palette.AlloyAccent, 4);
                        AddBuildCard("T4 SONNENBR.", "550m · 14kM", UnitArchetype.ExpArtillery, Palette.PlayerDark, Palette.UiDanger, 4);
                        if (sim.LocalFaction.Id == FactionId.Directorate)
                            AddBuildCard("★ NOVAX-ORBITAL", "460m Laser · 11.5kM", UnitArchetype.ExpNovaxCenter, Palette.EnergyAccent, Palette.ShadowDeep, 4);
                        else if (sim.LocalFaction.Id == FactionId.Helix)
                            AddBuildCard("★ SCATHIS-ARTY", "380m Rapid · 11kM", UnitArchetype.ExpScathisArty, Palette.EnergyAccent, Palette.ShadowDeep, 4);
                        else if (sim.LocalFaction.Id == FactionId.Solaris)
                            AddBuildCard("★ PARAGON-KERN", "+2.4kE/+65M · 16kM", UnitArchetype.SolarParagonCore, Palette.EnergyAccent, Palette.ShadowDeep, 4);
                    }
                }
                else if (_activeTechTab == 5 && hasAcu && sim.LocalCommander != null)
                {
                    var acu = sim.LocalCommander;
                    if (!acu.IsUpgrading)
                    {
                        if (acu.AcuEngineeringTier < 3)
                            AddSlot($"ACU → T{acu.AcuEngineeringTier + 1}", $"Schaltet T{acu.AcuEngineeringTier + 1} frei", Palette.PlayerPrimary, Palette.ShadowDeep, () => ctrl.TriggerAcuUpgrade(AcuUpgradeType.EngineeringSuite), BuildCardIconAtlas.GetActionIcon("upgrade"));
                        if (!acu.AcuHasHeavyWeapon)
                            AddSlot("ACU WAFFE+", "+65% DMG & Splash", Palette.AlloyAccent, Palette.ShadowDeep, () => ctrl.TriggerAcuUpgrade(AcuUpgradeType.HeavyWeapon), BuildCardIconAtlas.GetActionIcon("overcharge"));
                        if (!acu.AcuHasPersonalShield)
                            AddSlot("ACU SCHILD", "+2200 Schild", Palette.SelectionRing, Palette.ShadowDeep, () => ctrl.TriggerAcuUpgrade(AcuUpgradeType.PersonalShield), BuildCardIconAtlas.GetActionIcon("shield"));
                    }
                    AddSlot("OVERCH. [O]", "Plasma · 2kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BeginOverchargeTargeting(), BuildCardIconAtlas.GetActionIcon("overcharge"));
                }
                return;
            }

            // 2. Single Factory Selected -> Tabbed T1 | T2 | T3 Production + Factory Self-Upgrade & Demolish!
            if (ctrl.SelectedUnits.Count == 1 && ctrl.SelectedUnits[0].IsFactory)
            {
                var f = ctrl.SelectedUnits[0];
                SetHeaderPos(true);
                if (_activeTechTab == 4) _activeTechTab = f.UpgradeTier;
                RefreshTechTabVisuals(maxTier: f.UpgradeTier, showT4: false, showUpgrades: true);

                _contextHeaderText.text = $"{f.Stats.DisplayName.ToUpper()} T{f.UpgradeTier} · BP {f.EffectiveBuildPower:0}";

                if (f.IsUpgrading)
                    AddSlot("ABBRECHEN", "Upgrade stoppen", Palette.UiDanger, Palette.UiTextLight, () => ctrl.CancelSelectedUpgrades(), BuildCardIconAtlas.GetActionIcon("cancel"));

                void AddProdCard(string title, string sub, UnitArchetype unitArch, Color bg, Color accent, int tier)
                {
                    AddSlot(title, sub, bg, accent, () => ctrl.QueueUnitFromSelectedFactory(unitArch), BuildCardIconAtlas.GetArchetypeIcon(unitArch));
                }

                if (_activeTechTab == 5)
                {
                    if (f.CanUpgradeTier())
                    {
                        f.GetTierUpgradeCosts(out float e, out float m, out _);
                        AddSlot($"FAB → T{f.UpgradeTier + 1} [U]", $"{m:0}M · {e:0}E", Palette.PlayerPrimary, Palette.ShadowDeep, () => ctrl.UpgradeSelectedStructures(), BuildCardIconAtlas.GetActionIcon("upgrade"));
                    }
                    AddSlot(f.RepeatProduction ? "REPEAT: AN [R]" : "REPEAT: AUS [R]", "Endlosschleife", f.RepeatProduction ? Palette.CivilianAccent : Palette.UiPanel, f.RepeatProduction ? Palette.ShadowDeep : Palette.UiTextLight, () => ctrl.ToggleFactoryRepeat(), BuildCardIconAtlas.GetActionIcon("repeat"));
                    AddSlot(f.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Produktion pausieren", f.IsPaused ? Palette.UiWarning : Palette.UiPanel, f.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
                    AddSlot("ABRISS [STRG+K]", "60% Masse zurück", Palette.UiDanger, Palette.UiTextLight, () => ctrl.ScuttleSelectedUnits(), BuildCardIconAtlas.GetActionIcon("demolish"));
                }
                else if (_activeTechTab > f.UpgradeTier)
                {
                    AddSlot($"TECH {_activeTechTab} GESPERRT", $"Fabrik erst auf Tech {_activeTechTab} aufrüsten", Palette.ShadowDeep, Palette.UiWarning, () => { _activeTechTab = 5; _lastContextSignature = string.Empty; });
                }
                else
                {
                    if (f.Archetype == UnitArchetype.LandFactory)
                    {
                        if (_activeTechTab == 1)
                        {
                            AddProdCard("T1 TECHNIKER", "Baut T1 · 52M", UnitArchetype.Pioneer, Palette.UiPanel, Palette.AlloyAccent, 1);
                            AddProdCard("T1 AUFKLÄRER", "24.5 Spd · 32M", UnitArchetype.LandScoutT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                            AddProdCard("T1 PULS-BOTS", "48M · 240E", UnitArchetype.RifleSquad, Palette.UiPanel, Palette.PlayerSecondary, 1);
                            AddProdCard("T1 KAMPFPANZER", "84M · 420E", UnitArchetype.LightTank, Palette.UiPanel, Palette.PlayerPrimary, 1);
                            AddProdCard("T1 MÖRSER-BOT", "Arty 52m · 78M", UnitArchetype.MobileArtilleryT1, Palette.UiPanel, Palette.EnergyAccent, 1);
                            AddProdCard("T1 MOBIL-FLAK", "Luft 38m · 68M", UnitArchetype.MobileAntiAirT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                        }
                        else if (_activeTechTab == 2)
                        {
                            AddProdCard("T2 TECHNIKER", "Baut T2 · 130M", UnitArchetype.EngineerT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                            AddProdCard("T2 KAMPFPANZER", "Pillar · 195M", UnitArchetype.HeavyTankT2, Palette.PlayerDark, Palette.PlayerPrimary, 2);
                            AddProdCard("T2 GATLING-BOT", "Rapid · 155M", UnitArchetype.GatlingBotT2, Palette.PlayerDark, Palette.PlayerSecondary, 2);
                            AddProdCard("T2 AMPHIBIEN-PZ.", "Land/See · 220M", UnitArchetype.AmphibiousTankT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                            AddProdCard("T2 HORDEN-BRECH.", "260M · 1.4kE", UnitArchetype.FlameTank, Palette.PlayerDark, Palette.AlloyAccent, 2);
                            AddProdCard("T2 MOBIL-SCHILD", "18m Kuppel · 240M", UnitArchetype.MobileShieldT2, Palette.PlayerDark, Palette.SelectionRing, 2);
                            AddProdCard("T2 RAKETEN-WERF.", "82m Reichw. · 280M", UnitArchetype.MobileMissileT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                            AddProdCard("T2 MOBILES FLAK", "Luft 56m · 165M", UnitArchetype.MobileFlakT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                            if (sim.LocalFaction.Id == FactionId.Helix)
                                AddProdCard("★ CYBER-STALKER", "Amphib. · 290M", UnitArchetype.ViperSpiderBot, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                            else if (sim.LocalFaction.Id == FactionId.Solaris)
                                AddProdCard("★ SOLAR-PRISMA", "Hover 56m · 340M", UnitArchetype.PrismHoverTank, Palette.PlayerPrimary, Palette.ShadowDeep, 2);
                        }
                        else if (_activeTechTab == 3)
                        {
                            AddProdCard("T3 TECHNIKER", "Baut T3/T4 · 310M", UnitArchetype.EngineerT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                            AddProdCard("T3 STURM-MECH", "720M · 4.8kE", UnitArchetype.SiegeMech, Palette.PlayerDark, Palette.EnergyAccent, 3);
                            AddProdCard("T3 ARTILLERIE", "820M · 5.4kE", UnitArchetype.MobileArtillery, Palette.PlayerDark, Palette.EnergyAccent, 3);
                            AddProdCard("T3 RAIL-SNIPER", "74m Präzis. · 780M", UnitArchetype.SniperBotT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                            AddProdCard("T3 MOBILER SAM", "Luft 84m · 420M", UnitArchetype.MobileSamT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                            if (sim.LocalFaction.Id == FactionId.Directorate)
                                AddProdCard("★ BELAGER.-KOLOSS", "900S · 980M", UnitArchetype.PercivalTank, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                            else if (sim.LocalFaction.Id == FactionId.Helix)
                                AddProdCard("★ THE BRICK", "Amphib. 3.4kHP · 740M", UnitArchetype.BrickAssaultBot, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                            else if (sim.LocalFaction.Id == FactionId.Solaris)
                                AddProdCard("★ HARBINGER", "Hover+1.15kS · 720M", UnitArchetype.HarbingerHoverBot, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                        }
                    }
                    else if (f.Archetype == UnitArchetype.AirFactory)
                    {
                        if (_activeTechTab == 1)
                        {
                            AddProdCard("T1 TECHNIKER", "52M · 260E", UnitArchetype.Pioneer, Palette.UiPanel, Palette.AlloyAccent, 1);
                            AddProdCard("T1 LUFTAUFKL.", "34 Spd · 36M", UnitArchetype.AirScoutT1, Palette.UiPanel, Palette.CivilianAccent, 1);
                            AddProdCard("T1 ABFANG-DR.", "70M · 650E", UnitArchetype.ScoutDrone, Palette.UiPanel, Palette.SelectionRing, 1);
                            AddProdCard("T1 TAKT.-BOMBER", "Fläche · 95M", UnitArchetype.T1Bomber, Palette.UiPanel, Palette.AlloyAccent, 1);
                        }
                        else if (_activeTechTab == 2)
                        {
                            AddProdCard("T2 TECHNIKER", "130M · 650E", UnitArchetype.EngineerT2, Palette.PlayerDark, Palette.AlloyAccent, 2);
                            AddProdCard("T2 JAGDBOMBER", "Multirole · 240M", UnitArchetype.FighterBomberT2, Palette.PlayerDark, Palette.SelectionRing, 2);
                            AddProdCard("T2 GUNSHIP", "300M · 2.6kE", UnitArchetype.Gunship, Palette.PlayerDark, Palette.SelectionRing, 2);
                            AddProdCard("T2 TORPEDO-B.", "Seeziel · 255M", UnitArchetype.TorpedoBomberT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                        }
                        else if (_activeTechTab == 3)
                        {
                            AddProdCard("T3 TECHNIKER", "310M · 1.55kE", UnitArchetype.EngineerT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                            AddProdCard("T3 JÄGER (ASF)", "Luft-Ass · 360M", UnitArchetype.AirSuperiorityT3, Palette.PlayerDark, Palette.SelectionRing, 3);
                            AddProdCard("T3 SCHW. GUNSH.", "1.95kHP · 820M", UnitArchetype.HeavyGunshipT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                            AddProdCard("T3 BOMBER", "920M · 8.2kE", UnitArchetype.PlasmaBomber, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        }
                    }
                    else if (f.Archetype == UnitArchetype.NavalShipyard)
                    {
                        if (_activeTechTab == 1)
                        {
                            AddProdCard("T1 KANONENBOOT", "145M · 1.1kE", UnitArchetype.PatrolBoat, Palette.UiPanel, Palette.BuildingGlass, 1);
                            AddProdCard("T1 U-BOOT", "Torpedo · 185M", UnitArchetype.AttackSubmarineT1, Palette.UiPanel, Palette.PlayerPrimary, 1);
                        }
                        else if (_activeTechTab == 2)
                        {
                            AddProdCard("T2 ZERSTÖRER", "68m Dual · 580M", UnitArchetype.DestroyerT2, Palette.PlayerDark, Palette.BuildingGlass, 2);
                            AddProdCard("T2 AA-KREUZER", "Luft 66m · 620M", UnitArchetype.CruiserT2, Palette.PlayerDark, Palette.EnergyAccent, 2);
                            AddProdCard("T2 SCHILD-BOOT", "24m Kuppel · 420M", UnitArchetype.ShieldBoatT2, Palette.PlayerDark, Palette.SelectionRing, 2);
                            AddProdCard("T2 FREGATTE", "480M · 3.6kE", UnitArchetype.MissileFrigate, Palette.PlayerDark, Palette.SelectionRing, 2);
                        }
                        else if (_activeTechTab == 3)
                        {
                            AddProdCard("T3 SCHLACHTSCH.", "110m 460D · 2.2kM", UnitArchetype.BattleshipT3, Palette.PlayerDark, Palette.EnergyAccent, 3);
                            AddProdCard("T3 RAKETEN-UB", "130m 410D · 1.85kM", UnitArchetype.MissileSubT3, Palette.PlayerDark, Palette.PlayerPrimary, 3);
                            AddProdCard("T3 KREUZER", "1450M · 11.5kE", UnitArchetype.BattleCruiser, Palette.PlayerDark, Palette.EnergyAccent, 3);
                        }
                    }
                    else if (f.Archetype == UnitArchetype.SupportCommandGate)
                    {
                        AddProdCard("T3 SUB-COMM. (SACU)", "30 BP · 3.2kM", UnitArchetype.SupportCommander, Palette.PlayerPrimary, Palette.ShadowDeep, 3);
                    }

                    if (f.CanUpgradeTier())
                    {
                        f.GetTierUpgradeCosts(out float e, out float m, out _);
                        AddSlot($"FAB → T{f.UpgradeTier + 1} [U]", $"{m:0}M · {e:0}E", Palette.PlayerPrimary, Palette.ShadowDeep, () => ctrl.UpgradeSelectedStructures(), BuildCardIconAtlas.GetActionIcon("upgrade"));
                    }
                    AddSlot(f.RepeatProduction ? "REPEAT: AN [R]" : "REPEAT: AUS [R]", "Endlos-Schleife", f.RepeatProduction ? Palette.CivilianAccent : Palette.UiPanel, f.RepeatProduction ? Palette.ShadowDeep : Palette.UiTextLight, () => ctrl.ToggleFactoryRepeat(), BuildCardIconAtlas.GetActionIcon("repeat"));
                    AddSlot(f.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Fabrik anhalten", f.IsPaused ? Palette.UiWarning : Palette.UiPanel, f.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
                }
                return;
            }

            // 2.5 Strategic Missile Buildings (Nuke Silo / Anti-Nuke Defense) Selected!
            if (ctrl.SelectedUnits.Count >= 1 && ctrl.SelectedUnits[0].IsMissileBuilding)
            {
                SetHeaderPos(false);
                var m = ctrl.SelectedUnits[0];
                m.GetMissileCosts(out float me, out float mm, out _);
                _contextHeaderText.text = $"{m.Stats.DisplayName.ToUpper()}  ·  RAKETEN: {m.MissileCount} / {m.MaxMissiles}";

                if (m.IsNukeSilo)
                {
                    AddSlot("NUKE BAUEN", $"{mm:0}M · {me / 1000f:0}kE", Palette.PlayerDark, Palette.EnergyAccent, () => ctrl.BuildMissileWithSelected(), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.NukeSilo));
                    if (m.MissileCount > 0)
                        AddSlot("NUKE START [N]", $"{m.MissileCount} Raketen bereit", Palette.UiDanger, Palette.UiTextLight, () => ctrl.BeginNukeTargeting(), BuildCardIconAtlas.GetActionIcon("nuke_launch"));
                }
                else
                {
                    AddSlot("ABFANGR. BAUEN", $"{mm:0}M · {me / 1000f:0}kE", Palette.PlayerDark, Palette.CivilianAccent, () => ctrl.BuildMissileWithSelected(), BuildCardIconAtlas.GetArchetypeIcon(UnitArchetype.AntiNukeDefense));
                    AddSlot(m.AutoBuildInterceptors ? "AUTO: AN" : "AUTO: AUS", "Interceptors automatisch", m.AutoBuildInterceptors ? Palette.PlayerPrimary : Palette.UiPanel, m.AutoBuildInterceptors ? Palette.ShadowDeep : Palette.UiTextLight, () => { m.AutoBuildInterceptors = !m.AutoBuildInterceptors; _lastContextSignature = string.Empty; }, BuildCardIconAtlas.GetActionIcon("repeat"));
                }
                AddSlot(m.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Raketenbau pausieren", m.IsPaused ? Palette.UiWarning : Palette.UiPanel, m.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
                AddSlot("ABRISS [STRG+K]", "60% Masse zurück", Palette.UiDanger, Palette.UiTextLight, () => ctrl.ScuttleSelectedUnits(), BuildCardIconAtlas.GetActionIcon("demolish"));
                return;
            }

            // 3. Upgradeable Structure OR any non-Commander Building Selected -> Upgrade / Cancel / Demolish!
            if (ctrl.SelectedUnits.Count >= 1 && (ctrl.SelectedUnits[0].CanUpgradeTier() || ctrl.SelectedUnits[0].IsUpgrading || (ctrl.SelectedUnits[0].Stats.IsBuilding && ctrl.SelectedUnits[0].Archetype != UnitArchetype.Commander)))
            {
                SetHeaderPos(false);
                var u = ctrl.SelectedUnits[0];
                _contextHeaderText.text = $"{u.Stats.DisplayName.ToUpper()} (TECH {u.UpgradeTier})";
                if (u.IsUpgrading)
                    AddSlot("ABBRECHEN", "Upgrade stoppen", Palette.UiDanger, Palette.UiTextLight, () => ctrl.CancelSelectedUpgrades(), BuildCardIconAtlas.GetActionIcon("cancel"));
                else if (u.CanUpgradeTier())
                {
                    u.GetTierUpgradeCosts(out float e, out float m, out _);
                    AddSlot($"AUF T{u.UpgradeTier + 1} [U]", $"{m:0}M · {e:0}E", Palette.PlayerPrimary, Palette.ShadowDeep, () => ctrl.UpgradeSelectedStructures(), BuildCardIconAtlas.GetActionIcon("upgrade"));
                }
                if (u.IsUpgrading || u.IsFactory || u.IsMissileBuilding)
                    AddSlot(u.IsPaused ? "WEITER [Z]" : "PAUSE [Z]", "Upgrade / Bau pausieren", u.IsPaused ? Palette.UiWarning : Palette.UiPanel, u.IsPaused ? Palette.ShadowDeep : Palette.EnergyAccent, () => ctrl.TogglePauseSelectedUnits(), BuildCardIconAtlas.GetActionIcon("pause"));
                AddSlot("ABRISS [STRG+K]", "60% Masse zurück", Palette.UiDanger, Palette.UiTextLight, () => ctrl.ScuttleSelectedUnits(), BuildCardIconAtlas.GetActionIcon("demolish"));
                return;
            }

            // 4. Default / Combat Force Selected
            SetHeaderPos(false);
            _contextHeaderText.text = "ACU [,] · TECH [.] · ASSIST [I] · RECLAIM [E] · PAUSE [Z] · HILFE [F1]";
        }

        private void RefreshTechTabVisuals(int maxTier, bool showT4, bool showUpgrades)
        {
            string[] names = { "T1", "T2", "T3", "T4", "UPGRADES" };
            Color[] activeCols = { Palette.CivilianAccent, Palette.EnergyAccent, Palette.PlayerPrimary, Palette.AlloyAccent, Palette.SelectionRing };

            for (int i = 0; i < 5; i++)
            {
                if (_techTabImgs[i] == null) continue;
                int tabId = i + 1;
                bool visible = (tabId != 4 || showT4) && (tabId != 5 || showUpgrades);
                _techTabImgs[i].gameObject.SetActive(visible);
                if (!visible) continue;

                bool unlocked = tabId == 5 || (tabId == 4 ? maxTier >= 3 : maxTier >= tabId);
                bool active = _activeTechTab == tabId;

                _techTabImgs[i].color = active ? activeCols[i] : (unlocked ? Palette.PlayerDark : Palette.ShadowDeep);
                _techTabLabels[i].color = active ? Palette.ShadowDeep : (unlocked ? activeCols[i] : Palette.UiTextMuted);
                _techTabLabels[i].text = unlocked ? names[i] : $"{names[i]} [X]";
            }
        }

        private string ComputeContextSignature(RtsPlayerController ctrl, MatchSimulation sim)
        {
            if (ctrl.SelectedBridge != null) return $"B_{ctrl.SelectedBridge.BridgeId}_{ctrl.SelectedBridge.IsIntact}";
            if (ctrl.SelectedDistrict != null) return $"D_{ctrl.SelectedDistrict.DistrictId}_{ctrl.SelectedDistrict.IsEvacuated}";
            if (ctrl.SelectedUnits.Count == 0) return "NONE";
            var u = ctrl.SelectedUnits[0];
            return $"U_{_activeTechTab}_{ctrl.SelectedUnits.Count}_{u.UnitId}_{u.Archetype}_{u.UpgradeTier}_{u.AcuEngineeringTier}_{u.AcuHasHeavyWeapon}_{u.AcuHasPersonalShield}_{u.IsUpgrading}_{u.IsPaused}_{u.RepeatProduction}_{u.MissileCount}_{u.QueuedMissiles}_{u.AutoBuildInterceptors}_{ctrl.GetHighestSelectedBuilderTier()}";
        }

        private void BuildControlsHelpPanel(Transform root)
        {
            _controlsHelpPanel = new GameObject("ControlsHelpOverlay");
            var rect = _controlsHelpPanel.AddComponent<RectTransform>();
            rect.SetParent(root, false);
            Stretch(rect);

            var scrim = _controlsHelpPanel.AddComponent<UnityEngine.UI.Image>();
            scrim.sprite = _whiteSprite;
            scrim.color = Palette.WithAlpha(Palette.ShadowDeep, 0.72f);

            var card = CreatePanel("ControlsCard", rect, Palette.UiTitleCard, Palette.PlayerPrimary);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(960f, 570f);

            var hdr = CreateLabel(card, "HelpHdr", new Vector2(24f, -14f), new Vector2(912f, 34f),
                "SUPREME COMMANDER STEUERUNG — OUTBREAK 2120 [F1]", 22, Palette.PlayerPrimary, TextAlignmentOptions.Center);
            hdr.fontStyle = FontStyles.Bold;

            string leftCol =
                "<b><color=#4DD2FF>KAMERA (SUPCOM)</color></b>\n" +
                "• <b>Pfeiltasten / Mittlere Maus</b>: Kamera verschieben\n" +
                "• <b>Mausrad / Q / W</b>: Rein- & Rauszoomen (<b>+Shift</b> schnell)\n" +
                "• <b>Leertaste + Maus</b>: Kamera frei drehen\n" +
                "• <b>V</b>: Kamera nach Norden zurücksetzen\n" +
                "• <b>T</b>: Ausgewählte Einheit live verfolgen\n\n" +
                "<b><color=#FFD24C>AUSWAHL-HOTKEYS</color></b>\n" +
                "• <b>,</b> oder <b>Alt + ,</b>: ACU Commander wählen\n" +
                "• <b>.</b> oder <b>Alt + .</b>: Untätigen Techniker durchschalten\n" +
                "• <b>/</b>: Untätige Fabrik wählen   • <b>Tab</b> / <b>Strg+X</b>: Alle Kampf\n" +
                "• <b>Strg/⌘ + A / L / S</b>: Alle Luft / Land / Marine\n" +
                "• <b>Strg/⌘ + B</b>: Alle Techniker   • <b>Strg/⌘ + C</b>: Alle im Bild\n" +
                "• <b>Strg/⌘ + 0–9</b>: Gruppe speichern · <b>0–9</b>: Abrufen";

            string rightCol =
                "<b><color=#44EE99>BAU-, ASSIST- & EINHEITENBEFEHLE</color></b>\n" +
                "• <b>Rechtsklick auf ACU/Techniker</b>: <b>Builder-Assist!</b> (hilft bauen & folgt Queue)\n" +
                "• <b>Rechtsklick auf Fabrik/Silobau/Baustelle</b>: Bau beschleunigen\n" +
                "• <b>Shift / Strg / ⌘ + Klick</b>: Bau- & Befehlskette anreihen\n" +
                "• <b>A</b>: Angriff-Bewegung   • <b>M</b>: Bewegen   • <b>P</b>: Patrouille   • <b>S</b> / <b>X</b>: Stopp\n" +
                "• <b>I</b>: Assist / Guard-Modus   • <b>R</b>: Reparieren (oder Fabrik-Repeat)\n" +
                "• <b>E</b>: Reclaim-Modus (2× E = nächstes Objekt einsammeln)\n" +
                "• <b>Z</b>: Bau, Fabrik-Produktion oder Upgrade pausieren\n" +
                "• <b>U</b>: Tech-Upgrade   • <b>O</b>: ACU Overcharge   • <b>N</b>: Nuke starten\n" +
                "• <b>Strg/⌘ + K</b> oder <b>Entf</b>: Abriss / Selbstzerstörung (60% Masse)";

            var lTxt = CreateLabel(card, "HelpLeft", new Vector2(26f, -58f), new Vector2(442f, 444f), leftCol, 14, Palette.UiTextLight, TextAlignmentOptions.TopLeft);
            lTxt.richText = true;
            var rTxt = CreateLabel(card, "HelpRight", new Vector2(492f, -58f), new Vector2(442f, 444f), rightCol, 14, Palette.UiTextLight, TextAlignmentOptions.TopLeft);
            rTxt.richText = true;

            var closeBtn = CreateButton(card, "CloseHelpBtn", "SCHLIESSEN [F1 / ESC]", Palette.PlayerPrimary, Palette.ShadowDeep, CloseControlsHelp);
            var cbRect = closeBtn.GetComponent<RectTransform>();
            cbRect.anchorMin = new Vector2(0.5f, 0f);
            cbRect.anchorMax = new Vector2(0.5f, 0f);
            cbRect.pivot = new Vector2(0.5f, 0f);
            cbRect.anchoredPosition = new Vector2(0f, 16f);
            cbRect.sizeDelta = new Vector2(280f, 42f);

            _controlsHelpPanel.SetActive(false);
        }

        private void BuildPauseScreen(Transform root)
        {
            _pauseScreen = new GameObject("PauseScreen");
            var rect = _pauseScreen.AddComponent<RectTransform>();
            rect.SetParent(root, false);
            Stretch(rect);

            var bg = _pauseScreen.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = _whiteSprite;
            bg.color = Palette.UiScrim;

            var card = CreatePanel("PauseCard", rect, Palette.UiPanel, Palette.PlayerPrimary);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(480f, 410f);

            var hdr = CreateLabel(card, "PauseHeader", new Vector2(0f, -24f), new Vector2(440f, 52f), "OPERATION PAUSIERT", 34, Palette.PlayerPrimary, TextAlignmentOptions.Center);
            hdr.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f);

            BuildVolumeSlider(card, "Musik-Lautstärke", new Vector2(0f, -100f), 0.45f, v => SynthAudioManager.Instance?.SetMusicVolume(v));
            BuildVolumeSlider(card, "Effekt-Lautstärke", new Vector2(0f, -165f), 0.70f, v => SynthAudioManager.Instance?.SetSfxVolume(v));

            var resume = CreateButton(card, "ResumeBtn", "WEITERSPIELEN", Palette.PlayerPrimary, Palette.ShadowDeep, () => GameLoop.Instance?.SetPaused(false));
            CenterButton(resume, new Vector2(0f, -242f), new Vector2(320f, 48f));

            var restart = CreateButton(card, "RestartPauseBtn", "NEU STARTEN", Palette.UiPanelAlt, Palette.UiTextLight, () => GameLoop.Instance?.RestartMatch());
            CenterButton(restart, new Vector2(0f, -302f), new Vector2(320f, 44f));

            var quit = CreateButton(card, "QuitBtn", "BEENDEN", Palette.ZombieBrute, Palette.UiTextLight, () => Application.Quit());
            CenterButton(quit, new Vector2(0f, -356f), new Vector2(320f, 40f));

            _pauseScreen.SetActive(false);
        }

        private void BuildEndScreen(Transform root)
        {
            _endScreen = new GameObject("EndScreen");
            var rect = _endScreen.AddComponent<RectTransform>();
            rect.SetParent(root, false);
            Stretch(rect);

            var bg = _endScreen.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = _whiteSprite;
            bg.color = Palette.UiScrim;

            var card = CreatePanel("EndCard", rect, Palette.UiPanel, Palette.EnergyAccent);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(640f, 360f);

            _endTitleText = CreateLabel(card, "EndTitle", new Vector2(0f, -28f), new Vector2(600f, 70f), "SIEG", 44, Palette.CivilianAccent, TextAlignmentOptions.Center);
            _endTitleText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _endTitleText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _endTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);

            _endSummaryText = CreateLabel(card, "EndSummary", new Vector2(0f, -110f), new Vector2(580f, 130f), "", 19, Palette.UiTextLight, TextAlignmentOptions.Center);
            _endSummaryText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _endSummaryText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _endSummaryText.rectTransform.pivot = new Vector2(0.5f, 1f);

            var restartBtn = CreateButton(card, "RestartEndBtn", "NEUE RUNDE STARTEN", Palette.PlayerPrimary, Palette.ShadowDeep, () => GameLoop.Instance?.RestartMatch());
            CenterButton(restartBtn, new Vector2(0f, -276f), new Vector2(320f, 54f));

            _endScreen.SetActive(false);
        }

        private void BuildFlashAndFadeOverlays(Transform root)
        {
            var flashGo = new GameObject("MilestoneFlash");
            var fRect = flashGo.AddComponent<RectTransform>();
            fRect.SetParent(root, false);
            Stretch(fRect);
            _flashOverlay = flashGo.AddComponent<UnityEngine.UI.Image>();
            _flashOverlay.sprite = _whiteSprite;
            _flashOverlay.color = Palette.WithAlpha(Palette.EnergyAccent, 0f);
            _flashOverlay.raycastTarget = false;

            var fadeGo = new GameObject("TransitionFade");
            var fadeRect = fadeGo.AddComponent<RectTransform>();
            fadeRect.SetParent(root, false);
            Stretch(fadeRect);
            _fadeOverlay = fadeGo.AddComponent<UnityEngine.UI.Image>();
            _fadeOverlay.sprite = _whiteSprite;
            _fadeOverlay.color = Palette.WithAlpha(Palette.ShadowDeep, 0f);
            _fadeOverlay.raycastTarget = false;
        }

        private void OnStateChanged(GameState state) => StartCoroutine(FadeTransition(state));

        private IEnumerator FadeTransition(GameState next)
        {
            yield return Ease.Tween(0.14f, t => _fadeOverlay.color = Palette.WithAlpha(Palette.ShadowDeep, t * 0.85f), Ease.OutCubic, unscaled: true);
            ApplyScreenVisibility(next);
            yield return Ease.Tween(0.16f, t => _fadeOverlay.color = Palette.WithAlpha(Palette.ShadowDeep, (1f - t) * 0.85f), Ease.OutCubic, unscaled: true);
        }

        private void ApplyScreenVisibility(GameState state)
        {
            _titleScreen.SetActive(state == GameState.Title);
            _hudRoot.SetActive(state == GameState.Playing || state == GameState.Paused);
            if (state != GameState.Playing && _controlsHelpPanel != null) _controlsHelpPanel.SetActive(false);
            _pauseScreen.SetActive(state == GameState.Paused);
            _endScreen.SetActive(state == GameState.Won || state == GameState.Lost);

            if (state == GameState.Won || state == GameState.Lost)
            {
                bool won = state == GameState.Won;
                _endTitleText.text = won ? "ARCHIPEL GERETTET — SIEG!" : "STADT GEFALLEN — NIEDERLAGE";
                _endTitleText.color = won ? Palette.CivilianAccent : Palette.UiDanger;

                var sim = MatchSimulation.Instance;
                var loop = GameLoop.Instance;
                int mins = loop != null ? Mathf.FloorToInt(loop.MatchElapsedSeconds / 60f) : 0;
                int secs = loop != null ? Mathf.FloorToInt(loop.MatchElapsedSeconds % 60f) : 0;

                _endSummaryText.text =
                    $"{loop?.EndReason}\n\n" +
                    $"Fraktion: {FactionDefinitions.Current.Name}   •   Zivilisten: {sim?.TotalCiviliansAlive ?? 0} / {sim?.TotalCiviliansMax ?? 0}\n" +
                    $"Zombies eliminiert: {loop?.ZombiesKilled ?? 0}   •   Zeit: {mins:00}:{secs:00}";
            }
        }

        public void ShowCommanderQuote(string quote)
        {
            var fac = FactionDefinitions.Current;
            _radioNameText.text = $"{fac.CommanderName.ToUpper()} ({fac.Name})";
            _radioNameText.color = fac.AccentColor;
            _radioQuoteText.text = $"„{quote}“";
            var sp = Resources.Load<Sprite>(fac.PortraitResourcePath);
            _radioPortrait.sprite = sp != null ? sp : _whiteSprite;
            _radioPanel.SetActive(true);
            _radioTimer = 8.5f;
        }

        public void ShowMilestoneBanner(string message, Color accent)
        {
            if (_milestoneRoutine != null) StopCoroutine(_milestoneRoutine);
            _milestoneRoutine = StartCoroutine(PlayMilestoneMoment(message, accent));
        }

        private IEnumerator PlayMilestoneMoment(string message, Color accent)
        {
            _milestonePanel.gameObject.SetActive(true);
            _milestoneText.text = message;
            _milestoneText.color = accent;

            StartCoroutine(Ease.Tween(0.14f, t => _flashOverlay.color = Palette.WithAlpha(accent, (1f - t) * 0.24f), Ease.OutCubic, unscaled: true));
            yield return Ease.Tween(0.30f, t => _milestonePanel.localScale = Vector3.one * Mathf.Max(0.01f, t), Ease.OutBack, unscaled: true);
            yield return new WaitForSecondsRealtime(2.8f);
            yield return Ease.Tween(0.20f, t => _milestonePanel.localScale = Vector3.one * Mathf.Max(0.01f, 1f - t), Ease.OutCubic, unscaled: true);
            _milestonePanel.gameObject.SetActive(false);
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            if (loop.State == GameState.Title)
            {
                UpdateTitleLobbyUi();
                return;
            }

            if (loop.State != GameState.Playing) return;

            if (_radioTimer > 0f)
            {
                _radioTimer -= Time.unscaledDeltaTime;
                if (_radioTimer <= 0f) _radioPanel.SetActive(false);
            }

            UpdateTopBar();
            UpdateSelectionInfo();
            UpdateMultiSelectGrid();
            UpdateFactoryQueueStrip();
            UpdateQuickFinderBadges();
            UpdateWorldProgressBars();
            UpdateStrategicIcons();
            RebuildContextButtonsIfNeeded();
            UpdateSelectionBoxVisual();

            _minimapRefreshTimer -= Time.unscaledDeltaTime;
            if (_minimapRefreshTimer <= 0f)
            {
                _minimapRefreshTimer = 0.25f;
                RefreshMinimapTexture();
            }
        }

        private void RefreshMinimapTexture()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || _minimapTex == null) return;
            var grid = sim.MapGrid;
            int w = grid.Width;
            int h = grid.Height;

            Color32 cOcean = Palette.OceanDeep;
            Color32 cLand = Palette.GroundPark;
            Color32 cBridge = Palette.BridgeDeck;
            Color32 cBlown = Palette.UiDanger;

            for (int z = 0; z < h; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    var t = grid.GetCell(x, z);
                    _minimapPixels[z * w + x] = t switch
                    {
                        CellTerrain.Land => cLand,
                        CellTerrain.Road => cLand,
                        CellTerrain.BridgeIntact => cBridge,
                        CellTerrain.BridgeDestroyed => cBlown,
                        _ => cOcean
                    };
                }
            }

            void Dot(Vector3 pos, Color32 col, int r)
            {
                var c = grid.WorldToCell(pos);
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                        if (grid.InBounds(c.x + dx, c.y + dz))
                            _minimapPixels[(c.y + dz) * w + (c.x + dx)] = col;
            }

            Color32 cMass = Palette.AlloyAccent;
            for (int i = 0; i < sim.AlloyDeposits.Count; i++)
                if (!sim.AlloyDeposits[i].IsClaimed) Dot(sim.AlloyDeposits[i].transform.position, cMass, 2);

            for (int i = 0; i < sim.Districts.Count; i++)
                Dot(sim.Districts[i].transform.position, sim.Districts[i].IsFallen ? (Color32)Palette.UiDanger : (Color32)Palette.CivilianAccent, 3);

            Color32 cPlayer = sim.LocalFaction.PrimaryColor;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i] != null && sim.Units[i].IsAlive)
                    Dot(sim.Units[i].transform.position, sim.Units[i].Archetype == UnitArchetype.Commander ? (Color32)Palette.EnergyAccent : cPlayer, sim.Units[i].Stats.IsExperimental ? 3 : 2);

            Color32 cZombie = Palette.ZombieRunner;
            var zs = sim.HordeManager?.ActiveZombies;
            if (zs != null)
                for (int i = 0; i < zs.Count; i++) Dot(zs[i].Position, cZombie, 1);

            Color32 cHive = Palette.HiveCore;
            for (int i = 0; i < sim.Hives.Count; i++)
                if (sim.Hives[i] != null && sim.Hives[i].IsAlive)
                    Dot(sim.Hives[i].transform.position, cHive, sim.Hives[i].IsPrimary ? 4 : 3);

            // Blinking Red Cross on Minimap when a Breed Spore-Nuke is inbound!
            var smm = StrategicMissileManager.Instance;
            if (smm != null && smm.HasIncomingBreedNuke && (Mathf.FloorToInt(Time.unscaledTime * 4f) % 2 == 0))
                Dot(smm.IncomingImpactPos, Palette.UiDanger, 5);

            _minimapTex.SetPixels32(_minimapPixels);
            _minimapTex.Apply(false);
        }

        private void UpdateTopBar()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var eco = sim.LocalEconomy;

            float dt = Time.deltaTime;
            _displayMassRatio = Mathf.Lerp(_displayMassRatio, eco.MassStored / Mathf.Max(1f, eco.MassCapacity), dt * 6f);
            _displayEnergyRatio = Mathf.Lerp(_displayEnergyRatio, eco.EnergyStored / Mathf.Max(1f, eco.EnergyCapacity), dt * 6f);

            _massFill.fillAmount = Mathf.Clamp01(_displayMassRatio);
            _energyFill.fillAmount = Mathf.Clamp01(_displayEnergyRatio);

            string mNet = eco.MassNet >= 0f ? $"+{eco.MassNet:0.0}" : $"{eco.MassNet:0.0}";
            string eNet = eco.EnergyNet >= 0f ? $"+{eco.EnergyNet:0}" : $"{eco.EnergyNet:0}";
            string stallTag = eco.IsEnergyStalled ? " [STALL!]" : $" {(eco.Efficiency * 100f):0}%";

            _massText.text = $"MASSE {eco.MassStored:0}/{eco.MassCapacity:0} ({mNet}/s)";
            _energyText.text = $"ENERGIE {eco.EnergyStored:0}/{eco.EnergyCapacity:0} ({eNet}/s){stallTag}";
            _energyText.color = eco.IsEnergyStalled ? Palette.UiDanger : Palette.EnergyAccent;

            _civiliansText.text = $"STADT-EINWOHNER\n{sim.TotalCiviliansAlive} / {sim.TotalCiviliansMax} LEBEND";

            var hive = OriginHive.Primary;
            if (hive != null)
            {
                _displayHiveRatio = Mathf.Lerp(_displayHiveRatio, hive.CurrentHp / Mathf.Max(1f, hive.MaxHp), dt * 6f);
                _hiveFill.fillAmount = Mathf.Clamp01(_displayHiveRatio);
                _hiveText.text = $"URSPRUNGS-NEST {hive.CurrentHp:0}/{hive.MaxHp:0}";
            }

            var smm = StrategicMissileManager.Instance;
            if (smm != null && smm.HasIncomingBreedNuke)
            {
                _evolutionText.color = Palette.UiDanger;
                _evolutionText.text = $"WARNUNG: SPOREN-NUKE EINSCHLAG IN {smm.IncomingSecondsRemaining:0.0}s!\nANTI-NUKE IN REICHWEITE FÄNGT AB!";
            }
            else if (sim.HordeManager != null && sim.HordeManager.IsInBuildupPhase)
            {
                float rem = sim.HordeManager.BuildupRemainingSeconds;
                int rm = Mathf.FloorToInt(rem / 60f);
                int rs = Mathf.FloorToInt(rem % 60f);
                _evolutionText.color = Palette.CivilianAccent;
                _evolutionText.text = $"AUFBAU-SCHONZEIT: {rm:00}:{rs:00}\nBaue T1 Masse, Energie & erste Fabrik!";
            }
            else if (sim.EvolutionManager != null)
            {
                var evo = sim.EvolutionManager;
                _evolutionText.color = Palette.UiWarning;
                bool hasScanner = sim.HasActiveBioScanner();
                string nextLine = evo.UpcomingEvolution.HasValue
                    ? (hasScanner ? $"NÄCHSTE: {evo.UpcomingEvolution.Value.Title} ({evo.TimeUntilNextEvolution:0}s)" : $"MUTATION IN {evo.TimeUntilNextEvolution:0}s (Bio-Radar)")
                    : "ALLE APEX-MUTATIONEN AKTIV";

                string nukeNote = (hasScanner && smm != null && smm.BreedNukeCharge01 > 0.01f)
                    ? $" · SPOREN-NUKE: {(smm.BreedNukeCharge01 * 100f):0}%"
                    : "";

                var sb = new StringBuilder();
                sb.AppendLine(nextLine + nukeNote);
                if (evo.ActiveEvolutions.Count == 0) sb.Append("Aktiv: Basis-Schwarm");
                else
                {
                    sb.Append("Aktiv: ");
                    int start = Mathf.Max(0, evo.ActiveEvolutions.Count - 2);
                    for (int i = start; i < evo.ActiveEvolutions.Count; i++)
                    {
                        if (i > start) sb.Append(", ");
                        sb.Append(evo.ActiveEvolutions[i].Title);
                    }
                }
                _evolutionText.text = sb.ToString();
            }

            var cam = StrategicCameraController.Instance;
            if (cam != null)
                _zoomModeText.text = cam.IsStrategicIconMode ? $"TAKTIK-ICONS\n{cam.CurrentHeight:0}m" : $"3D ANSICHT\n{cam.CurrentHeight:0}m";
        }

        private void UpdateSelectionInfo()
        {
            var sim = MatchSimulation.Instance;
            var ctrl = RtsPlayerController.Instance;
            if (sim == null || ctrl == null) return;

            bool showSingleBar = false;
            bool showUnitBars = false;
            bool multiMode = ctrl.SelectedUnits.Count > 1;
            if (_multiSelectGrid != null) _multiSelectGrid.gameObject.SetActive(multiMode);

            if (ctrl.SelectedBridge != null)
            {
                var b = ctrl.SelectedBridge;
                _selectionTitleText.text = b.DisplayName.ToUpper();
                _selectionTierBadgeText.text = b.IsIntact ? "INTAKT" : "RUINE";
                _selectionTierBadgeText.color = b.IsIntact ? Palette.CivilianAccent : Palette.UiDanger;
                _selectionInfoText.text = b.IsIntact ? "Brücke begehbar — C4 Sprengung möglich" : "Brücke gesprengt (Boden-Horde gestoppt)";
            }
            else if (ctrl.SelectedDistrict != null)
            {
                var d = ctrl.SelectedDistrict;
                _selectionTitleText.text = d.DistrictName.ToUpper();
                _selectionTierBadgeText.text = d.IsEvacuated ? "EVAK." : "STADT";
                _selectionTierBadgeText.color = d.IsEvacuated ? Palette.PlayerPrimary : Palette.CivilianAccent;
                _selectionInfoText.text = $"Einwohner: {d.CiviliansAlive}/{d.MaxCivilians} · Bonus: +{d.EnergySupportPerSec:0} E/s · +{d.MassSupportPerSec:0.0} M/s";
            }
            else if (ctrl.SelectedUnits.Count == 1)
            {
                var u = ctrl.SelectedUnits[0];
                showUnitBars = true;
                int dispTier = u.Archetype == UnitArchetype.Commander ? u.AcuEngineeringTier : u.UpgradeTier;
                string vet = u.VeteranRank > 0 ? $" ★{u.VeteranRank}" : "";
                _selectionTitleText.text = $"{u.Stats.DisplayName}{vet}";
                _selectionTierBadgeText.text = $"T{dispTier}";
                _selectionTierBadgeText.color = dispTier >= 4 ? Palette.AlloyAccent : (dispTier == 3 ? Palette.PlayerPrimary : (dispTier == 2 ? Palette.EnergyAccent : Palette.CivilianAccent));

                _selHpFill.fillAmount = Mathf.Clamp01(u.CurrentHp / Mathf.Max(1f, u.MaxHp));
                _selHpText.text = $"HP {u.CurrentHp:0}/{u.MaxHp:0}";

                bool hasShield = u.MaxShield > 0f;
                if (_selShieldRoot != null) _selShieldRoot.SetActive(hasShield);
                if (hasShield)
                {
                    _selShieldFill.fillAmount = Mathf.Clamp01(u.CurrentShield / Mathf.Max(1f, u.MaxShield));
                    _selShieldText.text = $"SCHILD {u.CurrentShield:0}/{u.MaxShield:0}";
                }

                string extra = "Bereit für Befehle · [ENTF] = Abriss (60% Masse)";
                if (u.Archetype == UnitArchetype.AlloyExtractor)
                    extra = $"ERTRAG: +{u.EffectiveMassIncome:0.0} M/s (+{Mathf.Min(4, u.AdjacentMassStorages) * 12.5f:0.0}% Adj · {u.AdjacentMassStorages}/4 Speicher)";
                else if (u.IsMassFabricator)
                    extra = $"UMWANDLUNG: +{u.EffectiveMassIncome:0.0} M/s (-{u.EffectiveEnergyUpkeep:0} E/s · {(u.LastEcoEfficiency >= 0.45f ? "AKTIV" : "ENERGIE-STALL!")})";
                else if (u.IsEngineeringStation)
                    extra = $"AUTO-ASSIST & REPARATUR: {u.EffectiveBuildPower:0} BP im 36m-Radius";
                else if (u.IsAreaShieldGenerator && !u.Stats.IsBuilding)
                    extra = $"MOBILER SCHILD-DOM: {u.AreaShieldRadius:0}m Flächenschutz (-{u.EffectiveEnergyUpkeep:0} E/s)";
                else if (u.IsPowerGenerator)
                    extra = u.Archetype == UnitArchetype.SolarParagonCore
                        ? $"PARAGON-KERN: +{u.EffectiveEnergyIncome:0} E/s · +{u.EffectiveMassIncome:0.0} M/s"
                        : $"ERTRAG: +{u.EffectiveEnergyIncome:0} E/s (+{Mathf.Min(4, u.AdjacentEnergyStorages) * 12.5f:0.0}% Adj · {u.AdjacentEnergyStorages}/4 Speicher)";
                else if (u.IsFactory)
                    extra = $"RABATT: -{(1f - u.EnergyDrainDiscount) * 100f:0.0}% E · -{(1f - u.MassDrainDiscount) * 100f:0.0}% M · BP {u.EffectiveBuildPower:0}";
                else if (u.IsMissileBuilding)
                    extra = $"RAKETEN: {u.MissileCount}/{u.MaxMissiles} (IN BAU: {u.QueuedMissiles})";
                else if (u.IsDefenseTurret)
                {
                    string adjFire = u.FireRateAdjacencyBonus > 1.01f ? $" · +{(u.FireRateAdjacencyBonus - 1f) * 100f:0}% Rate" : "";
                    extra = $"ZIEL: {UnitDefinitions.GetTargetMaskLabel(u.Archetype)} · {u.EffectiveAttackRange:0}m{adjFire}";
                }
                else if (u.Stats.CanBuild)
                {
                    if (u.GuardAssistBuilder != null && u.GuardAssistBuilder.IsAlive)
                        extra = $"ASSISTIERT: {u.GuardAssistBuilder.Stats.DisplayName} (BP +{u.EffectiveBuildPower:0})";
                    else if (u.RepairTarget != null && u.RepairTarget.IsAlive)
                        extra = $"REPARIERT: {u.RepairTarget.Stats.DisplayName}";
                    else
                        extra = $"BUILD POWER: {u.EffectiveBuildPower:0} · TECH T{u.EffectiveBuilderTier}";
                }
                else if (u.Stats.AttackDamage > 0f)
                    extra = $"ZIEL: {UnitDefinitions.GetTargetMaskLabel(u.Archetype)} · DMG {u.EffectiveAttackDamage:0}";

                if (u.IsPaused) extra += " · [PAUSIERT — Z]";
                _selectionInfoText.text = extra;

                // Show live Build / Upgrade / Production Progress Bar with remaining time!
                if (u.TryGetActiveProgress(sim.LocalEconomy.Efficiency, out float ratio, out string lbl, out float secs))
                {
                    showSingleBar = true;
                    _singleProgressFill.fillAmount = ratio;
                    _singleProgressFill.color = u.IsPaused ? Palette.UiWarning : (sim.LocalEconomy.IsEnergyStalled ? Palette.UiDanger : Palette.CivilianAccent);
                    int sm = Mathf.FloorToInt(secs / 60f);
                    int ss = Mathf.FloorToInt(secs % 60f);
                    _singleProgressLabel.text = u.IsPaused ? $"{lbl}  ·  PAUSIERT [Z]" : $"{lbl}  ·  RESTZEIT {sm:00}:{ss:00}";
                }
            }
            else if (multiMode)
            {
                _selectionTitleText.text = $"GRUPPENAUSWAHL ({ctrl.SelectedUnits.Count})";
                _selectionTierBadgeText.text = "GRUPPE";
                _selectionTierBadgeText.color = Palette.SelectionRing;
                _selectionInfoText.text = "Klick Kachel = Filtern · Shift/⌘ = Entfernen";
            }
            else
            {
                _selectionTitleText.text = sim.LocalFaction.Name.ToUpper();
                _selectionTierBadgeText.text = "1000m";
                _selectionTierBadgeText.color = Palette.UiTextMuted;
                _selectionInfoText.text = $"Ausbruch: {sim.OutbreakIslandName} · Zombies: {sim.HordeManager?.ActiveCount ?? 0}";
            }

            if (_selHpRoot != null) _selHpRoot.SetActive(showUnitBars);
            if (_selShieldRoot != null && !showUnitBars) _selShieldRoot.SetActive(false);
            if (_selectionInfoText != null)
                _selectionInfoText.rectTransform.anchoredPosition = new Vector2(10f, showUnitBars ? -50f : -30f);
            if (_multiSelectGrid != null)
                _multiSelectGrid.offsetMax = new Vector2(-8f, -50f);
            if (_singleProgressRoot != null) _singleProgressRoot.SetActive(showSingleBar && !multiMode);

            string modeBanner = ctrl.GetActiveModeBannerText();
            if (!string.IsNullOrEmpty(modeBanner) && _contextHeaderText != null)
                _contextHeaderText.text = modeBanner;
            else if (!string.IsNullOrEmpty(_lastModeBanner))
                _lastContextSignature = string.Empty;
            _lastModeBanner = modeBanner;
        }

        private void UpdateMultiSelectGrid()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || _multiSelectGrid == null || ctrl.SelectedUnits.Count <= 1)
            {
                _lastMultiSelectSig = string.Empty;
                return;
            }

            var grouped = new Dictionary<UnitArchetype, List<UnitActor>>();
            for (int i = 0; i < ctrl.SelectedUnits.Count; i++)
            {
                var u = ctrl.SelectedUnits[i];
                if (u == null || !u.IsAlive) continue;
                if (!grouped.TryGetValue(u.Archetype, out var list))
                {
                    list = new List<UnitActor>();
                    grouped[u.Archetype] = list;
                }
                list.Add(u);
            }

            var sb = new StringBuilder();
            foreach (var kv in grouped) sb.Append((int)kv.Key).Append(':').Append(kv.Value.Count).Append('|');
            string sig = sb.ToString();
            if (sig == _lastMultiSelectSig) return;
            _lastMultiSelectSig = sig;

            for (int i = 0; i < _multiSelectTiles.Count; i++) Destroy(_multiSelectTiles[i]);
            _multiSelectTiles.Clear();

            int col = 0, row = 0;
            foreach (var kv in grouped)
            {
                var arch = kv.Key;
                var list = kv.Value;
                var stats = UnitDefinitions.Get(arch);
                float avgHp = 0f;
                for (int k = 0; k < list.Count; k++) avgHp += list[k].CurrentHp / Mathf.Max(1f, list[k].MaxHp);
                avgHp /= Mathf.Max(1, list.Count);

                var capturedArch = arch;
                var btn = CreateButton(_multiSelectGrid, $"MsTile_{arch}", $"T{stats.TechTier} {stats.DisplayName}\n×{list.Count}",
                    Palette.PlayerDark, Palette.UiTextLight, () =>
                    {
                        bool remove = RtsPlayerController.IsQueueModifierHeld(UnityEngine.InputSystem.Keyboard.current);
                        RtsPlayerController.Instance?.FilterSelectionToArchetype(capturedArch, remove);
                    });

                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(col * 98f, -row * 50f);
                r.sizeDelta = new Vector2(93f, 45f);

                // Mini HP strip at bottom of tile
                var hpGo = new GameObject("MiniHp");
                var hpRect = hpGo.AddComponent<RectTransform>();
                hpRect.SetParent(r, false);
                hpRect.anchorMin = new Vector2(0f, 0f);
                hpRect.anchorMax = new Vector2(1f, 0f);
                hpRect.pivot = new Vector2(0f, 0f);
                hpRect.anchoredPosition = new Vector2(2f, 2f);
                hpRect.sizeDelta = new Vector2(-4f, 4f);
                var hpImg = hpGo.AddComponent<UnityEngine.UI.Image>();
                hpImg.sprite = _whiteSprite;
                hpImg.type = UnityEngine.UI.Image.Type.Filled;
                hpImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                hpImg.fillAmount = Mathf.Clamp01(avgHp);
                hpImg.color = avgHp > 0.55f ? Palette.CivilianAccent : (avgHp > 0.25f ? Palette.EnergyAccent : Palette.UiDanger);
                hpImg.raycastTarget = false;

                _multiSelectTiles.Add(btn.gameObject);
                col++;
                if (col >= 4) { col = 0; row++; if (row >= 2) break; }
            }
        }

        private void UpdateFactoryQueueStrip()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || _queueStripRoot == null) return;

            UnitActor sel = ctrl.SelectedUnits.Count >= 1 ? ctrl.SelectedUnits[0] : null;
            UnitActor fac = (ctrl.SelectedUnits.Count == 1 && sel != null && sel.IsFactory && sel.ProductionQueue.Count > 0) ? sel : null;
            UnitActor builder = (fac == null && sel != null && sel.IsBuilderUnit && sel.ActiveBuildOrderCount > 0) ? sel : null;

            string sig = "NONE";
            if (fac != null)
            {
                sig = $"F_{fac.UnitId}:{fac.ProductionQueue.Count}:{(int)fac.ProductionQueue.Peek()}";
            }
            else if (builder != null)
            {
                int firstId = builder.BuildAssistTarget != null ? builder.BuildAssistTarget.UnitId : 0;
                sig = $"B_{builder.UnitId}:{builder.ActiveBuildOrderCount}:{firstId}";
            }

            if (sig == _lastQueueSig) return;
            _lastQueueSig = sig;

            for (int i = 0; i < _queueChips.Count; i++) Destroy(_queueChips[i]);
            _queueChips.Clear();
            if (fac == null && builder == null) return;

            if (builder != null)
            {
                var items = new List<UnitActor>(8);
                if (builder.BuildAssistTarget != null && builder.BuildAssistTarget.IsAlive)
                    items.Add(builder.BuildAssistTarget);
                foreach (var q in builder.BuildQueue)
                    if (q != null && q.IsAlive) items.Add(q);

                int shownCount = Mathf.Min(8, items.Count);
                for (int k = 0; k < shownCount; k++)
                {
                    int capturedIdx = k;
                    var capturedBuilder = builder;
                    var item = items[k];
                    bool active = k == 0;
                    var chip = CreateButton(_queueStripRoot, $"BQChip_{k}", "",
                        active ? Palette.CivilianAccent : Palette.PlayerDark,
                        active ? Palette.ShadowDeep : Palette.UiTextLight,
                        () => { capturedBuilder.CancelBuildOrderAtIndex(capturedIdx); _lastQueueSig = string.Empty; });

                    var r = chip.GetComponent<RectTransform>();
                    r.anchorMin = new Vector2(1f, 0.5f);
                    r.anchorMax = new Vector2(1f, 0.5f);
                    r.pivot = new Vector2(1f, 0.5f);
                    r.anchoredPosition = new Vector2(-(shownCount - 1 - k) * 32f, 0f);
                    r.sizeDelta = new Vector2(28f, 26f);

                    var icGo = new GameObject("QIcon");
                    var icRect = icGo.AddComponent<RectTransform>();
                    icRect.SetParent(r, false);
                    icRect.anchorMin = Vector2.zero;
                    icRect.anchorMax = Vector2.one;
                    icRect.offsetMin = new Vector2(2f, 2f);
                    icRect.offsetMax = new Vector2(-2f, -2f);
                    var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                    icImg.sprite = BuildCardIconAtlas.GetArchetypeIcon(item.Archetype);
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;

                    _queueChips.Add(chip.gameObject);
                }
                return;
            }

            var prodList = new List<UnitArchetype>(fac.ProductionQueue);
            int pShown = Mathf.Min(8, prodList.Count);
            for (int k = 0; k < pShown; k++)
            {
                int capturedIdx = k;
                var capturedFac = fac;
                bool active = k == 0;
                var chip = CreateButton(_queueStripRoot, $"QChip_{k}", "",
                    active ? Palette.PlayerPrimary : Palette.PlayerDark,
                    active ? Palette.ShadowDeep : Palette.UiTextLight,
                    () => { capturedFac.CancelProductionAtIndex(capturedIdx); _lastQueueSig = string.Empty; SynthAudioManager.Instance?.PlayUiClick(); });

                var r = chip.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(1f, 0.5f);
                r.anchorMax = new Vector2(1f, 0.5f);
                r.pivot = new Vector2(1f, 0.5f);
                r.anchoredPosition = new Vector2(-(pShown - 1 - k) * 32f, 0f);
                r.sizeDelta = new Vector2(28f, 26f);

                var icGo = new GameObject("PIcon");
                var icRect = icGo.AddComponent<RectTransform>();
                icRect.SetParent(r, false);
                icRect.anchorMin = Vector2.zero;
                icRect.anchorMax = Vector2.one;
                icRect.offsetMin = new Vector2(2f, 2f);
                icRect.offsetMax = new Vector2(-2f, -2f);
                var icImg = icGo.AddComponent<UnityEngine.UI.Image>();
                icImg.sprite = BuildCardIconAtlas.GetArchetypeIcon(prodList[k]);
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                _queueChips.Add(chip.gameObject);
            }
        }

        private void UpdateQuickFinderBadges()
        {
            var ctrl = RtsPlayerController.Instance;
            var sim = MatchSimulation.Instance;
            if (ctrl == null) return;
            int idleEng = ctrl.CountIdleEngineers();
            int idleFac = ctrl.CountIdleFactories();

            if (_acuBtnText != null && sim != null && sim.LocalCommander != null && sim.LocalCommander.IsAlive)
            {
                int bq = sim.LocalCommander.ActiveBuildOrderCount;
                _acuBtnText.text = bq > 0 ? $"ACU [,] BAU ({bq})" : (sim.LocalCommander.IsUpgrading ? "ACU [,] UPGR." : "ACU [,]");
                _acuBtnImg.color = bq > 0 ? Palette.CivilianAccent : Palette.PlayerDark;
                _acuBtnText.color = bq > 0 ? Palette.ShadowDeep : Palette.PlayerPrimary;
            }

            if (_idleTechBtnText != null)
            {
                _idleTechBtnText.text = $"IDLE TECH [.] ({idleEng})";
                _idleTechBtnImg.color = idleEng > 0 ? Palette.AlloyAccent : Palette.PlayerDark;
                _idleTechBtnText.color = idleEng > 0 ? Palette.ShadowDeep : Palette.AlloyAccent;
            }
            if (_idleFacBtnText != null)
            {
                _idleFacBtnText.text = $"IDLE FAB [/] ({idleFac})";
                _idleFacBtnImg.color = idleFac > 0 ? Palette.EnergyAccent : Palette.PlayerDark;
                _idleFacBtnText.color = idleFac > 0 ? Palette.ShadowDeep : Palette.EnergyAccent;
            }
        }

        private void UpdateWorldProgressBars()
        {
            var sim = MatchSimulation.Instance;
            var cam = Camera.main;
            if (sim == null || cam == null || _worldBars.Count == 0) return;

            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            float eff = sim.LocalEconomy.Efficiency;
            bool stalled = sim.LocalEconomy.IsEnergyStalled;
            int used = 0;

            for (int i = 0; i < sim.Units.Count && used < _worldBars.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.PlayerId != MatchSimulation.LocalPlayerId) continue;
                if (!u.TryGetActiveProgress(eff, out float ratio, out string lbl, out float secs)) continue;

                Vector3 worldPos = u.transform.position + Vector3.up * (u.Stats.IsBuilding ? 6.5f : 5.2f);
                Vector3 sp = cam.WorldToScreenPoint(worldPos);
                if (sp.z <= 0f || sp.x < 40f || sp.x > Screen.width - 40f || sp.y < 230f * scale || sp.y > Screen.height - 100f * scale)
                    continue;

                var bar = _worldBars[used++];
                bar.Root.SetActive(true);
                bar.Rect.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
                bar.Rect.sizeDelta = new Vector2(Mathf.Clamp(u.Stats.Radius * 16f, 44f, 84f), 6f);
                bar.Fill.fillAmount = ratio;
                bar.Fill.color = stalled ? Palette.UiDanger : (u.IsUpgrading ? Palette.EnergyAccent : Palette.CivilianAccent);
                if (u.IsSelected)
                {
                    bar.Label.gameObject.SetActive(true);
                    int sm = Mathf.FloorToInt(secs / 60f);
                    int ss = Mathf.FloorToInt(secs % 60f);
                    bar.Label.text = $"{Mathf.RoundToInt(ratio * 100f)}% · {sm:00}:{ss:00}";
                }
                else
                {
                    bar.Label.gameObject.SetActive(false);
                }
            }

            for (int i = used; i < _worldBars.Count; i++)
                if (_worldBars[i].Root.activeSelf) _worldBars[i].Root.SetActive(false);
        }

        private void UpdateStrategicIcons()
        {
            var camCtrl = StrategicCameraController.Instance;
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null || _strategicIconPool.Count == 0) return;

            bool iconMode = camCtrl != null && camCtrl.IsStrategicIconMode;
            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            int used = 0;

            void PlaceIcon(Vector3 worldPos, Sprite sp, Color tint, float pxSize)
            {
                if (used >= _strategicIconPool.Count || sp == null) return;
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (screenPos.z <= 0f || screenPos.x < 10f || screenPos.x > Screen.width - 10f || screenPos.y < 10f || screenPos.y > Screen.height - 10f)
                    return;

                var img = _strategicIconPool[used++];
                img.gameObject.SetActive(true);
                img.sprite = sp;
                img.color = tint;
                var rt = img.rectTransform;
                rt.anchoredPosition = new Vector2(screenPos.x / scale, screenPos.y / scale);
                rt.sizeDelta = new Vector2(pxSize, pxSize);
            }

            // Always show blinking Screen-Space Nuke Icon for in-flight strategic missiles!
            var smm = StrategicMissileManager.Instance;
            if (smm != null)
            {
                var missiles = smm.ActiveMissiles;
                for (int i = 0; i < missiles.Count; i++)
                {
                    var m = missiles[i];
                    if (m.IsInterceptor) continue;
                    Color nc = m.IsBreedNuke ? Palette.UiDanger : Palette.EnergyAccent;
                    if (Mathf.FloorToInt(Time.unscaledTime * 6f) % 2 == 0) nc = Palette.UiTextLight;
                    PlaceIcon(m.CurrentPos, StrategicIconAtlas.GetNukeMissileIcon(), nc, 28f);
                }
            }

            if (iconMode || AlwaysShowStrategicIcons)
            {
                float iconMult = iconMode ? 1.0f : 0.72f;
                float heightLift = iconMode ? 2.2f : 4.2f;

                // 1. Player Units & Buildings
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u == null || !u.IsAlive) continue;
                    int tier = u.Archetype == UnitArchetype.Commander ? u.AcuEngineeringTier : u.UpgradeTier;
                    float baseSize = (u.Archetype == UnitArchetype.Commander || u.Stats.IsExperimental) ? 32f : (u.Stats.IsBuilding ? 24f : 23f);
                    Color tint = u.IsSelected ? Palette.SelectionRing
                        : (u.Archetype == UnitArchetype.AlloyExtractor || u.Archetype == UnitArchetype.MassStorage || u.IsMassFabricator ? Palette.CivilianAccent
                        : (u.IsPowerGenerator || u.Archetype == UnitArchetype.EnergyStorage ? Palette.EnergyAccent
                        : (u.IsNukeSilo ? Palette.UiDanger : sim.GetPlayerFaction(u.PlayerId).PrimaryColor)));
                    PlaceIcon(u.transform.position + Vector3.up * (heightLift + (u.Stats.IsAir ? 6f : 0f)), StrategicIconAtlas.GetUnitIcon(u.Archetype, tier), tint, baseSize * iconMult);
                }

                // 2. Origin Hives
                for (int i = 0; i < sim.Hives.Count; i++)
                {
                    var h = sim.Hives[i];
                    if (h != null && h.IsAlive)
                        PlaceIcon(h.transform.position + Vector3.up * 4.5f, StrategicIconAtlas.GetHiveIcon(), Palette.HiveCore, (h.IsPrimary ? 34f : 26f) * iconMult);
                }

                // 3. Active Zombies
                var zombies = sim.HordeManager?.ActiveZombies;
                if (zombies != null)
                {
                    for (int i = 0; i < zombies.Count; i++)
                    {
                        var z = zombies[i];
                        if (z.Hp <= 0f) continue;
                        float size = z.Kind == ZombieKind.Behemoth ? 28f : (z.Kind == ZombieKind.Brute || z.Kind == ZombieKind.Flyer ? 21f : 16f);
                        Color zc = z.Kind == ZombieKind.Flyer ? Palette.ZombieMutant : Palette.HiveCore;
                        PlaceIcon(z.Position + Vector3.up * heightLift, StrategicIconAtlas.GetZombieIcon(z.Kind), zc, size * iconMult);
                    }
                }
            }

            for (int i = used; i < _strategicIconPool.Count; i++)
                if (_strategicIconPool[i].gameObject.activeSelf) _strategicIconPool[i].gameObject.SetActive(false);
        }

        private void UpdateSelectionBoxVisual()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || !ctrl.IsBoxSelecting) { _selectionBoxRect.gameObject.SetActive(false); return; }
            _selectionBoxRect.gameObject.SetActive(true);
            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            Vector2 min = Vector2.Min(ctrl.BoxStartScreen, ctrl.BoxCurrentScreen) / scale;
            Vector2 max = Vector2.Max(ctrl.BoxStartScreen, ctrl.BoxCurrentScreen) / scale;
            _selectionBoxRect.anchoredPosition = min;
            _selectionBoxRect.sizeDelta = max - min;
        }

        // --- UI Helpers ---
        private void BuildResourceMeter(RectTransform parent, string name, Vector2 pos, Vector2 size, Color accent, out UnityEngine.UI.Image fillImg, out TextMeshProUGUI label)
        {
            var box = CreatePanel(name, parent, Palette.ShadowDeep, Palette.UiBorder);
            box.anchorMin = new Vector2(0f, 1f);
            box.anchorMax = new Vector2(0f, 1f);
            box.pivot = new Vector2(0f, 1f);
            box.anchoredPosition = pos;
            box.sizeDelta = size;

            var barBg = new GameObject("BarBg");
            var bgRect = barBg.AddComponent<RectTransform>();
            bgRect.SetParent(box, false);
            bgRect.anchorMin = new Vector2(0f, 0f);
            bgRect.anchorMax = new Vector2(1f, 0f);
            bgRect.pivot = new Vector2(0.5f, 0f);
            bgRect.anchoredPosition = new Vector2(0f, 8f);
            bgRect.sizeDelta = new Vector2(-16f, 16f);
            var bgImg = barBg.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = _whiteSprite;
            bgImg.color = Palette.UiPanelAlt;
            bgImg.raycastTarget = false;

            var fillGo = new GameObject("Fill");
            var fRect = fillGo.AddComponent<RectTransform>();
            fRect.SetParent(bgRect, false);
            Stretch(fRect);
            fillImg = fillGo.AddComponent<UnityEngine.UI.Image>();
            fillImg.sprite = _whiteSprite;
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillAmount = 1f;
            fillImg.color = accent;
            fillImg.raycastTarget = false;

            label = CreateLabel(box, "Text", new Vector2(8f, -4f), new Vector2(size.x - 16f, 30f), name, 14, accent, TextAlignmentOptions.Left);
        }

        private void BuildVolumeSlider(RectTransform parent, string labelText, Vector2 pos, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
        {
            CreateLabel(parent, labelText + "Lbl", new Vector2(36f, pos.y), new Vector2(180f, 34f), labelText, 17, Palette.UiTextLight, TextAlignmentOptions.Left);

            var sliderGo = new GameObject(labelText + "Slider");
            var sRect = sliderGo.AddComponent<RectTransform>();
            sRect.SetParent(parent, false);
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(0f, 1f);
            sRect.pivot = new Vector2(0f, 1f);
            sRect.anchoredPosition = new Vector2(220f, pos.y - 6f);
            sRect.sizeDelta = new Vector2(215f, 24f);

            var bgImg = sliderGo.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = _whiteSprite;
            bgImg.color = Palette.ShadowDeep;

            var fillArea = new GameObject("FillArea");
            var faRect = fillArea.AddComponent<RectTransform>();
            faRect.SetParent(sRect, false);
            Stretch(faRect);

            var fill = new GameObject("Fill");
            var fRect = fill.AddComponent<RectTransform>();
            fRect.SetParent(faRect, false);
            Stretch(fRect);
            var fImg = fill.AddComponent<UnityEngine.UI.Image>();
            fImg.sprite = _whiteSprite;
            fImg.color = Palette.PlayerPrimary;

            var handle = new GameObject("Handle");
            var hRect = handle.AddComponent<RectTransform>();
            hRect.SetParent(sRect, false);
            hRect.sizeDelta = new Vector2(18f, 28f);
            var hImg = handle.AddComponent<UnityEngine.UI.Image>();
            hImg.sprite = _whiteSprite;
            hImg.color = Palette.EnergyAccent;

            var slider = sliderGo.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fRect;
            slider.handleRect = hRect;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialValue;
            slider.onValueChanged.AddListener(onChanged);
        }

        private RectTransform CreatePanel(string name, Transform parent, Color fillColor, Color borderColor)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = _whiteSprite;
            img.color = fillColor;
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return rect;
        }

        private TextMeshProUGUI CreateLabel(Transform parent, string name, Vector2 pos, Vector2 size, string text, int fontSize, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private UnityEngine.UI.Button CreateButton(Transform parent, string name, string labelText, Color bg, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = _whiteSprite;
            img.color = bg;

            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Palette.UiBorder;
            outline.effectDistance = new Vector2(1f, -1f);

            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lbl = new GameObject("Label");
            var lRect = lbl.AddComponent<RectTransform>();
            lRect.SetParent(rect, false);
            Stretch(lRect);
            var tmp = lbl.AddComponent<TextMeshProUGUI>();
            tmp.text = labelText;
            tmp.fontSize = 13;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btn;
        }

        private void UpdateTitleLobbyUi()
        {
            var sess = MultiplayerSessionManager.Instance;
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = sess != null && sess.IsConnectedOrInLobby;
            UpdateStartSpotRow();

            if (_titleIdleRow != null) _titleIdleRow.SetActive(!inLobby);
            if (_titleLobbyRow != null) _titleLobbyRow.SetActive(inLobby);

            if (inLobby)
            {
                if (_lobbyCodeText != null)
                    _lobbyCodeText.text = string.IsNullOrEmpty(sess.JoinCode) ? "LOBBY AKTIV" : $"CODE: {sess.JoinCode}";

                if (_lobbyStartMatchBtn != null) _lobbyStartMatchBtn.gameObject.SetActive(sess.IsHost);
                if (_lobbyClientWaitLabel != null) _lobbyClientWaitLabel.SetActive(!sess.IsHost);

                if (_lobbyPlayersText != null && bridge != null && bridge.LobbySlots != null)
                {
                    var sb = new StringBuilder();
                    int n = bridge.LobbySlots.Count;
                    sb.Append($"SPIELER ({n}/{MatchSimulation.MaxCoopPlayers}):  ");
                    for (int i = 0; i < n; i++)
                    {
                        var slot = bridge.LobbySlots[i];
                        var fac = FactionDefinitions.Get((FactionId)Mathf.Clamp(slot.FactionId, 0, 2));
                        if (i > 0) sb.Append("  |  ");
                        string where = StartLocations.Get(slot.StartSpot).ShortName;
                        // Kein ★: das Zeichen fehlt in der Schrift und erscheint als Kästchen.
                        sb.Append(slot.IsHost ? $"{slot.PlayerName} (Host) [{fac.Name}, {where}]" : $"{slot.PlayerName} [{fac.Name}, {where}]");
                    }
                    _lobbyPlayersText.text = n > 0 ? sb.ToString() : "Verbinde mit Host...";
                }
            }

            if (_titlePromptText != null)
            {
                if (sess != null && !string.IsNullOrEmpty(sess.LastError))
                {
                    _titlePromptText.text = sess.LastError;
                    _titlePromptText.color = Palette.UiDanger;
                }
                else if (sess != null && !string.IsNullOrEmpty(sess.StatusMessage))
                {
                    _titlePromptText.text = sess.StatusMessage;
                    _titlePromptText.color = Palette.EnergyAccent;
                }
                else
                {
                    float alpha = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.25f));
                    _titlePromptText.text = "LIVE-AUSBRUCH AUF DEM 1000m-KONTINENT  •  SOLO ODER BIS ZU 4 SPIELER IM ONLINE-KOOP";
                    _titlePromptText.color = Palette.WithAlpha(Palette.UiTextLight, alpha);
                }
            }
        }

        private TMP_InputField CreateInputField(Transform parent, string name, string placeholderText, Vector2 posFromBottomLeft, Vector2 size)
        {
            var go = new GameObject(name);
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = posFromBottomLeft;
            r.sizeDelta = size;

            var bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = _whiteSprite;
            bg.color = Palette.ShadowDeep;
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Palette.UiBorder;
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            var areaGo = new GameObject("TextArea");
            var areaRect = areaGo.AddComponent<RectTransform>();
            areaRect.SetParent(r, false);
            Stretch(areaRect);
            areaRect.offsetMin = new Vector2(8f, 4f);
            areaRect.offsetMax = new Vector2(-8f, -4f);
            areaGo.AddComponent<UnityEngine.UI.RectMask2D>();

            var phGo = new GameObject("Placeholder");
            var phRect = phGo.AddComponent<RectTransform>();
            phRect.SetParent(areaRect, false);
            Stretch(phRect);
            var phTmp = phGo.AddComponent<TextMeshProUGUI>();
            phTmp.text = placeholderText;
            phTmp.fontSize = 14;
            phTmp.color = Palette.UiTextMuted;
            phTmp.alignment = TextAlignmentOptions.MidlineLeft;

            var txtGo = new GameObject("Text");
            var txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.SetParent(areaRect, false);
            Stretch(txtRect);
            var txtTmp = txtGo.AddComponent<TextMeshProUGUI>();
            txtTmp.fontSize = 16;
            txtTmp.fontStyle = FontStyles.Bold;
            txtTmp.color = Palette.EnergyAccent;
            txtTmp.alignment = TextAlignmentOptions.MidlineLeft;

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = areaRect;
            input.textComponent = txtTmp;
            input.placeholder = phTmp;
            input.characterLimit = 18;
            return input;
        }

        private static void PlaceButton(UnityEngine.UI.Button btn, Vector2 posFromBottomLeft, Vector2 size)
        {
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.zero;
            r.pivot = Vector2.zero;
            r.anchoredPosition = posFromBottomLeft;
            r.sizeDelta = size;
        }

        private static void CenterButton(UnityEngine.UI.Button btn, Vector2 posFromTopCenter, Vector2 size)
        {
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0.5f, 1f);
            r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = posFromTopCenter;
            r.sizeDelta = size;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }
    }
}
