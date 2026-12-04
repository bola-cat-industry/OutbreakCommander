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
                            float bp = (u.IsFactory || u.Archetype == UnitArchetype.Commander ? u.EffectiveBuildPower : 10f * u.UpgradeTier) + GetAssistingBuildPower(u);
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
                    // Bauplan wird erst zum Gebäude, wenn ein Techniker wirklich anfängt
                    if (assistBP > 0.01f && u.IsPlanned && !TryActivatePlannedBlueprint(u))
                        continue;
                    if (assistBP > 0.01f)
                    {
                        u.AdvanceConstruction(dt, assistBP, eco.Efficiency);
                        if (u.IsConstructed && u.Stats.IsExperimental)
                        {
                            CombatVfxManager.Instance?.SpawnMilestoneBurst(u.transform.position, fac.AccentColor);
                            AnnounceToAll($"EXPERIMENTAL FERTIGGESTELLT: {u.Stats.DisplayName} (Commander {pid + 1})!", fac.AccentColor);
                            if (pid == LocalPlayerId)
                            {
                                CommanderRadioQuote?.Invoke(fac.ExperimentalQuote);
                            }
                        }
                    }
                }
                else if (u.IsUpgrading && !u.IsPaused)
                {
                    float selfBP = (u.IsFactory || u.Archetype == UnitArchetype.Commander ? u.EffectiveBuildPower : 10f * u.UpgradeTier);
                    if (u.AdvanceSelfUpgrade(dt, selfBP + assistBP, eco.Efficiency))
                    {
                        {
                            string msg = u.Archetype == UnitArchetype.Commander
                                ? $"ACU UPGRADE ABGESCHLOSSEN (Tech-Suite T{u.AcuEngineeringTier} | BP {u.EffectiveBuildPower:0})!"
                                : $"{u.Stats.DisplayName} auf Tech {u.UpgradeTier} aufgerüstet!";
                            NotifyPlayer(pid, msg, Palette.EnergyAccent);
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

                if (u.HasForcedTarget) TickForcedTarget(u);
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
                float artilleryPower = 0f;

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
                        else if (o.Archetype == UnitArchetype.PowerGeneratorT3 || o.Archetype == UnitArchetype.SolarSunCore)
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
                    if (u.IsDefenseTurret && !u.IsArtilleryStructure && o.IsPowerGenerator)
                        turretPowerNeighbors++;

                    // 5b. Artillerie: Feuerrate je nach Kraftwerk daneben (T1 +15 %, T2 +30 %, T3 +60 %, Speicher +8 %), max. +120 %
                    if (u.IsArtilleryStructure && o.PlayerId == u.PlayerId)
                    {
                        if (o.Archetype == UnitArchetype.PowerGenerator) artilleryPower += 0.15f;
                        else if (o.Archetype == UnitArchetype.PowerGeneratorT2) artilleryPower += 0.30f;
                        else if (o.Archetype == UnitArchetype.PowerGeneratorT3 || o.Archetype == UnitArchetype.SolarSunCore) artilleryPower += 0.60f;
                        else if (o.Archetype == UnitArchetype.EnergyStorage) artilleryPower += 0.08f;
                    }
                }

                // 6. Omni-Sensor-Array within 90m gives +10% fire rate coordination bonus to turrets/artillery
                float omniBonus = 0f;
                if (u.IsDefenseTurret || u.IsArtilleryStructure)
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
                u.FireRateAdjacencyBonus = u.IsArtilleryStructure
                    ? Mathf.Clamp(1f + artilleryPower + omniBonus, 1f, 2.2f)
                    : Mathf.Clamp(1f + turretPowerNeighbors * 0.10f + omniBonus, 1f, 1.50f);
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

        /// <summary>
        /// Ein Techniker beginnt an einem Bauplan: Ist der Platz inzwischen belegt (anderer Spieler war schneller),
        /// wird der Plan verworfen. Sonst wird er zum echten Gebäude: sichtbar für alle, blockiert den Platz,
        /// belegt den Masse-Knoten. Überlappende Pläne anderer Spieler werden dann verworfen.
        /// </summary>
        private bool TryActivatePlannedBlueprint(UnitActor u)
        {
            bool blocked = IsBuildFootprintBlocked(u.transform.position, u.Stats.Radius, u.PlayerId, u)
                || (u.ClaimedDeposit != null && u.ClaimedDeposit.IsClaimed);
            if (blocked)
            {
                NotifyPlayer(u.PlayerId, $"{u.Stats.DisplayName}: Bauplatz wurde inzwischen belegt — Bauplan verworfen.", Palette.UiWarning);
                u.ClaimedDeposit = null; // Knoten gehört dann jemand anderem – nicht freigeben
                u.AbortUnstartedBlueprint();
                return false;
            }

            u.SetPlanned(false);
            if (u.ClaimedDeposit != null) u.ClaimedDeposit.IsClaimed = true;

            for (int i = 0; i < Units.Count; i++)
            {
                var other = Units[i];
                if (other == null || other == u || !other.IsPlanned || other.PlayerId == u.PlayerId || !other.IsAlive) continue;
                float limit = u.Stats.Radius + other.Stats.Radius - 0.25f;
                bool overlap = Mathf.Abs(other.transform.position.x - u.transform.position.x) < limit
                    && Mathf.Abs(other.transform.position.z - u.transform.position.z) < limit;
                bool sameDeposit = other.ClaimedDeposit != null && other.ClaimedDeposit == u.ClaimedDeposit;
                if (overlap || sameDeposit)
                {
                    NotifyPlayer(other.PlayerId, $"{other.Stats.DisplayName}: Commander {u.PlayerId + 1} baut dort schon — Bauplan verworfen.", Palette.UiWarning);
                    other.ClaimedDeposit = null;
                    other.AbortUnstartedBlueprint();
                }
            }
            return true;
        }

        /// <summary>Position und Größe des befohlenen Ziels; false, wenn es nicht mehr existiert.</summary>
        private bool TryGetForcedTarget(UnitActor u, out Vector3 pos, out float radius)
        {
            pos = default; radius = 0f;
            if (u.ForcedZombie != null)
            {
                if (u.ForcedZombie.Hp <= 0f) return false;
                // Im Nebel verschwunden: Ziel aufgeben statt blind hinterherzujagen
                if (FogOfWar.Active && !FogOfWar.IsDetected(u.ForcedZombie.Position)) return false;
                pos = u.ForcedZombie.Position; radius = u.ForcedZombie.Radius;
                return true;
            }
            if (u.ForcedStructure is OriginHive h && h != null && h.IsAlive) { pos = h.transform.position; radius = 6f; return true; }
            if (u.ForcedStructure is BreedStructure s && s != null && s.IsAlive) { pos = s.transform.position; radius = s.Radius; return true; }
            return false;
        }

        /// <summary>Einheit mit Angriffsbefehl fährt in Reichweite und bleibt dort; Ziel tot → Befehl erledigt.</summary>
        private void TickForcedTarget(UnitActor u)
        {
            if (!TryGetForcedTarget(u, out Vector3 pos, out float radius)) { u.ClearForcedTarget(); return; }
            if (u.IsBomberAircraft) return; // Bomber fliegen ihre Anflüge selbst
            u.ChaseForcedTarget(pos, Mathf.Max(3f, u.EffectiveAttackRange * 0.9f + radius));
        }

        private void TryUnitFire(UnitActor u)
        {
            if (u.IsTacticalLauncher || u.IsTacticalDefense) return; // eigene Logik (MatchSimulation.Tactical)
            float range = u.EffectiveAttackRange;
            // Bomber werfen nur ab, wenn das Ziel fast direkt unter ihnen ist (Überflug)
            if (u.IsBomberAircraft) range = UnitActor.BombDropRadius;
            var mask = UnitDefinitions.GetTargetMask(u.Archetype);
            ZombieEntity zombieTarget = null;
            OriginHive hiveTarget = null;
            BreedStructure structureTarget = null;
            bool ground = (mask & WeaponTargetMask.Ground) != 0;
            // Nebel des Krieges: Zombies nur in Sicht oder auf dem Radar, Nester/Bauten nur wenn schon entdeckt
            bool fog = FogOfWar.Active;
            // Radar reicht zum Beschießen (wichtig für Artillerie), Sicht ist für Einzelheiten
            System.Func<Vector3, bool> visible = fog ? FogOfWar.IsDetected : (System.Func<Vector3, bool>)null;
            // Befohlenes Ziel (Rechtsklick) hat Vorrang, sobald es in Reichweite ist
            if (u.HasForcedTarget && TryGetForcedTarget(u, out Vector3 fPos, out float fRad)
                && new Vector2(fPos.x - u.transform.position.x, fPos.z - u.transform.position.z).magnitude <= range + fRad + 1f)
            {
                if (u.ForcedZombie != null) { if (ZombieHordeManager.MaskHits(u.ForcedZombie, mask, MapGrid)) zombieTarget = u.ForcedZombie; }
                else if (u.ForcedStructure is OriginHive fh) { if (ground) hiveTarget = fh; }
                else if (u.ForcedStructure is BreedStructure fs) { if (ground) structureTarget = fs; }
            }
            if (zombieTarget != null || hiveTarget != null || structureTarget != null) { }
            else if (UnitDefinitions.IsGameEnder(u.Archetype))
            {
                // Spielbeender: zuerst Breed-Bauten (Silos, Kanonen …), dann Nester, erst dann Zombies
                structureTarget = ground
                    ? (FindNearestBreedStructure(u.transform.position, range + 4f, fog, onlyGameEnders: true)
                       ?? FindNearestBreedStructure(u.transform.position, range + 4f, fog))
                    : null;
                hiveTarget = structureTarget == null && ground ? FindNearestHive(u.transform.position, range + 6f, fog) : null;
                zombieTarget = structureTarget == null && hiveTarget == null
                    ? HordeManager?.FindNearestZombie(u.transform.position, range, mask, MapGrid, visible) : null;
            }
            else
            {
                zombieTarget = HordeManager?.FindNearestZombie(u.transform.position, range, mask, MapGrid, visible);
                hiveTarget = zombieTarget == null && ground ? FindNearestHive(u.transform.position, range + 6f, fog) : null;
                structureTarget = zombieTarget == null && hiveTarget == null && ground
                    ? FindNearestBreedStructure(u.transform.position, range + 4f, fog) : null;
            }
            if (zombieTarget == null && hiveTarget == null && structureTarget == null) return;
            int pid = Mathf.Clamp(u.PlayerId, 0, MaxCoopPlayers - 1);
            var eco = Economies[pid];
            var fac = GetPlayerFaction(pid);
            if (u.Stats.ShotEnergyCost > 0f && !eco.TrySpendInstant(u.Stats.ShotEnergyCost, 0f))
                return;

            Vector3 targetPos = zombieTarget != null ? zombieTarget.Position + Vector3.up * (zombieTarget.IsAir ? 7.5f : 1.1f)
                : hiveTarget != null ? hiveTarget.transform.position + Vector3.up * 3.5f
                : structureTarget.transform.position + Vector3.up * 3f;
            // Einschlag auf der Außenseite des Modells statt in dessen Mitte (Hitbox = Körpergröße)
            float hitRadius = zombieTarget != null ? zombieTarget.Radius * 0.7f : hiveTarget != null ? 5f : structureTarget.Radius * 0.85f;
            Vector3 fromShooter = targetPos - u.transform.position;
            fromShooter.y = 0f;
            if (fromShooter.sqrMagnitude > hitRadius * hitRadius * 4f)
                targetPos -= fromShooter.normalized * hitRadius;
            u.AimAndRecordFire(targetPos);

            // Geschoss mit Flugzeit und Trefferchance (Schaden beim Einschlag, siehe MatchSimulation.Projectiles)
            FireProjectile(u, zombieTarget, zombieTarget == null ? hiveTarget : null, targetPos, mask,
                zombieTarget == null && hiveTarget == null ? structureTarget : null);
        }
    }
}
