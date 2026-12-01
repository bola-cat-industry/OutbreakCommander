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
    }
}
