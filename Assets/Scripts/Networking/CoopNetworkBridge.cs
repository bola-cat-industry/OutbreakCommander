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
        /// <summary>Gast hat auf BEREIT gedrückt. Der Host ist immer bereit.</summary>
        public bool IsReady;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref FactionId);
            serializer.SerializeValue(ref PlayerName);
            serializer.SerializeValue(ref IsHost);
            serializer.SerializeValue(ref StartSpot);
            serializer.SerializeValue(ref IsReady);
        }

        public bool Equals(LobbySlot other)
        {
            return ClientId == other.ClientId
                && PlayerId == other.PlayerId
                && FactionId == other.FactionId
                && StartSpot == other.StartSpot
                && PlayerName.Equals(other.PlayerName)
                && IsHost == other.IsHost
                && IsReady == other.IsReady;
        }
    }

    /// <summary>
    /// Authoritative NGO 2.14 NetworkBehaviour synchronizing 4-player Co-op lobbies,
    /// deterministic commands, streaming economy, units, zombie horde snapshots, and world state.
    /// </summary>
    public partial class CoopNetworkBridge : NetworkBehaviour
    {
        public static CoopNetworkBridge Instance { get; private set; }

        public readonly NetworkVariable<int> NetMatchPhase = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> NetDifficulty = new NetworkVariable<int>((int)Difficulty.Normal);
        public readonly NetworkVariable<int> NetOutbreakRegionIndex = new NetworkVariable<int>(4);
        /// <summary>Vom Host gewählte Karte (Index in MapLibrary). Clients bauen die Welt bei Änderung neu.</summary>
        public readonly NetworkVariable<int> NetMapIndex = new NetworkVariable<int>(0);
        /// <summary>Nebel des Krieges, vom Host in der Lobby gewählt.</summary>
        public readonly NetworkVariable<bool> NetFogOfWar = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<float> NetMatchElapsed = new NetworkVariable<float>(0f);
        public readonly NetworkVariable<int> NetZombiesKilled = new NetworkVariable<int>(0);
        public readonly NetworkVariable<FixedString128Bytes> NetEndReason = new NetworkVariable<FixedString128Bytes>();

        public NetworkList<LobbySlot> LobbySlots { get; private set; }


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
                MatchSimulation.Instance.GlobalNotice += HandleServerGlobalNotice;
                MatchSimulation.Instance.GlobalBanner += HandleServerBanner;
                MatchSimulation.Instance.VoiceToAll += HandleServerVoice;
                if (StrategicMissileManager.Instance != null) StrategicMissileManager.Instance.MissileLaunched += HandleServerMissile;
                MatchSimulation.Instance.RemotePlayerNotice += HandleServerPlayerNotice;
            }

            if (GameLoop.Instance != null)
                GameLoop.Instance.StateChanged += HandleServerGameStateChanged;

            NetMapIndex.OnValueChanged += OnNetMapChanged;

            if (IsServer)
            {
                MatchSimulation.Instance.IsNetworkClientOnly = false;
                NetMatchPhase.Value = 0;
                NetDifficulty.Value = (int)DifficultySettings.Selected;
                NetMapIndex.Value = MapLibrary.CurrentIndex;
                NetFogOfWar.Value = GameSettings.FogOfWar;
                LobbySlots.Clear();
                AddSlotForClient(NetworkManager.Singleton.LocalClientId, (byte)FactionDefinitions.SelectedFaction, isHost: true);

                NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
            }
            else if (IsClient)
            {
                MatchSimulation.Instance.IsNetworkClientOnly = true;
                if (NetMapIndex.Value != MapLibrary.CurrentIndex) BattlefieldBootstrap.Instance?.LoadMap(NetMapIndex.Value);
                RequestFactionServerRpc((byte)FactionDefinitions.SelectedFaction);
                if (GameSettings.HasCustomName) RequestNameServerRpc(new FixedString32Bytes(GameSettings.PlayerName));
                RequestStartSpotServerRpc((byte)StartLocations.Clamp(StartLocations.SelectedIndex));
            }
        }

        private void OnNetMapChanged(int previous, int current)
        {
            if (!IsServer && current != MapLibrary.CurrentIndex) BattlefieldBootstrap.Instance?.LoadMap(current);
        }

        public override void OnNetworkDespawn()
        {
            NetMapIndex.OnValueChanged -= OnNetMapChanged;
            if (MatchSimulation.Instance != null)
            {
                MatchSimulation.Instance.NetworkCommandSubmitted -= HandleLocalNetworkCommand;
                MatchSimulation.Instance.GlobalNotice -= HandleServerGlobalNotice;
                MatchSimulation.Instance.GlobalBanner -= HandleServerBanner;
                MatchSimulation.Instance.VoiceToAll -= HandleServerVoice;
                if (StrategicMissileManager.Instance != null) StrategicMissileManager.Instance.MissileLaunched -= HandleServerMissile;
                MatchSimulation.Instance.RemotePlayerNotice -= HandleServerPlayerNotice;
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

    }
}
