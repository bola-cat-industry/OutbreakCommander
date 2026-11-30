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
    /// Runtime actor for all player military units, structures, Commander ACU, and Experimental titans.
    /// Supports streaming construction progress, T1-T3 building upgrades, shield regeneration,
    /// Shift-queued waypoints, Strategic Zoom icon switching, and auto-combat against zombies & hives.
    /// </summary>
    public class UnitActor : MonoBehaviour
    {
        public int UnitId { get; private set; }
        public int PlayerId { get; private set; }
        public UnitArchetype Archetype { get; private set; }
        public UnitStats Stats { get; private set; }
        public int UpgradeTier { get; private set; } = 1; // 1..3 for Power/Alloy/Factory/Turret

        public float MaxHp { get; private set; }
        public float CurrentHp { get; private set; }
        public float MaxShield { get; private set; }
        public float CurrentShield { get; private set; }
        public bool IsAlive => CurrentHp > 0f;

        public bool IsConstructed { get; private set; }
        public float BuildProgress { get; private set; } // 0..1
        public AlloyDeposit ClaimedDeposit { get; set; }

        public bool IsSelected { get; private set; }
        public float EmpDisabledTimer { get; set; }

        // Production queue for factories
        public readonly Queue<UnitArchetype> ProductionQueue = new Queue<UnitArchetype>();
        public float CurrentProductionProgress { get; private set; }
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

        public void Initialize(int unitId, int playerId, UnitArchetype archetype, Vector3 position, bool startConstructed)
        {
            UnitId = unitId;
            PlayerId = playerId;
            Archetype = archetype;
            Stats = UnitDefinitions.Get(archetype);
            UpgradeTier = Stats.TechTier;

            MaxHp = Stats.MaxHp;
            MaxShield = Stats.MaxShield;
            IsConstructed = startConstructed;
            BuildProgress = startConstructed ? 1f : 0.05f;
            CurrentHp = startConstructed ? MaxHp : MaxHp * 0.15f;
            CurrentShield = startConstructed ? MaxShield : 0f;

            transform.position = position;
            RallyPoint = position + new Vector3(8f, 0f, 0f);
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);

            var built = UnitMeshFactory.BuildUnitVisuals(transform, archetype);
            _modelRoot = built.ModelRoot;
            _turretRoot = built.TurretRoot;
            _shieldVisual = built.ShieldVisual;
            _selectionRing = built.SelectionRing;
            _strategicIcon = built.StrategicIcon;
            _hpBarFill = built.HealthBarFill;

            var col = gameObject.AddComponent<CapsuleCollider>();
            col.radius = Mathf.Max(1.2f, Stats.Radius);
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
                if (Archetype == UnitArchetype.LandFactory)
                    RallyPoint = target;
                return;
            }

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

        public void AdvanceConstruction(float dt, float efficiency)
        {
            if (IsConstructed) return;
            float delta = (dt / Mathf.Max(0.5f, Stats.BuildTime)) * efficiency;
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
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, Palette.PlayerPrimary, 10, 6f, 0.7f);
            }
        }

        public bool CanUpgradeTier()
        {
            if (!IsConstructed || UpgradeTier >= 3) return false;
            return Archetype == UnitArchetype.PowerGenerator
                || Archetype == UnitArchetype.AlloyExtractor
                || Archetype == UnitArchetype.LandFactory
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
            if (_modelRoot != null)
            {
                _modelRoot.localScale *= 1.12f;
            }
            CombatVfxManager.Instance?.SpawnMilestoneBurst(transform.position, Palette.EnergyAccent);
            SynthAudioManager.Instance?.PlayBuildComplete();
            UpdateHealthBar();
        }

        public float EffectiveEnergyIncome => !IsConstructed ? 0f : Stats.EnergyIncome * TierIncomeMultiplier();
        public float EffectiveAlloyIncome => !IsConstructed ? 0f : Stats.AlloyIncome * TierIncomeMultiplier();
        public float EffectiveAttackDamage => Stats.AttackDamage * (Archetype == UnitArchetype.DefenseTurret ? (1f + (UpgradeTier - 1) * 0.55f) : 1f);
        public float EffectiveAttackRange => Stats.AttackRange + (Archetype == UnitArchetype.DefenseTurret ? (UpgradeTier - 1) * 5f : 0f);

        private float TierIncomeMultiplier()
        {
            return UpgradeTier switch
            {
                2 => 2.2f,
                3 => 4.0f,
                _ => 1.0f
            };
        }

        public void TakeDamage(float dmg)
        {
            if (!IsAlive) return;

            if (CurrentShield > 0f && EmpDisabledTimer <= 0f)
            {
                float absorbed = Mathf.Min(CurrentShield, dmg);
                CurrentShield -= absorbed;
                dmg -= absorbed;
            }

            if (dmg > 0f)
            {
                CurrentHp = Mathf.Max(0f, CurrentHp - dmg);
            }

            UpdateHealthBar();

            if (CurrentHp <= 0f)
            {
                if (ClaimedDeposit != null)
                    ClaimedDeposit.IsClaimed = false;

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

        public void TickUnit(float dt, MapGrid grid, out bool spawnProducedUnit, out UnitArchetype producedArchetype, float ecoEfficiency, float speedBonus)
        {
            spawnProducedUnit = false;
            producedArchetype = UnitArchetype.RifleSquad;

            if (!IsAlive) return;

            if (EmpDisabledTimer > 0f)
                EmpDisabledTimer = Mathf.Max(0f, EmpDisabledTimer - dt);

            // Regenerate shields & Commander self-repair
            if (IsConstructed && EmpDisabledTimer <= 0f)
            {
                if (MaxShield > 0f && CurrentShield < MaxShield)
                {
                    CurrentShield = Mathf.Min(MaxShield, CurrentShield + (MaxShield * 0.06f) * dt);
                }
                if (Archetype == UnitArchetype.Commander && CurrentHp < MaxHp)
                {
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + 18f * dt);
                    UpdateHealthBar();
                }
            }

            if (_shieldVisual != null)
            {
                _shieldVisual.gameObject.SetActive(IsConstructed && CurrentShield > 1f && EmpDisabledTimer <= 0f);
            }

            // Strategic Zoom Icon toggle
            if (_strategicIcon != null && StrategicCameraController.Instance != null)
            {
                bool iconMode = StrategicCameraController.Instance.IsStrategicIconMode;
                _strategicIcon.gameObject.SetActive(iconMode);
            }

            // Idle life / hover bob / extractor drill spin
            _bobPhase += dt * 2.8f;
            if (IsConstructed && _modelRoot != null)
            {
                if (Stats.IsAir)
                {
                    float baseY = Archetype == UnitArchetype.ExpValkyrie ? 8.8f : 6.2f;
                    _modelRoot.localPosition = new Vector3(0f, baseY + Mathf.Sin(_bobPhase) * 0.35f, 0f);
                }
                else if (Archetype == UnitArchetype.AlloyExtractor && _turretRoot != null)
                {
                    _turretRoot.Rotate(0f, 65f * dt, 0f, Space.Self);
                }
                else if (Archetype == UnitArchetype.BioScanner && _turretRoot != null)
                {
                    _turretRoot.Rotate(0f, 45f * dt, 0f, Space.Self);
                }
            }

            // Factory unit production queue
            if (IsConstructed && Archetype == UnitArchetype.LandFactory && ProductionQueue.Count > 0)
            {
                var nextType = ProductionQueue.Peek();
                var nextStats = UnitDefinitions.Get(nextType);
                CurrentProductionProgress += (dt / Mathf.Max(0.5f, nextStats.BuildTime)) * ecoEfficiency * (1f + speedBonus);
                if (CurrentProductionProgress >= 1f)
                {
                    CurrentProductionProgress = 0f;
                    producedArchetype = ProductionQueue.Dequeue();
                    spawnProducedUnit = true;
                }
            }

            // Movement for mobile units
            if (IsConstructed && !Stats.IsBuilding && _currentMoveTarget.HasValue)
            {
                Vector3 target = _currentMoveTarget.Value;
                target.y = 0f;
                Vector3 toTarget = target - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist <= 1.25f)
                {
                    if (_waypoints.Count > 0) _currentMoveTarget = _waypoints.Dequeue();
                    else _currentMoveTarget = null;
                }
                else
                {
                    Vector3 dir = toTarget / dist;
                    Vector3 candidate = transform.position + dir * (Stats.MoveSpeed * dt);

                    if (Stats.IsAir || grid.IsWalkableGround(candidate, amphibious: false))
                    {
                        transform.position = candidate;
                    }
                    else
                    {
                        // Guide around river toward nearest intact bridge using ground flow or slide along shore
                        Vector3 slideX = transform.position + new Vector3(dir.x, 0f, 0f) * (Stats.MoveSpeed * dt);
                        Vector3 slideZ = transform.position + new Vector3(0f, 0f, dir.z) * (Stats.MoveSpeed * dt);
                        if (grid.IsWalkableGround(slideZ)) transform.position = slideZ;
                        else if (grid.IsWalkableGround(slideX)) transform.position = slideX;
                    }

                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 9f));
                }
            }

            if (_attackTimer > 0f) _attackTimer -= dt;
        }

        public bool IsReadyToFire => IsConstructed && IsAlive && EmpDisabledTimer <= 0f && Stats.AttackDamage > 0f && _attackTimer <= 0f;

        public void AimAndRecordFire(Vector3 targetPos)
        {
            _attackTimer = Stats.AttackCooldown;
            Vector3 flat = targetPos - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f && _turretRoot != null)
            {
                _turretRoot.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }
        }

        public Vector3 GetMuzzlePosition()
        {
            float y = Stats.IsAir ? (Archetype == UnitArchetype.ExpValkyrie ? 8.2f : 5.8f)
                : (Stats.TechTier >= 4 ? 4.8f : 2.1f);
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
