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
    /// <summary>Obere Leiste (Masse, Energie, Nest, Evolution), Funkspruch-Feld und Meilenstein-Banner.</summary>
    public partial class GameHudController
    {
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
        // Milestone Banner & Flash
        private RectTransform _milestonePanel;
        private TextMeshProUGUI _milestoneText;
        private UnityEngine.UI.Image _flashOverlay;
        private Coroutine _milestoneRoutine;
        public void ShowCommanderQuote(string quote)
        {
            var fac = FactionDefinitions.Current;
            _radioNameText.text = $"{fac.CommanderName.ToUpper()} ({fac.Name})";
            _radioNameText.color = fac.AccentColor;
            _radioQuoteText.text = $"„{quote}“";
            // Commander so, wie er im Spiel aussieht (sonst das Fraktionswappen)
            _radioPortrait.sprite = FactionVisuals.GetPortrait(fac.Id) ?? FactionVisuals.GetEmblem(fac.Id);
            _radioPortrait.color = Color.white;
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

        private void UpdateTopBar()
        {
            UpdateSharePanel();
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var eco = sim.LocalEconomy;

            float dt = Time.deltaTime;
            _displayMassRatio = Mathf.Lerp(_displayMassRatio, eco.MassStored / Mathf.Max(1f, eco.MassCapacity), dt * 6f);
            _displayEnergyRatio = Mathf.Lerp(_displayEnergyRatio, eco.EnergyStored / Mathf.Max(1f, eco.EnergyCapacity), dt * 6f);

            _massFill.fillAmount = Mathf.Clamp01(_displayMassRatio);
            _energyFill.fillAmount = Mathf.Clamp01(_displayEnergyRatio);

            // Bilanz = Einnahmen minus VOLLER Bedarf (nicht gedrosselt). So sieht man bei leerem Speicher,
            // wie viel pro Sekunde fehlt, um wieder auf volle Baugeschwindigkeit zu kommen.
            float mBalance = eco.MassIncome - eco.MassDrain;
            float eBalance = eco.EnergyIncome - eco.EnergyDrain;
            bool mShort = mBalance < -0.05f && eco.MassStored < eco.MassCapacity * 0.05f;
            bool eShort = eBalance < -0.5f && eco.EnergyStored < eco.EnergyCapacity * 0.05f;

            string mNet = mBalance >= 0f ? $"+{mBalance:0.0}" : $"{mBalance:0.0}";
            string eNet = eBalance >= 0f ? $"+{eBalance:0}" : $"{eBalance:0}";
            string speed = eco.Efficiency < 0.99f ? $" · {(eco.Efficiency * 100f):0}% Tempo" : "";

            _massText.text = mShort
                ? $"MASSE {eco.MassStored:0}/{eco.MassCapacity:0} ({mNet}/s) FEHLEN {-mBalance:0.0}/s{speed}"
                : $"MASSE {eco.MassStored:0}/{eco.MassCapacity:0} ({mNet}/s)";
            _massText.color = mShort ? Palette.UiDanger : (mBalance < 0f ? Palette.UiWarning : Palette.CivilianAccent);

            _energyText.text = eShort
                ? $"ENERGIE {eco.EnergyStored:0}/{eco.EnergyCapacity:0} ({eNet}/s) FEHLEN {-eBalance:0}/s{speed}"
                : $"ENERGIE {eco.EnergyStored:0}/{eco.EnergyCapacity:0} ({eNet}/s)";
            _energyText.color = eShort ? Palette.UiDanger : (eBalance < 0f ? Palette.UiWarning : Palette.EnergyAccent);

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

                int fallenCities = 0;
                for (int i = 0; i < sim.Districts.Count; i++) if (sim.Districts[i] != null && sim.Districts[i].IsFallen) fallenCities++;
                var diff = DifficultySettings.Current;
                string strength = fallenCities > 0 ? $" · STÄRKE +{Mathf.RoundToInt(diff.FallenCityBoost * fallenCities * 100f)}% ({fallenCities} Städte)" : "";

                var sb = new StringBuilder();
                sb.AppendLine(nextLine + nukeNote);
                sb.Append(diff.Name).Append(" · BEDROHUNG ").Append(OutbreakCommander.Zombies.ZombieHordeManager.ThreatLevel).Append(strength).Append(" · ");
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

        /// <summary>Obere Leiste mit Masse, Energie, Nest-Anzeige und Knöpfen (Icons, Hilfe, Pause).</summary>
        private void BuildTopBar(RectTransform hudRect)
        {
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

            // Koop: TEILEN-Knopf an der Stelle der Zoom-Anzeige (wird im Solo ausgeblendet)
            _shareButton = CreateButton(topBar, "ShareButton", "TEILEN", Palette.CivilianAccent, Palette.ShadowDeep, ToggleSharePanel);
            var shRect = _shareButton.GetComponent<RectTransform>();
            shRect.anchorMin = new Vector2(0f, 0.5f);
            shRect.anchorMax = new Vector2(0f, 0.5f);
            shRect.pivot = new Vector2(0f, 0.5f);
            shRect.anchoredPosition = new Vector2(1496f, 0f);
            shRect.sizeDelta = new Vector2(96f, 46f);
            _shareButton.gameObject.SetActive(false);
            BuildSharePanel(hudRect);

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
        }

        /// <summary>Funkspruch-Feld mit Commander-Porträt.</summary>
        private void BuildRadioFeed(RectTransform hudRect)
        {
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
        }

        /// <summary>Banner für Meilensteine und Warnungen.</summary>
        // Kleine Hinweiszeile über der Befehlsleiste (alles außer Breed-Evolutionen)
        private RectTransform _noticePanel;
        private TextMeshProUGUI _noticeText;
        private CanvasGroup _noticeGroup;
        private Coroutine _noticeRoutine;

        private void BuildNoticeLine(RectTransform hudRect)
        {
            _noticePanel = CreatePanel("NoticeLine", hudRect, Palette.WithAlpha(Palette.UiPanel, 0.86f), Palette.UiBorder);
            _noticePanel.anchorMin = new Vector2(0.5f, 0f);
            _noticePanel.anchorMax = new Vector2(0.5f, 0f);
            _noticePanel.pivot = new Vector2(0.5f, 0f);
            _noticePanel.anchoredPosition = new Vector2(0f, DeckTop + 6f);
            _noticePanel.sizeDelta = new Vector2(820f, 30f);
            _noticeText = CreateLabel(_noticePanel, "NoticeText", Vector2.zero, Vector2.zero, "", 14, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_noticeText.rectTransform);
            _noticeGroup = _noticePanel.gameObject.AddComponent<CanvasGroup>();
            _noticeGroup.blocksRaycasts = false;
            _noticePanel.gameObject.SetActive(false);
        }

        /// <summary>Kurzer Hinweis unten (verschwindet nach 3,5 s, neuer Hinweis ersetzt den alten).</summary>
        public void ShowNotice(string message, Color accent)
        {
            // Auf dem Titelbildschirm ist die Spiel-Oberfläche ausgeblendet: Hinweis unten im Menü zeigen
            if (_titleScreen != null && _titleScreen.activeInHierarchy)
            {
                _titleNotice = message;
                _titleNoticeColor = accent;
                _titleNoticeUntil = Time.unscaledTime + 3.5f;
                return;
            }
            if (_noticePanel == null) return;
            if (_noticeRoutine != null) StopCoroutine(_noticeRoutine);
            _noticeRoutine = StartCoroutine(PlayNotice(message, accent));
        }

        private IEnumerator PlayNotice(string message, Color accent)
        {
            _noticePanel.gameObject.SetActive(true);
            _noticeText.text = message;
            _noticeText.color = accent;
            _noticeGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(3.5f);
            yield return Ease.Tween(0.4f, t => _noticeGroup.alpha = 1f - t, Ease.OutCubic, unscaled: true);
            _noticePanel.gameObject.SetActive(false);
        }

        // ---------------- Teilen (Koop) ----------------
        private UnityEngine.UI.Button _shareButton;
        private GameObject _sharePanel;
        private readonly GameObject[] _shareRows = new GameObject[MatchSimulation.MaxCoopPlayers];
        private readonly TextMeshProUGUI[] _shareRowLabels = new TextMeshProUGUI[MatchSimulation.MaxCoopPlayers];
        private TextMeshProUGUI _shareHint;

        private void ToggleSharePanel()
        {
            if (_sharePanel == null) return;
            _sharePanel.SetActive(!_sharePanel.activeSelf);
            if (_sharePanel.activeSelf) _sharePanel.transform.SetAsLastSibling(); // immer obenauf
            SynthAudioManager.Instance?.PlayUiClick();
        }

        /// <summary>Teilen-Menü wie in Supreme Commander: je Mitspieler Masse/Energie schicken oder Auswahl übergeben.</summary>
        private void BuildSharePanel(RectTransform hudRect)
        {
            var panel = CreatePanel("SharePanel", hudRect, Palette.WithAlpha(Palette.UiPanel, 0.96f), Palette.CivilianAccent);
            panel.anchorMin = new Vector2(1f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 1f);
            // Unter der Anzeige „Techniker/Fabriken frei“ (die liegt bei -98 und ist 66 hoch), damit nichts verdeckt wird
            panel.anchoredPosition = new Vector2(-14f, -172f);
            panel.sizeDelta = new Vector2(640f, 40f + 46f * (MatchSimulation.MaxCoopPlayers - 1) + 30f);
            _sharePanel = panel.gameObject;

            var title = CreateLabel(panel, "ShareTitle", new Vector2(12f, -8f), new Vector2(600f, 24f), "TEILEN — Ressourcen schicken oder ausgewählte Einheiten übergeben (ACU bleibt)", 13, Palette.CivilianAccent, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;

            (string label, float mass, float energy)[] amounts = { ("+100 M", 100f, 0f), ("+500 M", 500f, 0f), ("+1k E", 0f, 1000f), ("+5k E", 0f, 5000f) };
            int row = 0;
            for (int pid = 0; pid < MatchSimulation.MaxCoopPlayers; pid++)
            {
                int target = pid;
                var rowGo = new GameObject($"ShareRow_{pid}");
                var rr = rowGo.AddComponent<RectTransform>();
                rr.SetParent(panel, false);
                rr.anchorMin = new Vector2(0f, 1f);
                rr.anchorMax = new Vector2(1f, 1f);
                rr.pivot = new Vector2(0.5f, 1f);
                rr.sizeDelta = new Vector2(-16f, 40f);
                rr.anchoredPosition = new Vector2(0f, -36f - row * 46f);
                _shareRows[pid] = rowGo;
                _shareRowLabels[pid] = CreateLabel(rr, "Name", new Vector2(4f, -4f), new Vector2(130f, 32f), $"COMMANDER {pid + 1}", 13, Palette.TeamColor(pid), TextAlignmentOptions.Left);
                _shareRowLabels[pid].fontStyle = FontStyles.Bold;

                for (int k = 0; k < amounts.Length; k++)
                {
                    var a = amounts[k];
                    var b = CreateButton(rr, $"Share_{pid}_{k}", a.label, a.mass > 0f ? Palette.UiPanelAlt : Palette.PlayerDark, a.mass > 0f ? Palette.CivilianAccent : Palette.EnergyAccent,
                        () => RtsPlayerController.Instance?.ShareResourcesWith(target, a.mass, a.energy));
                    PlaceButton(b, new Vector2(138f + k * 82f, 4f), new Vector2(76f, 32f));
                }
                var give = CreateButton(rr, $"Give_{pid}", "AUSWAHL GEBEN", Palette.PlayerPrimary, Palette.ShadowDeep, () => RtsPlayerController.Instance?.GiveSelectedUnitsTo(target));
                PlaceButton(give, new Vector2(470f, 4f), new Vector2(146f, 32f));
                row++;
            }
            _shareHint = CreateLabel(panel, "ShareHint", new Vector2(12f, -36f - (MatchSimulation.MaxCoopPlayers - 1) * 46f - 4f), new Vector2(600f, 22f),
                "Was beim Empfänger nicht mehr in den Speicher passt, kommt zurück.", 11, Palette.UiTextMuted, TextAlignmentOptions.Left);
            _sharePanel.SetActive(false);
        }

        /// <summary>Jedes Bild: Knopf nur im Koop, Zeilen nur für andere Spieler, Reihenfolge ohne Lücken.</summary>
        private void UpdateSharePanel()
        {
            var sim = MatchSimulation.Instance;
            bool coop = sim != null && sim.ActivePlayerCount > 1;
            if (_shareButton != null && _shareButton.gameObject.activeSelf != coop) _shareButton.gameObject.SetActive(coop);
            if (_zoomModeText != null && _zoomModeText.gameObject.activeSelf == coop) _zoomModeText.gameObject.SetActive(!coop);
            if (!coop) { if (_sharePanel != null && _sharePanel.activeSelf) _sharePanel.SetActive(false); return; }
            if (_sharePanel == null || !_sharePanel.activeSelf) return;

            int row = 0;
            for (int pid = 0; pid < MatchSimulation.MaxCoopPlayers; pid++)
            {
                bool show = pid < sim.ActivePlayerCount && pid != MatchSimulation.LocalPlayerId;
                if (_shareRows[pid].activeSelf != show) _shareRows[pid].SetActive(show);
                if (!show) continue;
                var rt = (RectTransform)_shareRows[pid].transform;
                rt.anchoredPosition = new Vector2(0f, -36f - row * 46f);
                var c = sim.Commanders[pid];
                _shareRowLabels[pid].text = c != null && c.IsAlive ? $"COMMANDER {pid + 1}" : $"COMMANDER {pid + 1} †";
                row++;
            }
            var panelRect = (RectTransform)_sharePanel.transform;
            panelRect.sizeDelta = new Vector2(640f, 40f + 46f * row + 26f);
            _shareHint.rectTransform.anchoredPosition = new Vector2(12f, -36f - row * 46f - 2f);
        }

        private void BuildMilestoneBanner(RectTransform hudRect)
        {
            _milestonePanel = CreatePanel("MilestoneBanner", hudRect, Palette.UiPanelAlt, Palette.EnergyAccent);
            _milestonePanel.anchorMin = new Vector2(0.5f, 1f);
            _milestonePanel.anchorMax = new Vector2(0.5f, 1f);
            _milestonePanel.pivot = new Vector2(0.5f, 1f);
            _milestonePanel.anchoredPosition = new Vector2(0f, -104f);
            _milestonePanel.sizeDelta = new Vector2(880f, 54f);
            _milestoneText = CreateLabel(_milestonePanel, "MilestoneText", Vector2.zero, Vector2.zero, "", 19, Palette.UiTextLight, TextAlignmentOptions.Center);
            Stretch(_milestoneText.rectTransform);
            _milestonePanel.gameObject.SetActive(false);
        }
    }
}
