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
    /// <summary>Bau-Fortschritt sowie Tech-Upgrades von Gebäuden und ACU.</summary>
    public partial class UnitActor
    {
        /// <summary>Name mit aktueller Tech-Stufe: eine auf T3 aufgerüstete „T1 Punkt-Abwehr“ heißt „T3 Punkt-Abwehr“.</summary>
        public string TieredName
        {
            get
            {
                string n = Stats.DisplayName;
                if (UpgradeTier > Stats.TechTier && n.StartsWith($"T{Stats.TechTier} "))
                    return $"T{UpgradeTier} " + n.Substring(3);
                return n;
            }
        }

        public bool CanUpgradeTier()
        {
            if (!IsConstructed || IsUpgrading || UpgradeTier >= 3) return false;
            return Archetype == UnitArchetype.AlloyExtractor
                || IsFactory
                || IsDefenseTurret
                || Archetype == UnitArchetype.ShieldGenerator
                || Archetype == UnitArchetype.BioScanner; // Radar T1 → T2 → T3: größere Sicht- und Radarweite
        }

        public void GetTierUpgradeCosts(out float energyCost, out float massCost, out float workTotal)
        {
            if (Archetype == UnitArchetype.AlloyExtractor)
            {
                energyCost = UpgradeTier == 1 ? 3600f : 18000f;
                massCost = UpgradeTier == 1 ? 450f : 2200f;
                workTotal = 1.2f * massCost; // mit eigener Bauleistung 10 (T1) bzw. 20 (T2): ca. 54 s / 132 s
            }
            else if (IsFactory)
            {
                energyCost = UpgradeTier == 1 ? 4800f : 19000f;
                massCost = UpgradeTier == 1 ? 650f : 2400f;
                workTotal = 1.3f * massCost; // Fabrik 20 → T2 ca. 42 s, Fabrik 40 → T3 ca. 78 s
            }
            else if (Archetype == UnitArchetype.BioScanner)
            {
                energyCost = UpgradeTier == 1 ? 1800f : 7500f;
                massCost = UpgradeTier == 1 ? 260f : 900f;
                workTotal = 1.2f * massCost;
            }
            else
            {
                energyCost = UpgradeTier == 1 ? 2600f : 8500f;
                massCost = UpgradeTier == 1 ? 360f : 1100f;
                workTotal = 1.2f * massCost;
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
                    work = 1.3f * mCost;
                    return true;
                case AcuUpgradeType.HeavyWeapon:
                    if (AcuHasHeavyWeapon) return false;
                    eCost = 6200f; mCost = 750f; work = 1.3f * mCost;
                    return true;
                case AcuUpgradeType.PersonalShield:
                    if (AcuHasPersonalShield) return false;
                    eCost = 7500f; mCost = 850f; work = 1.3f * mCost;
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
                    ContinueAutoUpgrade();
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
                ContinueAutoUpgrade();
            }
        }

        /// <summary>Gewünschte Endstufe (z. B. „T3 Masse-Extraktor“ direkt gebaut). 0 = keine.</summary>
        public int AutoUpgradeToTier { get; set; }

        private void ContinueAutoUpgrade()
        {
            if (AutoUpgradeToTier > UpgradeTier && !IsUpgrading) StartStructureTierUpgrade();
        }
    }
}
