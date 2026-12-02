using System;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Economy;
using OutbreakCommander.VFX;
using OutbreakCommander.World;

namespace OutbreakCommander.Units
{
    /// <summary>Befehle einer Einheit: Bewegen, Patrouille, Bauaufträge, Assist, Reparieren, Bergen.</summary>
    public partial class UnitActor
    {
        // ---------------- Gezieltes Angriffsziel (Rechtsklick auf Zombie / Nest / Breed-Bau) ----------------

        /// <summary>Befohlenes Zombie-Ziel (nur auf dem Host gesetzt).</summary>
        public Zombies.ZombieEntity ForcedZombie { get; private set; }
        /// <summary>Befohlenes Nest oder Breed-Gebäude (nur auf dem Host gesetzt).</summary>
        public Component ForcedStructure { get; private set; }
        public bool HasForcedTarget => ForcedZombie != null || ForcedStructure != null;

        public void SetForcedTarget(Zombies.ZombieEntity zombie, Component structure)
        {
            ForcedZombie = zombie;
            ForcedStructure = structure;
            IsPatrolling = false;
            IsAttackMoving = false;
            _waypoints.Clear();
        }

        public void ClearForcedTarget()
        {
            ForcedZombie = null;
            ForcedStructure = null;
        }

        /// <summary>Zum befohlenen Ziel fahren, bis es in Reichweite ist; dann stehen bleiben und feuern.</summary>
        public void ChaseForcedTarget(Vector3 targetPos, float stopDistance)
        {
            if (Stats.IsBuilding) return;
            Vector2 d = new Vector2(targetPos.x - transform.position.x, targetPos.z - transform.position.z);
            _currentMoveTarget = d.magnitude > stopDistance ? targetPos : (Vector3?)null;
        }

        /// <summary>Wohin zuletzt gefeuert wurde (für die Ziellinie ausgewählter Einheiten, auch bei Koop-Gästen).</summary>
        public Vector3 LastAimPos { get; private set; }
        public float LastAimTime { get; private set; } = -99f;

        public void IssueMove(Vector3 target, bool queueShift, bool attackMove = false)
        {
            _walkingToBuildSite = false;
            if (!queueShift) AreaReclaimCenter = null;
            if (Stats.IsBuilding)
            {
                if (IsFactory) RallyPoint = target;
                return;
            }

            if (!queueShift)
            {
                ClearForcedTarget();
                IsPatrolling = false;
                IsAttackMoving = attackMove;
                BuildQueue.Clear();
                BuildAssistTarget = null;
                GuardAssistBuilder = null;
                RepairTarget = null;
                ReclaimTarget = null;
                _waypoints.Clear();
                _currentMoveTarget = target;
            }
            else
            {
                if (attackMove) IsAttackMoving = true;
                if (!_currentMoveTarget.HasValue && BuildAssistTarget == null && GuardAssistBuilder == null && RepairTarget == null && ReclaimTarget == null)
                    _currentMoveTarget = target;
                else
                    _waypoints.Enqueue(target);
            }
        }

        public void IssuePatrol(Vector3 dest)
        {
            if (Stats.IsBuilding)
            {
                if (IsFactory) RallyPoint = dest;
                return;
            }
            BuildQueue.Clear();
            BuildAssistTarget = null;
            GuardAssistBuilder = null;
            RepairTarget = null;
            ReclaimTarget = null;
            _waypoints.Clear();
            IsAttackMoving = true;
            IsPatrolling = true;
            PatrolPointA = transform.position;
            PatrolPointB = dest;
            _currentMoveTarget = dest;
        }

        public void StopAllOrders()
        {
            ClearForcedTarget();
            AreaReclaimCenter = null;
            IsPatrolling = false;
            IsAttackMoving = false;
            BuildQueue.Clear();
            BuildAssistTarget = null;
            _assistWasBlueprint = false;
            GuardAssistBuilder = null;
            RepairTarget = null;
            ReclaimTarget = null;
            _waypoints.Clear();
            _currentMoveTarget = null;
        }

