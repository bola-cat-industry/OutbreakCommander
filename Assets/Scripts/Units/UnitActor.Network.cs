using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Economy;
using OutbreakCommander.VFX;
using OutbreakCommander.World;

namespace OutbreakCommander.Units
{
    /// <summary>
    /// Übernahme des vom Host gesendeten Zustands auf Clients. Neben Position und Leben wird auch der
    /// Befehls-Zustand übertragen (Bauziel, Warteschlangen, Wege, Fortschritte), damit Clients
    /// Bau-Strahlen, Befehlslinien, Fortschrittsbalken und Fabrik-Warteschlangen sehen.
    /// </summary>
    public partial class UnitActor
    {
        [Flags]
        private enum NetOrderFlags : ushort
        {
            None = 0,
            BuildAssist = 1 << 0,
            Guard = 1 << 1,
            Repair = 1 << 2,
            BuildQueue = 1 << 3,
            Reclaim = 1 << 4,
            Rally = 1 << 5,
            Patrol = 1 << 6,
            Move = 1 << 7,
            Waypoints = 1 << 8,
            AttackMove = 1 << 9,
            ProductionQueue = 1 << 10,
            Upgrade = 1 << 11,
            Production = 1 << 12,
            Missiles = 1 << 13
        }

        private const int NetMaxListEntries = 12;

        // Auf dem Client: IDs aus dem Snapshot, aufgelöst erst wenn alle Einheiten des Snapshots existieren
        private int _netBuildAssistId;
        private int _netGuardId;
        private int _netRepairId;
        private readonly List<int> _netBuildQueueIds = new List<int>(NetMaxListEntries);
        private Vector3? _netReclaimPos;

        /// <summary>Host: Befehls-Zustand anhängen. Untätige Einheiten kosten nur 2 Bytes.</summary>
        public void WriteNetworkOrders(BinaryWriter bw)
        {
            var f = NetOrderFlags.None;
            if (BuildAssistTarget != null && BuildAssistTarget.IsAlive) f |= NetOrderFlags.BuildAssist;
            if (GuardAssistBuilder != null && GuardAssistBuilder.IsAlive) f |= NetOrderFlags.Guard;
            if (RepairTarget != null && RepairTarget.IsAlive) f |= NetOrderFlags.Repair;
            if (BuildQueue.Count > 0) f |= NetOrderFlags.BuildQueue;
            if (ReclaimTarget != null && !ReclaimTarget.IsDepleted) f |= NetOrderFlags.Reclaim;
            if (IsFactory && IsConstructed) f |= NetOrderFlags.Rally;
            if (IsPatrolling) f |= NetOrderFlags.Patrol;
            if (_currentMoveTarget.HasValue) f |= NetOrderFlags.Move;
            if (_waypoints.Count > 0) f |= NetOrderFlags.Waypoints;
            if (IsAttackMoving) f |= NetOrderFlags.AttackMove;
            if (ProductionQueue.Count > 0) f |= NetOrderFlags.ProductionQueue;
            if (IsUpgrading) f |= NetOrderFlags.Upgrade;
            if (IsFactory && ProductionQueue.Count > 0) f |= NetOrderFlags.Production;
            if (IsMissileBuilding && QueuedMissiles > 0) f |= NetOrderFlags.Missiles;

            bw.Write((ushort)f);
            if ((f & NetOrderFlags.BuildAssist) != 0) bw.Write(BuildAssistTarget.UnitId);
            if ((f & NetOrderFlags.Guard) != 0) bw.Write(GuardAssistBuilder.UnitId);
            if ((f & NetOrderFlags.Repair) != 0) bw.Write(RepairTarget.UnitId);
            if ((f & NetOrderFlags.BuildQueue) != 0)
            {
                int n = Mathf.Min(BuildQueue.Count, NetMaxListEntries);
                bw.Write((byte)n);
                int k = 0;
                foreach (var q in BuildQueue)
                {
                    if (k++ >= n) break;
                    bw.Write(q != null ? q.UnitId : 0);
                }
            }
            if ((f & NetOrderFlags.Reclaim) != 0) WriteVec(bw, ReclaimTarget.transform.position);
            if ((f & NetOrderFlags.Rally) != 0) WriteVec(bw, RallyPoint);
            if ((f & NetOrderFlags.Patrol) != 0) { WriteVec(bw, PatrolPointA); WriteVec(bw, PatrolPointB); }
            if ((f & NetOrderFlags.Move) != 0) WriteVec(bw, _currentMoveTarget.Value);
            if ((f & NetOrderFlags.Waypoints) != 0)
            {
                int n = Mathf.Min(_waypoints.Count, NetMaxListEntries);
                bw.Write((byte)n);
                int k = 0;
                foreach (var wp in _waypoints)
                {
                    if (k++ >= n) break;
                    WriteVec(bw, wp);
                }
            }
            if ((f & NetOrderFlags.ProductionQueue) != 0)
            {
                int n = Mathf.Min(ProductionQueue.Count, NetMaxListEntries);
                bw.Write((byte)n);
                int k = 0;
                foreach (var a in ProductionQueue)
                {
                    if (k++ >= n) break;
                    bw.Write((ushort)a);
                }
            }
            if ((f & NetOrderFlags.Upgrade) != 0)
            {
                bw.Write(UpgradeProgress);
                bw.Write(PendingAcuUpgrade.HasValue ? (byte)PendingAcuUpgrade.Value : (byte)255);
            }
            if ((f & NetOrderFlags.Production) != 0) bw.Write(CurrentProductionProgress);
            if ((f & NetOrderFlags.Missiles) != 0)
            {
                bw.Write((byte)Mathf.Clamp(QueuedMissiles, 0, 255));
                bw.Write(MissileBuildProgress);
            }
        }

