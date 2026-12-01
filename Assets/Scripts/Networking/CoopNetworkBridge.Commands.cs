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
