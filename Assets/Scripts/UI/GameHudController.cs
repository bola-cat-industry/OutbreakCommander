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
    /// Complete palette-styled uGUI + TextMeshPro Game Shell and Supreme Commander RTS HUD:
    /// Title Screen over live orbiting 3D battlefield, Streaming Economy Top Bar, Random Evolution Tracker,
    /// Bottom Tactical Command Deck (Buildings, T1-T3 Units, 3 Experimentals, Bridges, Civilians),
    /// Animated Milestone Banner, Pause/Settings (Music/SFX Sliders), and Victory/Defeat End Screen.
    /// </summary>
    public class GameHudController : MonoBehaviour
    {
        public static GameHudController Instance { get; private set; }

        private Canvas _canvas;
        private Sprite _whiteSprite;

        // Screens
        private GameObject _titleScreen;
        private GameObject _hudRoot;
        private GameObject _pauseScreen;
        private GameObject _endScreen;
        private UnityEngine.UI.Image _fadeOverlay;

        // Title pulse
        private TextMeshProUGUI _titlePromptText;

        // Top Bar (Streaming Economy + Goal + Evolutions)
        private UnityEngine.UI.Image _energyFill;
        private UnityEngine.UI.Image _alloyFill;
        private UnityEngine.UI.Image _hiveFill;
        private TextMeshProUGUI _energyText;
        private TextMeshProUGUI _alloyText;
        private TextMeshProUGUI _civiliansText;
        private TextMeshProUGUI _hiveText;
        private TextMeshProUGUI _evolutionText;
        private TextMeshProUGUI _zoomModeText;

        // Bottom Tactical Deck
        private TextMeshProUGUI _selectionInfoText;
        private TextMeshProUGUI _techButtonLabel;
        private TextMeshProUGUI _contextActionLabel;
        private UnityEngine.UI.Button _contextActionButton;
        private TextMeshProUGUI _overchargeLabel;

        // Selection Box
        private RectTransform _selectionBoxRect;
        private UnityEngine.UI.Image _selectionBoxImage;

        // Milestone Banner & Flash
        private RectTransform _milestonePanel;
        private TextMeshProUGUI _milestoneText;
        private UnityEngine.UI.Image _milestoneBorder;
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
            }
        }

        private void OnDestroy()
        {
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged -= OnStateChanged;
            if (MatchSimulation.Instance != null)
                MatchSimulation.Instance.MilestoneAnnouncement -= ShowMilestoneBanner;
        }

        private void CreateWhiteSprite()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var px = new[] { new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 1f) };
            tex.SetPixels(px);
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private void EnsureEventSystem()
        {
            var existing = FindObjectsByType<EventSystem>();
            EventSystem es;
            if (existing.Length == 0)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
            else
            {
                es = existing[0];
            }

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
            _selectionBoxImage = selGo.AddComponent<UnityEngine.UI.Image>();
            _selectionBoxImage.sprite = _whiteSprite;
            _selectionBoxImage.color = Palette.WithAlpha(Palette.SelectionRing, 0.22f);
            _selectionBoxImage.raycastTarget = false;
            selGo.SetActive(false);

            // TOP COMMAND BAR (Streaming Economy + Goal + Evolution)
            var topBar = CreatePanel("TopCommandBar", hudRect, Palette.UiPanel, Palette.UiBorder);
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.anchoredPosition = new Vector2(0f, -8f);
            topBar.sizeDelta = new Vector2(-24f, 84f);

            // Energy Bar
            BuildResourceMeter(topBar, "EnergyMeter", new Vector2(18f, -12f), new Vector2(280f, 60f), Palette.EnergyAccent, out _energyFill, out _energyText);
            // Alloy Bar
            BuildResourceMeter(topBar, "AlloyMeter", new Vector2(314f, -12f), new Vector2(280f, 60f), Palette.AlloyAccent, out _alloyFill, out _alloyText);
            // Civilians Protected
            _civiliansText = CreateLabel(topBar, "CiviliansLabel", new Vector2(616f, -10f), new Vector2(250f, 64f), "CIVILIANS\n420 / 420", 19, Palette.CivilianAccent, TextAlignmentOptions.Left);
            // Origin Hive Goal Bar
            BuildResourceMeter(topBar, "HiveMeter", new Vector2(884f, -12f), new Vector2(310f, 60f), Palette.HiveCore, out _hiveFill, out _hiveText);
            // Evolution Tracker
            _evolutionText = CreateLabel(topBar, "EvolutionLabel", new Vector2(1214f, -10f), new Vector2(460f, 64f), "NEXT EVOLUTION: 75s\nBuild Bio-Scanner for Intel", 17, Palette.UiWarning, TextAlignmentOptions.Left);
            // Zoom Mode + Pause Button
            _zoomModeText = CreateLabel(topBar, "ZoomModeLabel", new Vector2(1686f, -12f), new Vector2(115f, 60f), "3D VIEW\n46m", 15, Palette.UiTextMuted, TextAlignmentOptions.Center);

            var pauseBtn = CreateButton(topBar, "PauseButton", "PAUSE", Palette.UiPanelAlt, Palette.UiTextLight, () => GameLoop.Instance?.TogglePause());
            var pRect = pauseBtn.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(1f, 0.5f);
            pRect.anchorMax = new Vector2(1f, 0.5f);
            pRect.pivot = new Vector2(1f, 0.5f);
            pRect.anchoredPosition = new Vector2(-14f, 0f);
            pRect.sizeDelta = new Vector2(96f, 46f);

            // MILESTONE BANNER (Center-top)
            _milestonePanel = CreatePanel("MilestoneBanner", hudRect, Palette.UiPanelAlt, Palette.EnergyAccent);
            _milestonePanel.anchorMin = new Vector2(0.5f, 1f);
            _milestonePanel.anchorMax = new Vector2(0.5f, 1f);
            _milestonePanel.pivot = new Vector2(0.5f, 1f);
            _milestonePanel.anchoredPosition = new Vector2(0f, -106f);
            _milestonePanel.sizeDelta = new Vector2(820f, 58f);
            _milestoneBorder = _milestonePanel.GetComponent<UnityEngine.UI.Image>();
            _milestoneText = CreateLabel(_milestonePanel, "MilestoneText", Vector2.zero, Vector2.zero, "", 22, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_milestoneText.rectTransform);
            _milestonePanel.gameObject.SetActive(false);

            // BOTTOM TACTICAL COMMAND DECK
            var deck = CreatePanel("BottomCommandDeck", hudRect, Palette.UiPanel, Palette.UiBorder);
            deck.anchorMin = new Vector2(0f, 0f);
            deck.anchorMax = new Vector2(1f, 0f);
            deck.pivot = new Vector2(0.5f, 0f);
            deck.anchoredPosition = new Vector2(0f, 10f);
            deck.sizeDelta = new Vector2(-24f, 178f);

            // Left: Selection & Context Actions
            var infoPanel = CreatePanel("SelectionPanel", deck, Palette.UiPanelAlt, Palette.UiBorder);
            infoPanel.anchorMin = new Vector2(0f, 0f);
            infoPanel.anchorMax = new Vector2(0f, 1f);
            infoPanel.pivot = new Vector2(0f, 0.5f);
            infoPanel.anchoredPosition = new Vector2(12f, 0f);
            infoPanel.sizeDelta = new Vector2(360f, -20f);

            _selectionInfoText = CreateLabel(infoPanel, "SelectionInfo", new Vector2(12f, -10f), new Vector2(336f, 88f),
                "ACU COMMANDER READY\nScroll: Strategic Zoom | R-Drag: Line Form", 15, Palette.UiTextLight, TextAlignmentOptions.TopLeft);

            var cmdBtn = CreateButton(infoPanel, "JumpAcuBtn", "ACU [Tab]", Palette.PlayerDark, Palette.PlayerPrimary, () => RtsPlayerController.Instance?.SelectCommander());
            PlaceButton(cmdBtn, new Vector2(12f, 12f), new Vector2(104f, 44f));

            var ovBtn = CreateButton(infoPanel, "OverchargeBtn", "OVERCHARGE [O]", Palette.PlayerDark, Palette.EnergyAccent, () => RtsPlayerController.Instance?.BeginOverchargeTargeting());
            PlaceButton(ovBtn, new Vector2(122f, 12f), new Vector2(138f, 44f));
            _overchargeLabel = ovBtn.GetComponentInChildren<TextMeshProUGUI>();

            _contextActionButton = CreateButton(infoPanel, "ContextBtn", "UPGRADE [U]", Palette.AlloyAccent, Palette.ShadowDeep, OnContextActionClicked);
            PlaceButton(_contextActionButton, new Vector2(266f, 12f), new Vector2(84f, 44f));
            _contextActionLabel = _contextActionButton.GetComponentInChildren<TextMeshProUGUI>();

            // Middle: Structures & Tech Tier
            var buildPanel = CreatePanel("BuildDeck", deck, Palette.UiPanelAlt, Palette.UiBorder);
            buildPanel.anchorMin = new Vector2(0f, 0f);
            buildPanel.anchorMax = new Vector2(0f, 1f);
            buildPanel.pivot = new Vector2(0f, 0.5f);
            buildPanel.anchoredPosition = new Vector2(384f, 0f);
            buildPanel.sizeDelta = new Vector2(560f, -20f);

            CreateLabel(buildPanel, "BuildHeader", new Vector2(12f, -6f), new Vector2(300f, 24f), "BUILD STRUCTURES (1-6) & TECH", 13, Palette.UiTextMuted, TextAlignmentOptions.Left);

            AddBuildBtn(buildPanel, "1 POWER\n+36 E/s", new Vector2(12f, -34f), Palette.EnergyAccent, UnitArchetype.PowerGenerator);
            AddBuildBtn(buildPanel, "2 ALLOY\nNode Only", new Vector2(146f, -34f), Palette.AlloyAccent, UnitArchetype.AlloyExtractor);
            AddBuildBtn(buildPanel, "3 FACTORY\nBuild Army", new Vector2(280f, -34f), Palette.PlayerPrimary, UnitArchetype.LandFactory);
            AddBuildBtn(buildPanel, "4 TURRET\nDefense", new Vector2(414f, -34f), Palette.PlayerSecondary, UnitArchetype.DefenseTurret);

            AddBuildBtn(buildPanel, "5 SHIELD\nT2 Dome", new Vector2(12f, -94f), Palette.SelectionRing, UnitArchetype.ShieldGenerator);
            AddBuildBtn(buildPanel, "6 BIO-SCAN\nEvo Intel", new Vector2(146f, -94f), Palette.CivilianAccent, UnitArchetype.BioScanner);

            var techBtn = CreateButton(buildPanel, "TechUpgradeBtn", "UPGRADE TO TECH 2\n(500E / 260A)", Palette.PlayerPrimary, Palette.ShadowDeep, () => MatchSimulation.Instance?.UpgradeGlobalTechTier());
            var tRect = techBtn.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(0f, 1f);
            tRect.pivot = new Vector2(0f, 1f);
            tRect.anchoredPosition = new Vector2(280f, -94f);
            tRect.sizeDelta = new Vector2(262f, 52f);
            _techButtonLabel = techBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Right: Military Production (T1-T3 + 3 Experimentals)
            var armyPanel = CreatePanel("ArmyDeck", deck, Palette.UiPanelAlt, Palette.UiBorder);
            armyPanel.anchorMin = new Vector2(0f, 0f);
            armyPanel.anchorMax = new Vector2(1f, 1f);
            armyPanel.pivot = new Vector2(0f, 0.5f);
            armyPanel.anchoredPosition = new Vector2(956f, 0f);
            armyPanel.sizeDelta = new Vector2(-968f, -20f);

            CreateLabel(armyPanel, "ArmyHeader", new Vector2(12f, -6f), new Vector2(540f, 24f), "WAR FACTORY PRODUCTION: T1-T3 & 3 EXPERIMENTALS", 13, Palette.UiTextMuted, TextAlignmentOptions.Left);

            // Row 1: T1-T3
            AddUnitBtn(armyPanel, "T1 PIONEER\n75E / 35A", new Vector2(12f, -34f), 126f, Palette.UiPanel, Palette.AlloyAccent, UnitArchetype.Pioneer);
            AddUnitBtn(armyPanel, "T1 SQUAD\n65E / 30A", new Vector2(144f, -34f), 126f, Palette.UiPanel, Palette.PlayerSecondary, UnitArchetype.RifleSquad);
            AddUnitBtn(armyPanel, "T1 TANK\n115E / 58A", new Vector2(276f, -34f), 126f, Palette.UiPanel, Palette.PlayerPrimary, UnitArchetype.LightTank);
            AddUnitBtn(armyPanel, "T2 FLAME\n230E / 105A", new Vector2(408f, -34f), 126f, Palette.UiPanel, Palette.AlloyAccent, UnitArchetype.FlameTank);
            AddUnitBtn(armyPanel, "T2 GUNSHIP\n310E / 125A", new Vector2(540f, -34f), 126f, Palette.UiPanel, Palette.SelectionRing, UnitArchetype.Gunship);
            AddUnitBtn(armyPanel, "T3 MECH\n460E / 210A", new Vector2(672f, -34f), 126f, Palette.UiPanel, Palette.EnergyAccent, UnitArchetype.SiegeMech);
            AddUnitBtn(armyPanel, "T3 ARTY\n520E / 240A", new Vector2(804f, -34f), 126f, Palette.UiPanel, Palette.EnergyAccent, UnitArchetype.MobileArtillery);

            // Row 2: 3 Experimental Units!
            AddUnitBtn(armyPanel, "EXP TITAN AEGIS (T4)\nShielded Fortress Mech  |  1400E / 680A", new Vector2(12f, -94f), 300f, Palette.PlayerDark, Palette.SelectionRing, UnitArchetype.ExpTitanAegis);
            AddUnitBtn(armyPanel, "EXP VALKYRIE (T4)\nFlying Skyfortress  |  1650E / 620A", new Vector2(320f, -94f), 300f, Palette.PlayerDark, Palette.PlayerPrimary, UnitArchetype.ExpValkyrie);
            AddUnitBtn(armyPanel, "EXP HELLFIRE (T4)\nSuper Siege Platform  |  1800E / 760A", new Vector2(628f, -94f), 302f, Palette.PlayerDark, Palette.AlloyAccent, UnitArchetype.ExpHellfire);
        }

        private void BuildTitleScreen(Transform root)
        {
            _titleScreen = new GameObject("TitleScreen");
            var rect = _titleScreen.AddComponent<RectTransform>();
            rect.SetParent(root, false);
            Stretch(rect);

            // Crisp dark tactical scrim so Title reads cleanly over the live orbiting 3D city
            var scrim = CreatePanel("TitleScrim", rect, Palette.UiTitleCard, Palette.UiBorder);
            scrim.anchorMin = new Vector2(0.5f, 0.5f);
            scrim.anchorMax = new Vector2(0.5f, 0.5f);
            scrim.pivot = new Vector2(0.5f, 0.5f);
            scrim.anchoredPosition = new Vector2(0f, 35f);
            scrim.sizeDelta = new Vector2(960f, 320f);

            var title = CreateLabel(scrim, "GameTitle", new Vector2(0f, -34f), new Vector2(920f, 76f), "OUTBREAK COMMANDER", 54, Palette.PlayerPrimary, TextAlignmentOptions.Center);
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;

            var subtitle = CreateLabel(scrim, "Subtitle", new Vector2(0f, -118f), new Vector2(880f, 44f),
                "DEFEND THE CITY  •  HOLD THE BRIDGES  •  SCALE T1–T3 & EXPERIMENTALS  •  PURGE THE ORIGIN HIVE",
                16, Palette.UiTextLight, TextAlignmentOptions.Center);
            subtitle.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            subtitle.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            subtitle.rectTransform.pivot = new Vector2(0.5f, 1f);

            var deployBtn = CreateButton(scrim, "DeployButton", "DEPLOY COMMANDER", Palette.PlayerPrimary, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                GameLoop.Instance?.StartMatch();
            });
            var dRect = deployBtn.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0f);
            dRect.anchorMax = new Vector2(0.5f, 0f);
            dRect.pivot = new Vector2(0.5f, 0f);
            dRect.anchoredPosition = new Vector2(0f, 54f);
            dRect.sizeDelta = new Vector2(320f, 58f);

            _titlePromptText = CreateLabel(scrim, "PromptText", new Vector2(0f, 14f), new Vector2(700f, 32f),
                "PRESS ENTER OR CLICK DEPLOY TO BEGIN  (4-PLAYER CO-OP READY ARCHITECTURE)",
                14, Palette.UiTextMuted, TextAlignmentOptions.Center);
            _titlePromptText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _titlePromptText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _titlePromptText.rectTransform.pivot = new Vector2(0.5f, 0f);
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

            var hdr = CreateLabel(card, "PauseHeader", new Vector2(0f, -24f), new Vector2(440f, 52f), "OPERATION PAUSED", 34, Palette.PlayerPrimary, TextAlignmentOptions.Center);
            hdr.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f);

            // Settings Sliders (Music & SFX)
            BuildVolumeSlider(card, "Music Volume", new Vector2(0f, -100f), 0.45f, v => SynthAudioManager.Instance?.SetMusicVolume(v));
            BuildVolumeSlider(card, "SFX Volume", new Vector2(0f, -165f), 0.70f, v => SynthAudioManager.Instance?.SetSfxVolume(v));

            var resume = CreateButton(card, "ResumeBtn", "RESUME", Palette.PlayerPrimary, Palette.ShadowDeep, () => GameLoop.Instance?.SetPaused(false));
            CenterButton(resume, new Vector2(0f, -242f), new Vector2(320f, 48f));

            var restart = CreateButton(card, "RestartPauseBtn", "RESTART OPERATION", Palette.UiPanelAlt, Palette.UiTextLight, () => GameLoop.Instance?.RestartMatch());
            CenterButton(restart, new Vector2(0f, -302f), new Vector2(320f, 44f));

            var quit = CreateButton(card, "QuitBtn", "QUIT GAME", Palette.ZombieBrute, Palette.UiTextLight, () => Application.Quit());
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
            card.sizeDelta = new Vector2(620f, 360f);

            _endTitleText = CreateLabel(card, "EndTitle", new Vector2(0f, -28f), new Vector2(580f, 70f), "VICTORY", 46, Palette.CivilianAccent, TextAlignmentOptions.Center);
            _endTitleText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _endTitleText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _endTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);

            _endSummaryText = CreateLabel(card, "EndSummary", new Vector2(0f, -110f), new Vector2(560f, 130f), "", 20, Palette.UiTextLight, TextAlignmentOptions.Center);
            _endSummaryText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _endSummaryText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _endSummaryText.rectTransform.pivot = new Vector2(0.5f, 1f);

            var restartBtn = CreateButton(card, "RestartEndBtn", "PLAY AGAIN", Palette.PlayerPrimary, Palette.ShadowDeep, () => GameLoop.Instance?.RestartMatch());
            CenterButton(restartBtn, new Vector2(0f, -276f), new Vector2(300f, 54f));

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

        private void OnStateChanged(GameState state)
        {
            StartCoroutine(FadeTransition(state));
        }

        private IEnumerator FadeTransition(GameState next)
        {
            yield return Ease.Tween(0.15f, t => _fadeOverlay.color = Palette.WithAlpha(Palette.ShadowDeep, t * 0.85f), Ease.OutCubic, unscaled: true);
            ApplyScreenVisibility(next);
            yield return Ease.Tween(0.18f, t => _fadeOverlay.color = Palette.WithAlpha(Palette.ShadowDeep, (1f - t) * 0.85f), Ease.OutCubic, unscaled: true);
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
                _endTitleText.text = won ? "SECTOR PURGED — VICTORY" : "CITY LOST — DEFEAT";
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
                    $"Civilians Saved: {civAlive} / {civMax}   •   Zombies Purged: {loop?.ZombiesKilled ?? 0}\n" +
                    $"Evolutions Survived: {evos}   •   Time: {mins:00}:{secs:00}";
            }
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
            _milestoneBorder.color = Palette.UiPanelAlt;

            // Flash + OutBack pop (craft-game-floors/game-feel)
            StartCoroutine(Ease.Tween(0.14f, t => _flashOverlay.color = Palette.WithAlpha(accent, (1f - t) * 0.25f), Ease.OutCubic, unscaled: true));
            yield return Ease.Tween(0.32f, t => _milestonePanel.localScale = Vector3.one * Mathf.Max(0.01f, t), Ease.OutBack, unscaled: true);
            yield return new WaitForSecondsRealtime(2.8f);
            yield return Ease.Tween(0.22f, t => _milestonePanel.localScale = Vector3.one * Mathf.Max(0.01f, 1f - t), Ease.OutCubic, unscaled: true);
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

            UpdateTopBar();
            UpdateBottomDeck();
            UpdateSelectionBoxVisual();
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
            _energyText.text = $"ENERGY  {eco.EnergyStored:0}/{eco.EnergyCapacity:0}  ({eNet}/s)  {(eco.Efficiency * 100f):0}%";
            _alloyText.text = $"ALLOY   {eco.AlloyStored:0}/{eco.AlloyCapacity:0}  ({aNet}/s)";

            _civiliansText.text = $"CITY CIVILIANS\n{sim.TotalCiviliansAlive} / {sim.TotalCiviliansMax}  ALIVE";

            var hive = OriginHive.Primary;
            if (hive != null)
            {
                float targetHive = hive.CurrentHp / Mathf.Max(1f, hive.MaxHp);
                _displayHiveRatio = Mathf.Lerp(_displayHiveRatio, targetHive, dt * 6f);
                _hiveFill.fillAmount = Mathf.Clamp01(_displayHiveRatio);
                _hiveText.text = $"GOAL: ORIGIN HIVE  {hive.CurrentHp:0}/{hive.MaxHp:0}";
            }

            var evo = sim.EvolutionManager;
            if (evo != null)
            {
                bool hasScanner = sim.HasActiveBioScanner();
                string nextLine = evo.UpcomingEvolution.HasValue
                    ? (hasScanner ? $"NEXT: {evo.UpcomingEvolution.Value.Title} ({evo.TimeUntilNextEvolution:0}s)" : $"MUTATION IN {evo.TimeUntilNextEvolution:0}s (Build Bio-Scan)")
                    : "ALL APEX MUTATIONS ACTIVE";

                var sb = new StringBuilder();
                sb.AppendLine(nextLine);
                if (evo.ActiveEvolutions.Count == 0)
                    sb.Append("Active: None (Baseline Horde)");
                else
                {
                    sb.Append("Active: ");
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
            {
                _zoomModeText.text = cam.IsStrategicIconMode
                    ? $"STRAT ICONS\n{cam.CurrentHeight:0}m"
                    : $"3D VIEW\n{cam.CurrentHeight:0}m";
            }
        }

        private void UpdateBottomDeck()
        {
            var sim = MatchSimulation.Instance;
            var ctrl = RtsPlayerController.Instance;
            if (sim == null || ctrl == null) return;

            _techButtonLabel.text = sim.UnlockedTechTier switch
            {
                1 => "UPGRADE TO TECH 2\n(500E / 260A)",
                2 => "UNLOCK T3 & EXPERIMENTALS\n(1100E / 540A)",
                _ => "TECH 3 + EXPERIMENTALS\nUNLOCKED"
            };

            _overchargeLabel.text = sim.OverchargeCooldown > 0.1f
                ? $"OVERCHARGE ({sim.OverchargeCooldown:0}s)"
                : "OVERCHARGE [O]";

            if (ctrl.SelectedBridge != null)
            {
                var b = ctrl.SelectedBridge;
                _selectionInfoText.text = $"{b.DisplayName.ToUpper()}\nStatus: {(b.IsIntact ? "INTACT — Zombies can cross" : "DEMOLISHED — Ground zombies blocked")}";
                _contextActionLabel.text = b.IsIntact ? "BLOW C4 [B]" : "REBUILD [B]";
            }
            else if (ctrl.SelectedDistrict != null)
            {
                var d = ctrl.SelectedDistrict;
                _selectionInfoText.text = $"{d.DistrictName.ToUpper()}\nCivilians: {d.CiviliansAlive}/{d.MaxCivilians} | Support: +{d.EnergySupportPerSec:0} E/s";
                _contextActionLabel.text = d.IsEvacuated ? "EVACUATED" : "EVACUATE";
            }
            else if (ctrl.SelectedUnits.Count == 1)
            {
                var u = ctrl.SelectedUnits[0];
                _selectionInfoText.text = $"{u.Stats.DisplayName} (T{u.UpgradeTier})\nHP: {u.CurrentHp:0}/{u.MaxHp:0}  |  Shield: {u.CurrentShield:0}/{u.MaxShield:0}";
                _contextActionLabel.text = u.CanUpgradeTier() ? $"UP T{u.UpgradeTier + 1} [U]" : "UPGRADE [U]";
            }
            else if (ctrl.SelectedUnits.Count > 1)
            {
                _selectionInfoText.text = $"SELECTED FORCE: {ctrl.SelectedUnits.Count} UNITS\nRight-click or drag line formation to deploy";
                _contextActionLabel.text = "UPGRADE [U]";
            }
            else
            {
                _selectionInfoText.text = $"TECH TIER {sim.UnlockedTechTier}  |  ZOMBIES: {sim.HordeManager?.ActiveCount ?? 0}\nClick Bridges to blow C4 • Click Alloy Nodes";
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

            label = CreateLabel(box, "Text", new Vector2(8f, -4f), new Vector2(size.x - 16f, 30f), name, 15, accent, TextAlignmentOptions.Left);
        }

        private void AddBuildBtn(RectTransform parent, string label, Vector2 pos, Color textCol, UnitArchetype type)
        {
            var btn = CreateButton(parent, $"Build_{type}", label, Palette.UiPanel, textCol, () => RtsPlayerController.Instance?.BeginBuildPlacement(type));
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(128f, 52f);
        }

        private void AddUnitBtn(RectTransform parent, string label, Vector2 pos, float width, Color bg, Color textCol, UnitArchetype type)
        {
            var btn = CreateButton(parent, $"Unit_{type}", label, bg, textCol, () => RtsPlayerController.Instance?.QueueUnitFromDeck(type));
            var r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(width, 52f);
        }

        private void BuildVolumeSlider(RectTransform parent, string labelText, Vector2 pos, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var lbl = CreateLabel(parent, labelText + "Lbl", new Vector2(40f, pos.y), new Vector2(170f, 34f), labelText, 18, Palette.UiTextLight, TextAlignmentOptions.Left);

            var sliderGo = new GameObject(labelText + "Slider");
            var sRect = sliderGo.AddComponent<RectTransform>();
            sRect.SetParent(parent, false);
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(0f, 1f);
            sRect.pivot = new Vector2(0f, 1f);
            sRect.anchoredPosition = new Vector2(215f, pos.y - 6f);
            sRect.sizeDelta = new Vector2(220f, 24f);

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
