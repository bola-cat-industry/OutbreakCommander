using UnityEngine;

namespace OutbreakCommander.Core
{
    /// <summary>
    /// Spieler-Einstellungen aus dem Menü „Einstellungen“, dauerhaft in PlayerPrefs gespeichert:
    /// Name (Lobby), Musik- und Effekt-Lautstärke, Sprachansagen, Vollbild und zuletzt gewählte Karte.
    /// </summary>
    public static class GameSettings
    {
        public static string PlayerName
        {
            get
            {
                string n = PlayerPrefs.GetString("oc.name", string.Empty);
                return string.IsNullOrWhiteSpace(n) ? "Commander" : n;
            }
            set => PlayerPrefs.SetString("oc.name", (value ?? string.Empty).Trim());
        }

        /// <summary>Hat der Spieler in den Einstellungen einen eigenen Namen eingetragen?</summary>
        public static bool HasCustomName => !string.IsNullOrWhiteSpace(PlayerPrefs.GetString("oc.name", string.Empty));

        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat("oc.music", 0.45f);
            set { PlayerPrefs.SetFloat("oc.music", Mathf.Clamp01(value)); Apply(); }
        }

        public static float SfxVolume
        {
            get => PlayerPrefs.GetFloat("oc.sfx", 0.70f);
            set { PlayerPrefs.SetFloat("oc.sfx", Mathf.Clamp01(value)); Apply(); }
        }

        public static bool VoiceEnabled
        {
            get => PlayerPrefs.GetInt("oc.voice", 1) == 1;
            set => PlayerPrefs.SetInt("oc.voice", value ? 1 : 0);
        }

        public static bool Fullscreen
        {
            get => PlayerPrefs.GetInt("oc.fullscreen", Screen.fullScreen ? 1 : 0) == 1;
            set
            {
                PlayerPrefs.SetInt("oc.fullscreen", value ? 1 : 0);
                if (!Application.isEditor) Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            }
        }

        /// <summary>Nebel des Krieges im nächsten Match (Solo; im Koop gilt die Wahl des Hosts).</summary>
        public static bool FogOfWar
        {
            get => PlayerPrefs.GetInt("oc.fog", 0) == 1;
            set => PlayerPrefs.SetInt("oc.fog", value ? 1 : 0);
        }

        public static int LastMap
        {
            get => PlayerPrefs.GetInt("oc.map", 0);
            set => PlayerPrefs.SetInt("oc.map", value);
        }

        /// <summary>Lautstärken an den Audio-Manager geben (beim Start und nach jeder Änderung).</summary>
        public static void Apply()
        {
            var audio = Audio.SynthAudioManager.Instance;
            if (audio == null) return;
            audio.SetMusicVolume(MusicVolume);
            audio.SetSfxVolume(SfxVolume);
        }
    }
}
