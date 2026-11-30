using System;
using System.Collections.Generic;
using UnityEngine;

namespace OutbreakCommander.Core
{
    public enum CommandType
    {
        MoveUnits,
        AttackPosition,
        BuildStructure,
        QueueUnit,
        UpgradeStructure,
        DetonateBridge,
        RebuildBridge,
        CommanderOvercharge,
        EvacuateDistrict
    }

    /// <summary>
    /// Serializable command envelope for all player actions.
    /// Currently executed locally for Player 0; directly networkable via Unity Netcode / Relay for 4-player Co-op.
    /// </summary>
    [Serializable]
    public struct GameCommand
    {
        public int PlayerId;
        public CommandType Type;
        public int[] TargetIds;
        public Vector3 WorldPosition;
        public Vector3 FormationRight;
        public int ParamInt;
        public bool QueueShift;
    }

    public sealed class CommandBus
    {
        private readonly Queue<GameCommand> _pending = new Queue<GameCommand>();
        public event Action<GameCommand> CommandExecuted;

        public void Submit(GameCommand cmd)
        {
            _pending.Enqueue(cmd);
        }

        public void ProcessPending()
        {
            while (_pending.Count > 0)
            {
                var cmd = _pending.Dequeue();
                CommandExecuted?.Invoke(cmd);
            }
        }

        public void Clear()
        {
            _pending.Clear();
        }
    }
}
