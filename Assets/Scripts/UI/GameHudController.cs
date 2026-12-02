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
    /// - Start Screen with Logo, Live 1000m 3D Outbreak Backdrop & 3 Faction Cards with Indie Portraits
    /// - Top Bar: Mass & Energy Streaming Meters, Stall Warning, Civilians, Hive Goal, Breed Evolutions
    /// - Dynamic Context-Sensitive Bottom Command Deck:
    ///     * ACU Selected -> T1 (or T2/T3) Build Buttons + 3 ACU Self-Upgrades + Overcharge + Reclaim
    ///     * T1/T2/T3 Engineer Selected -> Exact tier-appropriate Build Buttons + Reclaim
    ///     * Factory Selected -> Domain & Tier-appropriate Units + T1/T2/T3 Engineers + Factory T2/T3 Upgrade + Repeat
    ///     * Mass Extractor Selected -> T2/T3 Upgrade + Adjacency Storage Bonus readout
    ///     * Bridge / City Selected -> C4 Blow/Rebuild or Evacuate
    /// - 1000m x 1000m Interactive Tactical Minimap (150x150 live pixels, click to jump camera!)
    /// </summary>
    public partial class GameHudController : MonoBehaviour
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
                MatchSimulation.Instance.Notice += ShowNotice;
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
                MatchSimulation.Instance.Notice -= ShowNotice;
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
            // Expand: die 1920x1080-Fläche passt immer ganz aufs Bild. Bei 16:10 wie bisher nach Breite,
            // bei breiten Fenstern (z. B. mit Taskleiste oder 21:9) nach Höhe, damit unten nichts abgeschnitten wird.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildHudRoot(canvasGo.transform);
            BuildControlsHelpPanel(canvasGo.transform);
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

            BuildStrategicIconLayer(hudRect);
            BuildSelectionBox(hudRect);
            BuildTopBar(hudRect);
            BuildRadioFeed(hudRect);
            BuildMilestoneBanner(hudRect);
            BuildNoticeLine(hudRect);
            BuildWorldProgressBarPool(hudRect);
            BuildTacticalMinimap(hudRect);
            BuildCommandDeck(hudRect);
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

            FitBottomDeck();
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
    }
}
