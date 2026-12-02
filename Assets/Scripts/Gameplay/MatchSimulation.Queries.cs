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
    /// <summary>Abfragen auf der Welt: Einheiten-Suche, Bauplatz-Prüfung, Andock-Raster und nächstgelegene Objekte.</summary>
    public partial class MatchSimulation
    {
        public UnitActor FindUnitById(int id)
        {
            return _unitsById.TryGetValue(id, out var u) && u != null ? u : null;
        }

        /// <param name="forPlayer">Für wen geprüft wird (-1 = lokaler Spieler). Baupläne anderer Spieler blockieren nicht.</param>
        /// <param name="ignore">Diese Einheit nicht mitzählen (z. B. der Bauplan selbst).</param>
        public bool IsBuildFootprintBlocked(Vector3 buildPos, float radius, int forPlayer = -1, UnitActor ignore = null)
        {
            if (forPlayer < 0) forPlayer = LocalPlayerId;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || u == ignore || !u.IsAlive || !u.Stats.IsBuilding) continue;
                if (u.IsPlanned && u.PlayerId != forPlayer) continue;
                float limit = radius + u.Stats.Radius - 0.25f;
                if (Mathf.Abs(buildPos.x - u.transform.position.x) < limit && Mathf.Abs(buildPos.z - u.transform.position.z) < limit)
                    return true;
            }

            Vector2 posXZ = new Vector2(buildPos.x, buildPos.z);
            for (int i = 0; i < Districts.Count; i++)
            {
                var d = Districts[i];
                if (d == null) continue;
                if (Vector2.Distance(posXZ, new Vector2(d.transform.position.x, d.transform.position.z)) < radius + 8.5f)
                    return true;
            }

            for (int i = 0; i < Hives.Count; i++)
            {
                var h = Hives[i];
                if (h == null || !h.IsAlive) continue;
                if (Vector2.Distance(posXZ, new Vector2(h.transform.position.x, h.transform.position.z)) < radius + 7.5f)
                    return true;
            }

            return false;
        }

        public static bool HasAdjacencySynergy(UnitArchetype placing, UnitActor neighbor)
        {
            if (neighbor == null || !neighbor.Stats.IsBuilding) return false;
            bool placingPower = placing == UnitArchetype.PowerGenerator || placing == UnitArchetype.PowerGeneratorT2 || placing == UnitArchetype.PowerGeneratorT3 || placing == UnitArchetype.SolarSunCore;
            bool placingFab = placing == UnitArchetype.MassFabricatorT1 || placing == UnitArchetype.MassFabricatorT2 || placing == UnitArchetype.MassFabricatorT3;
            bool placingFactory = placing == UnitArchetype.LandFactory || placing == UnitArchetype.AirFactory || placing == UnitArchetype.NavalShipyard || placing == UnitArchetype.SupportCommandGate;
            bool placingShield = placing == UnitArchetype.ShieldGenerator || placing == UnitArchetype.ShieldGeneratorT3 || placing == UnitArchetype.SolarAegisTower;
            bool placingTurret = placing == UnitArchetype.DefenseTurret || placing == UnitArchetype.AntiAirTurret || placing == UnitArchetype.TorpedoLauncher
                || placing == UnitArchetype.HeavyDefenseT2 || placing == UnitArchetype.FlakTurretT2 || placing == UnitArchetype.TorpedoDefenseT2
                || placing == UnitArchetype.ArtilleryT2 || placing == UnitArchetype.HeavyArtilleryT3 || placing == UnitArchetype.TacticalMissileLauncher
                || placing == UnitArchetype.SamLauncherT3 || placing == UnitArchetype.RavagerBunker || placing == UnitArchetype.SolarAegisTower
                || placing == UnitArchetype.ExpArtillery || placing == UnitArchetype.ExpOrbitalLance || placing == UnitArchetype.ExpHailstormArty;

            if (placing == UnitArchetype.MassStorage && (neighbor.Archetype == UnitArchetype.AlloyExtractor || neighbor.IsFactory || neighbor.IsMassFabricator)) return true;
            if (placing == UnitArchetype.EnergyStorage && (neighbor.IsPowerGenerator || neighbor.IsFactory || neighbor.IsAreaShieldGenerator || neighbor.IsMassFabricator)) return true;
            if (placingPower && (neighbor.IsFactory || neighbor.Archetype == UnitArchetype.EnergyStorage || neighbor.IsAreaShieldGenerator || neighbor.IsDefenseTurret || neighbor.IsMassFabricator)) return true;
            if (placingFab && (neighbor.IsPowerGenerator || neighbor.Archetype == UnitArchetype.EnergyStorage || neighbor.Archetype == UnitArchetype.MassStorage)) return true;
            if (placingFactory && (neighbor.IsPowerGenerator || neighbor.Archetype == UnitArchetype.EnergyStorage || neighbor.Archetype == UnitArchetype.MassStorage || neighbor.Archetype == UnitArchetype.AlloyExtractor)) return true;
            if ((placingShield || placingTurret) && neighbor.IsPowerGenerator) return true;
            return false;
        }

        public bool IsPlacementTerrainValid(UnitArchetype arch, Vector3 pos)
        {
            var stats = UnitDefinitions.Get(arch);
            var rule = UnitDefinitions.GetPlacementRule(arch);
            if (rule == BuildingPlacementRule.WaterOnly)
            {
                return stats.RequiresCoastWater && arch == UnitArchetype.NavalShipyard
                    ? MapGrid.IsCoastalWater(pos, 28f)
                    : MapGrid.IsNavigableWater(pos);
            }
            if (rule == BuildingPlacementRule.LandOrWater)
                return MapGrid.IsWalkableGround(pos, amphibious: true);
            if (!stats.IsAir && !stats.IsNaval)
                return MapGrid.IsWalkableGround(pos, amphibious: stats.IsAmphibious);
            return true;
        }

        public void CollectAdjacencySnapSlots(UnitArchetype placing, Vector3 cursorWorld, List<Vector3> outSlots, out UnitActor anchorBuilding, int forPlayer = -1)
        {
            if (forPlayer < 0) forPlayer = LocalPlayerId;
            outSlots.Clear();
            anchorBuilding = null;
            var stats = UnitDefinitions.Get(placing);
            if (!stats.IsBuilding && !stats.IsExperimental) return;
            var rule = UnitDefinitions.GetPlacementRule(placing);
            if (rule == BuildingPlacementRule.MassDeposit) return;

            float bestDistSqr = 18f * 18f;
            Vector2 cXZ = new Vector2(cursorWorld.x, cursorWorld.z);
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.Stats.IsBuilding) continue;
                if (u.IsPlanned && u.PlayerId != forPlayer) continue;
                if (!HasAdjacencySynergy(placing, u)) continue;
                Vector2 uXZ = new Vector2(u.transform.position.x, u.transform.position.z);
                float dSqr = (uXZ - cXZ).sqrMagnitude;
                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    anchorBuilding = u;
                }
            }
            if (anchorBuilding == null) return;

            float r = stats.Radius;
            float nr = anchorBuilding.Stats.Radius;
            float flush = nr + r;
            float nx = anchorBuilding.transform.position.x;
            float nz = anchorBuilding.transform.position.z;
            bool sitWater = rule == BuildingPlacementRule.WaterOnly;

            void TryAdd(float sx, float sz)
            {
                Vector3 candidate = new Vector3(sx, 0f, sz);
                candidate.y = MapGrid.SampleSurfaceY(candidate, sitWater || (rule == BuildingPlacementRule.LandOrWater && MapGrid.IsNavigableWater(candidate)));
                if (IsPlacementTerrainValid(placing, candidate) && !IsBuildFootprintBlocked(candidate, r, forPlayer))
                    outSlots.Add(candidate);
            }

            if (nr >= r)
            {
                int perSide = Mathf.Max(1, Mathf.FloorToInt((nr * 2f + 0.05f) / (r * 2f)));
                for (int k = 0; k < perSide; k++)
                {
                    float along = (k - (perSide - 1) * 0.5f) * (r * 2f);
                    TryAdd(nx + flush, nz + along);
                    TryAdd(nx - flush, nz + along);
                    TryAdd(nx + along, nz + flush);
                    TryAdd(nx + along, nz - flush);
                }
            }
            else
            {
                TryAdd(nx + flush, nz);
                TryAdd(nx - flush, nz);
                TryAdd(nx, nz + flush);
                TryAdd(nx, nz - flush);
            }
        }

        public Vector3 ComputeSnappedBuildPosition(UnitArchetype placing, Vector3 rawWorldPos, int forPlayer = -1)
        {
            var rule = UnitDefinitions.GetPlacementRule(placing);
            if (rule == BuildingPlacementRule.MassDeposit)
            {
                var dep = FindNearestUnclaimedDeposit(rawWorldPos, 16f);
                if (dep != null) return dep.transform.position;
            }

            CollectAdjacencySnapSlots(placing, rawWorldPos, _snapTemp, out _, forPlayer);
            if (_snapTemp.Count > 0)
            {
                float bestDistSqr = 2.65f * 2.65f;
                Vector3 bestSlot = Vector3.zero;
                bool found = false;
                Vector2 rawXZ = new Vector2(rawWorldPos.x, rawWorldPos.z);
                for (int i = 0; i < _snapTemp.Count; i++)
                {
                    float dSqr = (new Vector2(_snapTemp[i].x, _snapTemp[i].z) - rawXZ).sqrMagnitude;
                    if (dSqr < bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestSlot = _snapTemp[i];
                        found = true;
                    }
                }
                if (found) return bestSlot;
            }

            return new Vector3(Mathf.Round(rawWorldPos.x / 1.5f) * 1.5f, rawWorldPos.y, Mathf.Round(rawWorldPos.z / 1.5f) * 1.5f);
        }

        public AlloyDeposit FindNearestUnclaimedDeposit(Vector3 pos, float maxDist)
        {
            AlloyDeposit best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < AlloyDeposits.Count; i++)
            {
                var d = AlloyDeposits[i];
                if (d == null || d.IsClaimed) continue;
                float sqr = (new Vector2(d.transform.position.x - pos.x, d.transform.position.z - pos.z)).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = d; }
            }
            return best;
        }

        public ReclaimableProp FindNearestReclaimable(Vector3 pos, float maxDist)
        {
            ReclaimableProp best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < Reclaimables.Count; i++)
            {
                var p = Reclaimables[i];
                if (p == null || p.IsDepleted) continue;
                float sqr = (new Vector2(p.transform.position.x - pos.x, p.transform.position.z - pos.z)).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = p; }
            }
            return best;
        }

        private OriginHive FindNearestHive(Vector3 pos, float maxDist, bool onlyKnown = false)
        {
            OriginHive best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < Hives.Count; i++)
            {
                var h = Hives[i];
                if (h == null || !h.IsAlive) continue;
                if (onlyKnown && !FogOfWar.IsKnown(h)) continue;
                float sqr = (h.transform.position - pos).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = h; }
            }
            return best;
        }
    }
}
