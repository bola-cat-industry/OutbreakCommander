using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using OutbreakCommander.Gameplay;

namespace OutbreakCommander.Networking
{
    /// <summary>
    /// Handles Unity Cloud Sign-In, Online Join-Code Sessions via Unity Relay (Multiplayer Services 2.5),
    /// Direct LAN fallback via UnityTransport, and optional CLI launch flags (-join CODE / -lan IP).
    /// </summary>
    public class MultiplayerSessionManager : MonoBehaviour
    {
        public static MultiplayerSessionManager Instance { get; private set; }

        public ISession CurrentSession { get; private set; }
        public string JoinCode { get; private set; } = string.Empty;
        public string StatusMessage { get; private set; } = string.Empty;
        public string LastError { get; private set; } = string.Empty;
        public bool IsBusy { get; private set; }

        /// <summary>Maximale Wartezeit für Cloud-Aufrufe, damit die UI nie stumm hängen bleibt.</summary>
        private const float CloudTimeoutSeconds = 30f;

        public bool IsConnectedOrInLobby
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return CurrentSession != null || (nm != null && nm.IsListening);
            }
        }

        public bool IsHost
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return (CurrentSession != null && CurrentSession.IsHost) || (nm != null && nm.IsServer);
            }
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (_subscribedManager != null)
                _subscribedManager.OnClientStopped -= HandleClientStopped;
            _leavingOnPurpose = true;
            if (Instance == this) Instance = null;
            _ = CleanupFailedStartAsync();
        }

        private bool _leavingOnPurpose;
        private NetworkManager _subscribedManager;

        private void Start()
        {
            _subscribedManager = NetworkManager.Singleton;
            if (_subscribedManager != null)
            {
                _subscribedManager.OnClientStopped += HandleClientStopped;

                // Snapshots mit vielen Einheiten und Befehlen sind größer als die 96 KB Standard-Sendepuffer.
                // Läuft der Puffer über (langsame Relay-Verbindung), trennt Unity die Verbindung.
                var utp = _subscribedManager.GetComponent<UnityTransport>();
                if (utp != null) utp.MaxSendQueueSize = 1024 * 1024;
            }
            TryHandleCommandLineAutoJoin();
        }

        /// <summary>
        /// Client-Seite: Verbindung zum Host ist weg (Host hat verlassen, Internet weg, abgewiesen).
        /// Läuft hier statt im CoopNetworkBridge, weil dessen NetworkObject beim Trennen schon abgebaut ist.
        /// </summary>
        private void HandleClientStopped(bool wasHost)
        {
            if (wasHost || _leavingOnPurpose) return;

            string reason = _subscribedManager != null ? _subscribedManager.DisconnectReason : string.Empty;
            reason = TranslateDisconnectReason(reason);
            Debug.Log($"[Multiplayer] {reason}");

            var loop = OutbreakCommander.Core.GameLoop.Instance;
            if (loop != null && (loop.State == OutbreakCommander.Core.GameState.Playing || loop.State == OutbreakCommander.Core.GameState.Paused))
                loop.ApplyNetworkEndState(false, reason);
            if (MatchSimulation.Instance != null)
                MatchSimulation.Instance.IsNetworkClientOnly = false;

            ReportDisconnected(reason);
        }

        private void TryHandleCommandLineAutoJoin()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-join", StringComparison.OrdinalIgnoreCase))
                {
                    string code = args[i + 1];
                    _ = JoinOnlineByCodeAsync(code);
                    return;
                }
                if (string.Equals(args[i], "-lan", StringComparison.OrdinalIgnoreCase))
                {
                    string ip = args[i + 1];
                    JoinDirectLan(ip);
                    return;
                }
            }
        }

        private async Task<bool> EnsureServicesSignedInAsync()
        {
            try
            {
                // PlayerAuthentication meldet schon beim Spielstart an. Erst darauf warten, sonst
                // laufen zwei Anmeldungen gleichzeitig ("The player is already signing in") –
                // z. B. bei "-join CODE" oder wenn jemand sofort auf BEITRETEN klickt.
                StatusMessage = "Verbinde mit Unity Cloud Services...";
                await PlayerAuthentication.SignedIn;

                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    // Normalerweise hat PlayerAuthentication das schon vor der ersten Szene erledigt.
                    // Fallback mit demselben Profil (-profile NAME), falls dessen Anmeldung fehlschlug.
                    var options = new InitializationOptions();
                    string prof = PlayerAuthentication.ProfileFromCommandLine();
                    if (!string.IsNullOrEmpty(prof)) options.SetProfile(prof);
                    await UnityServices.InitializeAsync(options);
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    StatusMessage = "Melde anonymen Spieler an...";
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                return true;
            }
            catch (Exception ex)
            {
                LastError = $"Cloud-Anmeldung fehlgeschlagen: {ex.Message}";
                StatusMessage = LastError;
                Debug.LogWarning($"[Multiplayer] {LastError}");
                return false;
            }
        }

        public async Task<string> HostOnlineAsync(int maxPlayers = MatchSimulation.MaxCoopPlayers)
        {
            if (IsBusy) return JoinCode;
            IsBusy = true;
            LastError = string.Empty;
            JoinCode = string.Empty;

            try
            {
                if (!await EnsureServicesSignedInAsync())
                    return string.Empty;

                StatusMessage = "Erstelle Online-Sitzung (Unity Relay)...";
                var options = new SessionOptions
                {
                    MaxPlayers = Mathf.Clamp(maxPlayers, 2, MatchSimulation.MaxCoopPlayers),
                    IsPrivate = false,
                    Name = "Outbreak2120_Coop"
                }.WithRelayNetwork();

                CurrentSession = await WithTimeout(MultiplayerService.Instance.CreateSessionAsync(options), "Online-Sitzung erstellen");
                JoinCode = CurrentSession.Code ?? string.Empty;
                StatusMessage = $"Online-Lobby aktiv! Code: {JoinCode}";
                Debug.Log($"[Multiplayer] {StatusMessage}");
                return JoinCode;
            }
            catch (Exception ex)
            {
                LastError = $"Online-Hosting fehlgeschlagen: {ex.Message} (Tipp: Unity Cloud Services prüfen oder LAN/Direkt nutzen)";
                StatusMessage = LastError;
                Debug.LogWarning($"[Multiplayer] {LastError}");
                await CleanupFailedStartAsync();
                return string.Empty;
            }
            finally
            {
                IsBusy = false;
            }
        }

        public async Task<bool> JoinOnlineByCodeAsync(string code)
        {
            if (IsBusy) return false;
            string cleanCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(cleanCode))
            {
                LastError = "Bitte einen gültigen Raum-Code eingeben.";
                StatusMessage = LastError;
                return false;
            }

            IsBusy = true;
            LastError = string.Empty;

            try
            {
                if (!await EnsureServicesSignedInAsync())
                    return false;

                StatusMessage = $"Trete Lobby {cleanCode} bei...";
                CurrentSession = await WithTimeout(MultiplayerService.Instance.JoinSessionByCodeAsync(cleanCode), "Lobby beitreten");
                JoinCode = CurrentSession.Code ?? cleanCode;
                StatusMessage = $"Verbunden mit Lobby {JoinCode}!";
                Debug.Log($"[Multiplayer] {StatusMessage}");
                return true;
            }
            catch (Exception ex)
            {
                LastError = $"Beitritt fehlgeschlagen ({cleanCode}): {ex.Message}";
                StatusMessage = LastError;
                Debug.LogWarning($"[Multiplayer] {LastError}");
                await CleanupFailedStartAsync();
                return false;
            }
            finally
            {
                IsBusy = false;
            }
        }

        public bool HostDirectLan(ushort port = 7777)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                LastError = "Kein NetworkManager in der Szene!";
                return false;
            }

            ShutdownDirectNetwork();
            LastError = string.Empty;
            JoinCode = $"LAN:{port}";

            var utp = nm.GetComponent<UnityTransport>();
            if (utp != null)
                utp.SetConnectionData("127.0.0.1", port, "0.0.0.0");

            bool ok = nm.StartHost();
            StatusMessage = ok ? $"LAN-Host aktiv auf Port {port}" : "LAN-Host konnte nicht gestartet werden.";
            if (!ok) LastError = StatusMessage;
            return ok;
        }

        public bool JoinDirectLan(string ipAddress, ushort port = 7777)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                LastError = "Kein NetworkManager in der Szene!";
                return false;
            }

            string targetIp = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim();
            ShutdownDirectNetwork();
            LastError = string.Empty;
            JoinCode = $"{targetIp}:{port}";

            var utp = nm.GetComponent<UnityTransport>();
            if (utp != null)
                utp.SetConnectionData(targetIp, port);

            bool ok = nm.StartClient();
            StatusMessage = ok ? $"Verbinde zu {targetIp}:{port}..." : "LAN-Verbindung fehlgeschlagen.";
            if (!ok) LastError = StatusMessage;
            return ok;
        }

        /// <summary>
        /// Wartet höchstens <see cref="CloudTimeoutSeconds"/> auf einen Cloud-Aufruf. Typischer Grund für ein
        /// Timeout: Play Mode pausiert (dann läuft die Netzwerk-Schleife nicht), keine Internetverbindung
        /// oder Relay/Lobby im Unity-Dashboard nicht aktiviert.
        /// </summary>
        private static async Task<T> WithTimeout<T>(Task<T> task, string what)
        {
            var timeout = Task.Delay(TimeSpan.FromSeconds(CloudTimeoutSeconds));
            if (await Task.WhenAny(task, timeout) == task)
                return await task;

            // Spätes Ergebnis nicht unbeobachtet lassen (verhindert "unobserved task exception").
            _ = task.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            throw new TimeoutException($"{what}: keine Antwort nach {CloudTimeoutSeconds:0} s");
        }

        private static string TranslateDisconnectReason(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "Verbindung zum Host verloren.";
            if (reason.IndexOf("host shutting down", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Der Host hat das Spiel beendet.";
            if (reason.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0
                || reason.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Host nicht erreichbar (Zeitüberschreitung). IP und Firewall prüfen.";
            return reason;
        }

        /// <summary>Wird gemeldet, wenn ein Client die Verbindung zum Host verliert.</summary>
        public void ReportDisconnected(string reason)
        {
            LastError = string.IsNullOrEmpty(reason) ? "Verbindung zum Host verloren." : reason;
            StatusMessage = LastError;
            _ = CleanupFailedStartAsync();
        }

        public async void LeaveSession()
        {
            await LeaveSessionAsync();
        }

        public async Task LeaveSessionAsync()
        {
            IsBusy = true;
            _leavingOnPurpose = true;
            try
            {
                await CleanupFailedStartAsync();
                StatusMessage = "Lobby verlassen.";
                LastError = string.Empty;
            }
            finally
            {
                IsBusy = false;
                _leavingOnPurpose = false;
            }
        }

        private void ShutdownDirectNetwork()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                nm.Shutdown();
            if (MatchSimulation.Instance != null)
                MatchSimulation.Instance.IsNetworkClientOnly = false;
        }

        private async Task CleanupFailedStartAsync()
        {
            var session = CurrentSession;
            CurrentSession = null;
            JoinCode = string.Empty;
            if (session != null)
            {
                try
                {
                    if (session.IsHost)
                        await session.AsHost().DeleteAsync();
                    else
                        await session.LeaveAsync();
                }
                catch { }
            }
            ShutdownDirectNetwork();
        }
    }
}
