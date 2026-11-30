using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.VFX;
using OutbreakCommander.World;

namespace OutbreakCommander.Units
{
    /// <summary>
    /// Runtime actor for all player military units (Land, Air, Naval, Amphibious), structures,
    /// Commander ACU, and Experimental titans.
    /// Features Supreme-Commander physical Nano-Beam building & Assist, Faction traits (Hover/Nano-Repair),
    /// and Veterancy ranks (0..5 stars from kills).
    /// </summary>
    public class UnitActor : MonoBehaviour
    {
        public int UnitId { get; private set; }
        public int PlayerId { get; private set; }
        public FactionConfig Faction { get; private set; }
        public UnitArchetype Archetype { get; private set; }
        public UnitStats Stats { get; private set; }
        public int UpgradeTier { get; private set; } = 1;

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

        // SupCom Veterancy
        public int KillCount { get; private set; }
        public int VeteranRank { get; private set; }

        // SupCom Physical Nano-Beam Building
        public UnitActor BuildAssistTarget { get; set; }
        public const float NanoBuildRange = 24f;
        private LineRenderer _nanoBeam;

        // Factory Queue + Repeat Toggle
        public readonly Queue<UnitArchetype> ProductionQueue = new Queue<UnitArchetype>();
        public float CurrentProductionProgress { get; private set; }
        public bool RepeatProduction { get; set; }
        public Vector3 RallyPoint { get; set; }

        private readonly Queue<Vector3> _waypoints = new Queue<Vector3>();
        private Vector3? _currentMoveTarget;
        private float _attackTimer;
        private float _bobPhase;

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
            Archetype == UnitArchetype.NavalShipyard;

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
            BuildProgress = startConstructed ? 1f : 0.06f;
            CurrentHp = startConstructed ? MaxHp : MaxHp * 0.15f;
            CurrentShield = startConstructed ? MaxShield : 0f;

            transform.position = position;
            RallyPoint = position + new Vector3(10f, 0f, 0f);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);

            var built = UnitMeshFactory.BuildUnitVisuals(transform, archetype, faction);
            _modelRoot = built.ModelRoot;
            _turretRoot = built.TurretRoot;
            _shieldVisual = built.ShieldVisual;
            _selectionRing = built.SelectionRing;
            _strategicIcon = built.StrategicIcon;
            _hpBarFill = built.HealthBarFill;

            if (Stats.CanBuild && !Stats.IsBuilding)
            {
                var beamGo = new GameObject("NanoLatheBeam");
                beamGo.transform.SetParent(transform, false);
                _nanoBeam = beamGo.AddComponent<LineRenderer>();
                _nanoBeam.positionCount = 2;
                _nanoBeam.useWorldSpace = true;
                _nanoBeam.startWidth = 0.28f;
                _nanoBeam.endWidth = 0.12f;
                _nanoBeam.sharedMaterial = MaterialLibrary.GetParticleMaterial("NanoBeam", Palette.NanoBeam);
                _nanoBeam.startColor = faction.AccentColor;
                _nanoBeam.endColor = Palette.NanoBeam;
                _nanoBeam.enabled = false;
            }

            var col = gameObject.AddComponent<CapsuleCollider>();
            col.radius = Mathf.Max(1.3f, Stats.Radius);
            col.height = Stats.IsAir ? 10f : 4.2f;
            col.center = new Vector3(0f, Stats.IsAir ? 5f : 1.8f, 0f);

