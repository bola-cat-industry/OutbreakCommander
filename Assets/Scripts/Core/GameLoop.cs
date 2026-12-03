using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OutbreakCommander.Core
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        Won,
        Lost
    }

    /// <summary>
    /// Single owner of match run state (Title -> Playing <-> Paused -> Won/Lost -> Restart).
    /// HUD, Audio, Feel, and Simulation subscribe to StateChanged.
    /// </summary>
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Title;
        public float MatchElapsedSeconds { get; private set; }
        public int ZombiesKilled { get; private set; }
        public string EndReason { get; private set; } = string.Empty;

        public event Action<GameState> StateChanged;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (IsSimulating)
            {
                MatchElapsedSeconds += Time.deltaTime;
            }
        }

        public void StartMatch()
        {
            if (State != GameState.Title) return;
            MatchElapsedSeconds = 0f;
            ZombiesKilled = 0;
            EndReason = string.Empty;
            Time.timeScale = 1f;
            SetState(GameState.Playing);
        }

        public void SetPaused(bool paused)
        {
            if (paused && State == GameState.Playing)
            {
                // Im Koop läuft die Welt weiter: nur das Menü öffnen, nicht die Zeit anhalten.
                // Sonst friert der Host alle Mitspieler ein bzw. ein Client seine eigene Ansicht.
                if (!IsNetworkedMatch) Time.timeScale = 0f;
                SetState(GameState.Paused);
            }
            else if (!paused && State == GameState.Paused)
            {
                Time.timeScale = 1f;
                SetState(GameState.Playing);
            }
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) SetPaused(true);
            else if (State == GameState.Paused) SetPaused(false);
        }

        /// <summary>
        /// Läuft die Welt? Im Koop öffnet ESC nur das Menü: dann ist der Status „pausiert“,
        /// die Simulation, Snapshots, Timer und Sieg/Niederlage laufen aber weiter.
        /// </summary>
        public bool IsSimulating => State == GameState.Playing || (State == GameState.Paused && IsNetworkedMatch);

        public void RegisterZombieKill()
        {
            if (IsSimulating)
                ZombiesKilled++;
        }

        public void TriggerVictory(string reason)
        {
            if (!IsSimulating) return;
            EndReason = reason;
            SetState(GameState.Won);
        }

        public void TriggerDefeat(string reason)
        {
            if (!IsSimulating) return;
            EndReason = reason;
            SetState(GameState.Lost);
        }

        private static bool IsNetworkedMatch
        {
            get
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }

        public async void RestartMatch()
        {
            // Vor dem Neuladen der Szene die Online-/LAN-Sitzung sauber verlassen, sonst bleibt
            // eine verwaiste Lobby bzw. ein zweiter NetworkManager übrig.
            var session = OutbreakCommander.Networking.MultiplayerSessionManager.Instance;
            if (IsNetworkedMatch && session != null)
                await session.LeaveSessionAsync();

            Time.timeScale = 1f;
            MaterialLibrary.ClearCache();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SyncNetworkMetrics(float elapsed, int kills)
        {
            MatchElapsedSeconds = elapsed;
            ZombiesKilled = kills;
        }

        public void ApplyNetworkEndState(bool won, string reason)
        {
            EndReason = reason ?? string.Empty;
            SetState(won ? GameState.Won : GameState.Lost);
        }

        private void SetState(GameState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
