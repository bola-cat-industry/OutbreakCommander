using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Networking
{
    /// <summary>Lobby: Plätze vergeben, Fraktion und Startpunkt wählen, Match starten.</summary>
    public partial class CoopNetworkBridge
    {
        // Wünsche, die ein Client schickt, bevor sein Lobby-Platz existiert (RPC kommt vor dem Connect-Callback)
        private readonly Dictionary<ulong, FixedString32Bytes> _pendingNames = new Dictionary<ulong, FixedString32Bytes>();
        private readonly Dictionary<ulong, byte> _pendingFactions = new Dictionary<ulong, byte>();
        private readonly Dictionary<ulong, byte> _pendingSpots = new Dictionary<ulong, byte>();

        private void OnClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            for (int i = 0; i < LobbySlots.Count; i++)
                if (LobbySlots[i].ClientId == clientId) return;

            // Lobby voll oder Match läuft schon: Client sauber abweisen, statt ihn ohne Slot
            // verbunden zu lassen (er würde sonst als Spieler 0 = Host Befehle senden).
            if (LobbySlots.Count >= LobbyCapacity || NetMatchPhase.Value != 0)
            {
                string reason = NetMatchPhase.Value != 0 ? "Das Match läuft bereits." : $"Die Lobby ist voll ({LobbyCapacity}/{LobbyCapacity}).";
                NetworkManager.Singleton.DisconnectClient(clientId, reason);
                return;
            }
            AddSlotForClient(clientId, (byte)FactionId.Directorate, isHost: false);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
            _pendingNames.Remove(clientId);
            _pendingFactions.Remove(clientId);
            _pendingSpots.Remove(clientId);
            CommandValidator.Forget(clientId);
            for (int i = LobbySlots.Count - 1; i >= 0; i--)
            {
                if (LobbySlots[i].ClientId == clientId)
                {
                    LobbySlots.RemoveAt(i);
                    break;
                }
            }
        }

        private void AddSlotForClient(ulong clientId, byte factionId, bool isHost)
        {
            int nextPid = 0;
            for (int pid = 0; pid < MatchSimulation.MaxCoopPlayers; pid++)
            {
                bool used = false;
                for (int j = 0; j < LobbySlots.Count; j++)
                    if (LobbySlots[j].PlayerId == pid) { used = true; break; }
                if (!used) { nextPid = pid; break; }
            }

            // Host bekommt seinen Wunsch-Startplatz, Gäste den ersten freien (wechselbar in der Lobby).
            int spot = isHost ? StartLocations.Clamp(StartLocations.SelectedIndex) : FirstFreeStartSpot();
            if (_pendingSpots.TryGetValue(clientId, out var wantedSpot) && wantedSpot < StartLocations.Count && GetSlotIndexAtStartSpot(wantedSpot) < 0) spot = wantedSpot;
            if (_pendingFactions.TryGetValue(clientId, out var wantedFaction)) factionId = (byte)Mathf.Clamp(wantedFaction, 0, 2);
            string hostName = isHost && GameSettings.HasCustomName ? CommandValidator.SanitizeName(GameSettings.PlayerName) : null;
            var name = new FixedString32Bytes(string.IsNullOrEmpty(hostName) ? $"Commander {nextPid + 1}" : hostName);
            if (_pendingNames.TryGetValue(clientId, out var wantedName)) name = wantedName;
            _pendingSpots.Remove(clientId);
            _pendingFactions.Remove(clientId);
            _pendingNames.Remove(clientId);

            LobbySlots.Add(new LobbySlot
            {
                ClientId = clientId,
                PlayerId = nextPid,
                FactionId = factionId,
                PlayerName = name,
                IsHost = isHost,
                IsReady = isHost,
                StartSpot = (byte)spot
            });
        }

        /// <summary>Welcher Lobby-Slot belegt diesen Startplatz? -1 = frei.</summary>
        public int GetSlotIndexAtStartSpot(int spot)
        {
            for (int i = 0; i < LobbySlots.Count; i++)
                if (LobbySlots[i].StartSpot == spot) return i;
            return -1;
        }

        private int FirstFreeStartSpot()
        {
            for (int s = 0; s < StartLocations.Count; s++)
                if (GetSlotIndexAtStartSpot(s) < 0) return s;
            return 0;
        }

        /// <summary>Startplatz des lokalen Spielers in der Lobby, -1 wenn (noch) kein Slot.</summary>
        public int GetLocalStartSpot()
        {
            if (!IsSpawned || NetworkManager.Singleton == null) return -1;
            ulong me = NetworkManager.Singleton.LocalClientId;
            for (int i = 0; i < LobbySlots.Count; i++)
                if (LobbySlots[i].ClientId == me) return LobbySlots[i].StartSpot;
            return -1;
        }

        public void RequestLocalStartSpotChange(int spot)
        {
            if (!IsSpawned) return;
            RequestStartSpotServerRpc((byte)StartLocations.Clamp(spot));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestStartSpotServerRpc(byte spot, RpcParams rpcParams = default)
        {
            if (NetMatchPhase.Value != 0) return;
            int wanted = StartLocations.Clamp(spot);
            ulong sender = rpcParams.Receive.SenderClientId;

            int owner = GetSlotIndexAtStartSpot(wanted);
            if (owner >= 0 && LobbySlots[owner].ClientId != sender) return; // schon von jemand anderem belegt

            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].ClientId == sender)
                {
                    var slot = LobbySlots[i];
                    slot.StartSpot = (byte)wanted;
                    LobbySlots[i] = slot;
                    return;
                }
            }
            _pendingSpots[sender] = (byte)wanted;
        }

        public int GetPlayerIdForClient(ulong clientId)
        {
            for (int i = 0; i < LobbySlots.Count; i++)
                if (LobbySlots[i].ClientId == clientId)
                    return LobbySlots[i].PlayerId;
            return -1;
        }

        public void RequestLocalFactionChange(byte factionId)
        {
            if (!IsSpawned) return;
            RequestFactionServerRpc(factionId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestFactionServerRpc(byte factionId, RpcParams rpcParams = default)
        {
            if (NetMatchPhase.Value != 0) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            byte clamped = (byte)Mathf.Clamp(factionId, 0, 2);
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].ClientId == sender)
                {
                    var slot = LobbySlots[i];
                    slot.FactionId = clamped;
                    LobbySlots[i] = slot;
                    return;
                }
            }
            _pendingFactions[sender] = clamped;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestNameServerRpc(FixedString32Bytes name, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            string clean = CommandValidator.SanitizeName(name.ToString());
            if (string.IsNullOrEmpty(clean)) return;
            var fixedName = new FixedString32Bytes(clean);
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].ClientId != sender) continue;
                var slot = LobbySlots[i];
                slot.PlayerName = fixedName;
                LobbySlots[i] = slot;
                return;
            }
            _pendingNames[sender] = fixedName;
        }

        /// <summary>Host wählt die Karte: Welt lokal neu bauen, Clients folgen über NetMapIndex. Startplätze werden neu verteilt.</summary>
        public void SetLobbyMap(int index)
        {
            if (!IsServer || !IsSpawned || NetMatchPhase.Value != 0) return;
            index = Mathf.Clamp(index, 0, MapLibrary.Count - 1);
            BattlefieldBootstrap.Instance?.LoadMap(index);
            NetMapIndex.Value = index;
            // Startplätze: gültig und eindeutig halten
            var used = new HashSet<int>();
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                var slot = LobbySlots[i];
                int spot = slot.StartSpot < StartLocations.Count ? slot.StartSpot : 0;
                if (used.Contains(spot))
                    for (int s = 0; s < StartLocations.Count; s++) if (!used.Contains(s)) { spot = s; break; }
                used.Add(spot);
                // Neue Karte: Gäste müssen erneut bestätigen, damit niemand auf einer ungesehenen Karte startet.
                bool ready = slot.IsHost;
                if (spot != slot.StartSpot || ready != slot.IsReady) { slot.StartSpot = (byte)spot; slot.IsReady = ready; LobbySlots[i] = slot; }
            }
        }

        /// <summary>Lobby voll bei so vielen Spielern, wie die Karte Startplätze hat (max. 4).</summary>
        public int LobbyCapacity => Mathf.Min(MatchSimulation.MaxCoopPlayers, MapLibrary.Current.MaxPlayers);

        public void SetLobbyFogOfWar(bool on)
        {
            if (IsServer && IsSpawned && NetMatchPhase.Value == 0) NetFogOfWar.Value = on;
        }

        public void SetLobbyDifficulty(Difficulty level)
        {
            if (IsServer && IsSpawned && NetMatchPhase.Value == 0) NetDifficulty.Value = (int)level;
        }

        /// <summary>Bereit-Status des lokalen Spielers (Host immer bereit).</summary>
        public bool IsLocalReady()
        {
            if (!IsSpawned || NetworkManager.Singleton == null) return false;
            ulong me = NetworkManager.Singleton.LocalClientId;
            for (int i = 0; i < LobbySlots.Count; i++)
                if (LobbySlots[i].ClientId == me) return LobbySlots[i].IsReady;
            return false;
        }

        /// <summary>Wie viele Spieler sind bereit (Host zählt immer)?</summary>
        public int ReadyCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < LobbySlots.Count; i++) if (LobbySlots[i].IsReady) n++;
                return n;
            }
        }

        public bool AllReady => LobbySlots.Count > 0 && ReadyCount == LobbySlots.Count;

        public void RequestLocalReady(bool ready)
        {
            if (!IsSpawned || IsServer) return;
            RequestReadyServerRpc(ready);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestReadyServerRpc(bool ready, RpcParams rpcParams = default)
        {
            if (NetMatchPhase.Value != 0) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].ClientId != sender || LobbySlots[i].IsHost) continue;
                var slot = LobbySlots[i];
                slot.IsReady = ready;
                LobbySlots[i] = slot;
                return;
            }
        }

        /// <summary>Startet das Koop-Match für alle. Nur wenn alle Gäste bereit sind; sonst false.</summary>
        public bool HostStartMatch()
        {
            if (!IsServer || !IsSpawned || NetMatchPhase.Value != 0) return false;
            if (!AllReady) return false;

            // Spieler-IDs lückenlos machen (0..n-1). Hat z. B. Spieler 2 die Lobby verlassen, würde
            // Spieler 3 sonst außerhalb von ActivePlayerCount liegen und nie simuliert.
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].PlayerId == i) continue;
                var slot = LobbySlots[i];
                slot.PlayerId = i;
                LobbySlots[i] = slot;
            }

            int count = Mathf.Clamp(LobbySlots.Count, 1, MatchSimulation.MaxCoopPlayers);
            var factions = new FactionId[MatchSimulation.MaxCoopPlayers];
            var factionBytes = new byte[MatchSimulation.MaxCoopPlayers];
            var spots = new int[MatchSimulation.MaxCoopPlayers];
            var spotBytes = new byte[MatchSimulation.MaxCoopPlayers];
            var clientIds = new ulong[MatchSimulation.MaxCoopPlayers];
            for (int i = 0; i < clientIds.Length; i++) clientIds[i] = ulong.MaxValue;
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                int pid = Mathf.Clamp(LobbySlots[i].PlayerId, 0, MatchSimulation.MaxCoopPlayers - 1);
                clientIds[pid] = LobbySlots[i].ClientId;
                factions[pid] = (FactionId)Mathf.Clamp(LobbySlots[i].FactionId, 0, 2);
                factionBytes[pid] = (byte)factions[pid];
                spots[pid] = StartLocations.Clamp(LobbySlots[i].StartSpot);
                spotBytes[pid] = (byte)spots[pid];
            }

            int regionIdx = BattlefieldBootstrap.Instance != null
                ? BattlefieldBootstrap.Instance.PickOutbreakRegionIndexFor(spots, count)
                : 5;

            NetOutbreakRegionIndex.Value = regionIdx;
            NetMatchPhase.Value = 1;

            int hostPid = Mathf.Max(0, GetPlayerIdForClient(NetworkManager.Singleton.LocalClientId));
            bool fog = NetFogOfWar.Value;
            MatchSimulation.Instance.ConfigureCoopMatch(hostPid, count, factions, spots, regionIdx, isClientOnly: false, fogOfWar: fog);

            // Zuordnung Spieler-ID → Client direkt mitschicken: die Lobby-Liste (NetworkList) kann beim
            // Client erst nach diesem RPC ankommen.
            StartMatchClientRpc(regionIdx, count, factionBytes, spotBytes, clientIds, (int)DifficultySettings.Selected, MapLibrary.CurrentIndex, fog);
            return true;
        }

        [Rpc(SendTo.NotServer)]
        private void StartMatchClientRpc(int regionIdx, int playerCount, byte[] factionBytes, byte[] spotBytes, ulong[] clientIds, int difficulty, int mapIndex, bool fogOfWar)
        {
            DifficultySettings.Selected = (Difficulty)difficulty;
            if (mapIndex != MapLibrary.CurrentIndex) BattlefieldBootstrap.Instance?.LoadMap(mapIndex);
            var factions = new FactionId[MatchSimulation.MaxCoopPlayers];
            var spots = new int[MatchSimulation.MaxCoopPlayers];
            for (int i = 0; i < factions.Length && i < factionBytes.Length; i++)
                factions[i] = (FactionId)Mathf.Clamp(factionBytes[i], 0, 2);
            for (int i = 0; i < spots.Length && i < spotBytes.Length; i++)
                spots[i] = StartLocations.Clamp(spotBytes[i]);

            int myPid = clientIds != null ? Array.IndexOf(clientIds, NetworkManager.Singleton.LocalClientId) : -1;
            Debug.Log($"[Multiplayer] Match-Start vom Host: Spieler {myPid + 1} von {playerCount}.");
            if (myPid < 0)
            {
                Debug.LogWarning("[Multiplayer] Kein Lobby-Slot für diesen Client – Match-Start ignoriert.");
                return;
            }
            MatchSimulation.Instance.ConfigureCoopMatch(myPid, playerCount, factions, spots, regionIdx, isClientOnly: true, fogOfWar: fogOfWar);
        }
    }
}
