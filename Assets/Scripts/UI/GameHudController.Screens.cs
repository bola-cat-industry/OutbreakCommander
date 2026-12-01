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
    /// <summary>Vollbild-Ebenen: Steuerungshilfe (F1), Pause, Spielende sowie Blitz- und Überblend-Effekte.</summary>
    public partial class GameHudController
    {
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

        // End Screen
        private TextMeshProUGUI _endTitleText;
        private TextMeshProUGUI _endSummaryText;
        private float _displayEnergyRatio = 1f;
        private float _displayMassRatio = 1f;
        private float _displayHiveRatio = 1f;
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
                "• <b>Strg/Cmd + A / L / S</b>: Alle Luft / Land / Marine\n" +
                "• <b>Strg/Cmd + B</b>: Alle Techniker   • <b>Strg/Cmd + C</b>: Alle im Bild\n" +
                "• <b>Strg/Cmd + 0–9</b>: Gruppe speichern · <b>0–9</b>: Abrufen";

            string rightCol =
                "<b><color=#44EE99>BAU-, ASSIST- & EINHEITENBEFEHLE</color></b>\n" +
                "• <b>Rechtsklick auf ACU/Techniker</b>: <b>Builder-Assist!</b> (hilft bauen & folgt Queue)\n" +
                "• <b>Rechtsklick auf Fabrik/Silobau/Baustelle</b>: Bau beschleunigen\n" +
                "• <b>Shift / Strg / Cmd + Klick</b>: Bau- & Befehlskette anreihen\n" +
                "• <b>A</b>: Angriff-Bewegung   • <b>M</b>: Bewegen   • <b>P</b>: Patrouille   • <b>S</b> / <b>X</b>: Stopp\n" +
                "• <b>F</b>: Formation wechseln (Linie / Block / Keil) · <b>Rechts ziehen</b>: Breite & Blickrichtung\n" +
                "• <b>I</b>: Assist / Guard-Modus   • <b>R</b>: Reparieren (oder Fabrik-Repeat)\n" +
                "• <b>E</b>: Reclaim-Modus (2× E = nächstes Objekt einsammeln)\n" +
                "• <b>Z</b>: Bau, Fabrik-Produktion oder Upgrade pausieren\n" +
                "• <b>U</b>: Tech-Upgrade   • <b>O</b>: ACU Overcharge   • <b>N</b>: Nuke starten\n" +
                "• <b>Strg/Cmd + K</b> oder <b>Entf</b>: Abriss / Selbstzerstörung (60% Masse)";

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
    }
}
