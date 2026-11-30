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
            if (State == GameState.Playing)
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
                Time.timeScale = 0f;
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

        public void RegisterZombieKill()
        {
            if (State == GameState.Playing)
                ZombiesKilled++;
        }

        public void TriggerVictory(string reason)
        {
            if (State != GameState.Playing) return;
            EndReason = reason;
            SetState(GameState.Won);
        }

        public void TriggerDefeat(string reason)
        {
            if (State != GameState.Playing) return;
            EndReason = reason;
            SetState(GameState.Lost);
        }

        public void RestartMatch()
        {
            Time.timeScale = 1f;
            MaterialLibrary.ClearCache();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SetState(GameState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
