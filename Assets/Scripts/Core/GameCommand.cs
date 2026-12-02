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
        AcuSelfUpgrade,
        AssistUnit,
        ReclaimNearest,
        DetonateBridge,
        RebuildBridge,
        CommanderOvercharge,
        EvacuateDistrict,
        BuildMissile,
        LaunchNuke,
        ScuttleUnit,
        RepairUnit,
        TogglePauseUnit,
        // Neue Typen nur hinten anhängen: der Wert wird als Byte übers Netz geschickt.
        AttackMove,
        Patrol,
        StopUnits,
        CancelUpgrade,
        ToggleRepeatProduction,
        ToggleAutoInterceptors,
        CancelBuildOrder,
        CancelProduction,
        ReclaimArea,
        LaunchTactical,
        ShareResources,
        GiveUnits,
        CancelAllBuildOrders,
        MoveBlueprint,   // geplantes, noch nicht begonnenes Gebäude verschieben (Shift + Klick)
        AttackTarget     // gezielter Angriffsbefehl auf Zombie/Nest/Breed-Bau (ParamInt = Ziel, siehe AttackTargetKind)
    }

    public enum AcuUpgradeType
    {
        EngineeringSuite = 0, // T1 -> T2 -> T3 Build Suite & Build Power
        HeavyWeapon = 1,      // Heavy Cannon + Splash + Cheaper Overcharge
        PersonalShield = 2    // Personal Energy Shield Dome
    }

    /// <summary>
    /// Serializable command envelope for all player actions (4-player Co-op ready).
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

        public void Submit(GameCommand cmd) => _pending.Enqueue(cmd);

        public void ProcessPending()
        {
            while (_pending.Count > 0)
            {
                var cmd = _pending.Dequeue();
                try
                {
                    CommandExecuted?.Invoke(cmd);
                }
                catch (Exception e)
                {
                    // One faulty command must never stop the simulation tick for everyone.
                    Debug.LogError($"[CommandBus] {cmd.Type} from player {cmd.PlayerId + 1} failed: {e}");
                }
            }
        }

        public void Clear() => _pending.Clear();
    }
}