        /// <summary>
        /// Alle Bauaufträge dieses Technikers verwerfen: geplante und noch nicht begonnene Baupläne verschwinden,
        /// angefangene Gebäude bleiben als Gerüst stehen (können weitergebaut oder recycelt werden).
        /// </summary>
        public int CancelAllBuildOrders()
        {
            int removed = 0;
            if (BuildAssistTarget != null && BuildAssistTarget.IsAlive && !BuildAssistTarget.IsConstructed)
            {
                bool wasAlive = BuildAssistTarget.IsAlive;
                BuildAssistTarget.AbortUnstartedBlueprint();
                if (wasAlive && !BuildAssistTarget.IsAlive) removed++;
            }
            foreach (var q in BuildQueue)
            {
                if (q == null || !q.IsAlive || q.IsConstructed) continue;
                q.AbortUnstartedBlueprint();
                if (!q.IsAlive) removed++;
            }
            BuildQueue.Clear();
            BuildAssistTarget = null;
            _assistWasBlueprint = false;
            if (_nanoBeam != null) _nanoBeam.enabled = false;
            return removed;
        }

        public void AbortUnstartedBlueprint()
        {
            if (IsConstructed || BuildProgress > 0.12f) return;
            if (ClaimedDeposit != null) { ClaimedDeposit.IsClaimed = false; ClaimedDeposit = null; }
            _destructionHandled = true;
            CurrentHp = 0f;
            if (_nanoBeam != null) _nanoBeam.enabled = false;
            if (_orderLine != null) _orderLine.enabled = false;
        }

