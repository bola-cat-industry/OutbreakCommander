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
    /// <summary>Befehle Client → Host sowie Meldungen und Spielende Host → Clients.</summary>
    public partial class CoopNetworkBridge
    {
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
            ulong sender = rpcParams.Receive.SenderClientId;
            int senderPid = GetPlayerIdForClient(sender);
            if (senderPid < 0 || senderPid >= MatchSimulation.Instance.ActivePlayerCount) return;
            if (!CommandValidator.AllowCommand(sender, Time.unscaledTime)) return;
            if (!CommandValidator.TryValidate(cmdType, targetIds, ref worldPos, ref formRight, out string reason))
            {
                Debug.LogWarning($"[Multiplayer] Rejected command from player {senderPid + 1}: {reason}");
                return;
            }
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

        // Breed-Evolutionen kommen über den Welt-Snapshot und lösen das Banner auf jedem Client selbst aus.
        // Hier nur die kleinen Hinweise: an alle bzw. gezielt an den Spieler, der einen Befehl gegeben hat.
        private void HandleServerGlobalNotice(string msg, Color col)
        {
            if (!IsServer || !IsSpawned) return;
            NoticeClientRpc(msg, col.r, col.g, col.b);
        }

        private void HandleServerPlayerNotice(int playerId, string msg, Color col)
        {
            if (!IsServer || !IsSpawned) return;
            for (int i = 0; i < LobbySlots.Count; i++)
            {
                if (LobbySlots[i].PlayerId != playerId) continue;
                ulong clientId = LobbySlots[i].ClientId;
                if (clientId == NetworkManager.Singleton.LocalClientId) return;
                PlayerNoticeClientRpc(msg, col.r, col.g, col.b, RpcTarget.Single(clientId, RpcTargetUse.Temp));
                return;
            }
        }

        private void HandleServerBanner(string msg, Color col)
        {
            if (!IsServer || !IsSpawned) return;
            BannerClientRpc(msg, col.r, col.g, col.b);
        }

        private void HandleServerVoice(string voiceId)
        {
            if (!IsServer || !IsSpawned) return;
            VoiceClientRpc(voiceId);
        }

        private void HandleServerMissile(StrategicMissile m)
        {
            if (!IsServer || !IsSpawned) return;
            byte kind = m.IsBreedNuke ? (byte)1 : (m.IsBreedInterceptor ? (byte)3 : (m.IsInterceptor ? (byte)2 : (byte)0));
            MissileClientRpc(m.Id, kind, m.StartPos, m.TargetPos, m.FlightDuration, m.ApexHeight, m.InterceptTargetId);
        }

        [Rpc(SendTo.NotServer)]
        private void BannerClientRpc(string msg, float r, float g, float b)
        {
            MatchSimulation.Instance?.ShowReceivedBanner(msg, new Color(r, g, b));
        }

        [Rpc(SendTo.NotServer)]
        private void VoiceClientRpc(string voiceId)
        {
            SynthAudioManager.Instance?.PlayVoice(voiceId);
        }

        [Rpc(SendTo.NotServer)]
        private void MissileClientRpc(int id, byte kind, Vector3 start, Vector3 target, float flight, float apex, int interceptTargetId)
        {
            StrategicMissileManager.Instance?.SpawnRemoteMissile(id, kind, start, target, flight, apex, interceptTargetId);
        }

        [Rpc(SendTo.NotServer)]
        private void NoticeClientRpc(string msg, float r, float g, float b)
        {
            Debug.Log($"[Multiplayer] Hinweis (alle): {msg}");
            MatchSimulation.Instance?.ShowReceivedNotice(msg, new Color(r, g, b));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PlayerNoticeClientRpc(string msg, float r, float g, float b, RpcParams rpcParams)
        {
            Debug.Log($"[Multiplayer] Hinweis (persönlich): {msg}");
            MatchSimulation.Instance?.ShowReceivedNotice(msg, new Color(r, g, b));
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
    }
}
