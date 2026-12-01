using System;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Economy;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>Simulationsschritt: Wirtschaft je Spieler, Nachbarschaftsboni, Baufortschritt und Feuer.</summary>
    public partial class MatchSimulation
    {
        private void TickEconomyAndUnits(float dt)
        {
            float baseCivEnergy = 0f;
            float baseCivMass = 0f;
            float prodSpeedBonus = 0f;
            for (int i = 0; i < Districts.Count; i++)
            {
                baseCivEnergy += Districts[i].EnergySupportPerSec;
                baseCivMass += Districts[i].MassSupportPerSec;
                prodSpeedBonus += Districts[i].ProductionSpeedBonus;
            }

            ComputeAdjacencyBonuses();
            RebuildAssistPowerCache();
            float evoEnergyMult = EvolutionManager != null ? EvolutionManager.EnergyDampenMultiplier : 1f;

            // Step each active human player's streaming SupCom Economy independently
            for (int pid = 0; pid < ActivePlayerCount; pid++)
            {
                var eco = Economies[pid];
                var fac = GetPlayerFaction(pid);
                int massStorages = 0;
                int energyStorages = 0;
                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u == null || !u.IsAlive || !u.IsConstructed || u.PlayerId != pid) continue;
                    if (u.Archetype == UnitArchetype.MassStorage) massStorages++;
                    else if (u.Archetype == UnitArchetype.EnergyStorage) energyStorages++;
                }

                eco.BeginTick(0f, baseCivMass * fac.CivilianBonusMultiplier, baseCivEnergy * fac.CivilianBonusMultiplier, energyStorages * 5000f, massStorages * 500f);

                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u == null || !u.IsAlive || u.PlayerId != pid) continue;

                    if (u.IsConstructed)
                    {
                        eco.RegisterIncome(u.EffectiveEnergyIncome * evoEnergyMult, u.EffectiveMassIncome);
                        float upkeep = u.EffectiveEnergyUpkeep;
                        if (upkeep > 0f) eco.RegisterDemand(upkeep, 0f);

                        if (u.IsUpgrading && !u.IsPaused)
                        {
                            float bp = (u.IsFactory || u.Archetype == UnitArchetype.Commander ? u.EffectiveBuildPower : 10f) + GetAssistingBuildPower(u);
                            float fracPerSec = bp / Mathf.Max(1f, u.UpgradeWorkTotal);
                            eco.RegisterDemand(
                                u.UpgradeEnergyCost * fracPerSec * u.EnergyDrainDiscount,
                                u.UpgradeMassCost * fracPerSec * u.MassDrainDiscount);
                        }
                        else if (u.IsFactory && !u.IsPaused && u.ProductionQueue.Count > 0)
                        {
                            var nextStats = UnitDefinitions.Get(u.ProductionQueue.Peek());
                            float totalBP = u.EffectiveBuildPower + GetAssistingBuildPower(u);
                            float fracPerSec = totalBP / Mathf.Max(1f, nextStats.BuildTime);
                            eco.RegisterDemand(
                                nextStats.EnergyCost * fracPerSec * u.EnergyDrainDiscount,
                                nextStats.AlloyCost * fracPerSec * u.MassDrainDiscount);
                        }
                        else if (u.IsMissileBuilding && !u.IsPaused && u.QueuedMissiles > 0 && u.MissileCount < u.MaxMissiles)
                        {
                            u.GetMissileCosts(out float mEnergy, out float mMass, out float mWork);
                            float totalBP = u.EffectiveBuildPower + GetAssistingBuildPower(u);
                            float fracPerSec = totalBP / Mathf.Max(1f, mWork);
                            eco.RegisterDemand(
                                mEnergy * fracPerSec * u.EnergyDrainDiscount,
                                mMass * fracPerSec * u.MassDrainDiscount);
                        }
                    }
                    else
                    {
                        float bp = GetAssistingBuildPower(u);
                        if (bp > 0.01f)
                        {
                            float fracPerSec = bp / Mathf.Max(1f, u.Stats.BuildTime);
                            eco.RegisterDemand(u.Stats.EnergyCost * fracPerSec, u.Stats.AlloyCost * fracPerSec);
                        }
                    }
                }

                eco.CompleteTick(dt);
            }

            // Advance Construction, Upgrades, Production, Movement & Combat
            var newlyProduced = _newlyProduced;
            newlyProduced.Clear();

            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive)
                {
                    if (u != null)
                    {
                        _unitsById.Remove(u.UnitId);
                        Destroy(u.gameObject);
                    }
                    Units.RemoveAt(i);
                    continue;
                }

                int pid = Mathf.Clamp(u.PlayerId, 0, MaxCoopPlayers - 1);
                var eco = Economies[pid];
                var fac = GetPlayerFaction(pid);
                float assistBP = GetAssistingBuildPower(u);
                u.LastEcoEfficiency = eco.Efficiency;

                if (!u.IsConstructed)
                {
                    if (assistBP > 0.01f)
                    {
                        u.AdvanceConstruction(dt, assistBP, eco.Efficiency);
                        if (u.IsConstructed && u.Stats.IsExperimental)
                        {
                            CombatVfxManager.Instance?.SpawnMilestoneBurst(u.transform.position, fac.AccentColor);
                            if (pid == LocalPlayerId)
                            {
                                MilestoneAnnouncement?.Invoke($"EXPERIMENTAL FERTIGGESTELLT: {u.Stats.DisplayName}!", fac.AccentColor);
                                CommanderRadioQuote?.Invoke(fac.ExperimentalQuote);
                            }
                        }
                    }
                }
                else if (u.IsUpgrading && !u.IsPaused)
                {
                    float selfBP = (u.IsFactory || u.Archetype == UnitArchetype.Commander ? u.EffectiveBuildPower : 10f);
                    if (u.AdvanceSelfUpgrade(dt, selfBP + assistBP, eco.Efficiency))
                    {
                        if (pid == LocalPlayerId)
                        {
                            string msg = u.Archetype == UnitArchetype.Commander
                                ? $"ACU UPGRADE ABGESCHLOSSEN (Tech-Suite T{u.AcuEngineeringTier} | BP {u.EffectiveBuildPower:0})!"
                                : $"{u.Stats.DisplayName} auf Tech {u.UpgradeTier} aufgerüstet!";
                            MilestoneAnnouncement?.Invoke(msg, Palette.EnergyAccent);
                        }
                    }
                }

                u.TickUnit(dt, MapGrid, eco, assistBP, out bool produced, out var producedType, prodSpeedBonus);
                if (produced)
                {
                    Vector3 offset = u.Archetype == UnitArchetype.NavalShipyard
                        ? new Vector3(0f, 0f, 8.5f)
                        : new Vector3(6.5f, 0f, UnityEngine.Random.Range(-3f, 3f));
                    newlyProduced.Add((pid, producedType, u.transform.position + offset, u.RallyPoint));
                }

                if (u.IsReadyToFire) TryUnitFire(u);
            }

            for (int i = 0; i < newlyProduced.Count; i++)
            {
                var item = newlyProduced[i];
                var spawned = SpawnUnit(item.playerId, item.type, item.spawnPos, constructed: true, GetPlayerFaction(item.playerId));
                spawned.IssueMove(item.rallyPos, queueShift: false);
                if (item.playerId == LocalPlayerId) SynthAudioManager.Instance?.PlayBuildComplete();
            }
        }

        private void ComputeAdjacencyBonuses()
        {
            const float adjRangeSqr = 256f; // 16m SupCom Adjacency radius

            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || !u.Stats.IsBuilding) continue;

                int adjMassStorages = 0;
                int adjEnergyStorages = 0;
                float energyDiscount = 0f;
                float massDiscount = 0f;
                int turretPowerNeighbors = 0;

                for (int j = 0; j < Units.Count; j++)
                {
                    if (i == j) continue;
                    var o = Units[j];
                    if (o == null || !o.IsAlive || !o.IsConstructed || !o.Stats.IsBuilding) continue;

                    float sqr = (u.transform.position - o.transform.position).sqrMagnitude;
                    if (sqr > adjRangeSqr) continue;

                    // 1. Mass Storage around Mass Extractor or Mass Fabricator -> +12.5% each (max +50%)
                    if ((u.Archetype == UnitArchetype.AlloyExtractor || u.IsMassFabricator) && o.Archetype == UnitArchetype.MassStorage)
                        adjMassStorages++;

                    // 2. Energy Storage around Power Generator -> +12.5% each (max +50%)
                    if (u.IsPowerGenerator && o.Archetype == UnitArchetype.EnergyStorage)
                        adjEnergyStorages++;

                    // 3. Power Generators / Energy Storages around Factories, Mass Fabricators & Shields -> Energy cost discount (max -50%)
                    if (u.IsFactory || u.IsAreaShieldGenerator || u.IsMassFabricator)
                    {
                        if (o.Archetype == UnitArchetype.PowerGenerator || o.Archetype == UnitArchetype.EnergyStorage)
                            energyDiscount += 0.0625f;
                        else if (o.Archetype == UnitArchetype.PowerGeneratorT2)
                            energyDiscount += 0.125f;
                        else if (o.Archetype == UnitArchetype.PowerGeneratorT3 || o.Archetype == UnitArchetype.SolarParagonCore)
                            energyDiscount += 0.25f;
                    }

                    // 4. Mass Extractors / Mass Storages around Factories -> Mass cost discount (max -37.5%)
                    if (u.IsFactory)
                    {
                        if (o.Archetype == UnitArchetype.MassStorage)
                            massDiscount += 0.0625f;
                        else if (o.Archetype == UnitArchetype.AlloyExtractor)
                            massDiscount += o.UpgradeTier == 3 ? 0.25f : (o.UpgradeTier == 2 ? 0.125f : 0.0625f);
                    }

                    // 5. Power Generators around Defense Turrets -> +10% fire rate each (max +40%)
                    if (u.IsDefenseTurret && o.IsPowerGenerator)
                        turretPowerNeighbors++;
                }

                // 6. Omni-Sensor-Array within 90m gives +10% fire rate coordination bonus to turrets/artillery
                float omniBonus = 0f;
                if (u.IsDefenseTurret)
                {
                    for (int k = 0; k < Units.Count; k++)
                    {
                        var o = Units[k];
                        if (o == null || !o.IsAlive || !o.IsConstructed || o.PlayerId != u.PlayerId) continue;
                        if (o.Archetype != UnitArchetype.OmniRadarT3) continue;
                        float dx = u.transform.position.x - o.transform.position.x;
                        float dz = u.transform.position.z - o.transform.position.z;
                        if (dx * dx + dz * dz <= 8100f)
                        {
                            omniBonus = 0.10f;
                            break;
                        }
                    }
                }

                u.AdjacentMassStorages = adjMassStorages;
                u.AdjacentEnergyStorages = adjEnergyStorages;
                u.EnergyDrainDiscount = Mathf.Clamp(1f - energyDiscount, 0.50f, 1f);
                u.MassDrainDiscount = Mathf.Clamp(1f - massDiscount, 0.625f, 1f);
                u.FireRateAdjacencyBonus = Mathf.Clamp(1f + turretPowerNeighbors * 0.10f + omniBonus, 1f, 1.50f);
            }
        }

        // Wiederverwendete Puffer, damit der Simulationsschritt keinen Müll für den GC erzeugt
        private readonly List<(int playerId, UnitArchetype type, Vector3 spawnPos, Vector3 rallyPos)> _newlyProduced =
            new List<(int playerId, UnitArchetype type, Vector3 spawnPos, Vector3 rallyPos)>();
        private readonly Dictionary<UnitActor, float> _assistPowerCache = new Dictionary<UnitActor, float>();

        /// <summary>
        /// Summiert einmal pro Schritt, wie viel Bauleistung auf jedes Ziel strahlt. Vorher wurde das für jede
        /// Einheit einzeln über alle Einheiten gesucht (quadratischer Aufwand, bei 4 Spielern spürbar).
        /// </summary>
        private void RebuildAssistPowerCache()
        {
            _assistPowerCache.Clear();
            for (int i = 0; i < Units.Count; i++)
            {
                var b = Units[i];
                if (b == null) continue;
                var target = b.ResolveEffectiveBuildBeamTarget();
                if (target == null || !b.IsActivelyBeamingTarget(target)) continue;
                _assistPowerCache.TryGetValue(target, out float sum);
                _assistPowerCache[target] = sum + b.EffectiveBuildPower;
            }
        }

        /// <summary>Bauleistung aller Einheiten, die gerade auf <paramref name="target"/> strahlen (Stand: dieser Schritt).</summary>
        public float GetAssistingBuildPower(UnitActor target)
        {
            return target != null && _assistPowerCache.TryGetValue(target, out float sum) ? sum : 0f;
        }

        private void TryUnitFire(UnitActor u)
        {
            float range = u.EffectiveAttackRange;
            var mask = UnitDefinitions.GetTargetMask(u.Archetype);
            var zombieTarget = HordeManager?.FindNearestZombie(u.transform.position, range, mask, MapGrid);
            OriginHive hiveTarget = (zombieTarget == null && (mask & WeaponTargetMask.Ground) != 0)
                ? FindNearestHive(u.transform.position, range + 6f) : null;

            if (zombieTarget == null && hiveTarget == null) return;
            int pid = Mathf.Clamp(u.PlayerId, 0, MaxCoopPlayers - 1);
            var eco = Economies[pid];
            var fac = GetPlayerFaction(pid);
            if (u.Stats.ShotEnergyCost > 0f && !eco.TrySpendInstant(u.Stats.ShotEnergyCost, 0f))
                return;

            Vector3 targetPos = zombieTarget != null ? zombieTarget.Position + Vector3.up * 1.1f : hiveTarget.transform.position + Vector3.up * 3.5f;
            u.AimAndRecordFire(targetPos);

            float dmg = u.EffectiveAttackDamage;
            float splash = u.EffectiveSplashRadius;
            if (zombieTarget != null)
            {
                if (splash > 0.5f)
                    HordeManager.ApplySplashDamage(zombieTarget.Position, splash, dmg, EvolutionManager, Units, u);
                else
                    HordeManager.DamageZombie(zombieTarget, dmg, EvolutionManager, Units, u);
            }
            else if (hiveTarget != null)
            {
                hiveTarget.TakeDamage(dmg);
                if (splash > 0.5f)
                    HordeManager?.ApplySplashDamage(hiveTarget.transform.position, splash, dmg * 0.6f, EvolutionManager, Units, u);
            }

            Color beamColor = u.Archetype == UnitArchetype.FlameTank || u.Archetype == UnitArchetype.ExpHellfire ? Palette.AlloyAccent
                : (u.Stats.IsExperimental ? fac.AccentColor : Palette.EnergyAccent);
            float beamWidth = u.Stats.IsExperimental ? 0.6f : (u.Stats.TechTier == 3 ? 0.35f : 0.2f);

            CombatVfxManager.Instance?.SpawnTracer(u.GetMuzzlePosition(), targetPos, beamColor, beamWidth, 0.12f);
            if (splash >= 3.5f) CombatVfxManager.Instance?.SpawnBurst(targetPos, beamColor, 10, 9f, 1.1f);
            SynthAudioManager.Instance?.PlayShot(u.Stats.TechTier >= 3);
        }
    }
}