        public void CancelBuildOrderAtIndex(int index)
        {
            if (index == 0)
            {
                if (BuildAssistTarget != null)
                {
                    if (!BuildAssistTarget.IsConstructed && BuildAssistTarget.BuildProgress < 0.12f)
                        BuildAssistTarget.AbortUnstartedBlueprint();
                    BuildAssistTarget = null;
                    _assistWasBlueprint = false;
                    while (BuildQueue.Count > 0 && BuildAssistTarget == null)
                    {
                        var next = BuildQueue.Dequeue();
                        if (next != null && next.IsAlive)
                        {
                            BuildAssistTarget = next;
                            _assistWasBlueprint = !next.IsConstructed;
                        }
                    }
                }
                SynthAudioManager.Instance?.PlayUiClick();
                return;
            }

            int qIdx = index - 1;
            if (qIdx < 0 || qIdx >= BuildQueue.Count) return;
            var list = new List<UnitActor>(BuildQueue);
            var removed = list[qIdx];
            list.RemoveAt(qIdx);
            BuildQueue.Clear();
            for (int i = 0; i < list.Count; i++) BuildQueue.Enqueue(list[i]);
            if (removed != null && !removed.IsConstructed && removed.BuildProgress < 0.12f)
                removed.AbortUnstartedBlueprint();
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void CancelProductionAtIndex(int index)
        {
            if (index < 0 || index >= ProductionQueue.Count) return;
            var list = new List<UnitArchetype>(ProductionQueue);
            list.RemoveAt(index);
            ProductionQueue.Clear();
            for (int i = 0; i < list.Count; i++) ProductionQueue.Enqueue(list[i]);
            if (index == 0) CurrentProductionProgress = 0f;
        }

        public void QueueBlueprint(UnitActor blueprint, bool append)
        {
            if (!Stats.CanBuild || Stats.IsBuilding || blueprint == null) return;
            if (!append)
            {
                BuildQueue.Clear();
                BuildAssistTarget = blueprint;
                _assistWasBlueprint = true;
                GuardAssistBuilder = null;
                RepairTarget = null;
                ReclaimTarget = null;
                _waypoints.Clear();
                _currentMoveTarget = null;
            }
            else
            {
                GuardAssistBuilder = null;
                if (BuildAssistTarget == null || !BuildAssistTarget.IsAlive)
                {
                    BuildAssistTarget = blueprint;
                    _assistWasBlueprint = true;
                }
                else
                {
                    BuildQueue.Enqueue(blueprint);
                }
            }
        }

        public void AssignAssist(UnitActor target, bool queueAppend = false)
        {
            if (Stats.IsBuilding || target == null || !target.IsAlive || target == this) return;

            if (IsBuilderUnit)
            {
                if (target.IsBuilderUnit)
                {
                    if (target.GuardAssistBuilder == this) target.GuardAssistBuilder = null;
                    if (queueAppend && (BuildAssistTarget != null && BuildAssistTarget.IsAlive))
                    {
                        BuildQueue.Enqueue(target);
                        return;
                    }
                    BuildQueue.Clear();
                    BuildAssistTarget = null;
                    _assistWasBlueprint = false;
                    RepairTarget = null;
                    ReclaimTarget = null;
                    _waypoints.Clear();
                    _currentMoveTarget = null;
                    IsPatrolling = false;
                    GuardAssistBuilder = target;
                    return;
                }

                if (target.IsConstructed && !target.IsFactory && !target.IsUpgrading && !target.IsMissileBuilding && target.CurrentHp < target.MaxHp - 0.5f)
                {
                    AssignRepair(target, queueAppend);
                    return;
                }

                if (queueAppend && BuildAssistTarget != null && BuildAssistTarget.IsAlive)
                {
                    BuildQueue.Enqueue(target);
                    return;
                }

                BuildQueue.Clear();
                GuardAssistBuilder = null;
                RepairTarget = null;
                ReclaimTarget = null;
                BuildAssistTarget = target;
                _assistWasBlueprint = !target.IsConstructed;
                _waypoints.Clear();
                _currentMoveTarget = null;
                IsPatrolling = false;
            }
            else
            {
                // Mobile combat units can Guard any friendly unit and follow/escort it!
                IsPatrolling = false;
                IsAttackMoving = true;
                _waypoints.Clear();
                _currentMoveTarget = null;
                GuardAssistBuilder = target;
            }
        }

        public void AssignRepair(UnitActor target, bool queueAppend = false)
        {
            if (!IsBuilderUnit || target == null || !target.IsAlive) return;
            if (!queueAppend)
            {
                BuildQueue.Clear();
                BuildAssistTarget = null;
                GuardAssistBuilder = null;
                ReclaimTarget = null;
                _waypoints.Clear();
                _currentMoveTarget = null;
                IsPatrolling = false;
            }
            RepairTarget = target;
        }

        /// <summary>Bereich, in dem der Techniker nacheinander alles einsammelt (null = kein Bereichsauftrag).</summary>
        public Vector3? AreaReclaimCenter { get; private set; }
        public float AreaReclaimRadius { get; private set; }

        /// <summary>Alles in einem Kreis nacheinander einsammeln (Bäume, Steine, Wracks).</summary>
        public void AssignAreaReclaim(Vector3 center, float radius)
        {
            if (!IsBuilderUnit) return;
            BuildQueue.Clear();
            BuildAssistTarget = null;
            GuardAssistBuilder = null;
            RepairTarget = null;
            ReclaimTarget = null;
            IsPatrolling = false;
            _waypoints.Clear();
            _currentMoveTarget = null;
            AreaReclaimCenter = center;
            AreaReclaimRadius = Mathf.Clamp(radius, 6f, 90f);
        }

        /// <summary>
        /// Jeden Schritt: im Bereichsauftrag das nächste Objekt wählen; auf Patrouille Masse in der Nähe
        /// automatisch mitnehmen und danach weiterlaufen. Wird von TickUnit aufgerufen (nur Host).
        /// </summary>
        private void TickAutoReclaim(Func<Vector3, Vector3, float, ReclaimableProp> findInArea)
        {
            if (!IsBuilderUnit || findInArea == null || BuildAssistTarget != null || RepairTarget != null) return;
            bool needTarget = ReclaimTarget == null || ReclaimTarget.IsDepleted;
            if (!needTarget) return;

            if (AreaReclaimCenter.HasValue)
            {
                ReclaimTarget = findInArea(transform.position, AreaReclaimCenter.Value, AreaReclaimRadius);
                if (ReclaimTarget == null) AreaReclaimCenter = null; // Bereich leer
                return;
            }

            if (IsPatrolling)
            {
                ReclaimTarget = findInArea(transform.position, transform.position, 16f);
                // nach dem Einsammeln die Patrouille fortsetzen
                if (ReclaimTarget == null && !_currentMoveTarget.HasValue)
                {
                    float dA = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(PatrolPointA.x, PatrolPointA.z));
                    float dB = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(PatrolPointB.x, PatrolPointB.z));
                    _currentMoveTarget = dA < dB ? PatrolPointB : PatrolPointA;
                }
            }
        }

