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
    public struct LobbySlot : INetworkSerializable, IEquatable<LobbySlot>
    {
        public ulong ClientId;
        public int PlayerId;
        public byte FactionId;
        public FixedString32Bytes PlayerName;
        public bool IsHost;
        /// <summary>Gewählter Startplatz (Index in StartLocations.All), pro Lobby nur einmal vergeben.</summary>
        public byte StartSpot;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref FactionId);
            serializer.SerializeValue(ref PlayerName);
            serializer.SerializeValue(ref IsHost);
            serializer.SerializeValue(ref StartSpot);
        }

        public bool Equals(LobbySlot other)
        {
            return ClientId == other.ClientId
                && PlayerId == other.PlayerId
                && FactionId == other.FactionId
                && StartSpot == other.StartSpot
                && PlayerName.Equals(other.PlayerName)
                && IsHost == other.IsHost;
        }
    }

    /// <summary>
    /// Authoritative NGO 2.14 NetworkBehaviour synchronizing 4-player Co-op lobbies,
    /// deterministic commands, streaming economy, units, zombie horde snapshots, and world state.
    /// </summary>
    public class CoopNetworkBridge : NetworkBehaviour
    {
        public static CoopNetworkBridge Instance { get; private set; }

        public readonly NetworkVariable<int> NetMatchPhase = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> NetOutbreakRegionIndex = new NetworkVariable<int>(4);
        public readonly NetworkVariable<float> NetMatchElapsed = new NetworkVariable<float>(0f);
        public readonly NetworkVariable<int> NetZombiesKilled = new NetworkVariable<int>(0);
        public readonly NetworkVariable<FixedString128Bytes> NetEndReason = new NetworkVariable<FixedString128Bytes>();

        public NetworkList<LobbySlot> LobbySlots { get; private set; }

        private float _unitSyncTimer;
        private float _ecoSyncTimer;
        private float _zombieSyncTimer;
        private float _worldSyncTimer;

        private void Awake()
        {
            Instance = this;
            LobbySlots = new NetworkList<LobbySlot>();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (MatchSimulation.Instance != null)
            {
                MatchSimulation.Instance.NetworkCommandSubmitted += HandleLocalNetworkCommand;
                MatchSimulation.Instance.MilestoneAnnouncement += HandleServerMilestone;
            }

            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged += HandleServerGameStateChanged;

            if (IsServer)
            {
                MatchSimulation.Instance.IsNetworkClientOnly = false;
                NetMatchPhase.Value = 0;
                LobbySlots.Clear();
                AddSlotForClient(NetworkManager.Singleton.LocalClientId, (byte)FactionDefinitions.SelectedFaction, isHost: true);

                NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
            }
            else if (IsClient)
            {
                MatchSimulation.Instance.IsNetworkClientOnly = true;
                RequestFactionServerRpc((byte)FactionDefinitions.SelectedFaction);
                RequestStartSpotServerRpc((byte)StartLocations.Clamp(StartLocations.SelectedIndex));
            }
        }

        public override void OnNetworkDespawn()
        {
            if (MatchSimulation.Instance != null)
            {
                MatchSimulation.Instance.NetworkCommandSubmitted -= HandleLocalNetworkCommand;
                MatchSimulation.Instance.MilestoneAnnouncement -= HandleServerMilestone;
                MatchSimulation.Instance.IsNetworkClientOnly = false;
            }
            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged -= HandleServerGameStateChanged;

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            for (int i = 0; i < LobbySlots.Count; i++)
                if (LobbySlots[i].ClientId == clientId) return;

            // Lobby voll oder Match läuft schon: Client sauber abweisen, statt ihn ohne Slot
            // verbunden zu lassen (er würde sonst als Spieler 0 = Host Befehle senden).
            if (LobbySlots.Count >= MatchSimulation.MaxCoopPlayers || NetMatchPhase.Value != 0)
            {
                string reason = NetMatchPhase.Value != 0 ? "Das Match läuft bereits." : "Die Lobby ist voll (4/4).";
                NetworkManager.Singleton.DisconnectClient(clientId, reason);
                return;
            }
            AddSlotForClient(clientId, (byte)FactionId.Directorate, isHost: false);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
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

            LobbySlots.Add(new LobbySlot
            {
                ClientId = clientId,
                PlayerId = nextPid,
                FactionId = factionId,
                PlayerName = new FixedString32Bytes($"Commander {nextPid + 1}"),
                IsHost = isHost,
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
                    break;
                }
            }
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
                    break;
                }
            }
        }

        public void HostStartMatch()
        {
            if (!IsServer || !IsSpawned) return;

            // Spieler-IDs lückenlos machen (0..n-1). Hat z. B. Spieler 2 die Lobby verlassen, würde
            // Spieler 3 sonst außerhalb von ActivePlayerCount liegen und nie simuliert.
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].PlayerId == i) continue;
                var slot = LobbySlots[i];
                slot.PlayerId = i;
                slot.PlayerName = new FixedString32Bytes($"Commander {i + 1}");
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
            MatchSimulation.Instance.ConfigureCoopMatch(hostPid, count, factions, spots, regionIdx, isClientOnly: false);

            // Zuordnung Spieler-ID → Client direkt mitschicken: die Lobby-Liste (NetworkList) kann beim
            // Client erst nach diesem RPC ankommen.
            StartMatchClientRpc(regionIdx, count, factionBytes, spotBytes, clientIds);
        }

        [Rpc(SendTo.NotServer)]
        private void StartMatchClientRpc(int regionIdx, int playerCount, byte[] factionBytes, byte[] spotBytes, ulong[] clientIds)
        {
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
            MatchSimulation.Instance.ConfigureCoopMatch(myPid, playerCount, factions, spots, regionIdx, isClientOnly: true);
        }

        private void HandleLocalNetworkCommand(GameCommand cmd)
        {
            if (!IsSpawned || !IsClient || IsServer) return;
            SubmitCommandServerRpc(
                (byte)cmd.Type,
                cmd.TargetIds ?? Array.Empty<int>(),
                cmd.WorldPosition,
                cmd.FormationRight,
                cmd.ParamInt,
                cmd.QueueShift);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitCommandServerRpc(
            byte cmdType,
            int[] targetIds,
            Vector3 worldPos,
            Vector3 formRight,
            int paramInt,
            bool queueShift,
            RpcParams rpcParams = default)
        {
            if (MatchSimulation.Instance == null) return;
            int senderPid = GetPlayerIdForClient(rpcParams.Receive.SenderClientId);
            if (senderPid < 0 || senderPid >= MatchSimulation.Instance.ActivePlayerCount) return;
            MatchSimulation.Instance.CommandBus.Submit(new GameCommand
            {
                PlayerId = senderPid,
                Type = (CommandType)cmdType,
                TargetIds = targetIds,
                WorldPosition = worldPos,
                FormationRight = formRight,
                ParamInt = paramInt,
                QueueShift = queueShift
            });
        }

        private void HandleServerMilestone(string msg, Color col)
        {
            if (!IsServer || !IsSpawned) return;
            BroadcastMilestoneClientRpc(msg, col.r, col.g, col.b, col.a);
        }

        [Rpc(SendTo.NotServer)]
        private void BroadcastMilestoneClientRpc(string msg, float r, float g, float b, float a)
        {
            MatchSimulation.Instance?.TriggerExternalMilestone(msg, new Color(r, g, b, a));
        }

        private void HandleServerGameStateChanged(GameState state)
        {
            if (!IsServer || !IsSpawned) return;
            if (state == GameState.Won || state == GameState.Lost)
            {
                bool won = state == GameState.Won;
                string reason = GameLoop.Instance != null ? GameLoop.Instance.EndReason : string.Empty;
                NetMatchPhase.Value = won ? 2 : 3;
                NetEndReason.Value = new FixedString128Bytes(reason);
                EndMatchClientRpc(won, reason);
            }
        }

        [Rpc(SendTo.NotServer)]
        private void EndMatchClientRpc(bool won, string reason)
        {
            GameLoop.Instance?.ApplyNetworkEndState(won, reason);
        }

        private static readonly bool NetDebug = Array.IndexOf(Environment.GetCommandLineArgs(), "-netdebug") >= 0;
        private float _netDebugTimer;
        private int _netSelfTestStep;
        private Vector3 _netSelfTestStartPos;

        /// <summary>Mit "-netdebug" alle 5 s den synchronisierten Zustand ins Log schreiben (Player.log).</summary>
        private void LogNetDebug()
        {
            if (!NetDebug || !IsSpawned || MatchSimulation.Instance == null) return;
            _netDebugTimer -= Time.unscaledDeltaTime;
            if (_netDebugTimer > 0f) return;
            _netDebugTimer = 5f;

            var sim = MatchSimulation.Instance;
            var sb = new System.Text.StringBuilder();
            sb.Append(IsServer ? "[NetDebug HOST]" : "[NetDebug CLIENT]");
            sb.Append($" state={GameLoop.Instance?.State} localPid={MatchSimulation.LocalPlayerId} players={sim.ActivePlayerCount} slots={LobbySlots.Count} units={sim.Units.Count}");
            for (int pid = 0; pid < sim.ActivePlayerCount; pid++)
            {
                var c = sim.Commanders[pid];
                var e = sim.Economies[pid];
                sb.Append($" | P{pid}: ACU={(c != null && c.IsAlive ? c.UnitId.ToString() : "-")} Masse={e.MassStored:0}/{e.MassCapacity:0} (+{e.MassIncome:0.0}) Energie={e.EnergyStored:0}/{e.EnergyCapacity:0} (+{e.EnergyIncome:0.0})");
            }
            sb.Append($" | Zombies={sim.HordeManager?.ActiveZombies.Count ?? 0}");
            Debug.Log(sb.ToString());

            RunClientSelfTest(sim);
        }

        /// <summary>
        /// Nur mit "-netdebug" auf einem Client: prüft den Befehlsweg Client → Host einmal automatisch.
        /// Schickt einen Bewegungsbefehl für den eigenen ACU und meldet 10 s später, ob der Host ihn
        /// ausgeführt hat (die Position kommt per Snapshot zurück). Danach ein Screenshot ins Log-Verzeichnis.
        /// </summary>
        private void RunClientSelfTest(MatchSimulation sim)
        {
            if (IsServer || GameLoop.Instance == null || GameLoop.Instance.State != GameState.Playing) return;
            var acu = sim.LocalCommander;
            if (acu == null || !acu.IsAlive) return;

            if (_netSelfTestStep == 0)
            {
                _netSelfTestStartPos = acu.transform.position;
                sim.SubmitLocalCommand(new GameCommand
                {
                    Type = CommandType.MoveUnits,
                    TargetIds = new[] { acu.UnitId },
                    WorldPosition = _netSelfTestStartPos + new Vector3(18f, 0f, 18f),
                    FormationRight = Vector3.right
                });
                Debug.Log($"[NetDebug CLIENT] Selbsttest: Bewegungsbefehl für ACU {acu.UnitId} an den Host gesendet.");
                _netSelfTestStep = 1;
            }
            else if (_netSelfTestStep == 1)
            {
                _netSelfTestStep = 2; // 5 s Laufzeit abwarten
            }
            else if (_netSelfTestStep == 2)
            {
                float moved = Vector3.Distance(_netSelfTestStartPos, acu.transform.position);
                Debug.Log(moved > 3f
                    ? $"[NetDebug CLIENT] Selbsttest OK: ACU hat sich {moved:0.0} m bewegt (Befehl vom Host ausgeführt)."
                    : $"[NetDebug CLIENT] Selbsttest FEHLGESCHLAGEN: ACU nur {moved:0.0} m bewegt.");
                string shot = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath) ?? Application.persistentDataPath, "coop-client.png");
                ScreenCapture.CaptureScreenshot(shot);
                Debug.Log($"[NetDebug CLIENT] Screenshot: {shot}");
                _netSelfTestStep = 3;
            }
        }

        private void Update()
        {
            LogNetDebug();
            if (!IsSpawned || !IsServer || MatchSimulation.Instance == null || GameLoop.Instance == null)
                return;

            if (GameLoop.Instance.State != GameState.Playing)
                return;

            if (NetworkManager.Singleton.ConnectedClientsIds.Count <= 1)
                return;

            float dt = Time.unscaledDeltaTime;
            NetMatchElapsed.Value = GameLoop.Instance.MatchElapsedSeconds;
            NetZombiesKilled.Value = GameLoop.Instance.ZombiesKilled;

            _unitSyncTimer -= dt;
            if (_unitSyncTimer <= 0f)
            {
                _unitSyncTimer = 0.085f; // ~12 Hz unit state snapshots
                BroadcastUnitsSnapshot();
            }

            _ecoSyncTimer -= dt;
            if (_ecoSyncTimer <= 0f)
            {
                _ecoSyncTimer = 0.12f; // ~8 Hz player economies
                BroadcastEconomiesSnapshot();
            }

            _zombieSyncTimer -= dt;
            if (_zombieSyncTimer <= 0f)
            {
                _zombieSyncTimer = 0.14f; // ~7 Hz horde snapshots
                BroadcastZombiesSnapshot();
            }

            _worldSyncTimer -= dt;
            if (_worldSyncTimer <= 0f)
            {
                _worldSyncTimer = 0.50f; // 2 Hz world state (bridges, districts, hives, evolution)
                BroadcastWorldSnapshot();
            }
        }

        private void BroadcastUnitsSnapshot()
        {
            var sim = MatchSimulation.Instance;
            var units = sim.Units;
            using var ms = new MemoryStream(Mathf.Max(64, units.Count * 36));
            using var bw = new BinaryWriter(ms);

            int aliveCount = 0;
            for (int i = 0; i < units.Count; i++)
                if (units[i] != null && units[i].IsAlive) aliveCount++;

            bw.Write((ushort)aliveCount);
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive) continue;
                bw.Write(u.UnitId);
                bw.Write((byte)u.PlayerId);
                bw.Write((byte)u.Archetype);
                bw.Write(u.transform.position.x);
                bw.Write(u.transform.position.y);
                bw.Write(u.transform.position.z);
                bw.Write(u.transform.eulerAngles.y);
                bw.Write(u.CurrentHp);
                bw.Write(u.MaxHp);
                bw.Write(u.CurrentShield);
                bw.Write(u.MaxShield);
                bw.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(u.BuildProgress) * 255f));

                byte flags = 0;
                if (u.IsConstructed) flags |= 1 << 0;
                if (u.IsUpgrading) flags |= 1 << 1;
                if (u.IsPaused) flags |= 1 << 2;
                if (u.RepeatProduction) flags |= 1 << 3;
                int pid = Mathf.Clamp(u.PlayerId, 0, MatchSimulation.MaxCoopPlayers - 1);
                if (sim.Economies[pid].ShieldsPowered) flags |= 1 << 4;
                bw.Write(flags);

                bw.Write((byte)(u.Archetype == UnitArchetype.Commander ? u.AcuEngineeringTier : u.UpgradeTier));
                bw.Write((byte)u.MissileCount);
            }

            SyncUnitsClientRpc(ms.ToArray());
        }

        [Rpc(SendTo.NotServer)]
        private void SyncUnitsClientRpc(byte[] payload)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || payload == null || payload.Length < 2) return;

            using var ms = new MemoryStream(payload);
            using var br = new BinaryReader(ms);
            int count = br.ReadUInt16();

            var seenIds = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int unitId = br.ReadInt32();
                int playerId = br.ReadByte();
                var arch = (UnitArchetype)br.ReadByte();
                Vector3 pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                float yaw = br.ReadSingle();
                float hp = br.ReadSingle();
                float maxHp = br.ReadSingle();
                float shield = br.ReadSingle();
                float maxShield = br.ReadSingle();
                float buildProg = br.ReadByte() / 255f;
                byte flags = br.ReadByte();
                int tier = br.ReadByte();
                int missiles = br.ReadByte();

                bool constructed = (flags & (1 << 0)) != 0;
                bool upgrading = (flags & (1 << 1)) != 0;
                bool paused = (flags & (1 << 2)) != 0;
                bool repeat = (flags & (1 << 3)) != 0;
                bool shieldsPowered = (flags & (1 << 4)) != 0;

                seenIds.Add(unitId);
                var existing = sim.FindUnitById(unitId);
                if (existing == null)
                    existing = sim.SpawnUnitWithId(unitId, playerId, arch, pos, constructed, sim.GetPlayerFaction(playerId));

                existing.ApplyNetworkState(pos, yaw, hp, maxHp, shield, maxShield, buildProg, constructed, upgrading, paused, repeat, tier, missiles, shieldsPowered);
            }

            for (int i = sim.Units.Count - 1; i >= 0; i--)
            {
                var u = sim.Units[i];
                if (u == null || !seenIds.Contains(u.UnitId))
                    sim.RemoveClientUnitAt(i);
            }

            sim.SelectClientCommanderIfPending();
        }

        private void BroadcastEconomiesSnapshot()
        {
            var sim = MatchSimulation.Instance;
            int n = Mathf.Clamp(sim.ActivePlayerCount, 1, MatchSimulation.MaxCoopPlayers);
            var vals = new float[n * 9];
            for (int pid = 0; pid < n; pid++)
            {
                var e = sim.Economies[pid];
                int o = pid * 9;
                vals[o + 0] = e.EnergyStored;
                vals[o + 1] = e.EnergyCapacity;
                vals[o + 2] = e.EnergyIncome;
                vals[o + 3] = e.EnergyDrain;
                vals[o + 4] = e.MassStored;
                vals[o + 5] = e.MassCapacity;
                vals[o + 6] = e.MassIncome;
                vals[o + 7] = e.MassDrain;
                vals[o + 8] = e.Efficiency;
            }
            SyncEconomiesClientRpc(n, vals, NetMatchElapsed.Value, NetZombiesKilled.Value);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncEconomiesClientRpc(int count, float[] vals, float elapsed, int kills)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || vals == null) return;
            for (int pid = 0; pid < count && pid < sim.Economies.Length; pid++)
            {
                int o = pid * 9;
                if (o + 8 < vals.Length)
                    sim.Economies[pid].ApplyNetworkSnapshot(vals[o], vals[o + 1], vals[o + 2], vals[o + 3], vals[o + 4], vals[o + 5], vals[o + 6], vals[o + 7], vals[o + 8]);
            }
            GameLoop.Instance?.SyncNetworkMetrics(elapsed, kills);
        }

        private void BroadcastZombiesSnapshot()
        {
            var horde = MatchSimulation.Instance?.HordeManager;
            if (horde == null) return;
            var list = horde.ActiveZombies;
            int n = list.Count;
            var ids = new int[n];
            var kinds = new byte[n];
            var positions = new Vector3[n];
            var hpRatios = new byte[n];
            for (int i = 0; i < n; i++)
            {
                var z = list[i];
                ids[i] = z.ZombieId;
                kinds[i] = (byte)z.Kind;
                positions[i] = z.Position;
                hpRatios[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(z.Hp / Mathf.Max(1f, z.MaxHp)) * 255f);
            }
            SyncZombiesClientRpc(ids, kinds, positions, hpRatios);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncZombiesClientRpc(int[] ids, byte[] kinds, Vector3[] positions, byte[] hpRatios)
        {
            MatchSimulation.Instance?.HordeManager?.ApplyNetworkSnapshot(ids, kinds, positions, hpRatios);
        }

        private void BroadcastWorldSnapshot()
        {
            var sim = MatchSimulation.Instance;
            int bridgeMask = 0;
            for (int i = 0; i < sim.Bridges.Count && i < 31; i++)
                if (sim.Bridges[i] != null && sim.Bridges[i].IsIntact) bridgeMask |= (1 << i);

            int dCount = sim.Districts.Count;
            var dCivs = new int[dCount];
            var dEvac = new byte[dCount];
            for (int i = 0; i < dCount; i++)
            {
                dCivs[i] = sim.Districts[i].CiviliansAlive;
                dEvac[i] = sim.Districts[i].IsEvacuated ? (byte)1 : (byte)0;
            }

            int hCount = sim.Hives.Count;
            var hHps = new float[hCount];
            for (int i = 0; i < hCount; i++)
                hHps[i] = sim.Hives[i].CurrentHp;

            int evoMask = sim.EvolutionManager != null ? sim.EvolutionManager.GetActiveMask() : 0;
            float evoTime = sim.EvolutionManager != null ? sim.EvolutionManager.TimeUntilNextEvolution : 0f;
            int evoUpcoming = sim.EvolutionManager != null ? sim.EvolutionManager.GetUpcomingCatalogIndex() : -1;

            SyncWorldStateClientRpc(bridgeMask, dCivs, dEvac, hHps, evoMask, evoTime, evoUpcoming);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncWorldStateClientRpc(int bridgeMask, int[] dCivs, byte[] dEvac, float[] hHps, int evoMask, float evoTime, int evoUpcoming)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;

            for (int i = 0; i < sim.Bridges.Count && i < 31; i++)
                sim.Bridges[i]?.ApplyNetworkState((bridgeMask & (1 << i)) != 0);

            for (int i = 0; i < sim.Districts.Count && i < dCivs.Length && i < dEvac.Length; i++)
                sim.Districts[i]?.ApplyNetworkState(dCivs[i], dEvac[i] != 0);

            for (int i = 0; i < sim.Hives.Count && i < hHps.Length; i++)
                sim.Hives[i]?.ApplyNetworkState(hHps[i]);

            sim.EvolutionManager?.ApplyNetworkSnapshot(evoMask, evoTime, evoUpcoming);
        }
    }
}