            UpdateBuildScale();
            UpdateHealthBar();
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (_selectionRing != null)
                _selectionRing.gameObject.SetActive(selected);
        }

        public void IssueMove(Vector3 target, bool queueShift)
        {
            if (Stats.IsBuilding)
            {
                if (IsFactory) RallyPoint = target;
                return;
            }

            BuildAssistTarget = null;
            if (!queueShift)
            {
                _waypoints.Clear();
                _currentMoveTarget = target;
            }
            else
            {
                if (!_currentMoveTarget.HasValue) _currentMoveTarget = target;
                else _waypoints.Enqueue(target);
            }
        }

        public void AssignBuildTarget(UnitActor structure)
        {
            if (!Stats.CanBuild || Stats.IsBuilding || structure == null) return;
            BuildAssistTarget = structure;
            _waypoints.Clear();
            _currentMoveTarget = null;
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

        public void AdvanceConstruction(float dt, float efficiency, float buildRateMultiplier)
        {
            if (IsConstructed) return;
            float delta = (dt / Mathf.Max(0.5f, Stats.BuildTime)) * efficiency * buildRateMultiplier;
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
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, Faction.AccentColor, 12, 6f, 0.75f);
            }
        }

        public bool CanUpgradeTier()
        {
            if (!IsConstructed || UpgradeTier >= 3) return false;
            return Archetype == UnitArchetype.PowerGenerator
                || Archetype == UnitArchetype.AlloyExtractor
                || IsFactory
                || Archetype == UnitArchetype.DefenseTurret;
        }

        public void GetUpgradeCost(out float energyCost, out float alloyCost)
        {
            float mult = UpgradeTier == 1 ? 1.5f : 2.8f;
            energyCost = Mathf.Round(Stats.EnergyCost * mult + 140f);
            alloyCost = Mathf.Round(Stats.AlloyCost * mult + 85f);
        }

        public void ApplyTierUpgrade()
        {
            if (!CanUpgradeTier()) return;
            UpgradeTier++;
            MaxHp *= 1.45f;
            CurrentHp = MaxHp;
            if (_modelRoot != null) _modelRoot.localScale *= 1.12f;
            CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position, Faction.AccentColor);
            SynthAudioManager.Instance?.PlayBuildComplete();
            UpdateHealthBar();
        }

        public float EffectiveEnergyIncome => !IsConstructed ? 0f : Stats.EnergyIncome * TierIncomeMultiplier() * Faction.EnergyIncomeMultiplier;
        public float EffectiveAlloyIncome => !IsConstructed ? 0f : Stats.AlloyIncome * TierIncomeMultiplier();
        public float EffectiveAttackDamage => Stats.AttackDamage
            * (Archetype == UnitArchetype.DefenseTurret ? (1f + (UpgradeTier - 1) * 0.55f) : 1f)
            * (1f + VeteranRank * 0.10f);
        public float EffectiveAttackRange => Stats.AttackRange + (Archetype == UnitArchetype.DefenseTurret ? (UpgradeTier - 1) * 5f : 0f);
        public float EffectiveMoveSpeed => Stats.MoveSpeed * Faction.MoveSpeedMultiplier;

        private float TierIncomeMultiplier() => UpgradeTier switch { 2 => 2.2f, 3 => 4.0f, _ => 1.0f };

        public void TakeDamage(float dmg)
        {
            if (!IsAlive) return;

            if (CurrentShield > 0f && EmpDisabledTimer <= 0f)
            {
                float absorbed = Mathf.Min(CurrentShield, dmg);
                CurrentShield -= absorbed;
                dmg -= absorbed;
            }

            if (dmg > 0f) CurrentHp = Mathf.Max(0f, CurrentHp - dmg);
            UpdateHealthBar();

            if (CurrentHp <= 0f)
            {
                if (ClaimedDeposit != null) ClaimedDeposit.IsClaimed = false;
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, Palette.AlloyAccent, 18, 11f, 1.1f);
                SynthAudioManager.Instance?.PlayExplosion(Archetype == UnitArchetype.Commander || Stats.TechTier >= 4 ? 1f : 0.45f);
                if (Archetype == UnitArchetype.Commander || Stats.TechTier >= 4)
                    StrategicCameraController.Instance?.TriggerShake(1.8f);
            }
        }

        public void ApplyEmpDisruption(float seconds)
        {
            EmpDisabledTimer = Mathf.Max(EmpDisabledTimer, seconds);
            CurrentShield *= 0.4f;
        }

        public bool IsActivelyBeamingTarget(UnitActor target)
        {
            return IsAlive && IsConstructed && BuildAssistTarget == target && target != null && target.IsAlive
                && Vector3.Distance(transform.position, target.transform.position) <= NanoBuildRange + target.Stats.Radius;
        }

        public void TickUnit(float dt, MapGrid grid, out bool spawnProducedUnit, out UnitArchetype producedArchetype, float ecoEfficiency, float speedBonus)
        {
            spawnProducedUnit = false;
            producedArchetype = UnitArchetype.RifleSquad;

            if (!IsAlive) return;

            if (EmpDisabledTimer > 0f)
                EmpDisabledTimer = Mathf.Max(0f, EmpDisabledTimer - dt);

            // Shield regen + Commander/Helix/Veteran self-repair
            if (IsConstructed && EmpDisabledTimer <= 0f)
            {
                if (MaxShield > 0f && CurrentShield < MaxShield)
                    CurrentShield = Mathf.Min(MaxShield, CurrentShield + (MaxShield * 0.065f) * dt);

                float regen = (Archetype == UnitArchetype.Commander ? 22f : 0f)
                    + (Faction.HasNanoSelfRepair ? MaxHp * 0.025f : 0f)
                    + (VeteranRank * 4f);
                if (regen > 0f && CurrentHp < MaxHp)
                {
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + regen * dt);
                    UpdateHealthBar();
                }
            }

            if (_shieldVisual != null)
                _shieldVisual.gameObject.SetActive(IsConstructed && CurrentShield > 1f && EmpDisabledTimer <= 0f);

            if (_strategicIcon != null && StrategicCameraController.Instance != null)
                _strategicIcon.gameObject.SetActive(StrategicCameraController.Instance.IsStrategicIconMode);

            // Idle life / hover bob / drill spin / naval gentle rock
            _bobPhase += dt * 2.8f;
            if (IsConstructed && _modelRoot != null)
            {
                if (Stats.IsAir)
                {
                    float baseY = Archetype == UnitArchetype.ExpValkyrie ? 9.2f : (Archetype == UnitArchetype.PlasmaBomber ? 7.8f : 6.6f);
                    _modelRoot.localPosition = new Vector3(0f, baseY + Mathf.Sin(_bobPhase) * 0.35f, 0f);
                }
                else if (Stats.IsNaval)
                {
                    _modelRoot.localPosition = new Vector3(0f, -0.35f + Mathf.Sin(_bobPhase * 0.7f) * 0.14f, 0f);
                }
                else if (Archetype == UnitArchetype.AlloyExtractor && _turretRoot != null)
                {
                    _turretRoot.Rotate(0f, 65f * dt, 0f, Space.Self);
                }
                else if (Archetype == UnitArchetype.BioScanner && _turretRoot != null)
                {
                    _turretRoot.Rotate(0f, 48f * dt, 0f, Space.Self);
                }
            }

            // Physical Nano-Beam Construction Logic (SupCom style!)
            if (_nanoBeam != null)
            {
                if (BuildAssistTarget != null && BuildAssistTarget.IsAlive && !BuildAssistTarget.IsConstructed)
                {
                    float d = Vector3.Distance(transform.position, BuildAssistTarget.transform.position);
                    if (d <= NanoBuildRange + BuildAssistTarget.Stats.Radius)
                    {
                        _currentMoveTarget = null;
                        _nanoBeam.enabled = true;
                        _nanoBeam.SetPosition(0, GetMuzzlePosition());
                        _nanoBeam.SetPosition(1, BuildAssistTarget.transform.position + Vector3.up * 1.4f);
                    }
                    else
                    {
                        _nanoBeam.enabled = false;
                        _currentMoveTarget = BuildAssistTarget.transform.position;
                    }
                }
                else
                {
                    BuildAssistTarget = null;
                    _nanoBeam.enabled = false;
                }
            }

            // Factory unit production queue (Land, Air & Naval!)
            if (IsConstructed && IsFactory && ProductionQueue.Count > 0)
            {
                var nextType = ProductionQueue.Peek();
                var nextStats = UnitDefinitions.Get(nextType);
                CurrentProductionProgress += (dt / Mathf.Max(0.5f, nextStats.BuildTime)) * ecoEfficiency * (1f + speedBonus) * Faction.BuildSpeedMultiplier;
                if (CurrentProductionProgress >= 1f)
                {
                    CurrentProductionProgress = 0f;
                    producedArchetype = ProductionQueue.Dequeue();
                    if (RepeatProduction) ProductionQueue.Enqueue(producedArchetype);
                    spawnProducedUnit = true;
                }
            }

            // Movement (Land / Naval / Air / Hover / Amphibious)
            if (IsConstructed && !Stats.IsBuilding && _currentMoveTarget.HasValue)
            {
                Vector3 target = _currentMoveTarget.Value;
                target.y = 0f;
                Vector3 toTarget = target - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist <= 1.4f)
                {
                    if (_waypoints.Count > 0) _currentMoveTarget = _waypoints.Dequeue();
                    else _currentMoveTarget = null;
                }
                else
                {
                    Vector3 dir = toTarget / dist;
                    Vector3 candidate = transform.position + dir * (EffectiveMoveSpeed * dt);

                    if (CanMoveTo(grid, candidate))
                    {
                        transform.position = candidate;
                    }
                    else
                    {
                        Vector3 slideX = transform.position + new Vector3(dir.x, 0f, 0f) * (EffectiveMoveSpeed * dt);
                        Vector3 slideZ = transform.position + new Vector3(0f, 0f, dir.z) * (EffectiveMoveSpeed * dt);
                        if (CanMoveTo(grid, slideZ)) transform.position = slideZ;
                        else if (CanMoveTo(grid, slideX)) transform.position = slideX;
                    }

                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 8.5f));
                }
            }

            if (_attackTimer > 0f) _attackTimer -= dt;
        }

        private bool CanMoveTo(MapGrid grid, Vector3 pos)
        {
            if (Stats.IsAir) return true;
            if (Stats.IsNaval) return grid.IsNavigableWater(pos);
            return grid.IsWalkableGround(pos, amphibious: CanCrossWater);
        }

        public bool IsReadyToFire => IsConstructed && IsAlive && EmpDisabledTimer <= 0f && Stats.AttackDamage > 0f && _attackTimer <= 0f;

        public void AimAndRecordFire(Vector3 targetPos)
        {
            _attackTimer = Stats.AttackCooldown;
            Vector3 flat = targetPos - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f && _turretRoot != null)
                _turretRoot.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        public Vector3 GetMuzzlePosition()
        {
            float y = Stats.IsAir ? (Archetype == UnitArchetype.ExpValkyrie ? 8.6f : 6.0f)
                : (Stats.TechTier >= 4 ? 4.8f : (Stats.IsNaval ? 1.8f : 2.1f));
            return transform.position + Vector3.up * y + transform.forward * (Stats.Radius * 0.7f);
        }

        private void UpdateBuildScale()
        {
            if (_modelRoot == null) return;
            float yScale = Mathf.Lerp(0.15f, 1f, BuildProgress);
            _modelRoot.localScale = new Vector3(1f, yScale, 1f);
        }

        private void UpdateHealthBar()
        {
            if (_hpBarFill == null) return;
            float ratio = Mathf.Clamp01(CurrentHp / Mathf.Max(1f, MaxHp));
            _hpBarFill.localScale = new Vector3(Mathf.Max(0.02f, ratio * 0.96f), 1.2f, 1.1f);
            _hpBarFill.localPosition = new Vector3(-(1f - ratio) * 0.48f, 0.05f, 0f);
        }
    }
}
