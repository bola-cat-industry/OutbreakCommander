using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Geplante Bauaufträge aufräumen (nur Host):
    /// - Befehl "Bauaufträge abbrechen": alle Pläne der ausgewählten Techniker verschwinden auf einmal.
    /// - Verwaiste Pläne (kein lebender Techniker des Besitzers hat sie noch in der Liste, z. B. nach Stopp
    ///   oder Tod des Technikers) werden alle 2 s entfernt, damit keine Geister herumstehen.
    /// </summary>
    public partial class MatchSimulation
    {
        private float _orphanPlanTimer = 2f;
        private readonly HashSet<UnitActor> _referencedPlans = new HashSet<UnitActor>();

        private void ExecuteCancelAllBuildOrders(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            int removed = 0;
            ForEachOwnedUnit(cmd, u => removed += u.CancelAllBuildOrders());
            NotifyPlayer(pid, removed > 0 ? $"{removed} geplante Bauaufträge abgebrochen." : "Bauaufträge abgebrochen.", Palette.CivilianAccent);
        }

        private void TickOrphanPlans(float dt)
        {
            _orphanPlanTimer -= dt;
            if (_orphanPlanTimer > 0f) return;
            _orphanPlanTimer = 2f;

            _referencedPlans.Clear();
            for (int i = 0; i < Units.Count; i++)
            {
                var b = Units[i];
                if (b == null || !b.IsAlive) continue;
                var t = b.BuildAssistTarget;
                if (t != null && t.IsPlanned && t.PlayerId == b.PlayerId) _referencedPlans.Add(t);
                foreach (var q in b.BuildQueue)
                    if (q != null && q.IsPlanned && q.PlayerId == b.PlayerId) _referencedPlans.Add(q);
            }

            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsPlanned || u.IsConstructed) continue;
                if (!_referencedPlans.Contains(u)) u.AbortUnstartedBlueprint();
            }
        }
    }
}
