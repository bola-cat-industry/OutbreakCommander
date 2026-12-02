using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Networking;
using OutbreakCommander.World;

namespace OutbreakCommander.UI
{
    /// <summary>
    /// Titelbildschirm mit Seiten wie in Supreme Commander:
    /// - Hauptmenü: Einzelspieler, Mehrspieler, Einstellungen, Beenden + Versionsverlauf.
    /// - Einzelspieler: Karte (10), Startpunkt direkt auf der Kartenvorschau, Fraktion, Schwierigkeit.
    /// - Mehrspieler: Online hosten / per Code beitreten / LAN.
    /// - Lobby: Spielerliste (Name, Fraktion, Startpunkt), Kartenvorschau mit Startpunkten zum Anklicken,
    ///   Host wählt Karte und Schwierigkeit und startet.
    /// - Einstellungen: Name, Lautstärken, Sprachansagen, Vollbild.
    /// </summary>
    public partial class GameHudController
    {
        private enum TitlePage { Main, Solo, Multi, Lobby, Settings }

        private TitlePage _titlePage = TitlePage.Main;
        private GameObject _pageMain, _pageSetup, _pageMulti, _pageSettings;
        private TextMeshProUGUI _titlePromptText;

        // Einrichtung (Solo und Lobby teilen sich die Seite)
        private GameObject _setupSoloBar, _setupLobbyBar, _setupFactionBlock, _setupLobbyBlock;
        private TextMeshProUGUI _setupHeading;
        private readonly List<Image> _mapButtonImgs = new List<Image>();
        private readonly List<TextMeshProUGUI> _mapButtonLabels = new List<TextMeshProUGUI>();
        private RawImage _mapPreview;
        private RectTransform _mapPreviewRect;
        private TextMeshProUGUI _mapDescription;
        private readonly List<GameObject> _spotMarkers = new List<GameObject>();
        private string _spotMarkerSig = string.Empty;

        private readonly Image[] _factionCardBorders = new Image[3];
        private readonly Image[] _factionPortraitImgs = new Image[3];
        private Image[] _difficultyImgs;
        private Image _fogToggleImg;
        private TextMeshProUGUI _fogToggleLabel;
        private TextMeshProUGUI[] _difficultyLabels;

        // Lobby
        private TextMeshProUGUI _lobbyCodeText;
        private Button _lobbyStartMatchBtn;
        private TextMeshProUGUI _lobbyStartMatchLabel;
        private Button _lobbyReadyBtn;
        private TextMeshProUGUI _lobbyReadyLabel;
        private readonly List<GameObject> _lobbyRows = new List<GameObject>();
        private string _lobbyRowsSig = string.Empty;
        private RectTransform _lobbyRowsRoot;

        // Mehrspieler / Einstellungen
        private TMP_InputField _joinCodeInput;
        private TMP_InputField _lanIpInput;
        private TMP_InputField _nameInput;
        private TextMeshProUGUI _voiceToggleText, _fullscreenToggleText;

        private const float PreviewSize = 560f;

        // Kurzer Hinweis unten im Menü (ShowNotice auf dem Titelbildschirm)
        private string _titleNotice;
        private Color _titleNoticeColor;
        private float _titleNoticeUntil;

        private void BuildTitleScreen(Transform root)
        {
            _titleScreen = new GameObject("TitleScreen");
            var rect = _titleScreen.AddComponent<RectTransform>();
            rect.SetParent(root, false);
            Stretch(rect);

            BuildTitleHeader(rect);
            _pageMain = BuildMainPage(rect);
            _pageSetup = BuildSetupPage(rect);
            _pageMulti = BuildMultiPage(rect);
            _pageSettings = BuildSettingsPage(rect);

            _titlePromptText = CreateLabel(rect, "PromptText", Vector2.zero, new Vector2(1500f, 26f), string.Empty, 15, Palette.UiTextMuted, TextAlignmentOptions.Center);
            var pr = _titlePromptText.rectTransform;
            pr.anchorMin = new Vector2(0.5f, 0f);
            pr.anchorMax = new Vector2(0.5f, 0f);
            pr.pivot = new Vector2(0.5f, 0f);
            pr.anchoredPosition = new Vector2(0f, 6f);

            FactionVisuals.PortraitsReady += RefreshFactionPortraits;
            FactionVisuals.EnsurePortraits(this);
            GameSettings.Apply();
            ShowTitlePage(TitlePage.Main);
        }

        // ------------------------------------------------------------------ Kopf

        private void BuildTitleHeader(RectTransform rect)
        {
            var header = CreatePanel("TitleHeader", rect, Palette.UiTitleCard, Palette.UiBorder);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(0f, 1f);
            header.pivot = new Vector2(0f, 1f);
            header.anchoredPosition = new Vector2(30f, -24f);
            header.sizeDelta = new Vector2(900f, 112f);

            if (_logoSprite != null)
            {
                var logoGo = new GameObject("GameLogo");
                var lRect = logoGo.AddComponent<RectTransform>();
                lRect.SetParent(header, false);
                lRect.anchorMin = new Vector2(0f, 0.5f);
                lRect.anchorMax = new Vector2(0f, 0.5f);
                lRect.pivot = new Vector2(0f, 0.5f);
                lRect.anchoredPosition = new Vector2(16f, 0f);
                lRect.sizeDelta = new Vector2(88f, 88f);
                var lImg = logoGo.AddComponent<Image>();
                lImg.sprite = _logoSprite;
                lImg.preserveAspect = true;
                lImg.raycastTarget = false;
            }

            var title = CreateLabel(header, "GameTitle", new Vector2(120f, -14f), new Vector2(770f, 56f), "OUTBREAK COMMANDER 2120", 44, Palette.PlayerPrimary, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            CreateLabel(header, "Subtitle", new Vector2(122f, -70f), new Vector2(770f, 30f),
                $"KOOP-ECHTZEITSTRATEGIE GEGEN DIE BREED  •  SOLO ODER KOOP BIS 4 SPIELER  •  {Changelog.CurrentVersion}", 14, Palette.UiTextLight, TextAlignmentOptions.Left);
        }

        // ------------------------------------------------------------------ Hauptmenü

        private GameObject BuildMainPage(RectTransform rect)
        {
            var page = NewPage(rect, "PageMain");

            var menu = CreatePanel("MainMenu", page, Palette.UiTitleCard, Palette.UiBorder);
            menu.anchorMin = new Vector2(0f, 0.5f);
            menu.anchorMax = new Vector2(0f, 0.5f);
            menu.pivot = new Vector2(0f, 0.5f);
            menu.anchoredPosition = new Vector2(30f, -40f);
            menu.sizeDelta = new Vector2(460f, 430f);

            (string label, Color bg, Color fg, UnityEngine.Events.UnityAction act)[] items =
            {
                ("EINZELSPIELER", Palette.PlayerPrimary, Palette.ShadowDeep, () => ShowTitlePage(TitlePage.Solo)),
                ("MEHRSPIELER", Palette.CivilianAccent, Palette.ShadowDeep, () => ShowTitlePage(TitlePage.Multi)),
                ("EINSTELLUNGEN", Palette.PlayerDark, Palette.UiTextLight, () => ShowTitlePage(TitlePage.Settings)),
                ("BEENDEN", Palette.UiPanelAlt, Palette.UiDanger, () => Application.Quit())
            };
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                var b = CreateButton(menu, $"Main_{i}", it.label, it.bg, it.fg, () => { SynthAudioManager.Instance?.PlayConfirmBlip(); it.act(); });
                CenterButton(b, new Vector2(0f, -26f - i * 98f), new Vector2(400f, 80f));
                b.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;
            }

            // Versionsverlauf rechts
            var log = CreatePanel("Changelog", page, Palette.UiTitleCard, Palette.UiBorder);
            log.anchorMin = new Vector2(1f, 0.5f);
            log.anchorMax = new Vector2(1f, 0.5f);
            log.pivot = new Vector2(1f, 0.5f);
            log.anchoredPosition = new Vector2(-30f, -40f);
            log.sizeDelta = new Vector2(700f, 760f);
            var head = CreateLabel(log, "ChangelogTitle", new Vector2(20f, -14f), new Vector2(660f, 34f), $"VERSIONSVERLAUF  <size=16><color=#8A97A8>aktuell {Changelog.CurrentVersion}</color></size>", 22, Palette.EnergyAccent, TextAlignmentOptions.Left);
            head.fontStyle = FontStyles.Bold;

            var sb = new StringBuilder();
            foreach (var e in Changelog.Entries)
                sb.Append($"<color=#58C7FF><b>{e.version}</b></color>  <size=13><color=#8A97A8>{e.date}</color></size>\n{e.text}\n\n");
            BuildScrollText(log, sb.ToString(), new Vector2(20f, -58f), new Vector2(660f, 684f), 15);
            return page.gameObject;
        }