        /// <summary>Client: Befehls-Zustand lesen. Verweise auf andere Einheiten erst in <see cref="ResolveNetworkOrderRefs"/>.</summary>
        public void ReadNetworkOrders(BinaryReader br)
        {
            var f = (NetOrderFlags)br.ReadUInt16();
            _netBuildAssistId = (f & NetOrderFlags.BuildAssist) != 0 ? br.ReadInt32() : 0;
            _netGuardId = (f & NetOrderFlags.Guard) != 0 ? br.ReadInt32() : 0;
            _netRepairId = (f & NetOrderFlags.Repair) != 0 ? br.ReadInt32() : 0;
            _netBuildQueueIds.Clear();
            if ((f & NetOrderFlags.BuildQueue) != 0)
            {
                int n = br.ReadByte();
                for (int i = 0; i < n; i++) _netBuildQueueIds.Add(br.ReadInt32());
            }
            _netReclaimPos = (f & NetOrderFlags.Reclaim) != 0 ? ReadVec(br) : (Vector3?)null;
            if ((f & NetOrderFlags.Rally) != 0) RallyPoint = ReadVec(br);
            IsPatrolling = (f & NetOrderFlags.Patrol) != 0;
            if (IsPatrolling) { PatrolPointA = ReadVec(br); PatrolPointB = ReadVec(br); }
            _currentMoveTarget = (f & NetOrderFlags.Move) != 0 ? ReadVec(br) : (Vector3?)null;
            _waypoints.Clear();
            if ((f & NetOrderFlags.Waypoints) != 0)
            {
                int n = br.ReadByte();
                for (int i = 0; i < n; i++) _waypoints.Enqueue(ReadVec(br));
            }
            IsAttackMoving = (f & NetOrderFlags.AttackMove) != 0;
            ProductionQueue.Clear();
            if ((f & NetOrderFlags.ProductionQueue) != 0)
            {
                int n = br.ReadByte();
                for (int i = 0; i < n; i++) ProductionQueue.Enqueue((UnitArchetype)br.ReadUInt16());
            }
            if ((f & NetOrderFlags.Upgrade) != 0)
            {
                UpgradeProgress = br.ReadSingle();
                byte acu = br.ReadByte();
                PendingAcuUpgrade = acu == 255 ? (AcuUpgradeType?)null : (AcuUpgradeType)acu;
            }
            else
            {
                UpgradeProgress = 0f;
                PendingAcuUpgrade = null;
            }
            CurrentProductionProgress = (f & NetOrderFlags.Production) != 0 ? br.ReadSingle() : 0f;
            if ((f & NetOrderFlags.Missiles) != 0)
            {
                QueuedMissiles = br.ReadByte();
                MissileBuildProgress = br.ReadSingle();
            }
            else
            {
                QueuedMissiles = 0;
                MissileBuildProgress = 0f;
            }
        }

        /// <summary>Client: IDs aus dem Snapshot in Einheiten-Verweise umwandeln.</summary>
        public void ResolveNetworkOrderRefs(Func<int, UnitActor> findUnit, Func<Vector3, ReclaimableProp> findReclaim)
        {
            BuildAssistTarget = _netBuildAssistId != 0 ? findUnit(_netBuildAssistId) : null;
            GuardAssistBuilder = _netGuardId != 0 ? findUnit(_netGuardId) : null;
            RepairTarget = _netRepairId != 0 ? findUnit(_netRepairId) : null;
            BuildQueue.Clear();
            for (int i = 0; i < _netBuildQueueIds.Count; i++)
            {
                var q = findUnit(_netBuildQueueIds[i]);
                if (q != null) BuildQueue.Enqueue(q);
            }
            ReclaimTarget = _netReclaimPos.HasValue ? findReclaim(_netReclaimPos.Value) : null;
        }

