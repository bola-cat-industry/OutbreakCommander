using System.Collections;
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
using OutbreakCommander.Units;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.UI
{
    /// <summary>
    /// Outbreak Commander 2120 Game Shell & Tactical SupCom HUD (German):
    /// - Live Outbreak Start Screen with generated App Icon/Logo + 3 Playable Faction Cards & Indie Portraits
    /// - Top Streaming Economy Bar, Civilian Protection Counter, Origin Hive Goal & Breed Evolution Tracker
    /// - Indie Commander Radio Feed with Portrait + Witty 2120 Quotes
    /// - Interactive Tactical Minimap (Ocean, 6 Islands, Bridges, Fleet, Hive, Zombies — click to jump camera!)
    /// - Bottom Tabbed Command Deck (Bauen 1-8 / Land / Luft & See / Experimentals T4)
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
        private GameObject _pauseScreen;
        private GameObject _endScreen;
        private UnityEngine.UI.Image _fadeOverlay;

        // Title Faction Cards
        private readonly UnityEngine.UI.Image[] _factionCardBorders = new UnityEngine.UI.Image[3];
        private TextMeshProUGUI _titlePromptText;

        // Top Bar
        private UnityEngine.UI.Image _energyFill;
        private UnityEngine.UI.Image _alloyFill;
        private UnityEngine.UI.Image _hiveFill;
        private TextMeshProUGUI _energyText;
        private TextMeshProUGUI _alloyText;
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

        // Interactive Tactical Minimap
        private UnityEngine.UI.RawImage _minimapImage;
        private Texture2D _minimapTex;
        private Color32[] _minimapPixels;
        private float _minimapRefreshTimer;

        // Bottom Command Deck & Tabs
        private TextMeshProUGUI _selectionInfoText;
        private TextMeshProUGUI _techButtonLabel;
        private TextMeshProUGUI _contextActionLabel;
        private UnityEngine.UI.Button _contextActionButton;
        private TextMeshProUGUI _overchargeLabel;
        private GameObject _tabBuild;
        private GameObject _tabLand;
        private GameObject _tabAirNaval;
        private GameObject _tabExp;
        private readonly UnityEngine.UI.Image[] _tabBtnImages = new UnityEngine.UI.Image[4];
        private int _activeTab;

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

        // Smooth bar targets
        private float _displayEnergyRatio = 0.5f;
        private float _displayAlloyRatio = 0.5f;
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
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged -= OnStateChanged;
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
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildHudRoot(canvasGo.transform);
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

            // Top Header Banner with Logo (leaves middle/edges open to see live erupting 2120 island!)
            var header = CreatePanel("TitleHeader", rect, Palette.UiTitleCard, Palette.UiBorder);
            header.anchorMin = new Vector2(0.5f, 1f);
            header.anchorMax = new Vector2(0.5f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -28f);
            header.sizeDelta = new Vector2(1060f, 140f);

            if (_logoSprite != null)
            {
                var logoGo = new GameObject("GameLogo");
                var lRect = logoGo.AddComponent<RectTransform>();
                lRect.SetParent(header, false);
                lRect.anchorMin = new Vector2(0f, 0.5f);
                lRect.anchorMax = new Vector2(0f, 0.5f);
                lRect.pivot = new Vector2(0f, 0.5f);
                lRect.anchoredPosition = new Vector2(20f, 0f);
                lRect.sizeDelta = new Vector2(108f, 108f);
                var lImg = logoGo.AddComponent<UnityEngine.UI.Image>();
                lImg.sprite = _logoSprite;
                lImg.preserveAspect = true;
            }

            var title = CreateLabel(header, "GameTitle", new Vector2(148f, -18f), new Vector2(890f, 64f), "OUTBREAK COMMANDER 2120", 52, Palette.PlayerPrimary, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;

            CreateLabel(header, "Subtitle", new Vector2(150f, -84f), new Vector2(880f, 38f),
                "100 JAHRE NACH CORONA  •  INSEL-ARCHIPEL  •  LAND, LUFT & MARINE  •  EXTREME BREED-EVOLUTION",
                16, Palette.UiTextLight, TextAlignmentOptions.Left);

            // Bottom Faction Selector Dock (3 Human Factions with Indie Portraits!)
            var dock = CreatePanel("FactionDock", rect, Palette.UiTitleCard, Palette.UiBorder);
            dock.anchorMin = new Vector2(0.5f, 0f);
            dock.anchorMax = new Vector2(0.5f, 0f);
            dock.pivot = new Vector2(0.5f, 0f);
            dock.anchoredPosition = new Vector2(0f, 24f);
            dock.sizeDelta = new Vector2(1520f, 390f);

            CreateLabel(dock, "ChooseFactionTitle", new Vector2(24f, -14f), new Vector2(800f, 32f),
                "WÄHLE DEINE MENSCHEN-FRAKTION (3 TECHNOLOGIE-ZWEIGE):", 20, Palette.EnergyAccent, TextAlignmentOptions.Left);

            for (int i = 0; i < 3; i++)
            {
                var fac = FactionDefinitions.All[i];
                int capturedIdx = i;
                var card = CreatePanel($"FactionCard_{fac.Id}", dock, Palette.UiPanelAlt, fac.PrimaryColor);
                card.anchorMin = new Vector2(0f, 1f);
                card.anchorMax = new Vector2(0f, 1f);
                card.pivot = new Vector2(0f, 1f);
                card.anchoredPosition = new Vector2(24f + i * 498f, -54f);
                card.sizeDelta = new Vector2(478f, 232f);

                _factionCardBorders[i] = card.GetComponent<UnityEngine.UI.Image>();

                var cardBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                cardBtn.targetGraphic = _factionCardBorders[i];
                cardBtn.onClick.AddListener(() =>
                {
                    FactionDefinitions.SelectedFaction = (FactionId)capturedIdx;
                    SynthAudioManager.Instance?.PlayUiClick();
                    HighlightSelectedFactionCard();
                });

                // Indie Commander Portrait!
                var portGo = new GameObject("Portrait");
                var pRect = portGo.AddComponent<RectTransform>();
                pRect.SetParent(card, false);
                pRect.anchorMin = new Vector2(0f, 1f);
                pRect.anchorMax = new Vector2(0f, 1f);
                pRect.pivot = new Vector2(0f, 1f);
                pRect.anchoredPosition = new Vector2(14f, -14f);
                pRect.sizeDelta = new Vector2(116f, 116f);
                var pImg = portGo.AddComponent<UnityEngine.UI.Image>();
                var pSprite = Resources.Load<Sprite>(fac.PortraitResourcePath);
                pImg.sprite = pSprite != null ? pSprite : _whiteSprite;
                pImg.color = pSprite != null ? new Color(1f, 1f, 1f, 1f) : fac.PrimaryColor;
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;

                var fName = CreateLabel(card, "FacName", new Vector2(142f, -14f), new Vector2(324f, 34f), fac.Name.ToUpper(), 21, fac.PrimaryColor, TextAlignmentOptions.Left);
                fName.fontStyle = FontStyles.Bold;
                CreateLabel(card, "CmdName", new Vector2(142f, -48f), new Vector2(324f, 24f), fac.CommanderName, 16, Palette.UiTextLight, TextAlignmentOptions.Left);
                CreateLabel(card, "CmdTrait", new Vector2(142f, -74f), new Vector2(324f, 44f), fac.CommanderTrait, 13, Palette.UiTextMuted, TextAlignmentOptions.TopLeft);
                CreateLabel(card, "FacBonus", new Vector2(14f, -140f), new Vector2(450f, 44f), fac.BonusSummary, 14, fac.AccentColor, TextAlignmentOptions.TopLeft);
                CreateLabel(card, "FacExp", new Vector2(14f, -190f), new Vector2(450f, 28f), $"Signatur-Experimental: {fac.ExperimentalName}", 14, Palette.UiTextLight, TextAlignmentOptions.Left);
            }

            var deployBtn = CreateButton(dock, "DeployButton", "EINSATZ STARTEN", Palette.PlayerPrimary, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
            });
            var dRect = deployBtn.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0f);
            dRect.anchorMax = new Vector2(0.5f, 0f);
            dRect.pivot = new Vector2(0.5f, 0f);
            dRect.anchoredPosition = new Vector2(0f, 38f);
            dRect.sizeDelta = new Vector2(380f, 56f);

            _titlePromptText = CreateLabel(dock, "PromptText", new Vector2(0f, 8f), new Vector2(960f, 26f),
                "LIVE-AUSBRUCH IM HINTERGRUND  •  ENTER ODER KLICK ZUM LANDEN  •  4-SPIELER-KOOP-ARCHITEKTUR BEREIT",
                14, Palette.UiTextMuted, TextAlignmentOptions.Center);
            _titlePromptText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _titlePromptText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _titlePromptText.rectTransform.pivot = new Vector2(0.5f, 0f);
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

            // Selection drag box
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

            // TOP COMMAND BAR
            var topBar = CreatePanel("TopCommandBar", hudRect, Palette.UiPanel, Palette.UiBorder);
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.anchoredPosition = new Vector2(0f, -8f);
            topBar.sizeDelta = new Vector2(-24f, 84f);

            BuildResourceMeter(topBar, "EnergyMeter", new Vector2(16f, -12f), new Vector2(280f, 60f), Palette.EnergyAccent, out _energyFill, out _energyText);
            BuildResourceMeter(topBar, "AlloyMeter", new Vector2(310f, -12f), new Vector2(280f, 60f), Palette.AlloyAccent, out _alloyFill, out _alloyText);
            _civiliansText = CreateLabel(topBar, "CiviliansLabel", new Vector2(608f, -10f), new Vector2(246f, 64f), "STADT-EINWOHNER\n440 / 440 LEBEND", 18, Palette.CivilianAccent, TextAlignmentOptions.Left);
            BuildResourceMeter(topBar, "HiveMeter", new Vector2(868f, -12f), new Vector2(305f, 60f), Palette.HiveCore, out _hiveFill, out _hiveText);
            _evolutionText = CreateLabel(topBar, "EvolutionLabel", new Vector2(1190f, -10f), new Vector2(470f, 64f), "MUTATION IN 68s\nBio-Radar für Vorwarnung", 16, Palette.UiWarning, TextAlignmentOptions.Left);
            _zoomModeText = CreateLabel(topBar, "ZoomModeLabel", new Vector2(1674f, -12f), new Vector2(118f, 60f), "3D ANSICHT\n54m", 15, Palette.UiTextMuted, TextAlignmentOptions.Center);

            var pauseBtn = CreateButton(topBar, "PauseButton", "PAUSE", Palette.UiPanelAlt, Palette.UiTextLight, () => GameLoop.Instance?.TogglePause());
            var pRect = pauseBtn.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(1f, 0.5f);
            pRect.anchorMax = new Vector2(1f, 0.5f);
            pRect.pivot = new Vector2(1f, 0.5f);
            pRect.anchoredPosition = new Vector2(-14f, 0f);
            pRect.sizeDelta = new Vector2(94f, 46f);

            // INDIE COMMANDER RADIO FEED (Top-Left below Top Bar)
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
            _milestonePanel.sizeDelta = new Vector2(840f, 54f);
            _milestoneText = CreateLabel(_milestonePanel, "MilestoneText", Vector2.zero, Vector2.zero, "", 20, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_milestoneText.rectTransform);
            _milestonePanel.gameObject.SetActive(false);

            // INTERACTIVE TACTICAL MINIMAP (Bottom-Left above Command Deck!)
            BuildTacticalMinimap(hudRect);

            // BOTTOM TACTICAL COMMAND DECK
            var deck = CreatePanel("BottomCommandDeck", hudRect, Palette.UiPanel, Palette.UiBorder);
            deck.anchorMin = new Vector2(0f, 0f);
            deck.anchorMax = new Vector2(1f, 0f);
            deck.pivot = new Vector2(0.5f, 0f);
            deck.anchoredPosition = new Vector2(0f, 10f);
            deck.sizeDelta = new Vector2(-24f, 186f);

            // Left Selection & Context Box
            var infoPanel = CreatePanel("SelectionPanel", deck, Palette.UiPanelAlt, Palette.UiBorder);
            infoPanel.anchorMin = new Vector2(0f, 0f);
            infoPanel.anchorMax = new Vector2(0f, 1f);
            infoPanel.pivot = new Vector2(0f, 0.5f);
            infoPanel.anchoredPosition = new Vector2(12f, 0f);
            infoPanel.sizeDelta = new Vector2(390f, -18f);

            _selectionInfoText = CreateLabel(infoPanel, "SelectionInfo", new Vector2(12f, -10f), new Vector2(366f, 94f),
                "ACU BEREIT • LAND, LUFT & MARINE\nMausrad: Strategic Zoom | R-Ziehen: Formation", 15, Palette.UiTextLight, TextAlignmentOptions.TopLeft);

            var cmdBtn = CreateButton(infoPanel, "JumpAcuBtn", "ACU [Tab]", Palette.PlayerDark, Palette.PlayerPrimary, () => RtsPlayerController.Instance?.SelectCommander());
            PlaceButton(cmdBtn, new Vector2(12f, 12f), new Vector2(106f, 44f));

            var ovBtn = CreateButton(infoPanel, "OverchargeBtn", "OVERCHARGE [O]", Palette.PlayerDark, Palette.EnergyAccent, () => RtsPlayerController.Instance?.BeginOverchargeTargeting());
            PlaceButton(ovBtn, new Vector2(124f, 12f), new Vector2(148f, 44f));
            _overchargeLabel = ovBtn.GetComponentInChildren<TextMeshProUGUI>();

            _contextActionButton = CreateButton(infoPanel, "ContextBtn", "UPGRADE [U]", Palette.AlloyAccent, Palette.ShadowDeep, OnContextActionClicked);
            PlaceButton(_contextActionButton, new Vector2(278f, 12f), new Vector2(100f, 44f));
            _contextActionLabel = _contextActionButton.GetComponentInChildren<TextMeshProUGUI>();

            // Right Tabbed SupCom Command Area
            var cmdArea = CreatePanel("TabbedCommandArea", deck, Palette.UiPanelAlt, Palette.UiBorder);
            cmdArea.anchorMin = new Vector2(0f, 0f);
            cmdArea.anchorMax = new Vector2(1f, 1f);
            cmdArea.pivot = new Vector2(0f, 0.5f);
            cmdArea.anchoredPosition = new Vector2(414f, 0f);
            cmdArea.sizeDelta = new Vector2(-426f, -18f);

            // 4 Domain Tabs + Tech Upgrade Button
            string[] tabLabels = { "1. BAUEN (1-8)", "2. LAND-ARMEE", "3. LUFT & MARINE", "4. EXPERIMENTALS (T4)" };
            for (int t = 0; t < 4; t++)
            {
                int idx = t;
                var tb = CreateButton(cmdArea, $"Tab_{t}", tabLabels[t], Palette.UiPanel, Palette.UiTextLight, () => SwitchDeckTab(idx));
                var r = tb.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(12f + t * 228f, -10f);
                r.sizeDelta = new Vector2(220f, 36f);
                _tabBtnImages[t] = tb.GetComponent<UnityEngine.UI.Image>();
            }

            var techBtn = CreateButton(cmdArea, "TechUpgradeBtn", "TECH 2 FREISCHALTEN (500E / 260A)", Palette.PlayerPrimary, Palette.ShadowDeep, () => MatchSimulation.Instance?.UpgradeGlobalTechTier());
            var tRect = techBtn.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(1f, 1f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.pivot = new Vector2(1f, 1f);
            tRect.anchoredPosition = new Vector2(-12f, -10f);
            tRect.sizeDelta = new Vector2(360f, 36f);
            _techButtonLabel = techBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Tab 0: Build Structures (1-8)
            _tabBuild = CreateTabContainer("TabBuild", cmdArea);
            AddBuildBtn(_tabBuild, "1 REAKTOR\n+40 E/s", new Vector2(12f, -54f), 174f, Palette.EnergyAccent, UnitArchetype.PowerGenerator);
            AddBuildBtn(_tabBuild, "2 LEGIERUNG\nNur Knoten", new Vector2(194f, -54f), 174f, Palette.AlloyAccent, UnitArchetype.AlloyExtractor);
            AddBuildBtn(_tabBuild, "3 LAND-FABRIK\nBoden-Truppen", new Vector2(376f, -54f), 174f, Palette.PlayerPrimary, UnitArchetype.LandFactory);
            AddBuildBtn(_tabBuild, "4 LUFT-FABRIK\nDrohnen & Bomber", new Vector2(558f, -54f), 174f, Palette.SelectionRing, UnitArchetype.AirFactory);
            AddBuildBtn(_tabBuild, "5 MARINE-WERFT\nNur Küstenwasser!", new Vector2(740f, -54f), 174f, Palette.BuildingGlass, UnitArchetype.NavalShipyard);
            AddBuildBtn(_tabBuild, "6 ABWEHR-TURM\nT1–T3 Upgrade", new Vector2(922f, -54f), 174f, Palette.PlayerSecondary, UnitArchetype.DefenseTurret);
            AddBuildBtn(_tabBuild, "7 KUPPELSCHILD\nT2 Schutzdom", new Vector2(1104f, -54f), 174f, Palette.SelectionRing, UnitArchetype.ShieldGenerator);
            AddBuildBtn(_tabBuild, "8 BIO-RADAR\nEvo-Frühwarnung", new Vector2(1286f, -54f), 174f, Palette.CivilianAccent, UnitArchetype.BioScanner);

            // Tab 1: Land Army
            _tabLand = CreateTabContainer("TabLand", cmdArea);
            AddUnitBtn(_tabLand, "T1 PIONIER\nBaut / Sprengt | 70E/32A", new Vector2(12f, -54f), 232f, Palette.UiPanel, Palette.AlloyAccent, UnitArchetype.Pioneer);
            AddUnitBtn(_tabLand, "T1 PULS-BOTS\nSchnell | 60E/28A", new Vector2(252f, -54f), 232f, Palette.UiPanel, Palette.PlayerSecondary, UnitArchetype.RifleSquad);
            AddUnitBtn(_tabLand, "T1 KAMPFPANZER\nAllrounder | 110E/55A", new Vector2(492f, -54f), 232f, Palette.UiPanel, Palette.PlayerPrimary, UnitArchetype.LightTank);
            AddUnitBtn(_tabLand, "T2 HORDEN-BRECHER\nAoE-Feuer | 220E/100A", new Vector2(732f, -54f), 232f, Palette.UiPanel, Palette.AlloyAccent, UnitArchetype.FlameTank);
            AddUnitBtn(_tabLand, "T3 STURM-MECH\nSchild-Mech | 450E/200A", new Vector2(972f, -54f), 232f, Palette.UiPanel, Palette.EnergyAccent, UnitArchetype.SiegeMech);
            AddUnitBtn(_tabLand, "T3 ARTILLERIE\nLangstrecke | 500E/230A", new Vector2(1212f, -54f), 232f, Palette.UiPanel, Palette.EnergyAccent, UnitArchetype.MobileArtillery);

            // Tab 2: Air & Naval Fleet
            _tabAirNaval = CreateTabContainer("TabAirNaval", cmdArea);
            AddUnitBtn(_tabAirNaval, "T1 ABFANG-DROHNE\nLuft-Scout/Flak | 95E/42A", new Vector2(12f, -54f), 232f, Palette.UiPanel, Palette.SelectionRing, UnitArchetype.ScoutDrone);
            AddUnitBtn(_tabAirNaval, "T2 KAMPF-GUNSHIP\nLuft-Boden | 290E/120A", new Vector2(252f, -54f), 232f, Palette.UiPanel, Palette.SelectionRing, UnitArchetype.Gunship);
            AddUnitBtn(_tabAirNaval, "T3 PLASMA-BOMBER\nInsel-Bomber | 540E/240A", new Vector2(492f, -54f), 232f, Palette.UiPanel, Palette.EnergyAccent, UnitArchetype.PlasmaBomber);
            AddUnitBtn(_tabAirNaval, "T1 KANONENBOOT\nKüsten-See | 120E/65A", new Vector2(742f, -54f), 228f, Palette.PlayerDark, Palette.BuildingGlass, UnitArchetype.PatrolBoat);
            AddUnitBtn(_tabAirNaval, "T2 RAKETEN-FREGATTE\nKüsten-Arty | 320E/155A", new Vector2(978f, -54f), 228f, Palette.PlayerDark, Palette.BuildingGlass, UnitArchetype.MissileFrigate);
            AddUnitBtn(_tabAirNaval, "T3 SCHLACHTKREUZER\nMega-Reichw. | 680E/340A", new Vector2(1214f, -54f), 230f, Palette.PlayerDark, Palette.EnergyAccent, UnitArchetype.BattleCruiser);

            // Tab 3: Experimentals (T4)
            _tabExp = CreateTabContainer("TabExp", cmdArea);
            AddUnitBtn(_tabExp, "EXP PURIFIER COLOSSUS (T4)\nDirectorate Festungs-Mech | 1350E/640A", new Vector2(12f, -54f), 352f, Palette.PlayerDark, Palette.FactionDirectoratePrimary, UnitArchetype.ExpTitanAegis);
            AddUnitBtn(_tabExp, "EXP ARACHNO-KRAKEN (T4)\nHelix Amphibien-Spinne | 1450E/620A", new Vector2(374f, -54f), 352f, Palette.PlayerDark, Palette.FactionHelixAccent, UnitArchetype.ExpArachnoKraken);
            AddUnitBtn(_tabExp, "EXP CELESTIAL HALO (T4)\nSolaris Luftfestung | 1600E/600A", new Vector2(736f, -54f), 352f, Palette.PlayerDark, Palette.FactionSolarisAccent, UnitArchetype.ExpValkyrie);
            AddUnitBtn(_tabExp, "EXP HELLFIRE SOVEREIGN (T4)\nSuper-Belagerung | 1750E/720A", new Vector2(1098f, -54f), 352f, Palette.PlayerDark, Palette.AlloyAccent, UnitArchetype.ExpHellfire);

            SwitchDeckTab(0);
        }

        private void BuildTacticalMinimap(RectTransform hudRect)
        {
            var mapPanel = CreatePanel("TacticalMinimap", hudRect, Palette.ShadowDeep, Palette.PlayerPrimary);
            mapPanel.anchorMin = new Vector2(1f, 0f);
            mapPanel.anchorMax = new Vector2(1f, 0f);
            mapPanel.pivot = new Vector2(1f, 0f);
            mapPanel.anchoredPosition = new Vector2(-14f, 206f);
            mapPanel.sizeDelta = new Vector2(216f, 232f);

            CreateLabel(mapPanel, "MapTitle", new Vector2(8f, -4f), new Vector2(200f, 20f), "TAKTIK-RADAR (KLICK)", 12, Palette.UiTextMuted, TextAlignmentOptions.Center);

            var rawGo = new GameObject("MinimapImage");
            var rRect = rawGo.AddComponent<RectTransform>();
            rRect.SetParent(mapPanel, false);
            rRect.anchorMin = new Vector2(0.5f, 0f);
            rRect.anchorMax = new Vector2(0.5f, 0f);
            rRect.pivot = new Vector2(0.5f, 0f);
            rRect.anchoredPosition = new Vector2(0f, 8f);
            rRect.sizeDelta = new Vector2(198f, 198f);

            _minimapImage = rawGo.AddComponent<UnityEngine.UI.RawImage>();
            _minimapTex = new Texture2D(110, 110, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            _minimapPixels = new Color32[110 * 110];
            _minimapImage.texture = _minimapTex;

            // Click on minimap to jump camera!
            var trigger = rawGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(ev =>
            {
                var pe = ev as PointerEventData;
                if (pe != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(rRect, pe.position, pe.pressEventCamera, out var local))
                {
                    float nx = Mathf.Clamp01((local.x / rRect.rect.width) + 0.5f);
                    float nz = Mathf.Clamp01((local.y / rRect.rect.height) + 0.5f);
                    Vector3 world = new Vector3(Mathf.Lerp(-110f, 110f, nx), 0f, Mathf.Lerp(-110f, 110f, nz));
                    StrategicCameraController.Instance?.FocusOn(world);
                }
            });
            trigger.triggers.Add(entry);
        }

        private void SwitchDeckTab(int index)
        {
            _activeTab = index;
            _tabBuild.SetActive(index == 0);
            _tabLand.SetActive(index == 1);
            _tabAirNaval.SetActive(index == 2);
            _tabExp.SetActive(index == 3);

            for (int i = 0; i < 4; i++)
            {
                if (_tabBtnImages[i] != null)
                    _tabBtnImages[i].color = (i == index) ? Palette.PlayerDark : Palette.UiPanel;
            }
        }

        private GameObject CreateTabContainer(string name, RectTransform parent)
        {
            var go = new GameObject(name);
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            Stretch(r);
            return go;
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
            _pauseScreen.SetActive(state == GameState.Paused);
            _endScreen.SetActive(state == GameState.Won || state == GameState.Lost);

            if (state == GameState.Won || state == GameState.Lost)
            {
                bool won = state == GameState.Won;
                _endTitleText.text = won ? "ARCHIPEL GERETTET — SIEG!" : "STADT GEFALLEN — NIEDERLAGE";
                _endTitleText.color = won ? Palette.CivilianAccent : Palette.UiDanger;

                var sim = MatchSimulation.Instance;
                var loop = GameLoop.Instance;
                int civAlive = sim != null ? sim.TotalCiviliansAlive : 0;
                int civMax = sim != null ? sim.TotalCiviliansMax : 0;
                int evos = sim != null && sim.EvolutionManager != null ? sim.EvolutionManager.ActiveEvolutions.Count : 0;
                int mins = loop != null ? Mathf.FloorToInt(loop.MatchElapsedSeconds / 60f) : 0;
                int secs = loop != null ? Mathf.FloorToInt(loop.MatchElapsedSeconds % 60f) : 0;

                _endSummaryText.text =
                    $"{loop?.EndReason}\n\n" +
                    $"Fraktion: {FactionDefinitions.Current.Name}   •   Zivilisten: {civAlive} / {civMax}\n" +
                    $"Zombies eliminiert: {loop?.ZombiesKilled ?? 0}   •   Evolutionen: {evos}   •   Zeit: {mins:00}:{secs:00}";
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

        private void OnContextActionClicked()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null) return;
            if (ctrl.SelectedBridge != null) ctrl.ToggleSelectedBridge();
            else if (ctrl.SelectedDistrict != null) ctrl.EvacuateSelectedDistrict();
            else ctrl.UpgradeSelectedStructures();
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            if (loop.State == GameState.Title && _titlePromptText != null)
            {
                float alpha = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.25f));
                _titlePromptText.color = Palette.WithAlpha(Palette.UiTextLight, alpha);
                return;
            }

            if (loop.State != GameState.Playing) return;

            if (_radioTimer > 0f)
            {
                _radioTimer -= Time.unscaledDeltaTime;
                if (_radioTimer <= 0f) _radioPanel.SetActive(false);
            }

            UpdateTopBar();
            UpdateBottomDeck();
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

            Color32 cOcean = Palette.OceanDeep;
            Color32 cLand = Palette.GroundUrban;
            Color32 cBridge = Palette.BridgeDeck;
            Color32 cBlown = Palette.UiDanger;

            for (int z = 0; z < 110; z++)
            {
                for (int x = 0; x < 110; x++)
                {
                    var t = grid.GetCell(x, z);
                    _minimapPixels[z * 110 + x] = t switch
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
                            _minimapPixels[(c.y + dz) * 110 + (c.x + dx)] = col;
            }

            Color32 cAlloy = Palette.AlloyAccent;
            for (int i = 0; i < sim.AlloyDeposits.Count; i++)
                if (!sim.AlloyDeposits[i].IsClaimed) Dot(sim.AlloyDeposits[i].transform.position, cAlloy, 1);

            for (int i = 0; i < sim.Districts.Count; i++)
                Dot(sim.Districts[i].transform.position, sim.Districts[i].IsFallen ? (Color32)Palette.UiDanger : (Color32)Palette.CivilianAccent, 2);

            Color32 cPlayer = sim.LocalFaction.PrimaryColor;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i] != null && sim.Units[i].IsAlive)
                    Dot(sim.Units[i].transform.position, sim.Units[i].Archetype == UnitArchetype.Commander ? (Color32)Palette.EnergyAccent : cPlayer, sim.Units[i].Stats.TechTier >= 4 ? 2 : 1);

            Color32 cZombie = Palette.ZombieRunner;
            var zs = sim.HordeManager?.ActiveZombies;
            if (zs != null)
                for (int i = 0; i < zs.Count; i++) Dot(zs[i].Position, cZombie, 0);

            Color32 cHive = Palette.HiveCore;
            for (int i = 0; i < sim.Hives.Count; i++)
                if (sim.Hives[i] != null && sim.Hives[i].IsAlive)
                    Dot(sim.Hives[i].transform.position, cHive, sim.Hives[i].IsPrimary ? 3 : 2);

            _minimapTex.SetPixels32(_minimapPixels);
            _minimapTex.Apply(false);
        }

        private void UpdateTopBar()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var eco = sim.LocalEconomy;

            float dt = Time.deltaTime;
            _displayEnergyRatio = Mathf.Lerp(_displayEnergyRatio, eco.EnergyStored / Mathf.Max(1f, eco.EnergyCapacity), dt * 6f);
            _displayAlloyRatio = Mathf.Lerp(_displayAlloyRatio, eco.AlloyStored / Mathf.Max(1f, eco.AlloyCapacity), dt * 6f);

            _energyFill.fillAmount = Mathf.Clamp01(_displayEnergyRatio);
            _alloyFill.fillAmount = Mathf.Clamp01(_displayAlloyRatio);

            string eNet = eco.EnergyNet >= 0f ? $"+{eco.EnergyNet:0}" : $"{eco.EnergyNet:0}";
            string aNet = eco.AlloyNet >= 0f ? $"+{eco.AlloyNet:0}" : $"{eco.AlloyNet:0}";
            _energyText.text = $"ENERGIE {eco.EnergyStored:0}/{eco.EnergyCapacity:0} ({eNet}/s) {(eco.Efficiency * 100f):0}%";
            _alloyText.text = $"LEGIERUNG {eco.AlloyStored:0}/{eco.AlloyCapacity:0} ({aNet}/s)";

            _civiliansText.text = $"STADT-EINWOHNER\n{sim.TotalCiviliansAlive} / {sim.TotalCiviliansMax} LEBEND";

            var hive = OriginHive.Primary;
            if (hive != null)
            {
                _displayHiveRatio = Mathf.Lerp(_displayHiveRatio, hive.CurrentHp / Mathf.Max(1f, hive.MaxHp), dt * 6f);
                _hiveFill.fillAmount = Mathf.Clamp01(_displayHiveRatio);
                _hiveText.text = $"ZIEL: URSPRUNGS-NEST {hive.CurrentHp:0}/{hive.MaxHp:0}";
            }

            var evo = sim.EvolutionManager;
            if (evo != null)
            {
                bool hasScanner = sim.HasActiveBioScanner();
                string nextLine = evo.UpcomingEvolution.HasValue
                    ? (hasScanner ? $"NÄCHSTE: {evo.UpcomingEvolution.Value.Title} ({evo.TimeUntilNextEvolution:0}s)" : $"MUTATION IN {evo.TimeUntilNextEvolution:0}s (Bio-Radar bauen)")
                    : "ALLE APEX-MUTATIONEN AKTIV";

                var sb = new StringBuilder();
                sb.AppendLine(nextLine);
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

        private void UpdateBottomDeck()
        {
            var sim = MatchSimulation.Instance;
            var ctrl = RtsPlayerController.Instance;
            if (sim == null || ctrl == null) return;

            _techButtonLabel.text = sim.UnlockedTechTier switch
            {
                1 => "TECH 2 FREISCHALTEN (500E / 260A)",
                2 => "TECH 3 & T4 EXP (1100E / 540A)",
                _ => "TECH 3 + EXPERIMENTALS AKTIV"
            };

            _overchargeLabel.text = sim.OverchargeCooldown > 0.1f ? $"OVERCHARGE ({sim.OverchargeCooldown:0}s)" : "OVERCHARGE [O]";

            if (ctrl.SelectedBridge != null)
            {
                var b = ctrl.SelectedBridge;
                _selectionInfoText.text = $"{b.DisplayName.ToUpper()}\nStatus: {(b.IsIntact ? "INTAKT — Zombies können queren" : "GESPRENGT — Boden-Horde gestoppt")}";
                _contextActionLabel.text = b.IsIntact ? "SPRENGEN [B]" : "BAUEN [B]";
            }
            else if (ctrl.SelectedDistrict != null)
            {
                var d = ctrl.SelectedDistrict;
                _selectionInfoText.text = $"{d.DistrictName.ToUpper()}\nEinwohner: {d.CiviliansAlive}/{d.MaxCivilians} | Bonus: +{d.EnergySupportPerSec:0} E/s";
                _contextActionLabel.text = d.IsEvacuated ? "EVAKUIERT" : "EVAKUIEREN";
            }
            else if (ctrl.SelectedUnits.Count == 1)
            {
                var u = ctrl.SelectedUnits[0];
                string vet = u.VeteranRank > 0 ? $" ★{u.VeteranRank}" : "";
                _selectionInfoText.text = $"{u.Stats.DisplayName} (T{u.UpgradeTier}){vet}\nHP: {u.CurrentHp:0}/{u.MaxHp:0} | Schild: {u.CurrentShield:0}/{u.MaxShield:0}";
                _contextActionLabel.text = u.CanUpgradeTier() ? $"UP T{u.UpgradeTier + 1} [U]" : "UPGRADE [U]";
            }
            else if (ctrl.SelectedUnits.Count > 1)
            {
                _selectionInfoText.text = $"AUSWAHL: {ctrl.SelectedUnits.Count} EINHEITEN\nRechtsklick-Ziehen für SupCom-Linienformation";
                _contextActionLabel.text = "UPGRADE [U]";
            }
            else
            {
                _selectionInfoText.text = $"{sim.LocalFaction.Name} (Tech {sim.UnlockedTechTier}) | Zombies: {sim.HordeManager?.ActiveCount ?? 0}\nAusbruch: {sim.OutbreakIslandName} • Brücken per Klick sprengen";
                _contextActionLabel.text = "UPGRADE [U]";
            }
        }

        private void UpdateSelectionBoxVisual()
        {
            var ctrl = RtsPlayerController.Instance;
            if (ctrl == null || !ctrl.IsBoxSelecting)
            {
                _selectionBoxRect.gameObject.SetActive(false);
                return;
            }
            _selectionBoxRect.gameObject.SetActive(true);
            float scale = _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            Vector2 min = Vector2.Min(ctrl.BoxStartScreen, ctrl.BoxCurrentScreen) / scale;
            Vector2 max = Vector2.Max(ctrl.BoxStartScreen, ctrl.BoxCurrentScreen) / scale;
            _selectionBoxRect.anchoredPosition = min;
            _selectionBoxRect.sizeDelta = max - min;
        }

        // --- UI Builder Helpers ---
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
            fillImg.fillAmount = 0.5f;
            fillImg.color = accent;
            fillImg.raycastTarget = false;

            label = CreateLabel(box, "Text", new Vector2(8f, -4f), new Vector2(size.x - 16f, 30f), name, 14, accent, TextAlignmentOptions.Left);
        }

        private void AddBuildBtn(GameObject tabParent, string label, Vector2 pos, float width, Color textCol, UnitArchetype type)
        {
            var btn = CreateButton(tabParent.transform, $"Build_{type}", label, Palette.UiPanel, textCol, () => RtsPlayerController.Instance?.BeginBuildPlacement(type));
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(width, 96f);
        }

        private void AddUnitBtn(GameObject tabParent, string label, Vector2 pos, float width, Color bg, Color textCol, UnitArchetype type)
        {
            var btn = CreateButton(tabParent.transform, $"Unit_{type}", label, bg, textCol, () => RtsPlayerController.Instance?.QueueUnitFromDeck(type));
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(width, 96f);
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
            tmp.fontSize = 14;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btn;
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