        private void BuildScrollText(RectTransform parent, string text, Vector2 pos, Vector2 size, int fontSize)
        {
            var viewGo = new GameObject("ScrollView");
            var view = viewGo.AddComponent<RectTransform>();
            view.SetParent(parent, false);
            view.anchorMin = new Vector2(0f, 1f);
            view.anchorMax = new Vector2(0f, 1f);
            view.pivot = new Vector2(0f, 1f);
            view.anchoredPosition = pos;
            view.sizeDelta = size;
            var viewImg = viewGo.AddComponent<Image>();
            viewImg.color = new Color(0f, 0f, 0f, 0.01f); // fängt das Mausrad
            viewGo.AddComponent<RectMask2D>();

            var lbl = CreateLabel(view, "Content", Vector2.zero, new Vector2(size.x - 14f, 100f), text, fontSize, Palette.UiTextLight, TextAlignmentOptions.TopLeft);
            lbl.textWrappingMode = TextWrappingModes.Normal;
            var fitter = lbl.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewGo.AddComponent<ScrollRect>();
            scroll.content = lbl.rectTransform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = view;
        }

        // ------------------------------------------------------------------ Einrichtung (Solo + Lobby)

        private GameObject BuildSetupPage(RectTransform rect)
        {
            var page = NewPage(rect, "PageSetup");

            _setupHeading = CreateLabel(page, "SetupHeading", new Vector2(960f, -40f), new Vector2(930f, 50f), "EINZELSPIELER", 30, Palette.EnergyAccent, TextAlignmentOptions.Left);
            _setupHeading.fontStyle = FontStyles.Bold;

            // Kartenliste links
            var list = CreatePanel("MapList", page, Palette.UiTitleCard, Palette.UiBorder);
            TopLeft(list, new Vector2(30f, -150f), new Vector2(400f, 800f));
            CreateLabel(list, "MapListTitle", new Vector2(16f, -10f), new Vector2(370f, 30f), "KARTE", 19, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            for (int i = 0; i < MapLibrary.Count; i++)
            {
                int idx = i;
                var map = MapLibrary.All[i];
                var b = CreateButton(list, $"MapBtn_{i}", string.Empty, Palette.UiPanelAlt, Palette.UiTextLight, () => SelectMap(idx));
                var r = b.GetComponent<RectTransform>();
                TopLeft(r, new Vector2(14f, -48f - i * 74f), new Vector2(372f, 68f));
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
                lbl.margin = new Vector4(12f, 0f, 8f, 0f);
                lbl.fontStyle = FontStyles.Normal;
                string kind = map.BaseLand ? "Land" : (map.Corridors.Length > 0 ? "Land + See" : "Inseln");
                lbl.text = $"<b>{i + 1}. {map.Name.ToUpper()}</b>\n<size=12><color=#8A97A8>{map.MaxPlayers} Spieler  •  {kind}  •  {map.BridgeLinks.Length + map.BridgeSegments.Length} Brücken</color></size>";
                lbl.fontSize = 16;
                _mapButtonImgs.Add(b.GetComponent<Image>());
                _mapButtonLabels.Add(lbl);
            }

            // Kartenvorschau in der Mitte, Startpunkte zum Anklicken
            var mid = CreatePanel("MapPreviewPanel", page, Palette.UiTitleCard, Palette.UiBorder);
            TopLeft(mid, new Vector2(450f, -150f), new Vector2(PreviewSize + 32f, 800f));
            CreateLabel(mid, "PreviewTitle", new Vector2(16f, -10f), new Vector2(560f, 30f), "STARTPUNKT  <size=13><color=#8A97A8>(auf die Karte klicken: nächster Startpunkt)</color></size>", 19, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            var pvGo = new GameObject("MapPreview");
            _mapPreviewRect = pvGo.AddComponent<RectTransform>();
            _mapPreviewRect.SetParent(mid, false);
            TopLeft(_mapPreviewRect, new Vector2(16f, -48f), new Vector2(PreviewSize, PreviewSize));
            _mapPreview = pvGo.AddComponent<RawImage>();
            _mapPreview.raycastTarget = true;
            // Klick irgendwo auf die Karte: nächstgelegenen Startpunkt wählen
            var pvTrigger = pvGo.AddComponent<EventTrigger>();
            var pvClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            pvClick.callback.AddListener(ev => OnMapPreviewClicked(ev as PointerEventData));
            pvTrigger.triggers.Add(pvClick);
            _mapDescription = CreateLabel(mid, "MapDescription", new Vector2(16f, -620f), new Vector2(PreviewSize, 170f), string.Empty, 15, Palette.UiTextLight, TextAlignmentOptions.TopLeft);
            _mapDescription.textWrappingMode = TextWrappingModes.Normal;

            // Rechts: Fraktion + Schwierigkeit (Solo) bzw. Spielerliste (Lobby)
            var right = CreatePanel("SetupRight", page, Palette.UiTitleCard, Palette.UiBorder);
            TopLeft(right, new Vector2(1042f, -150f), new Vector2(848f, 800f));

            _setupFactionBlock = new GameObject("FactionBlock");
            var fb = _setupFactionBlock.AddComponent<RectTransform>();
            fb.SetParent(right, false);
            Stretch(fb);
            CreateLabel(fb, "FactionTitle", new Vector2(16f, -10f), new Vector2(800f, 30f), "FRAKTION", 19, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            for (int i = 0; i < 3; i++) BuildFactionCard(fb, i, new Vector2(16f + i * 276f, -48f), new Vector2(264f, 440f));

            _setupLobbyBlock = new GameObject("LobbyBlock");
            var lb = _setupLobbyBlock.AddComponent<RectTransform>();
            lb.SetParent(right, false);
            Stretch(lb);
            BuildLobbyBlock(lb);

            BuildDifficultyRow(right, new Vector2(16f, -520f));

            // Nebel des Krieges (Solo: eigene Wahl, Lobby: der Host)
            var fogBtn = CreateButton(right, "FogToggle", string.Empty, Palette.UiPanelAlt, Palette.UiTextLight, ToggleFogOfWar);
            TopLeft(fogBtn.GetComponent<RectTransform>(), new Vector2(16f, -636f), new Vector2(816f, 52f));
            _fogToggleImg = fogBtn.GetComponent<Image>();
            _fogToggleLabel = fogBtn.GetComponentInChildren<TextMeshProUGUI>();
            _fogToggleLabel.fontSize = 15;

            // Untere Knopfleisten
            _setupSoloBar = new GameObject("SoloBar");
            var sbR = _setupSoloBar.AddComponent<RectTransform>();
            sbR.SetParent(right, false);
            Stretch(sbR);
            var back = CreateButton(sbR, "SoloBack", "ZURÜCK", Palette.UiPanelAlt, Palette.UiTextLight, () => ShowTitlePage(TitlePage.Main));
            PlaceButton(back, new Vector2(16f, 16f), new Vector2(200f, 64f));
            var start = CreateButton(sbR, "SoloStart", "SPIEL STARTEN", Palette.PlayerPrimary, Palette.ShadowDeep, StartSoloGame);
            PlaceButton(start, new Vector2(512f, 16f), new Vector2(320f, 64f));
            start.GetComponentInChildren<TextMeshProUGUI>().fontSize = 22;

            _setupLobbyBar = new GameObject("LobbyBar");
            var lbR = _setupLobbyBar.AddComponent<RectTransform>();
            lbR.SetParent(right, false);
            Stretch(lbR);
            var leave = CreateButton(lbR, "LobbyLeave", "LOBBY VERLASSEN", Palette.UiDanger, Palette.UiTextLight, () =>
            {
                SynthAudioManager.Instance?.PlayUiClick();
                MultiplayerSessionManager.Instance?.LeaveSession();
                ShowTitlePage(TitlePage.Multi);
            });
            PlaceButton(leave, new Vector2(16f, 16f), new Vector2(240f, 64f));
            // Host: KOOP-MATCH STARTEN (erst wenn alle Gäste bereit sind)
            _lobbyStartMatchBtn = CreateButton(lbR, "LobbyStart", "KOOP-MATCH STARTEN", Palette.CivilianAccent, Palette.ShadowDeep, HostStartCoopMatch);
            PlaceButton(_lobbyStartMatchBtn, new Vector2(432f, 16f), new Vector2(400f, 64f));
            _lobbyStartMatchLabel = _lobbyStartMatchBtn.GetComponentInChildren<TextMeshProUGUI>();
            _lobbyStartMatchLabel.enableAutoSizing = true; _lobbyStartMatchLabel.fontSizeMin = 12f; _lobbyStartMatchLabel.fontSizeMax = 20f;
            // Gast: BEREIT umschalten, der Host startet dann für alle
            _lobbyReadyBtn = CreateButton(lbR, "LobbyReady", "BEREIT", Palette.CivilianAccent, Palette.ShadowDeep, () =>
            {
                var bridge = CoopNetworkBridge.Instance;
                if (bridge == null) return;
                SynthAudioManager.Instance?.PlayConfirmBlip();
                bridge.RequestLocalReady(!bridge.IsLocalReady());
            });
            PlaceButton(_lobbyReadyBtn, new Vector2(432f, 16f), new Vector2(400f, 64f));
            _lobbyReadyLabel = _lobbyReadyBtn.GetComponentInChildren<TextMeshProUGUI>();
            _lobbyReadyLabel.enableAutoSizing = true; _lobbyReadyLabel.fontSizeMin = 12f; _lobbyReadyLabel.fontSizeMax = 20f;

            return page.gameObject;
        }

        private void BuildFactionCard(RectTransform parent, int i, Vector2 pos, Vector2 size)
        {
            var fac = FactionDefinitions.All[i];
            int captured = i;
            var card = CreatePanel($"FactionCard_{fac.Id}", parent, Palette.UiPanelAlt, fac.PrimaryColor);
            TopLeft(card, pos, size);
            _factionCardBorders[i] = card.GetComponent<Image>();
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = _factionCardBorders[i];
            btn.onClick.AddListener(() => SelectFaction(captured));

            // Wappen oben links, Commander groß in der Mitte
            var emb = NewImage(card, "Emblem", FactionVisuals.GetEmblem(fac.Id), new Vector2(10f, -10f), new Vector2(58f, 58f));
            emb.raycastTarget = false;
            var nm = CreateLabel(card, "FacName", new Vector2(74f, -12f), new Vector2(184f, 54f), fac.Name.ToUpper(), 17, fac.PrimaryColor, TextAlignmentOptions.TopLeft);
            nm.fontStyle = FontStyles.Bold;
            nm.textWrappingMode = TextWrappingModes.Normal;

            var portrait = NewImage(card, "Commander", FactionVisuals.GetPortrait(fac.Id) ?? FactionVisuals.GetEmblem(fac.Id), new Vector2(22f, -74f), new Vector2(220f, 200f));
            portrait.raycastTarget = false;
            _factionPortraitImgs[i] = portrait;

            CreateLabel(card, "CmdName", new Vector2(12f, -280f), new Vector2(size.x - 24f, 24f), fac.CommanderName, 14, Palette.UiTextLight, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            var bonus = CreateLabel(card, "FacBonus", new Vector2(12f, -306f), new Vector2(size.x - 24f, 60f), fac.BonusSummary, 12, fac.AccentColor, TextAlignmentOptions.TopLeft);
            bonus.textWrappingMode = TextWrappingModes.Normal;
            var excl = CreateLabel(card, "FacExcl", new Vector2(12f, -366f), new Vector2(size.x - 24f, 66f), $"{fac.ExclusiveSummary}\nT4: {fac.ExperimentalName}", 11, Palette.UiTextMuted, TextAlignmentOptions.TopLeft);
            excl.textWrappingMode = TextWrappingModes.Normal;
        }

        private void BuildLobbyBlock(RectTransform lb)
        {
            CreateLabel(lb, "LobbyTitle", new Vector2(16f, -10f), new Vector2(500f, 30f), "SPIELER", 19, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;

            var codeBox = CreatePanel("LobbyCodeBox", lb, Palette.ShadowDeep, Palette.EnergyAccent);
            TopLeft(codeBox, new Vector2(470f, -8f), new Vector2(362f, 40f));
            _lobbyCodeText = CreateLabel(codeBox, "LobbyCodeText", new Vector2(10f, -4f), new Vector2(240f, 32f), "CODE: …", 18, Palette.EnergyAccent, TextAlignmentOptions.Left);
            _lobbyCodeText.fontStyle = FontStyles.Bold;
            var copyBtn = CreateButton(codeBox, "CopyCodeBtn", "KOPIEREN", Palette.PlayerDark, Palette.UiTextLight, () =>
            {
                string c = MultiplayerSessionManager.Instance?.JoinCode ?? string.Empty;
                if (!string.IsNullOrEmpty(c)) GUIUtility.systemCopyBuffer = c;
                SynthAudioManager.Instance?.PlayUiClick();
            });
            PlaceButton(copyBtn, new Vector2(258f, 5f), new Vector2(98f, 30f));

            var rowsGo = new GameObject("LobbyRows");
            _lobbyRowsRoot = rowsGo.AddComponent<RectTransform>();
            _lobbyRowsRoot.SetParent(lb, false);
            TopLeft(_lobbyRowsRoot, new Vector2(16f, -58f), new Vector2(816f, 440f));

            CreateLabel(lb, "LobbyHint", new Vector2(16f, -474f), new Vector2(816f, 40f),
                "Fraktion: auf ein Wappen in deiner Zeile klicken  •  Startpunkt: auf der Karte klicken  •  Gäste drücken BEREIT, dann startet der Host  •  Karte und Schwierigkeit wählt der Host",
                12, Palette.UiTextMuted, TextAlignmentOptions.TopLeft).textWrappingMode = TextWrappingModes.Normal;
        }

        /// <summary>Spielerzeilen neu aufbauen, wenn sich die Lobby ändert (Name, Fraktion, Startpunkt, Host).</summary>
        private void RebuildLobbyRows(CoopNetworkBridge bridge)
        {
            var sb = new StringBuilder();
            int n = bridge != null && bridge.LobbySlots != null ? bridge.LobbySlots.Count : 0;
            for (int i = 0; i < n; i++)
            {
                var s = bridge.LobbySlots[i];
                sb.Append(s.ClientId).Append(':').Append(s.FactionId).Append(':').Append(s.StartSpot).Append(':').Append(s.IsReady).Append(':').Append(s.PlayerName).Append('|');
            }
            sb.Append(FactionVisuals.HasPortraits).Append(MapLibrary.CurrentIndex);
            string sig = sb.ToString();
            if (sig == _lobbyRowsSig) return;
            _lobbyRowsSig = sig;

            foreach (var r in _lobbyRows) Destroy(r);
            _lobbyRows.Clear();
            ulong me = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
            int cap = bridge != null ? bridge.LobbyCapacity : 4;

            for (int i = 0; i < cap; i++)
            {
                var row = CreatePanel($"LobbyRow_{i}", _lobbyRowsRoot, Palette.UiPanelAlt, Palette.UiBorder);
                TopLeft(row, new Vector2(0f, -i * 104f), new Vector2(816f, 96f));
                _lobbyRows.Add(row.gameObject);
                if (i >= n)
                {
                    CreateLabel(row, "Empty", new Vector2(20f, -30f), new Vector2(700f, 36f), "— freier Platz —", 16, Palette.UiTextMuted, TextAlignmentOptions.Left);
                    continue;
                }
                var slot = bridge.LobbySlots[i];
                bool mine = slot.ClientId == me;
                var fid = (FactionId)Mathf.Clamp(slot.FactionId, 0, 2);
                var fac = FactionDefinitions.Get(fid);
                row.GetComponent<Outline>().effectColor = mine ? Palette.EnergyAccent : Palette.UiBorder;

                var sw = CreatePanel("TeamColor", row, Palette.TeamColor(slot.PlayerId), Palette.ShadowDeep);
                TopLeft(sw, new Vector2(0f, 0f), new Vector2(10f, 96f));
                NewImage(row, "Commander", FactionVisuals.GetPortrait(fid) ?? FactionVisuals.GetEmblem(fid), new Vector2(18f, -4f), new Vector2(88f, 88f)).raycastTarget = false;
                var nameLbl = CreateLabel(row, "Name", new Vector2(116f, -10f), new Vector2(300f, 30f),
                    $"{slot.PlayerName}{(slot.IsHost ? "  <size=13><color=#FFD24A>HOST</color></size>" : string.Empty)}{(mine ? "  <size=13><color=#58C7FF>(du)</color></size>" : string.Empty)}",
                    19, Palette.UiTextLight, TextAlignmentOptions.Left);
                nameLbl.fontStyle = FontStyles.Bold;
                CreateLabel(row, "Faction", new Vector2(116f, -42f), new Vector2(300f, 24f), fac.Name, 14, fac.PrimaryColor, TextAlignmentOptions.Left);
                CreateLabel(row, "Spot", new Vector2(116f, -66f), new Vector2(300f, 24f), $"Start: {StartLocations.Get(slot.StartSpot).Name}", 13, Palette.UiTextMuted, TextAlignmentOptions.Left);
                var readyLbl = CreateLabel(row, "Ready", new Vector2(420f, -30f), new Vector2(130f, 36f),
                    slot.IsHost ? "HOST" : (slot.IsReady ? "BEREIT" : "NICHT BEREIT"), 15,
                    slot.IsHost ? Palette.CivilianAccent : (slot.IsReady ? Palette.CivilianAccent : Palette.UiWarning), TextAlignmentOptions.Center);
                readyLbl.fontStyle = FontStyles.Bold;

                // Fraktionswahl: drei Wappen, nur in der eigenen Zeile anklickbar
                for (int f = 0; f < 3; f++)
                {
                    int cf = f;
                    var em = NewImage(row, $"Pick_{f}", FactionVisuals.GetEmblem((FactionId)f), new Vector2(560f + f * 84f, -12f), new Vector2(72f, 72f));
                    em.color = f == slot.FactionId ? Color.white : new Color(1f, 1f, 1f, mine ? 0.45f : 0.15f);
                    if (mine)
                    {
                        var b = em.gameObject.AddComponent<Button>();
                        b.targetGraphic = em;
                        b.onClick.AddListener(() => SelectFaction(cf));
                    }
                    else em.raycastTarget = false;
                }
            }
        }

        private void BuildDifficultyRow(RectTransform parent, Vector2 pos)
        {
            CreateLabel(parent, "DifficultyTitle", pos, new Vector2(800f, 30f), "ZOMBIES (SCHWIERIGKEIT)", 19, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            int n = DifficultySettings.All.Length;
            _difficultyImgs = new Image[n];
            _difficultyLabels = new TextMeshProUGUI[n];
            for (int i = 0; i < n; i++)
            {
                var level = DifficultySettings.All[i].Level;
                var btn = CreateButton(parent, $"DifficultyBtn_{i}", DifficultySettings.All[i].Name, Palette.UiPanelAlt, Palette.UiTextLight, () => SelectDifficulty(level));
                TopLeft(btn.GetComponent<RectTransform>(), pos + new Vector2(i * 164f, -38f), new Vector2(156f, 64f));
                _difficultyImgs[i] = btn.GetComponent<Image>();
                _difficultyLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                _difficultyLabels[i].fontSize = 14;
            }
        }

        // ------------------------------------------------------------------ Mehrspieler

        private GameObject BuildMultiPage(RectTransform rect)
        {
            var page = NewPage(rect, "PageMulti");
            var panel = CreatePanel("MultiPanel", page, Palette.UiTitleCard, Palette.UiBorder);
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = new Vector2(0f, -30f);
            panel.sizeDelta = new Vector2(760f, 600f);

            CreateLabel(panel, "MultiTitle", new Vector2(30f, -20f), new Vector2(700f, 40f), "MEHRSPIELER (KOOP GEGEN DIE BREED)", 26, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
            CreateLabel(panel, "OnlineTitle", new Vector2(30f, -80f), new Vector2(700f, 28f), "ONLINE (über Unity Relay, Raum-Code)", 17, Palette.UiTextLight, TextAlignmentOptions.Left);

            var host = CreateButton(panel, "HostOnline", "SPIEL ERSTELLEN (HOST)", Palette.CivilianAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                _ = MultiplayerSessionManager.Instance?.HostOnlineAsync();
            });
            PlaceButton(host, new Vector2(30f, 420f), new Vector2(700f, 64f));
            host.GetComponentInChildren<TextMeshProUGUI>().fontSize = 20;

            _joinCodeInput = CreateInputField(panel, "JoinCodeInput", "RAUM-CODE (Z. B. K7P9X)", new Vector2(30f, 340f), new Vector2(460f, 60f));
            var join = CreateButton(panel, "JoinOnline", "BEITRETEN", Palette.EnergyAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                _ = MultiplayerSessionManager.Instance?.JoinOnlineByCodeAsync(_joinCodeInput != null ? _joinCodeInput.text : string.Empty);
            });
            PlaceButton(join, new Vector2(506f, 340f), new Vector2(224f, 60f));

            CreateLabel(panel, "LanTitle", new Vector2(30f, -290f), new Vector2(700f, 28f), "LAN / DIREKTE IP (gleiches Netzwerk)", 17, Palette.UiTextLight, TextAlignmentOptions.Left);
            var lanHost = CreateButton(panel, "LanHost", "LAN-SPIEL ERSTELLEN", Palette.PlayerPrimary, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                MultiplayerSessionManager.Instance?.HostDirectLan();
            });
            PlaceButton(lanHost, new Vector2(30f, 210f), new Vector2(700f, 56f));
            _lanIpInput = CreateInputField(panel, "LanIpInput", "127.0.0.1", new Vector2(30f, 138f), new Vector2(460f, 56f));
            if (_lanIpInput != null) _lanIpInput.text = "127.0.0.1";
            var lanJoin = CreateButton(panel, "LanJoin", "VERBINDEN", Palette.EnergyAccent, Palette.ShadowDeep, () =>
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                MultiplayerSessionManager.Instance?.JoinDirectLan(_lanIpInput != null ? _lanIpInput.text : "127.0.0.1");
            });
            PlaceButton(lanJoin, new Vector2(506f, 138f), new Vector2(224f, 56f));

            var back = CreateButton(panel, "MultiBack", "ZURÜCK", Palette.UiPanelAlt, Palette.UiTextLight, () => ShowTitlePage(TitlePage.Main));
            PlaceButton(back, new Vector2(30f, 30f), new Vector2(200f, 60f));
            CreateLabel(panel, "MultiHint", new Vector2(250f, -520f), new Vector2(480f, 60f), "In der Lobby wählt jeder seine Fraktion und seinen Startpunkt. Der Host wählt Karte und Schwierigkeit.", 13, Palette.UiTextMuted, TextAlignmentOptions.TopLeft).textWrappingMode = TextWrappingModes.Normal;
            return page.gameObject;
        }

        // ------------------------------------------------------------------ Einstellungen

        private GameObject BuildSettingsPage(RectTransform rect)
        {
            var page = NewPage(rect, "PageSettings");
            var panel = CreatePanel("SettingsPanel", page, Palette.UiTitleCard, Palette.UiBorder);
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = new Vector2(0f, -30f);
            panel.sizeDelta = new Vector2(760f, 600f);

            CreateLabel(panel, "SettingsTitle", new Vector2(30f, -20f), new Vector2(700f, 40f), "EINSTELLUNGEN", 26, Palette.EnergyAccent, TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;

            CreateLabel(panel, "NameLabel", new Vector2(30f, -92f), new Vector2(240f, 40f), "Spielername", 18, Palette.UiTextLight, TextAlignmentOptions.Left);
            _nameInput = CreateInputField(panel, "NameInput", "Commander", new Vector2(280f, 468f), new Vector2(450f, 50f));
            _nameInput.characterLimit = 24;
            _nameInput.text = GameSettings.HasCustomName ? GameSettings.PlayerName : string.Empty;
            _nameInput.onEndEdit.AddListener(v => GameSettings.PlayerName = v);

            CreateLabel(panel, "MusicLabel", new Vector2(30f, -170f), new Vector2(240f, 40f), "Musik", 18, Palette.UiTextLight, TextAlignmentOptions.Left);
            CreateSlider(panel, new Vector2(280f, 398f), new Vector2(450f, 30f), GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            CreateLabel(panel, "SfxLabel", new Vector2(30f, -240f), new Vector2(240f, 40f), "Effekte", 18, Palette.UiTextLight, TextAlignmentOptions.Left);
            CreateSlider(panel, new Vector2(280f, 328f), new Vector2(450f, 30f), GameSettings.SfxVolume, v => GameSettings.SfxVolume = v);

            CreateLabel(panel, "VoiceLabel", new Vector2(30f, -310f), new Vector2(240f, 40f), "Sprachansagen", 18, Palette.UiTextLight, TextAlignmentOptions.Left);
            var voice = CreateButton(panel, "VoiceToggle", string.Empty, Palette.PlayerDark, Palette.UiTextLight, () =>
            {
                GameSettings.VoiceEnabled = !GameSettings.VoiceEnabled;
                SynthAudioManager.Instance?.PlayUiClick();
                RefreshSettingsToggles();
            });
            PlaceButton(voice, new Vector2(280f, 250f), new Vector2(200f, 50f));
            _voiceToggleText = voice.GetComponentInChildren<TextMeshProUGUI>();

            CreateLabel(panel, "FullLabel", new Vector2(30f, -380f), new Vector2(240f, 40f), "Vollbild", 18, Palette.UiTextLight, TextAlignmentOptions.Left);
            var full = CreateButton(panel, "FullToggle", string.Empty, Palette.PlayerDark, Palette.UiTextLight, () =>
            {
                GameSettings.Fullscreen = !GameSettings.Fullscreen;
                SynthAudioManager.Instance?.PlayUiClick();
                RefreshSettingsToggles();
            });
            PlaceButton(full, new Vector2(280f, 180f), new Vector2(200f, 50f));
            _fullscreenToggleText = full.GetComponentInChildren<TextMeshProUGUI>();
            RefreshSettingsToggles();

            var back = CreateButton(panel, "SettingsBack", "ZURÜCK", Palette.UiPanelAlt, Palette.UiTextLight, () =>
            {
                if (_nameInput != null) GameSettings.PlayerName = _nameInput.text;
                PlayerPrefs.Save();
                ShowTitlePage(TitlePage.Main);
            });
            PlaceButton(back, new Vector2(30f, 30f), new Vector2(200f, 60f));
            return page.gameObject;
        }

        private void RefreshSettingsToggles()
        {
            if (_voiceToggleText != null) _voiceToggleText.text = GameSettings.VoiceEnabled ? "AN" : "AUS";
            if (_fullscreenToggleText != null) _fullscreenToggleText.text = GameSettings.Fullscreen ? "AN" : "AUS";
        }

        private void CreateSlider(RectTransform parent, Vector2 posFromBottomLeft, Vector2 size, float value, UnityEngine.Events.UnityAction<float> onChange)
        {
            var go = new GameObject("Slider");
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.zero; r.pivot = Vector2.zero;
            r.anchoredPosition = posFromBottomLeft;
            r.sizeDelta = size;

            var bg = CreatePanel("Background", r, Palette.ShadowDeep, Palette.UiBorder);
            Stretch(bg);
            var fillArea = new GameObject("FillArea").AddComponent<RectTransform>();
            fillArea.SetParent(r, false);
            Stretch(fillArea);
            var fill = CreatePanel("Fill", fillArea, Palette.PlayerPrimary, Palette.PlayerPrimary);
            Stretch(fill);
            var handleArea = new GameObject("HandleArea").AddComponent<RectTransform>();
            handleArea.SetParent(r, false);
            Stretch(handleArea);
            var handle = CreatePanel("Handle", handleArea, Palette.UiTextLight, Palette.ShadowDeep);
            handle.sizeDelta = new Vector2(18f, 0f);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(onChange);
        }

        // ------------------------------------------------------------------ Aktionen

        private void ShowTitlePage(TitlePage page)
        {
            _titlePage = page;
            SynthAudioManager.Instance?.PlayUiClick();
            if (page == TitlePage.Solo || page == TitlePage.Lobby)
            {
                _spotMarkerSig = string.Empty;
                _lobbyRowsSig = string.Empty;
                if (page == TitlePage.Solo && MapLibrary.CurrentIndex != GameSettings.LastMap)
                    BattlefieldBootstrap.Instance?.LoadMap(GameSettings.LastMap);
                FocusSelectedStart();
            }
            ApplyTitlePageVisibility();
        }

        private void ApplyTitlePageVisibility()
        {
            bool setup = _titlePage == TitlePage.Solo || _titlePage == TitlePage.Lobby;
            bool lobby = _titlePage == TitlePage.Lobby;
            if (_pageMain != null) _pageMain.SetActive(_titlePage == TitlePage.Main);
            if (_pageMulti != null) _pageMulti.SetActive(_titlePage == TitlePage.Multi);
            if (_pageSettings != null) _pageSettings.SetActive(_titlePage == TitlePage.Settings);
            if (_pageSetup != null) _pageSetup.SetActive(setup);
            if (_setupSoloBar != null) _setupSoloBar.SetActive(!lobby);
            if (_setupFactionBlock != null) _setupFactionBlock.SetActive(!lobby);
            if (_setupLobbyBar != null) _setupLobbyBar.SetActive(lobby);
            if (_setupLobbyBlock != null) _setupLobbyBlock.SetActive(lobby);
            if (_setupHeading != null) _setupHeading.text = lobby ? "MEHRSPIELER-LOBBY" : "EINZELSPIELER";
        }

        private void SelectMap(int index)
        {
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = bridge != null && bridge.IsSpawned;
            if (inLobby && !bridge.IsServer)
            {
                ShowNotice("Die Karte wählt der Host.", Palette.UiWarning);
                return;
            }
            SynthAudioManager.Instance?.PlayUiClick();
            GameSettings.LastMap = index;
            if (inLobby) bridge.SetLobbyMap(index);
            else BattlefieldBootstrap.Instance?.LoadMap(index);
            _spotMarkerSig = string.Empty;
            FocusSelectedStart();
        }

        private void SelectFaction(int index)
        {
            FactionDefinitions.SelectedFaction = (FactionId)index;
            SynthAudioManager.Instance?.PlayUiClick();
            HighlightSelectedFactionCard();
            CoopNetworkBridge.Instance?.RequestLocalFactionChange((byte)index);
        }

        private void ToggleFogOfWar()
        {
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = bridge != null && bridge.IsSpawned;
            if (inLobby && !bridge.IsServer)
            {
                ShowNotice("Den Nebel des Krieges legt der Host fest.", Palette.UiWarning);
                return;
            }
            GameSettings.FogOfWar = !GameSettings.FogOfWar;
            if (inLobby) bridge.SetLobbyFogOfWar(GameSettings.FogOfWar);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        private void SelectDifficulty(Difficulty level)
        {
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = bridge != null && bridge.IsSpawned;
            if (inLobby && !bridge.IsServer)
            {
                ShowNotice("Die Schwierigkeit legt der Host fest.", Palette.UiWarning);
                return;
            }
            DifficultySettings.Selected = level;
            if (inLobby) bridge.SetLobbyDifficulty(level);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        private void SelectStartSpot(int spot)
        {
            var bridge = CoopNetworkBridge.Instance;
            if (bridge != null && bridge.IsSpawned)
            {
                int owner = bridge.GetSlotIndexAtStartSpot(spot);
                if (owner >= 0 && bridge.LobbySlots[owner].ClientId != Unity.Netcode.NetworkManager.Singleton.LocalClientId)
                {
                    ShowNotice("Dieser Startpunkt ist schon belegt.", Palette.UiWarning);
                    return;
                }
            }
            StartLocations.SelectedIndex = StartLocations.Clamp(spot);
            SynthAudioManager.Instance?.PlayUiClick();
            bridge?.RequestLocalStartSpotChange(spot);
            _spotMarkerSig = string.Empty;
            FocusSelectedStart();
        }

        /// <summary>Kamera im Hintergrund zum gewählten Startplatz, damit man sieht, wo man landet.</summary>
        private void FocusSelectedStart()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || sim.MapGrid == null) return;
            Vector2 p = StartLocations.Get(StartLocations.SelectedIndex).Position;
            StrategicCameraController.Instance?.SetTitlePreview(new Vector3(p.x, sim.MapGrid.SampleHeight(p.x, p.y), p.y));
        }

        private void RefreshFactionPortraits()
        {
            for (int i = 0; i < 3; i++)
            {
                var p = FactionVisuals.GetPortrait((FactionId)i);
                if (_factionPortraitImgs[i] != null && p != null) _factionPortraitImgs[i].sprite = p;
            }
            _lobbyRowsSig = string.Empty;
        }

        private void HighlightSelectedFactionCard()
        {
            int sel = (int)FactionDefinitions.SelectedFaction;
            for (int i = 0; i < 3; i++)
            {
                if (_factionCardBorders[i] == null) continue;
                var fac = FactionDefinitions.All[i];
                _factionCardBorders[i].color = i == sel ? Palette.PlayerDark : Palette.UiPanelAlt;
                var ol = _factionCardBorders[i].GetComponent<Outline>();
                if (ol != null)
                {
                    ol.effectColor = i == sel ? fac.AccentColor : Palette.UiBorder;
                    ol.effectDistance = i == sel ? new Vector2(3f, -3f) : new Vector2(1.5f, -1.5f);
                }
            }
        }

        // ------------------------------------------------------------------ Jedes Bild

        private void UpdateTitleLobbyUi()
        {
            var sess = MultiplayerSessionManager.Instance;
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = sess != null && sess.IsConnectedOrInLobby;

            // Lobby öffnet/schließt sich automatisch mit der Verbindung
            if (inLobby && _titlePage != TitlePage.Lobby) ShowTitlePage(TitlePage.Lobby);
            else if (!inLobby && _titlePage == TitlePage.Lobby) ShowTitlePage(TitlePage.Multi);

            HandleTitleKeyboard(sess, bridge);

            if (_titlePage == TitlePage.Solo || _titlePage == TitlePage.Lobby)
            {
                UpdateMapList(inLobby && bridge != null && !bridge.IsServer);
                UpdateSpotMarkers(bridge, inLobby);
                UpdateDifficultyRow();
                HighlightSelectedFactionCard();
            }

            if (_titlePage == TitlePage.Lobby && sess != null)
            {
                if (_lobbyCodeText != null) _lobbyCodeText.text = string.IsNullOrEmpty(sess.JoinCode) ? "LAN-LOBBY" : $"CODE: {sess.JoinCode}";
                UpdateLobbyButtons(sess.IsHost, bridge);
                RebuildLobbyRows(bridge);
            }

            if (_titlePromptText != null)
            {
                if (!string.IsNullOrEmpty(_titleNotice) && Time.unscaledTime < _titleNoticeUntil)
                {
                    _titlePromptText.text = _titleNotice;
                    _titlePromptText.color = _titleNoticeColor;
                }
                else if (sess != null && !string.IsNullOrEmpty(sess.LastError))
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
                    _titlePromptText.text = $"Karte: {MapLibrary.Current.Name}  •  {Changelog.CurrentVersion}";
                    _titlePromptText.color = Palette.UiTextMuted;
                }
            }
        }

        private void UpdateMapList(bool readOnly)
        {
            int cur = MapLibrary.CurrentIndex;
            for (int i = 0; i < _mapButtonImgs.Count; i++)
            {
                bool on = i == cur;
                _mapButtonImgs[i].color = on ? Palette.PlayerDark : Palette.UiPanelAlt;
                var ol = _mapButtonImgs[i].GetComponent<Outline>();
                if (ol != null)
                {
                    ol.effectColor = on ? Palette.EnergyAccent : Palette.UiBorder;
                    ol.effectDistance = on ? new Vector2(3f, -3f) : new Vector2(1f, -1f);
                }
                _mapButtonLabels[i].color = on ? Palette.EnergyAccent : (readOnly ? Palette.UiTextMuted : Palette.UiTextLight);
            }
            if (_mapPreview != null && _mapPreview.texture != MapLibrary.GetPreview(cur))
            {
                _mapPreview.texture = MapLibrary.GetPreview(cur);
                _mapDescription.text = $"<b>{MapLibrary.Current.Name}</b>  <size=13><color=#8A97A8>1000 × 1000 m  •  bis {MapLibrary.Current.MaxPlayers} Spieler</color></size>\n{MapLibrary.Current.Description}";
            }
        }

        /// <summary>Startpunkte als Knöpfe auf der Kartenvorschau: eigener hell, belegte in Spielerfarbe mit Nummer.</summary>
        private void UpdateSpotMarkers(CoopNetworkBridge bridge, bool inLobby)
        {
            int mine = inLobby && bridge != null ? bridge.GetLocalStartSpot() : StartLocations.SelectedIndex;
            if (mine < 0) mine = StartLocations.SelectedIndex;
            var sb = new StringBuilder().Append(MapLibrary.CurrentIndex).Append('/').Append(mine);
            if (inLobby && bridge != null)
                for (int i = 0; i < bridge.LobbySlots.Count; i++) sb.Append('|').Append(bridge.LobbySlots[i].StartSpot).Append(':').Append(bridge.LobbySlots[i].PlayerId);
            string sig = sb.ToString();
            if (sig == _spotMarkerSig) return;
            _spotMarkerSig = sig;

            foreach (var m in _spotMarkers) Destroy(m);
            _spotMarkers.Clear();
            for (int s = 0; s < StartLocations.Count; s++)
            {
                int captured = s;
                var loc = StartLocations.Get(s);
                int ownerSlot = inLobby && bridge != null ? bridge.GetSlotIndexAtStartSpot(s) : -1;
                bool isMine = s == mine;
                Color bg = isMine ? Palette.EnergyAccent : (ownerSlot >= 0 ? Palette.TeamColor(bridge.LobbySlots[ownerSlot].PlayerId) : Palette.UiPanelAlt);
                string label = ownerSlot >= 0 ? (bridge.LobbySlots[ownerSlot].PlayerId + 1).ToString() : (isMine ? "1" : "+");
                var b = CreateButton(_mapPreviewRect, $"Spot_{s}", label, bg, Palette.ShadowDeep, () => SelectStartSpot(captured));
                var r = b.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0.5f, 0.5f);
                r.anchorMax = new Vector2(0.5f, 0.5f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = loc.Position / TerrainBuilder2120.MapSize * PreviewSize;
                float size = isMine ? 40f : 32f;
                r.sizeDelta = new Vector2(size, size);
                var lbl = b.GetComponentInChildren<TextMeshProUGUI>();
                lbl.fontSize = isMine ? 20 : 16;
                lbl.color = ownerSlot < 0 && !isMine ? Palette.UiTextLight : Palette.ShadowDeep;
                var ol = b.GetComponent<Outline>();
                ol.effectColor = Palette.ShadowDeep;
                ol.effectDistance = new Vector2(2f, -2f);

                var name = CreateLabel(r, "Name", new Vector2(-60f, -size), new Vector2(size + 120f, 20f), loc.ShortName, 11, Palette.UiTextLight, TextAlignmentOptions.Top);
                name.rectTransform.anchorMin = new Vector2(0f, 1f);
                _spotMarkers.Add(b.gameObject);
            }
        }

        private void UpdateDifficultyRow()
        {
            if (_difficultyImgs == null) return;
            var bridge = CoopNetworkBridge.Instance;
            bool clientInLobby = bridge != null && bridge.IsSpawned && !bridge.IsServer;
            int current = clientInLobby ? bridge.NetDifficulty.Value : (int)DifficultySettings.Selected;

            if (_fogToggleLabel != null)
            {
                bool fog = clientInLobby ? bridge.NetFogOfWar.Value : GameSettings.FogOfWar;
                _fogToggleLabel.text = fog
                    ? "<b>NEBEL DES KRIEGES: AN</b>  <size=12>– ihr seht nur, was eure Einheiten, Aufklärer und Radare sehen</size>"
                    : "<b>NEBEL DES KRIEGES: AUS</b>  <size=12>– die ganze Karte ist sichtbar (klicken zum Einschalten)</size>";
                _fogToggleImg.color = fog ? Palette.PlayerDark : Palette.UiPanelAlt;
                _fogToggleLabel.color = fog ? Palette.EnergyAccent : Palette.UiTextLight;
            }
            for (int i = 0; i < _difficultyImgs.Length; i++)
            {
                var p = DifficultySettings.All[i];
                bool on = i == current;
                _difficultyImgs[i].color = on ? Palette.PlayerDark : Palette.UiPanelAlt;
                var ol = _difficultyImgs[i].GetComponent<Outline>();
                if (ol != null)
                {
                    ol.effectColor = on ? (i >= 3 ? Palette.UiDanger : Palette.EnergyAccent) : Palette.UiBorder;
                    ol.effectDistance = on ? new Vector2(3f, -3f) : new Vector2(1f, -1f);
                }
                _difficultyLabels[i].text = $"{p.Name}\n<size=10>{p.Summary}</size>";
                _difficultyLabels[i].color = on ? (i >= 3 ? Palette.UiDanger : Palette.EnergyAccent) : Palette.UiTextLight;
            }
        }

        // ------------------------------------------------------------------ Start (Solo / Koop)

        /// <summary>Solo-Spiel starten. Nie aus einer Mehrspieler-Sitzung heraus, sonst landet man allein im Spiel.</summary>
        private void StartSoloGame()
        {
            var sess = MultiplayerSessionManager.Instance;
            if (sess != null && sess.IsConnectedOrInLobby) return;
            SynthAudioManager.Instance?.PlayConfirmBlip();
            MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
        }

        private void HostStartCoopMatch()
        {
            var bridge = CoopNetworkBridge.Instance;
            if (bridge == null || !bridge.IsServer) return;
            if (!bridge.AllReady)
            {
                ShowNotice($"Noch nicht alle bereit ({bridge.ReadyCount}/{bridge.LobbySlots.Count}).", Palette.UiWarning);
                return;
            }
            SynthAudioManager.Instance?.PlayConfirmBlip();
            bridge.HostStartMatch();
        }

        /// <summary>Enter: Solo-Seite startet das Solo-Spiel, in der Lobby startet nur der Host das Koop-Match.
        /// Nie während in ein Textfeld getippt wird.</summary>
        private void HandleTitleKeyboard(MultiplayerSessionManager sess, CoopNetworkBridge bridge)
        {
            var kb = Keyboard.current;
            if (kb == null || !(kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null) return;

            if (_titlePage == TitlePage.Solo) StartSoloGame();
            else if (_titlePage == TitlePage.Lobby && sess != null && sess.IsHost) HostStartCoopMatch();
        }

        private void UpdateLobbyButtons(bool isHost, CoopNetworkBridge bridge)
        {
            if (_lobbyStartMatchBtn != null) _lobbyStartMatchBtn.gameObject.SetActive(isHost);
            if (_lobbyReadyBtn != null) _lobbyReadyBtn.gameObject.SetActive(!isHost);
            if (bridge == null || !bridge.IsSpawned) return;

            if (isHost && _lobbyStartMatchLabel != null)
            {
                int total = bridge.LobbySlots.Count;
                bool all = bridge.AllReady;
                _lobbyStartMatchLabel.text = all
                    ? $"KOOP-MATCH STARTEN ({total} SPIELER)"
                    : $"WARTE AUF BEREIT ({bridge.ReadyCount}/{total})";
                _lobbyStartMatchBtn.GetComponent<Image>().color = all ? Palette.CivilianAccent : Palette.UiPanelAlt;
                _lobbyStartMatchLabel.color = all ? Palette.ShadowDeep : Palette.UiTextMuted;
            }
            else if (!isHost && _lobbyReadyLabel != null)
            {
                bool ready = bridge.IsLocalReady();
                _lobbyReadyLabel.text = ready ? "BEREIT – WARTE AUF HOST" : "BEREIT";
                _lobbyReadyBtn.GetComponent<Image>().color = ready ? Palette.PlayerDark : Palette.CivilianAccent;
                _lobbyReadyLabel.color = ready ? Palette.CivilianAccent : Palette.ShadowDeep;
            }
        }

        /// <summary>Klick auf die Kartenvorschau: den Startpunkt wählen, der dem Klick am nächsten liegt.</summary>
        private void OnMapPreviewClicked(PointerEventData pe)
        {
            if (pe == null || _mapPreviewRect == null || StartLocations.Count == 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_mapPreviewRect, pe.position, pe.pressEventCamera, out var local)) return;
            // Vorschau ist 1:1 die Karte, Mittelpunkt = Weltursprung (wie die Startpunkt-Marker)
            Vector2 world = (local - _mapPreviewRect.rect.center) / PreviewSize * TerrainBuilder2120.MapSize;
            int best = 0;
            float bestDist = float.MaxValue;
            for (int s = 0; s < StartLocations.Count; s++)
            {
                float d = (StartLocations.Get(s).Position - world).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = s; }
            }
            SelectStartSpot(best);
        }

        // ------------------------------------------------------------------ Hilfen

        private static RectTransform NewPage(RectTransform parent, string name)
        {
            var go = new GameObject(name);
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            Stretch(r);
            return r;
        }

        private static void TopLeft(RectTransform r, Vector2 pos, Vector2 size)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            TopLeft(r, pos, size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            return img;
        }
    }
}
