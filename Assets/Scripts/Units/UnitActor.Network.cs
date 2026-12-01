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
    /// <summary>Übernahme des vom Host gesendeten Zustands auf Clients.</summary>
    public partial class UnitActor
    {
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
