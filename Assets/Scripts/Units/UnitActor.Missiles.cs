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
    /// <summary>Raketensilo und Raketenabwehr: Bau, Vorrat, Abschuss.</summary>
    public partial class UnitActor
    {
        // Strategic Missile Silo / Anti-Nuke state
        public bool IsNukeSilo => Archetype == UnitArchetype.NukeSilo;
        public bool IsAntiNuke => Archetype == UnitArchetype.AntiNukeDefense;
        public bool IsTacticalLauncher => Archetype == UnitArchetype.TacticalMissileLauncher;
        public bool IsTacticalDefense => Archetype == UnitArchetype.TacticalMissileDefense;
        public bool IsMissileBuilding => IsNukeSilo || IsAntiNuke || IsTacticalLauncher;
        /// <summary>TML: frühestens wieder feuern (Spielzeit). TMD: frühestens wieder abfangen.</summary>
        public float TacticalReadyAt { get; set; }
        public int MissileCount { get; private set; }
        public int MaxMissiles => IsNukeSilo ? 2 : (IsAntiNuke ? 4 : (IsTacticalLauncher ? 4 : 0));
        public int QueuedMissiles { get; private set; }
        public float MissileBuildProgress { get; private set; }
        public bool AutoBuildInterceptors { get; set; } = true;
        public void GetMissileCosts(out float energyCost, out float massCost, out float workTotal)
        {
            if (IsTacticalLauncher)
            {
                energyCost = 2000f;
                massCost = 220f;
                workTotal = 1.0f * massCost; // mit Bauleistung 12: ca. 18 s pro Rakete
                return;
            }
            if (IsNukeSilo)
            {
                energyCost = 60000f;
                massCost = 4500f;
                workTotal = 1.2f * massCost; // Nuke-Silo (Bauleistung 18): ca. 5 Minuten pro Rakete ohne Hilfe
            }
            else
            {
                energyCost = 24000f;
                massCost = 1800f;
                workTotal = 1.0f * massCost; // Abfangrakete: ca. 2 Minuten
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
    }
}