        public void AssignReclaim(ReclaimableProp prop, bool queueAppend = false)
        {
            AreaReclaimCenter = null;
            if (!Stats.CanBuild || Stats.IsBuilding || prop == null || prop.IsDepleted) return;
            if (queueAppend && BuildAssistTarget != null && BuildAssistTarget.IsAlive)
            {
                ReclaimTarget = prop; // Will harvest right after current build finishes!
                return;
            }
            BuildQueue.Clear();
            BuildAssistTarget = null;
            GuardAssistBuilder = null;
            RepairTarget = null;
            ReclaimTarget = prop;
            _waypoints.Clear();
            _currentMoveTarget = null;
        }

        public UnitActor ResolveEffectiveBuildBeamTarget()
        {
            if (!IsAlive || !IsConstructed || !CanNanoBeam || IsUpgrading || IsPaused)
                return null;
            if (BuildAssistTarget != null && BuildAssistTarget.IsAlive)
                return BuildAssistTarget;

            var cur = GuardAssistBuilder;
            for (int hop = 0; hop < 4 && cur != null; hop++)
            {
                if (!cur.IsAlive || cur == this) break;
                if (cur.IsUpgrading) return cur;
                if (cur.BuildAssistTarget != null && cur.BuildAssistTarget.IsAlive)
                    return cur.BuildAssistTarget;
                cur = cur.GuardAssistBuilder;
            }
            return null;
        }

        private ReclaimableProp ResolveEffectiveReclaimTarget()
        {
            if (!IsAlive || !IsConstructed || !IsBuilderUnit || IsUpgrading || IsPaused)
                return null;
            if (ReclaimTarget != null && !ReclaimTarget.IsDepleted)
                return ReclaimTarget;

            var cur = GuardAssistBuilder;
            for (int hop = 0; hop < 4 && cur != null; hop++)
            {
                if (!cur.IsAlive || cur == this) break;
                if (cur.ReclaimTarget != null && !cur.ReclaimTarget.IsDepleted)
                    return cur.ReclaimTarget;
                cur = cur.GuardAssistBuilder;
            }
            return null;
        }

        private UnitActor ResolveEffectiveRepairTarget()
        {
            if (!IsAlive || !IsConstructed || !CanNanoBeam || IsUpgrading || IsPaused)
                return null;
            if (RepairTarget != null && RepairTarget.IsAlive && RepairTarget.CurrentHp < RepairTarget.MaxHp - 0.5f)
                return RepairTarget;

            var cur = GuardAssistBuilder;
            for (int hop = 0; hop < 4 && cur != null; hop++)
            {
                if (!cur.IsAlive || cur == this) break;
                if (cur.RepairTarget != null && cur.RepairTarget.IsAlive && cur.RepairTarget.CurrentHp < cur.RepairTarget.MaxHp - 0.5f)
                    return cur.RepairTarget;
                if (cur.CurrentHp < cur.MaxHp - 0.5f)
                    return cur;
                cur = cur.GuardAssistBuilder;
            }
            return null;
        }

        public void ApplyRepair(float hpAmount)
        {
            if (!IsAlive || hpAmount <= 0f || CurrentHp >= MaxHp) return;
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + hpAmount);
            UpdateHealthBar();
        }

        public bool IsActivelyBeamingTarget(UnitActor target)
        {
            if (!IsAlive || !IsConstructed || target == null || !target.IsAlive || IsPaused)
                return false;
            var resolved = ResolveEffectiveBuildBeamTarget();
            if (resolved != target) return false;
            float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(target.transform.position.x, target.transform.position.z));
            float range = IsEngineeringStation ? 36f : NanoBuildRange;
            return d <= range + target.Stats.Radius;
        }
    }
}
