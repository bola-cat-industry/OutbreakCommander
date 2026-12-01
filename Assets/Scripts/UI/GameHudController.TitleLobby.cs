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
    /// <summary>Titelbildschirm: Fraktionskarten, Startpunkte, Solo-Start und Online-/LAN-Lobby.</summary>
    public partial class GameHudController
    {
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
                "1000m-KONTINENT  •  ECHTE SUPCOM T1–T3 TECHNIKER & FABRIK-UPGRADES  •  MASSE, ENERGIE & SPEICHER",
                15, Palette.UiTextLight, TextAlignmentOptions.Left);

            var dock = CreatePanel("FactionDock", rect, Palette.UiTitleCard, Palette.UiBorder);
            dock.anchorMin = new Vector2(0.5f, 0f);
            dock.anchorMax = new Vector2(0.5f, 0f);
            dock.pivot = new Vector2(0.5f, 0f);
            dock.anchoredPosition = new Vector2(0f, 20f);
            dock.sizeDelta = new Vector2(1520f, 526f);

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
            BuildDifficultyRow(dock);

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

        private UnityEngine.UI.Image[] _difficultyImgs;
        private TextMeshProUGUI[] _difficultyLabels;

        /// <summary>Zeile mit den Schwierigkeitsstufen (Solo: eigene Wahl, Koop: nur der Host wählt).</summary>
        private void BuildDifficultyRow(RectTransform dock)
        {
            var title = CreateLabel(dock, "DifficultyTitle", new Vector2(24f, -352f), new Vector2(150f, 46f),
                "ZOMBIES:", 17, Palette.EnergyAccent, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;

            int n = DifficultySettings.All.Length;
            _difficultyImgs = new UnityEngine.UI.Image[n];
            _difficultyLabels = new TextMeshProUGUI[n];
            for (int i = 0; i < n; i++)
            {
                var level = DifficultySettings.All[i].Level;
                var btn = CreateButton(dock, $"DifficultyBtn_{i}", DifficultySettings.All[i].Name, Palette.UiPanelAlt, Palette.UiTextLight, () => SelectDifficulty(level));
                var r = btn.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(180f + i * 264f, -352f);
                r.sizeDelta = new Vector2(254f, 46f);
                _difficultyImgs[i] = btn.GetComponent<UnityEngine.UI.Image>();
                _difficultyLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                _difficultyLabels[i].fontSize = 14;
            }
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

        private void UpdateDifficultyRow()
        {
            if (_difficultyImgs == null) return;
            var bridge = CoopNetworkBridge.Instance;
            bool clientInLobby = bridge != null && bridge.IsSpawned && !bridge.IsServer;
            int current = clientInLobby ? bridge.NetDifficulty.Value : (int)DifficultySettings.Selected;
            for (int i = 0; i < _difficultyImgs.Length; i++)
            {
                var p = DifficultySettings.All[i];
                bool on = i == current;
                _difficultyImgs[i].color = on ? Palette.PlayerDark : Palette.UiPanelAlt;
                var ol = _difficultyImgs[i].GetComponent<UnityEngine.UI.Outline>();
                if (ol != null)
                {
                    ol.effectColor = on ? (i >= 3 ? Palette.UiDanger : Palette.EnergyAccent) : Palette.UiBorder;
                    ol.effectDistance = on ? new Vector2(3f, -3f) : new Vector2(1f, -1f);
                }
                _difficultyLabels[i].text = $"{p.Name}\n<size=11>{p.Summary}</size>";
                _difficultyLabels[i].color = on ? (i >= 3 ? Palette.UiDanger : Palette.EnergyAccent) : Palette.UiTextLight;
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

        private void UpdateTitleLobbyUi()
        {
            var sess = MultiplayerSessionManager.Instance;
            var bridge = CoopNetworkBridge.Instance;
            bool inLobby = sess != null && sess.IsConnectedOrInLobby;
            UpdateStartSpotRow();
            UpdateDifficultyRow();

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
                        // Kein Stern-Symbol: das Zeichen fehlt in der Schrift (LiberationSans) und erscheint als Kästchen.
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
    }
}
