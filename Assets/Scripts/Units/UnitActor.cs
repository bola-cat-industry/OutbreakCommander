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
    /// <summary>
    /// Authentic Supreme Commander Unit & Structure Actor:
    /// - Real BuildPower & BuilderTier (T1/T2/T3 Engineers & ACU)
    /// - Physical Blueprint construction queue & Assist (NO self-building without a builder!)
    /// - Reclaim beam for harvesting 3D Forest Trees & Mass Rocks
    /// - Streaming Factory / Mass Extractor / Turret self-upgrades (T1 -> T2 -> T3)
    /// - 3 ACU Self-Upgrade Enhancements (Engineering Suite T2/T3, Heavy Weapon, Personal Shield)
    /// - Real 3D Terrain height conformance & Energy-Stall Shield shutdown
    /// </summary>
    public class UnitActor : MonoBehaviour
    {
        public int UnitId { get; private set; }
        public int PlayerId { get; private set; }
        public FactionConfig Faction { get; private set; }
        public UnitArchetype Archetype { get; private set; }
        public UnitStats Stats { get; private set; }
        public int UpgradeTier { get; private set; } = 1;

        // ACU Self-Upgrade state
        public int AcuEngineeringTier { get; private set; } = 1; // 1 -> 2 -> 3
        public bool AcuHasHeavyWeapon { get; private set; }
        public bool AcuHasPersonalShield { get; private set; }

        // Live streaming upgrade state (for Factories, Extractors, Turrets, and ACU!)
        public bool IsUpgrading { get; private set; }
        public float UpgradeProgress { get; private set; }
        public float UpgradeWorkTotal { get; private set; }
        public float UpgradeEnergyCost { get; private set; }
        public float UpgradeMassCost { get; private set; }
        public AcuUpgradeType? PendingAcuUpgrade { get; private set; }

        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public float MaxShield { get; private set; }
        public float CurrentShield { get; private set; }
        public bool IsAlive => CurrentHp > 0f;

        public bool IsConstructed { get; private set; }
        public float BuildProgress { get; private set; }
        public AlloyDeposit ClaimedDeposit { get; set; }

        public bool IsSelected { get; private set; }
        public float EmpDisabledTimer { get; set; }

        // Full SupCom Adjacency bonuses computed each tick
        public int AdjacentMassStorages { get; set; }
        public int AdjacentEnergyStorages { get; set; }
        public float EnergyDrainDiscount { get; set; } = 1f;
        public float MassDrainDiscount { get; set; } = 1f;
        public float FireRateAdjacencyBonus { get; set; } = 1f;
        public float LastEcoEfficiency { get; set; } = 1f;

        public bool IsPowerGenerator =>
            Archetype == UnitArchetype.PowerGenerator ||
            Archetype == UnitArchetype.PowerGeneratorT2 ||
            Archetype == UnitArchetype.PowerGeneratorT3 ||
            Archetype == UnitArchetype.SolarParagonCore;

        public bool IsMassFabricator =>
            Archetype == UnitArchetype.MassFabricatorT1 ||
            Archetype == UnitArchetype.MassFabricatorT2 ||
            Archetype == UnitArchetype.MassFabricatorT3;

        public bool IsEngineeringStation =>
            Archetype == UnitArchetype.NanoHiveStation;

        public bool CanNanoBeam => Stats.CanBuild && (!Stats.IsBuilding || IsEngineeringStation);

        public bool IsAreaShieldGenerator =>
            Archetype == UnitArchetype.ShieldGenerator ||
            Archetype == UnitArchetype.ShieldGeneratorT3 ||
            Archetype == UnitArchetype.MobileShieldT2 ||
            Archetype == UnitArchetype.ShieldBoatT2;

        public float AreaShieldRadius =>
            Archetype == UnitArchetype.ShieldGeneratorT3 || (Archetype == UnitArchetype.ShieldGenerator && UpgradeTier >= 3) ? 42f
            : (Archetype == UnitArchetype.ShieldGenerator ? 26f
            : (Archetype == UnitArchetype.ShieldBoatT2 ? 24f
            : (Archetype == UnitArchetype.MobileShieldT2 ? 18f : 0f)));

        // Veterancy
        public int KillCount { get; private set; }
        public int VeteranRank { get; private set; }

        // SupCom Engineer / ACU Build Queue, Assist, Guard, Repair & Reclaim
        public readonly Queue<UnitActor> BuildQueue = new Queue<UnitActor>();
        public UnitActor BuildAssistTarget { get; set; }
        public UnitActor GuardAssistBuilder { get; set; }
        public UnitActor RepairTarget { get; set; }
        public ReclaimableProp ReclaimTarget { get; set; }
        public bool IsPaused { get; set; }
        public bool IsBuilderUnit => Stats.CanBuild && !Stats.IsBuilding;
        public int ActiveBuildOrderCount => (BuildAssistTarget != null && BuildAssistTarget.IsAlive ? 1 : 0) + BuildQueue.Count;
        public const float NanoBuildRange = 28f;
        private LineRenderer _nanoBeam;
        private bool _assistWasBlueprint;

        // Strategic Missile Silo / Anti-Nuke state
        public bool IsNukeSilo => Archetype == UnitArchetype.NukeSilo;
        public bool IsAntiNuke => Archetype == UnitArchetype.AntiNukeDefense;
        public bool IsMissileBuilding => IsNukeSilo || IsAntiNuke;
        public int MissileCount { get; private set; }
        public int MaxMissiles => IsNukeSilo ? 2 : (IsAntiNuke ? 4 : 0);
        public int QueuedMissiles { get; private set; }
        public float MissileBuildProgress { get; private set; }
        public bool AutoBuildInterceptors { get; set; } = true;

        public void GetMissileCosts(out float energyCost, out float massCost, out float workTotal)
        {
            if (IsNukeSilo)
            {
                energyCost = 60000f;
                massCost = 4500f;
                workTotal = 420f;
            }
            else
            {
                energyCost = 24000f;
                massCost = 1800f;
                workTotal = 220f;
            }
        }

        public void QueueMissileBuild()
        {
            if (!IsMissileBuilding || !IsConstructed) return;
            if (MissileCount + QueuedMissiles < MaxMissiles)
                QueuedMissiles++;
        }

        public void CancelMissileBuild()
        {
            if (QueuedMissiles > 0)
            {
                QueuedMissiles--;
                if (QueuedMissiles == 0) MissileBuildProgress = 0f;
            }
        }

        public bool ConsumeMissile()
        {
            if (MissileCount <= 0) return false;
            MissileCount--;
            return true;
        }

        public void GrantTestMissile()
        {
            if (IsMissileBuilding && MissileCount < MaxMissiles) MissileCount++;
        }

        // Factory Production Queue
        public readonly Queue<UnitArchetype> ProductionQueue = new Queue<UnitArchetype>();
        public float CurrentProductionProgress { get; private set; }
        public bool RepeatProduction { get; set; }
        public Vector3 RallyPoint { get; set; }

        private readonly Queue<Vector3> _waypoints = new Queue<Vector3>();
        private Vector3? _currentMoveTarget;
        private float _attackTimer;
        private float _bobPhase;

        public bool IsAttackMoving { get; set; }
        public bool IsPatrolling { get; private set; }
        public Vector3 PatrolPointA { get; private set; }
        public Vector3 PatrolPointB { get; private set; }
        public Vector3? CurrentMoveTarget => _currentMoveTarget;
        public IReadOnlyCollection<Vector3> Waypoints => _waypoints;

        private LineRenderer _orderLine;
        private readonly List<Vector3> _orderLinePoints = new List<Vector3>(16);

        private Transform _modelRoot;
        private Transform _turretRoot;
        private Transform _shieldVisual;
        private Transform _selectionRing;
        private Transform _strategicIcon;
        private Transform _hpBarFill;

        public bool CanCrossWater =>
            Stats.IsAir || Stats.IsNaval || Stats.IsAmphibious ||
            (!Stats.IsBuilding && Faction.GroundUnitsHoverWater);

        public bool IsFactory =>
            Archetype == UnitArchetype.LandFactory ||
            Archetype == UnitArchetype.AirFactory ||
            Archetype == UnitArchetype.NavalShipyard ||
            Archetype == UnitArchetype.SupportCommandGate;

        public int EffectiveBuilderTier => Archetype == UnitArchetype.Commander ? AcuEngineeringTier : Stats.BuilderTier;

        public float EffectiveBuildPower
        {
            get
            {
                if (Archetype == UnitArchetype.Commander)
                {
                    float bp = AcuEngineeringTier == 3 ? 42f : (AcuEngineeringTier == 2 ? 22f : 10f);
                    return bp * Faction.BuildSpeedMultiplier;
                }
                if (IsFactory)
                {
                    float mult = UpgradeTier == 3 ? 2.6f : (UpgradeTier == 2 ? 1.7f : 1.0f);
                    return Stats.BuildPower * mult * Faction.BuildSpeedMultiplier;
                }
                return Stats.BuildPower * Faction.BuildSpeedMultiplier;
            }
        }

        public bool IsIdleEngineer =>
            Stats.CanBuild && !Stats.IsBuilding && IsAlive && IsConstructed &&
            BuildAssistTarget == null && GuardAssistBuilder == null && RepairTarget == null && BuildQueue.Count == 0 && ReclaimTarget == null && !_currentMoveTarget.HasValue && !IsPatrolling;

        public bool IsIdleFactory =>
            IsFactory && IsAlive && IsConstructed && !IsUpgrading && ProductionQueue.Count == 0;

        public bool TryGetActiveProgress(float economyEfficiency, out float ratio, out string label, out float secondsRemaining)
        {
            float eff = Mathf.Max(0.08f, economyEfficiency);
            if (!IsConstructed)
            {
                ratio = Mathf.Clamp01(BuildProgress);
                float remWork = Mathf.Max(0f, (1f - ratio) * Stats.BuildTime);
                secondsRemaining = remWork / (10f * eff);
                label = $"BAU {Mathf.RoundToInt(ratio * 100f)}%";
                return true;
            }
            if (IsUpgrading)
            {
                ratio = Mathf.Clamp01(UpgradeProgress);
                float remWork = Mathf.Max(0f, (1f - ratio) * UpgradeWorkTotal);
                float bp = Mathf.Max(4f, EffectiveBuildPower);
                secondsRemaining = remWork / (bp * eff);
                label = PendingAcuUpgrade.HasValue ? $"ACU UPGRADE {Mathf.RoundToInt(ratio * 100f)}%" : $"UPGRADE T{UpgradeTier + 1} {Mathf.RoundToInt(ratio * 100f)}%";
                return true;
            }
            if (IsFactory && ProductionQueue.Count > 0)
            {
                var nextType = ProductionQueue.Peek();
                var nextStats = UnitDefinitions.Get(nextType);
                ratio = Mathf.Clamp01(CurrentProductionProgress);
                float remWork = Mathf.Max(0f, (1f - ratio) * nextStats.BuildTime);
                float bp = Mathf.Max(5f, EffectiveBuildPower);
                secondsRemaining = remWork / (bp * eff);
                label = $"{nextStats.DisplayName} ({Mathf.RoundToInt(ratio * 100f)}%)";
                return true;
            }
            if (IsMissileBuilding && IsConstructed && QueuedMissiles > 0 && MissileCount < MaxMissiles)
            {
                GetMissileCosts(out _, out _, out float work);
                ratio = Mathf.Clamp01(MissileBuildProgress);
                float remWork = Mathf.Max(0f, (1f - ratio) * work);
                float bp = Mathf.Max(10f, EffectiveBuildPower);
                secondsRemaining = remWork / (bp * eff);
                label = IsNukeSilo ? $"NUKE-RAKETE ({Mathf.RoundToInt(ratio * 100f)}%)" : $"ABFANGR. ({Mathf.RoundToInt(ratio * 100f)}%)";
                return true;
            }
            ratio = 0f;
            label = string.Empty;
            secondsRemaining = 0f;
            return false;
        }

        public void Initialize(int unitId, int playerId, UnitArchetype archetype, FactionConfig faction, Vector3 position, bool startConstructed)
        {
            UnitId = unitId;
            PlayerId = playerId;
            Faction = faction;
            Archetype = archetype;
            Stats = UnitDefinitions.Get(archetype);
            UpgradeTier = Stats.TechTier;

            MaxHp = Stats.MaxHp * faction.HpMultiplier;
            MaxShield = Stats.MaxShield * faction.ShieldMultiplier;
            IsConstructed = startConstructed;
            BuildProgress = startConstructed ? 1f : 0.03f;
            CurrentHp = startConstructed ? MaxHp : MaxHp * 0.12f;
            CurrentShield = startConstructed ? MaxShield : 0f;

            transform.position = position;
            RallyPoint = position + new Vector3(14f, 0f, 0f);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);

            var built = UnitMeshFactory.BuildUnitVisuals(transform, archetype, faction);
            _modelRoot = built.ModelRoot;
            _turretRoot = built.TurretRoot;
            _shieldVisual = built.ShieldVisual;
            _selectionRing = built.SelectionRing;
            _strategicIcon = built.StrategicIcon;
            _hpBarFill = built.HealthBarFill;

            if (CanNanoBeam)
            {
                var beamGo = new GameObject("NanoLatheBeam");
                beamGo.transform.SetParent(transform, false);
                _nanoBeam = beamGo.AddComponent<LineRenderer>();
                _nanoBeam.positionCount = 2;
                _nanoBeam.useWorldSpace = true;
                _nanoBeam.startWidth = 0.32f;
                _nanoBeam.endWidth = 0.14f;
                _nanoBeam.sharedMaterial = MaterialLibrary.GetParticleMaterial("NanoBeam", Palette.NanoBeam);
                _nanoBeam.startColor = faction.AccentColor;
                _nanoBeam.endColor = Palette.NanoBeam;
                _nanoBeam.enabled = false;
            }

            var orderGo = new GameObject("OrderLine");
            orderGo.transform.SetParent(transform, false);
            _orderLine = orderGo.AddComponent<LineRenderer>();
            _orderLine.useWorldSpace = true;
            _orderLine.startWidth = 0.45f;
            _orderLine.endWidth = 0.45f;
            _orderLine.sharedMaterial = MaterialLibrary.GetParticleMaterial("OrderLineMat", Palette.SelectionRing);
            _orderLine.enabled = false;

            var col = gameObject.AddComponent<CapsuleCollider>();
            col.radius = Mathf.Max(1.4f, Stats.Radius);
            col.height = Stats.IsAir ? 10f : 4.6f;
            col.center = new Vector3(0f, Stats.IsAir ? 5f : 2.0f, 0f);

            UpdateBuildScale();
            UpdateHealthBar();
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (_selectionRing != null) _selectionRing.gameObject.SetActive(selected);
        }

        public void IssueMove(Vector3 target, bool queueShift, bool attackMove = false)
        {
            if (Stats.IsBuilding)
            {
                if (IsFactory) RallyPoint = target;
                return;
            }

            if (!queueShift)
            {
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

        public void AssignReclaim(ReclaimableProp prop, bool queueAppend = false)
        {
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

        public bool IsDefenseTurret =>
            Archetype == UnitArchetype.DefenseTurret ||
            Archetype == UnitArchetype.AntiAirTurret ||
            Archetype == UnitArchetype.TorpedoLauncher ||
            Archetype == UnitArchetype.HeavyDefenseT2 ||
            Archetype == UnitArchetype.FlakTurretT2 ||
            Archetype == UnitArchetype.TorpedoDefenseT2 ||
            Archetype == UnitArchetype.ArtilleryT2 ||
            Archetype == UnitArchetype.HeavyArtilleryT3 ||
            Archetype == UnitArchetype.TacticalMissileLauncher ||
            Archetype == UnitArchetype.SamLauncherT3 ||
            Archetype == UnitArchetype.RavagerBunker ||
            Archetype == UnitArchetype.SolarAegisTower ||
            Archetype == UnitArchetype.ExpArtillery ||
            Archetype == UnitArchetype.ExpNovaxCenter ||
            Archetype == UnitArchetype.ExpScathisArty;

        public bool CanUpgradeTier()
        {
            if (!IsConstructed || IsUpgrading || UpgradeTier >= 3) return false;
            return Archetype == UnitArchetype.AlloyExtractor
                || IsFactory
                || IsDefenseTurret
                || Archetype == UnitArchetype.ShieldGenerator;
        }

        public void GetTierUpgradeCosts(out float energyCost, out float massCost, out float workTotal)
        {
            if (Archetype == UnitArchetype.AlloyExtractor)
            {
                energyCost = UpgradeTier == 1 ? 3600f : 18000f;
                massCost = UpgradeTier == 1 ? 450f : 2200f;
                workTotal = UpgradeTier == 1 ? 140f : 380f;
            }
            else if (IsFactory)
            {
                energyCost = UpgradeTier == 1 ? 4800f : 19000f;
                massCost = UpgradeTier == 1 ? 650f : 2400f;
                workTotal = UpgradeTier == 1 ? 180f : 420f;
            }
            else
            {
                energyCost = UpgradeTier == 1 ? 2600f : 8500f;
                massCost = UpgradeTier == 1 ? 360f : 1100f;
                workTotal = UpgradeTier == 1 ? 110f : 240f;
            }
        }

        public bool StartStructureTierUpgrade()
        {
            if (!CanUpgradeTier()) return false;
            GetTierUpgradeCosts(out float e, out float m, out float w);
            IsUpgrading = true;
            UpgradeProgress = 0f;
            UpgradeEnergyCost = e;
            UpgradeMassCost = m;
            UpgradeWorkTotal = w;
            PendingAcuUpgrade = null;
            return true;
        }

        public bool CanStartAcuUpgrade(AcuUpgradeType type, out float eCost, out float mCost, out float work)
        {
            eCost = 0f; mCost = 0f; work = 120f;
            if (Archetype != UnitArchetype.Commander || !IsConstructed || IsUpgrading) return false;
            switch (type)
            {
                case AcuUpgradeType.EngineeringSuite:
                    if (AcuEngineeringTier >= 3) return false;
                    eCost = AcuEngineeringTier == 1 ? 5500f : 18000f;
                    mCost = AcuEngineeringTier == 1 ? 650f : 2200f;
                    work = AcuEngineeringTier == 1 ? 150f : 340f;
                    return true;
                case AcuUpgradeType.HeavyWeapon:
                    if (AcuHasHeavyWeapon) return false;
                    eCost = 6200f; mCost = 750f; work = 160f;
                    return true;
                case AcuUpgradeType.PersonalShield:
                    if (AcuHasPersonalShield) return false;
                    eCost = 7500f; mCost = 850f; work = 180f;
                    return true;
            }
            return false;
        }

        public bool StartAcuUpgrade(AcuUpgradeType type)
        {
            if (!CanStartAcuUpgrade(type, out float e, out float m, out float w)) return false;
            IsUpgrading = true;
            UpgradeProgress = 0f;
            UpgradeEnergyCost = e;
            UpgradeMassCost = m;
            UpgradeWorkTotal = w;
            PendingAcuUpgrade = type;
            _currentMoveTarget = null;
            BuildAssistTarget = null;
            GuardAssistBuilder = null;
            RepairTarget = null;
            return true;
        }

        public bool CancelUpgrade()
        {
            if (!IsUpgrading) return false;
            IsUpgrading = false;
            UpgradeProgress = 0f;
            PendingAcuUpgrade = null;
            SynthAudioManager.Instance?.PlayUiClick();
            return true;
        }

        public bool AdvanceSelfUpgrade(float dt, float totalBuildPower, float ecoEfficiency)
        {
            if (!IsUpgrading) return false;
            float delta = (totalBuildPower * dt / Mathf.Max(1f, UpgradeWorkTotal)) * ecoEfficiency;
            UpgradeProgress = Mathf.Clamp01(UpgradeProgress + delta);
            if (UpgradeProgress >= 1f)
            {
                IsUpgrading = false;
                UpgradeProgress = 0f;
                if (PendingAcuUpgrade.HasValue)
                {
                    var up = PendingAcuUpgrade.Value;
                    PendingAcuUpgrade = null;
                    if (up == AcuUpgradeType.EngineeringSuite)
                    {
                        AcuEngineeringTier++;
                        SpawnTechTierRing(AcuEngineeringTier);
                    }
                    else if (up == AcuUpgradeType.HeavyWeapon) AcuHasHeavyWeapon = true;
                    else if (up == AcuUpgradeType.PersonalShield)
                    {
                        AcuHasPersonalShield = true;
                        MaxShield = 2200f * Faction.ShieldMultiplier;
                        CurrentShield = MaxShield;
                    }
                }
                else
                {
                    UpgradeTier++;
                    MaxHp *= 1.5f;
                    CurrentHp = MaxHp;
                    if (Archetype == UnitArchetype.ShieldGenerator && UpgradeTier >= 3)
                    {
                        MaxShield = 5500f * Faction.ShieldMultiplier;
                        CurrentShield = MaxShield;
                        if (_shieldVisual != null) _shieldVisual.localScale = Vector3.one * 84f;
                    }
                    if (_modelRoot != null) _modelRoot.localScale *= 1.08f;
                    SpawnTechTierRing(UpgradeTier);
                }

                CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position, Faction.AccentColor);
                SynthAudioManager.Instance?.PlayMilestoneSting(true);
                UpdateHealthBar();
                return true;
            }
            return false;
        }

        private void SpawnTechTierRing(int tier)
        {
            if (_modelRoot == null) return;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(ring.GetComponent<Collider>());
            ring.name = $"TechRing_T{tier}";
            ring.transform.SetParent(_modelRoot, false);
            ring.transform.localPosition = new Vector3(0f, tier == 3 ? 4.8f : 3.6f, 0f);
            float r = Mathf.Max(2.2f, Stats.Radius * 1.45f);
            ring.transform.localScale = new Vector3(r, 0.14f, r);
            Color col = tier >= 3 ? Palette.PlayerPrimary : Palette.EnergyAccent;
            ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit($"TechRingMat_T{tier}", col, 0.7f, 0.2f, col, 2.5f);
        }

        public void AdvanceConstruction(float dt, float totalBuildPower, float ecoEfficiency)
        {
            if (IsConstructed || totalBuildPower <= 0.01f) return;
            float delta = (totalBuildPower * dt / Mathf.Max(1f, Stats.BuildTime)) * ecoEfficiency;
            BuildProgress = Mathf.Clamp01(BuildProgress + delta);
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + MaxHp * delta);
            UpdateBuildScale();

            if (BuildProgress >= 1f)
            {
                IsConstructed = true;
                CurrentHp = MaxHp;
                CurrentShield = MaxShield;
                UpdateBuildScale();
                SynthAudioManager.Instance?.PlayBuildComplete();
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, Faction.AccentColor, 14, 7f, 0.8f);
            }
        }

        public void RegisterKill()
        {
            KillCount++;
            int nextRank = Mathf.Min(5, KillCount / 5);
            if (nextRank > VeteranRank)
            {
                VeteranRank = nextRank;
                float hpBoost = MaxHp * 0.12f;
                MaxHp += hpBoost;
                CurrentHp = Mathf.Min(MaxHp, CurrentHp + hpBoost * 2f);
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 2.5f, Palette.EnergyAccent, 10, 6f, 0.6f);
                UpdateHealthBar();
            }
        }

        public float EffectiveEnergyIncome
        {
            get
            {
                if (!IsConstructed) return 0f;
                float baseInc = Stats.EnergyIncome * Faction.EnergyIncomeMultiplier;
                if (IsPowerGenerator)
                {
                    float adjBonus = 1f + Mathf.Min(4, AdjacentEnergyStorages) * 0.125f; // up to +50% Energy!
                    return baseInc * adjBonus;
                }
                return baseInc;
            }
        }

        public float EffectiveMassIncome
        {
            get
            {
                if (!IsConstructed) return 0f;
                if (Archetype == UnitArchetype.AlloyExtractor)
                {
                    float tierBase = UpgradeTier switch { 2 => 6.5f, 3 => 19.0f, _ => 2.5f };
                    float adjBonus = 1f + Mathf.Min(4, AdjacentMassStorages) * 0.125f; // up to +50% Mass!
                    return tierBase * adjBonus;
                }
                if (IsMassFabricator)
                {
                    if (IsPaused || LastEcoEfficiency < 0.45f) return 0f;
                    float adjBonus = 1f + Mathf.Min(4, AdjacentMassStorages) * 0.125f;
                    return Stats.AlloyIncome * adjBonus * LastEcoEfficiency;
                }
                return Stats.AlloyIncome;
            }
        }

        public float EffectiveEnergyUpkeep
        {
            get
            {
                if (!IsConstructed) return 0f;
                if (Archetype == UnitArchetype.AlloyExtractor)
                    return UpgradeTier switch { 2 => 9f, 3 => 54f, _ => 2f };
                if (IsMassFabricator && IsPaused)
                    return 0f;
                return Stats.EnergyUpkeep * EnergyDrainDiscount;
            }
        }

        public float EffectiveAttackDamage =>
            Stats.AttackDamage
            * (IsDefenseTurret ? (1f + (UpgradeTier - 1) * 0.65f) * Faction.TurretDamageMultiplier : 1f)
            * (Archetype == UnitArchetype.Commander && AcuHasHeavyWeapon ? 1.65f : 1f)
            * (1f + VeteranRank * 0.10f);

        public float EffectiveAttackRange =>
            (Stats.AttackRange
            + (IsDefenseTurret ? (UpgradeTier - 1) * 8f : 0f)
            + (Archetype == UnitArchetype.Commander && AcuHasHeavyWeapon ? 12f : 0f))
            * Faction.WeaponRangeMultiplier;

        public float EffectiveSplashRadius =>
            Stats.SplashRadius + (Archetype == UnitArchetype.Commander && AcuHasHeavyWeapon ? 3.5f : 0f);

        public float EffectiveMoveSpeed => Stats.MoveSpeed * Faction.MoveSpeedMultiplier;

        private bool _destructionHandled;

        public float InvestedMassEstimate
        {
            get
            {
                float m = Stats.AlloyCost * Mathf.Clamp01(BuildProgress);
                if (UpgradeTier >= 2)
                {
                    if (Archetype == UnitArchetype.AlloyExtractor)
                        m += UpgradeTier >= 3 ? (450f + 2200f) : 450f;
                    else if (IsFactory)
                        m += UpgradeTier >= 3 ? (650f + 2400f) : 650f;
                    else
                        m += UpgradeTier >= 3 ? (360f + 1100f) : 360f;
                }
                if (IsUpgrading)
                    m += UpgradeMassCost * Mathf.Clamp01(UpgradeProgress);
                return m;
            }
        }

        public void Scuttle()
        {
            if (!IsAlive || Archetype == UnitArchetype.Commander) return;
            CurrentHp = 0f;
            UpdateHealthBar();
            HandleDestruction();
        }

        public void TakeDamage(float dmg)
        {
            if (!IsAlive || dmg <= 0f) return;

            // True SupCom Area Shield Dome Absorption: nearby Shield Generators absorb hits first!
            if (!IsAreaShieldGenerator && OutbreakCommander.Gameplay.MatchSimulation.Instance != null)
            {
                var allUnits = OutbreakCommander.Gameplay.MatchSimulation.Instance.Units;
                for (int i = 0; i < allUnits.Count && dmg > 0f; i++)
                {
                    var s = allUnits[i];
                    if (s == null || !s.IsAlive || !s.IsConstructed || s.PlayerId != PlayerId || !s.IsAreaShieldGenerator) continue;
                    if (s.CurrentShield <= 1f || s.EmpDisabledTimer > 0f) continue;
                    float rad = s.AreaShieldRadius;
                    Vector2 d2 = new Vector2(transform.position.x - s.transform.position.x, transform.position.z - s.transform.position.z);
                    if (d2.sqrMagnitude <= rad * rad)
                    {
                        float absorbed = Mathf.Min(s.CurrentShield, dmg);
                        s.CurrentShield -= absorbed;
                        dmg -= absorbed;
                        CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 2.2f, Palette.PlayerPrimary, 4, 4f, 0.3f);
                    }
                }
            }

            if (dmg > 0f && CurrentShield > 0f && EmpDisabledTimer <= 0f)
            {
                float absorbed = Mathf.Min(CurrentShield, dmg);
                CurrentShield -= absorbed;
                dmg -= absorbed;
            }
            if (dmg > 0f) CurrentHp = Mathf.Max(0f, CurrentHp - dmg);
            UpdateHealthBar();

            if (CurrentHp <= 0f)
                HandleDestruction();
        }

        private void HandleDestruction()
        {
            if (_destructionHandled) return;
            _destructionHandled = true;

            if (ClaimedDeposit != null) ClaimedDeposit.IsClaimed = false;

            float invested = InvestedMassEstimate;
            if (Archetype != UnitArchetype.Commander && invested >= 10f && OutbreakCommander.Gameplay.MatchSimulation.Instance != null)
            {
                float reclaimMass = Mathf.Round(invested * 0.60f);
                SpawnUnitWreckage(transform.position, Stats.Radius, reclaimMass);
            }

            CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, Palette.AlloyAccent, 18, 11f, 1.1f);
            SynthAudioManager.Instance?.PlayExplosion(Archetype == UnitArchetype.Commander || Stats.IsExperimental ? 1f : 0.45f);
            if (Archetype == UnitArchetype.Commander || Stats.IsExperimental)
                StrategicCameraController.Instance?.TriggerShake(1.8f);
        }

        private static void SpawnUnitWreckage(Vector3 pos, float unitRadius, float reclaimMass)
        {
            var sim = OutbreakCommander.Gameplay.MatchSimulation.Instance;
            if (sim == null || reclaimMass < 1f) return;

            var root = new GameObject($"Wreckage_{reclaimMass:0}M");
            float s = Mathf.Clamp(unitRadius * 0.85f, 1.1f, 3.6f);
            float groundY = sim.MapGrid.SampleSurfaceY(pos, sim.MapGrid.IsNavigableWater(pos));
            root.transform.position = new Vector3(pos.x, groundY + 0.45f, pos.z);
            root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            var wreckMat = MaterialLibrary.GetLit("BuildingWreckMat", Palette.Hex("#4B5361"), 0.35f, 0.5f, Palette.AlloyAccent, 0.35f);

            var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(baseSlab.GetComponent<Collider>());
            baseSlab.transform.SetParent(root.transform, false);
            baseSlab.transform.localScale = new Vector3(s * 1.35f, s * 0.42f, s * 1.15f);
            baseSlab.GetComponent<Renderer>().sharedMaterial = wreckMat;

            var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shard.GetComponent<Collider>());
            shard.transform.SetParent(root.transform, false);
            shard.transform.localPosition = new Vector3(s * 0.18f, s * 0.28f, -s * 0.1f);
            shard.transform.localRotation = Quaternion.Euler(18f, 28f, -14f);
            shard.transform.localScale = new Vector3(s * 0.72f, s * 0.52f, s * 0.88f);
            shard.GetComponent<Renderer>().sharedMaterial = wreckMat;

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(s * 1.4f, s * 0.8f, s * 1.2f);

            var prop = root.AddComponent<ReclaimableProp>();
            prop.Initialize(ReclaimKind.Wreckage, reclaimMass, 0f);
            sim.Reclaimables.Add(prop);
        }

        public void ApplyEmpDisruption(float seconds)
        {
            EmpDisabledTimer = Mathf.Max(EmpDisabledTimer, seconds);
            CurrentShield *= 0.4f;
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

        public void TickUnit(
            float dt,
            MapGrid grid,
            PlayerEconomy eco,
            float assistFactoryBuildPower,
            out bool spawnProducedUnit,
            out UnitArchetype producedArchetype,
            float speedBonus)
        {
            spawnProducedUnit = false;
            producedArchetype = UnitArchetype.RifleSquad;

            if (!IsAlive) return;

            if (EmpDisabledTimer > 0f) EmpDisabledTimer = Mathf.Max(0f, EmpDisabledTimer - dt);

            // Shields collapse when Energy Stalled (true SupCom Energy Stall!)
            bool shieldsPowered = eco != null && eco.ShieldsPowered && EmpDisabledTimer <= 0f;
            if (IsConstructed)
            {
                if (MaxShield > 0f)
                {
                    if (shieldsPowered && CurrentShield < MaxShield)
                        CurrentShield = Mathf.Min(MaxShield, CurrentShield + (MaxShield * 0.06f) * dt);
                    else if (!shieldsPowered)
                        CurrentShield = Mathf.Max(0f, CurrentShield - MaxShield * 0.45f * dt);
                }

                float regen = (Archetype == UnitArchetype.Commander ? 22f : 0f)
                    + (Faction.HasNanoSelfRepair ? MaxHp * 0.015f : 0f)
                    + (VeteranRank * 4f);
                if (regen > 0f && CurrentHp < MaxHp)
                {
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + regen * dt);
                    UpdateHealthBar();
                }
            }

            if (_shieldVisual != null)
                _shieldVisual.gameObject.SetActive(IsConstructed && MaxShield > 0f && CurrentShield > 10f && shieldsPowered);

            if (_strategicIcon != null && StrategicCameraController.Instance != null)
                _strategicIcon.gameObject.SetActive(StrategicCameraController.Instance.IsStrategicIconMode);

            // Idle animations
            _bobPhase += dt * 2.8f;
            if (IsConstructed && _modelRoot != null)
            {
                if (Stats.IsAir)
                {
                    float baseY = Archetype == UnitArchetype.ExpValkyrie ? 11.5f
                        : (Archetype == UnitArchetype.AirSuperiorityT3 ? 9.8f
                        : (Archetype == UnitArchetype.HeavyGunshipT3 ? 9.6f
                        : (Archetype == UnitArchetype.PlasmaBomber ? 9.5f
                        : (Archetype == UnitArchetype.FighterBomberT2 || Archetype == UnitArchetype.TorpedoBomberT2 ? 8.7f
                        : (Archetype == UnitArchetype.AirScoutT1 ? 8.5f
                        : (Archetype == UnitArchetype.T1Bomber ? 8.2f : 8.0f))))));
                    _modelRoot.localPosition = new Vector3(0f, baseY + Mathf.Sin(_bobPhase) * 0.35f, 0f);
                }
                else if (Stats.IsNaval)
                {
                    float subOffset = (Archetype == UnitArchetype.AttackSubmarineT1 || Archetype == UnitArchetype.MissileSubT3) ? -0.52f : -0.25f;
                    _modelRoot.localPosition = new Vector3(0f, subOffset + Mathf.Sin(_bobPhase * 0.7f) * 0.14f, 0f);
                }
                else if (Archetype == UnitArchetype.AlloyExtractor && _turretRoot != null)
                {
                    _turretRoot.Rotate(0f, (65f * UpgradeTier) * dt, 0f, Space.Self);
                }
                else if ((Archetype == UnitArchetype.BioScanner || Archetype == UnitArchetype.NanoHiveStation || Archetype == UnitArchetype.OmniRadarT3) && _turretRoot != null)
                {
                    _turretRoot.Rotate(0f, 52f * dt, 0f, Space.Self);
                }
            }

            // Prune stale Guard / Repair references
            if (GuardAssistBuilder != null && !GuardAssistBuilder.IsAlive)
                GuardAssistBuilder = null;
            if (RepairTarget != null && (!RepairTarget.IsAlive || RepairTarget.CurrentHp >= RepairTarget.MaxHp - 0.5f))
                RepairTarget = null;

            // Advance build queue if current target finished or died (blueprints for Factories/Silos ALWAYS advance on completion!)
            bool buildDone = BuildAssistTarget != null && (!BuildAssistTarget.IsAlive
                || (BuildAssistTarget.IsConstructed && (_assistWasBlueprint || (!BuildAssistTarget.IsFactory && !BuildAssistTarget.IsUpgrading && !BuildAssistTarget.IsMissileBuilding))));
            if (buildDone)
            {
                BuildAssistTarget = null;
                _assistWasBlueprint = false;
                while (BuildQueue.Count > 0 && BuildAssistTarget == null && GuardAssistBuilder == null)
                {
                    var next = BuildQueue.Dequeue();
                    if (next == null || !next.IsAlive) continue;
                    if (next.IsBuilderUnit) GuardAssistBuilder = next;
                    else if (!next.IsConstructed || next.IsFactory || next.IsUpgrading || next.IsMissileBuilding)
                    {
                        BuildAssistTarget = next;
                        _assistWasBlueprint = !next.IsConstructed;
                    }
                }
            }

            // Autonomous Helix T2 Nano-Hive Engineering Station: auto-assists nearest blueprint/factory/upgrade or repairs within 36m!
            if (IsEngineeringStation && IsConstructed && !IsPaused && OutbreakCommander.Gameplay.MatchSimulation.Instance != null)
            {
                const float stationRange = 36f;
                if (BuildAssistTarget != null)
                {
                    float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(BuildAssistTarget.transform.position.x, BuildAssistTarget.transform.position.z));
                    bool stillWork = BuildAssistTarget.IsAlive && (!BuildAssistTarget.IsConstructed || BuildAssistTarget.IsUpgrading || (BuildAssistTarget.IsFactory && BuildAssistTarget.ProductionQueue.Count > 0) || (BuildAssistTarget.IsMissileBuilding && BuildAssistTarget.QueuedMissiles > 0));
                    if (!stillWork || d > stationRange + BuildAssistTarget.Stats.Radius) BuildAssistTarget = null;
                }
                if (RepairTarget != null)
                {
                    float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(RepairTarget.transform.position.x, RepairTarget.transform.position.z));
                    if (!RepairTarget.IsAlive || RepairTarget.CurrentHp >= RepairTarget.MaxHp - 0.5f || d > stationRange + RepairTarget.Stats.Radius) RepairTarget = null;
                }

                if (BuildAssistTarget == null)
                {
                    var all = OutbreakCommander.Gameplay.MatchSimulation.Instance.Units;
                    float bestSqr = float.MaxValue;
                    UnitActor bestBuild = null;
                    UnitActor bestRepair = null;
                    float bestRepSqr = float.MaxValue;
                    for (int k = 0; k < all.Count; k++)
                    {
                        var c = all[k];
                        if (c == null || !c.IsAlive || c == this || c.PlayerId != PlayerId) continue;
                        float lim = stationRange + c.Stats.Radius;
                        float dSqr = (new Vector2(c.transform.position.x - transform.position.x, c.transform.position.z - transform.position.z)).sqrMagnitude;
                        if (dSqr > lim * lim) continue;
                        bool needsBuild = !c.IsConstructed || c.IsUpgrading || (c.IsFactory && c.ProductionQueue.Count > 0) || (c.IsMissileBuilding && c.QueuedMissiles > 0);
                        if (needsBuild && dSqr < bestSqr) { bestSqr = dSqr; bestBuild = c; }
                        else if (c.CurrentHp < c.MaxHp - 0.5f && dSqr < bestRepSqr) { bestRepSqr = dSqr; bestRepair = c; }
                    }
                    if (bestBuild != null) { BuildAssistTarget = bestBuild; _assistWasBlueprint = !bestBuild.IsConstructed; RepairTarget = null; }
                    else if (RepairTarget == null && bestRepair != null) RepairTarget = bestRepair;
                }
            }

            // Engineer / ACU / Nano-Station Nano-Beam (Build / Assist / Repair / Reclaim / Guard)
            if (_nanoBeam != null && !IsUpgrading && !IsPaused)
            {
                float beamRange = IsEngineeringStation ? 36f : NanoBuildRange;
                var effectiveBuild = ResolveEffectiveBuildBeamTarget();
                var effectiveRepair = ResolveEffectiveRepairTarget();
                var effectiveReclaim = ResolveEffectiveReclaimTarget();

                if (effectiveBuild != null)
                {
                    float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(effectiveBuild.transform.position.x, effectiveBuild.transform.position.z));
                    if (d <= beamRange + effectiveBuild.Stats.Radius)
                    {
                        _currentMoveTarget = null;
                        _nanoBeam.enabled = true;
                        _nanoBeam.startColor = Faction.AccentColor;
                        _nanoBeam.endColor = Palette.NanoBeam;
                        _nanoBeam.SetPosition(0, GetMuzzlePosition());
                        _nanoBeam.SetPosition(1, effectiveBuild.transform.position + Vector3.up * 1.6f);
                    }
                    else if (!Stats.IsBuilding)
                    {
                        _nanoBeam.enabled = false;
                        _currentMoveTarget = effectiveBuild.transform.position;
                    }
                }
                else if (effectiveRepair != null)
                {
                    float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(effectiveRepair.transform.position.x, effectiveRepair.transform.position.z));
                    if (d <= beamRange + effectiveRepair.Stats.Radius)
                    {
                        _currentMoveTarget = null;
                        _nanoBeam.enabled = true;
                        _nanoBeam.startColor = Palette.CivilianAccent;
                        _nanoBeam.endColor = Palette.PlayerPrimary;
                        _nanoBeam.SetPosition(0, GetMuzzlePosition());
                        _nanoBeam.SetPosition(1, effectiveRepair.transform.position + Vector3.up * 1.6f);
                        float heal = EffectiveBuildPower * 6f * dt * (eco != null ? eco.Efficiency : 1f);
                        effectiveRepair.ApplyRepair(heal);
                    }
                    else if (!Stats.IsBuilding)
                    {
                        _nanoBeam.enabled = false;
                        _currentMoveTarget = effectiveRepair.transform.position;
                    }
                }
                else if (effectiveReclaim != null)
                {
                    float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(effectiveReclaim.transform.position.x, effectiveReclaim.transform.position.z));
                    if (d <= NanoBuildRange)
                    {
                        _currentMoveTarget = null;
                        _nanoBeam.enabled = true;
                        _nanoBeam.startColor = Palette.CivilianAccent;
                        _nanoBeam.endColor = Palette.AlloyAccent;
                        _nanoBeam.SetPosition(0, GetMuzzlePosition());
                        _nanoBeam.SetPosition(1, effectiveReclaim.transform.position + Vector3.up * 1.2f);
                        effectiveReclaim.Harvest(EffectiveBuildPower, dt, out float mGain, out float eGain);
                        eco?.AddReclaim(eGain, mGain);
                        if (effectiveReclaim == ReclaimTarget && ReclaimTarget.IsDepleted) ReclaimTarget = null;
                    }
                    else
                    {
                        _nanoBeam.enabled = false;
                        _currentMoveTarget = effectiveReclaim.transform.position;
                    }
                }
                else
                {
                    _nanoBeam.enabled = false;
                    if (GuardAssistBuilder != null)
                    {
                        float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(GuardAssistBuilder.transform.position.x, GuardAssistBuilder.transform.position.z));
                        if (d > 7.5f + GuardAssistBuilder.Stats.Radius) _currentMoveTarget = GuardAssistBuilder.transform.position;
                        else if (d <= 5.5f + GuardAssistBuilder.Stats.Radius) _currentMoveTarget = null;
                    }
                }
            }
            else if (_nanoBeam != null)
            {
                _nanoBeam.enabled = false;
            }
            else if (!IsBuilderUnit && !Stats.IsBuilding && GuardAssistBuilder != null && GuardAssistBuilder.IsAlive)
            {
                float d = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(GuardAssistBuilder.transform.position.x, GuardAssistBuilder.transform.position.z));
                if (d > 9f + GuardAssistBuilder.Stats.Radius)
                {
                    _currentMoveTarget = GuardAssistBuilder.transform.position;
                    IsAttackMoving = true;
                }
                else
                {
                    _currentMoveTarget = null;
                }
            }

            // Factory production (paused while factory is upgrading or manually paused with [Z]!)
            if (IsConstructed && IsFactory && !IsUpgrading && !IsPaused && ProductionQueue.Count > 0)
            {
                var nextType = ProductionQueue.Peek();
                var nextStats = UnitDefinitions.Get(nextType);
                float totalBP = EffectiveBuildPower + assistFactoryBuildPower;
                CurrentProductionProgress += (totalBP * dt / Mathf.Max(1f, nextStats.BuildTime)) * (eco != null ? eco.Efficiency : 1f) * (1f + speedBonus);
                if (CurrentProductionProgress >= 1f)
                {
                    CurrentProductionProgress = 0f;
                    producedArchetype = ProductionQueue.Dequeue();
                    if (RepeatProduction) ProductionQueue.Enqueue(producedArchetype);
                    spawnProducedUnit = true;
                }
            }

            // Strategic Missile / Anti-Nuke Interceptor fabrication (respects [Z] Pause!)
            if (IsConstructed && IsMissileBuilding && !IsPaused)
            {
                if (IsAntiNuke && AutoBuildInterceptors && QueuedMissiles == 0 && MissileCount < MaxMissiles)
                    QueuedMissiles = 1;

                if (QueuedMissiles > 0 && MissileCount < MaxMissiles)
                {
                    GetMissileCosts(out _, out _, out float work);
                    float totalBP = EffectiveBuildPower + assistFactoryBuildPower;
                    MissileBuildProgress += (totalBP * dt / Mathf.Max(1f, work)) * (eco != null ? eco.Efficiency : 1f);
                    if (MissileBuildProgress >= 1f)
                    {
                        MissileBuildProgress = 0f;
                        QueuedMissiles--;
                        MissileCount++;
                        SynthAudioManager.Instance?.PlayBuildComplete();
                        CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 3.5f,
                            IsNukeSilo ? Palette.UiDanger : Palette.PlayerPrimary, 10, 6f, 0.7f);
                    }
                }
            }

            // Movement with 3D Terrain height conformance
            if (IsConstructed && !Stats.IsBuilding && !IsUpgrading && _currentMoveTarget.HasValue)
            {
                Vector3 target = _currentMoveTarget.Value;
                Vector3 toTarget = new Vector3(target.x - transform.position.x, 0f, target.z - transform.position.z);
                float dist = toTarget.magnitude;

                if (dist <= 2.2f)
                {
                    if (_waypoints.Count > 0) _currentMoveTarget = _waypoints.Dequeue();
                    else if (IsPatrolling)
                    {
                        // Flip between PatrolPointA and PatrolPointB continuously!
                        float dA = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(PatrolPointA.x, PatrolPointA.z));
                        _currentMoveTarget = dA < 5f ? PatrolPointB : PatrolPointA;
                    }
                    else _currentMoveTarget = null;
                }
                else
                {
                    Vector3 dir = toTarget / dist;
                    Vector3 candidate = transform.position + dir * (EffectiveMoveSpeed * dt);
                    candidate.y = grid.SampleSurfaceY(candidate, Stats.IsNaval);

                    if (CanMoveTo(grid, candidate))
                    {
                        transform.position = candidate;
                    }
                    else
                    {
                        Vector3 slideX = transform.position + new Vector3(dir.x, 0f, 0f) * (EffectiveMoveSpeed * dt);
                        slideX.y = grid.SampleSurfaceY(slideX, Stats.IsNaval);
                        Vector3 slideZ = transform.position + new Vector3(0f, 0f, dir.z) * (EffectiveMoveSpeed * dt);
                        slideZ.y = grid.SampleSurfaceY(slideZ, Stats.IsNaval);
                        if (CanMoveTo(grid, slideZ)) transform.position = slideZ;
                        else if (CanMoveTo(grid, slideX)) transform.position = slideX;
                    }

                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 8.5f));
                }
            }

            if (_attackTimer > 0f) _attackTimer -= dt;
            UpdateOrderLine();
        }

        private void UpdateOrderLine()
        {
            if (_orderLine == null) return;
            bool showAllOrders = OutbreakCommander.Gameplay.RtsPlayerController.IsShiftHeld;
            bool hasPersistentBuild = IsBuilderUnit && ((BuildAssistTarget != null && BuildAssistTarget.IsAlive) || BuildQueue.Count > 0 || (GuardAssistBuilder != null && GuardAssistBuilder.IsAlive));
            if (!IsAlive || (!IsSelected && !showAllOrders && !hasPersistentBuild))
            {
                _orderLine.enabled = false;
                return;
            }

            bool fullHighlight = IsSelected || showAllOrders;

            _orderLinePoints.Clear();
            Vector3 startPos = transform.position + Vector3.up * 1.4f;
            Color lineCol = Palette.CivilianAccent;

            if (IsFactory && IsConstructed)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(RallyPoint + Vector3.up * 1.4f);
                lineCol = Palette.PlayerPrimary;
            }
            else if (BuildAssistTarget != null && BuildAssistTarget.IsAlive)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(BuildAssistTarget.transform.position + Vector3.up * 1.6f);
                foreach (var q in BuildQueue)
                {
                    if (q != null && q.IsAlive)
                        _orderLinePoints.Add(q.transform.position + Vector3.up * 1.6f);
                }
                lineCol = Palette.EnergyAccent;
            }
            else if (GuardAssistBuilder != null && GuardAssistBuilder.IsAlive)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(GuardAssistBuilder.transform.position + Vector3.up * 1.6f);
                var resolved = ResolveEffectiveBuildBeamTarget();
                if (resolved != null && resolved != GuardAssistBuilder && resolved.IsAlive)
                    _orderLinePoints.Add(resolved.transform.position + Vector3.up * 1.6f);
                lineCol = Palette.PlayerPrimary;
            }
            else if (RepairTarget != null && RepairTarget.IsAlive)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(RepairTarget.transform.position + Vector3.up * 1.6f);
                lineCol = Palette.CivilianAccent;
            }
            else if (ReclaimTarget != null && !ReclaimTarget.IsDepleted)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(ReclaimTarget.transform.position + Vector3.up * 1.4f);
                lineCol = Palette.AlloyAccent;
            }
            else if (IsPatrolling)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(PatrolPointB + Vector3.up * 1.4f);
                _orderLinePoints.Add(PatrolPointA + Vector3.up * 1.4f);
                lineCol = Palette.PlayerPrimary;
            }
            else if (_currentMoveTarget.HasValue)
            {
                _orderLinePoints.Add(startPos);
                _orderLinePoints.Add(_currentMoveTarget.Value + Vector3.up * 1.4f);
                foreach (var wp in _waypoints)
                    _orderLinePoints.Add(wp + Vector3.up * 1.4f);
                lineCol = IsAttackMoving ? Palette.UiDanger : Palette.CivilianAccent;
            }

            if (_orderLinePoints.Count >= 2)
            {
                _orderLine.enabled = true;
                _orderLine.positionCount = _orderLinePoints.Count;
                for (int i = 0; i < _orderLinePoints.Count; i++)
                    _orderLine.SetPosition(i, _orderLinePoints[i]);
                Color finalCol = fullHighlight ? lineCol : Palette.WithAlpha(lineCol, 0.50f);
                float width = fullHighlight ? 0.45f : 0.24f;
                _orderLine.startWidth = width;
                _orderLine.endWidth = width;
                _orderLine.startColor = finalCol;
                _orderLine.endColor = finalCol;
            }
            else
            {
                _orderLine.enabled = false;
            }
        }

        private bool CanMoveTo(MapGrid grid, Vector3 pos)
        {
            if (Stats.IsAir) return true;
            if (Stats.IsNaval) return grid.IsNavigableWater(pos);
            return grid.IsWalkableGround(pos, amphibious: CanCrossWater);
        }

        public bool IsReadyToFire => IsConstructed && IsAlive && !IsUpgrading && EmpDisabledTimer <= 0f && Stats.AttackDamage > 0f && _attackTimer <= 0f;

        public void AimAndRecordFire(Vector3 targetPos)
        {
            _attackTimer = Stats.AttackCooldown / Mathf.Max(1f, FireRateAdjacencyBonus);
            Vector3 flat = targetPos - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f && _turretRoot != null)
                _turretRoot.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        public Vector3 GetMuzzlePosition()
        {
            float y = Stats.IsAir ? (Archetype == UnitArchetype.ExpValkyrie ? 10.5f : 7.2f)
                : (Stats.IsExperimental ? 5.2f : (Stats.IsNaval ? 1.8f : 2.3f));
            return transform.position + Vector3.up * y + transform.forward * (Stats.Radius * 0.7f);
        }

        private void UpdateBuildScale()
        {
            if (_modelRoot == null) return;
            float yScale = Mathf.Lerp(0.18f, 1f, BuildProgress);
            _modelRoot.localScale = new Vector3(1f, yScale, 1f);
        }

        private void UpdateHealthBar()
        {
            if (_hpBarFill == null) return;
            float ratio = Mathf.Clamp01(CurrentHp / Mathf.Max(1f, MaxHp));
            _hpBarFill.localScale = new Vector3(Mathf.Max(0.02f, ratio * 0.96f), 1.2f, 1.1f);
            _hpBarFill.localPosition = new Vector3(-(1f - ratio) * 0.48f, 0.05f, 0f);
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