        /// <summary>
        /// Client: Bau-/Reparatur-/Berge-Strahl und Befehlslinie zeichnen. Auf dem Host erledigt das TickUnit;
        /// hier dieselbe Logik, aber ohne Spielwirkung (kein Bauen, Heilen oder Bergen).
        /// </summary>
        public void TickClientVisuals()
        {
            if (!IsAlive) return;
            UpdateClientNanoBeam();
            UpdateOrderLine();
        }

        private void UpdateClientNanoBeam()
        {
            if (_nanoBeam == null) return;
            if (IsUpgrading || IsPaused)
            {
                _nanoBeam.enabled = false;
                return;
            }

            float range = IsEngineeringStation ? 36f : NanoBuildRange;
            var build = ResolveEffectiveBuildBeamTarget();
            var repair = build == null ? ResolveEffectiveRepairTarget() : null;
            var reclaim = build == null && repair == null ? ResolveEffectiveReclaimTarget() : null;

            if (build != null && Dist2D(build.transform.position) <= range + build.Stats.Radius)
                DrawBeam(build.transform.position + Vector3.up * 1.6f, Faction.AccentColor, Palette.NanoBeam);
            else if (repair != null && Dist2D(repair.transform.position) <= range + repair.Stats.Radius)
                DrawBeam(repair.transform.position + Vector3.up * 1.6f, Palette.CivilianAccent, Palette.PlayerPrimary);
            else if (reclaim != null && Dist2D(reclaim.transform.position) <= NanoBuildRange)
                DrawBeam(reclaim.transform.position + Vector3.up * 1.2f, Palette.CivilianAccent, Palette.AlloyAccent);
            else
                _nanoBeam.enabled = false;
        }

        private void DrawBeam(Vector3 end, Color startColor, Color endColor)
        {
            _nanoBeam.enabled = true;
            _nanoBeam.startColor = startColor;
            _nanoBeam.endColor = endColor;
            _nanoBeam.SetPosition(0, GetMuzzlePosition());
            _nanoBeam.SetPosition(1, end);
        }

        private float Dist2D(Vector3 p)
        {
            return Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(p.x, p.z));
        }

        /// <summary>Für Diagnose (-netdebug): sind Strahl bzw. Befehlslinie gerade sichtbar?</summary>
        public bool IsNanoBeamVisible => _nanoBeam != null && _nanoBeam.enabled;
        public bool IsOrderLineVisible => _orderLine != null && _orderLine.enabled;

        private static void WriteVec(BinaryWriter bw, Vector3 v)
        {
            bw.Write(v.x);
            bw.Write(v.y);
            bw.Write(v.z);
        }

        private static Vector3 ReadVec(BinaryReader br)
        {
            return new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }

        public void ApplyNetworkState(
            Vector3 targetPos, float yawDeg, float hp, float maxHp,
            float shield, float maxShield, float buildProg,
            bool constructed, bool upgrading, bool paused, bool repeatProd,
            int upgradeTier, int missileCount, bool shieldsPowered)
        {
            MaxHp = Mathf.Max(1f, maxHp);
            CurrentHp = Mathf.Max(0f, hp);
            MaxShield = Mathf.Max(0f, maxShield);
            CurrentShield = Mathf.Max(0f, shield);
            BuildProgress = Mathf.Clamp01(buildProg);
            IsConstructed = constructed;
            IsUpgrading = upgrading;
            IsPaused = paused;
            RepeatProduction = repeatProd;
            UpgradeTier = Mathf.Clamp(upgradeTier, 1, 3);
            if (Archetype == UnitArchetype.Commander) AcuEngineeringTier = UpgradeTier;
            MissileCount = missileCount;

            if (Stats.IsBuilding)
                transform.position = targetPos;
            else
                transform.position = Vector3.Lerp(transform.position, targetPos, 0.45f);

            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            UpdateBuildScale();
            UpdateHealthBar();

            if (_shieldVisual != null)
                _shieldVisual.gameObject.SetActive(IsConstructed && MaxShield > 0f && CurrentShield > 10f && shieldsPowered);
            if (_strategicIcon != null && StrategicCameraController.Instance != null)
                _strategicIcon.gameObject.SetActive(StrategicCameraController.Instance.IsStrategicIconMode);
        }
    }
}
