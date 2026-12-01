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
    /// <summary>Reaktionen auf Welt-Ereignisse (Brücken, Städte, Evolution, Nester), Zombie-Wegfindung und Siegbedingungen.</summary>
    public partial class MatchSimulation
    {
        public bool HasActiveBioScanner(int playerId = -1)
        {
            if (playerId < 0) playerId = LocalPlayerId;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.IsAlive && u.IsConstructed && u.PlayerId == playerId &&
                    (u.Archetype == UnitArchetype.BioScanner || u.Archetype == UnitArchetype.OmniRadarT3))
                    return true;
            }
            return false;
        }

        public void RebuildZombieFlowFields()
        {
            var goals = new List<Vector3>();
            for (int i = 0; i < Districts.Count; i++)
            {
                if (!Districts[i].IsFallen && !Districts[i].IsEvacuated)
                    goals.Add(Districts[i].transform.position);
            }
            for (int pid = 0; pid < ActivePlayerCount; pid++)
            {
                var cmdr = Commanders[pid];
                if (cmdr != null && cmdr.IsAlive)
                    goals.Add(cmdr.transform.position);
            }
            if (goals.Count == 0)
                goals.Add(PlayerSpawnPoint);

            MapGrid.RebuildFlowFields(goals);
        }

        private void OnBridgeStateChanged(BridgeStructure bridge)
        {
            ApplyBridgeTerrain(bridge);
            RebuildZombieFlowFields();
        }

        private void ApplyBridgeTerrain(BridgeStructure bridge)
        {
            MapGrid.SetOrientedSegmentTerrain(
                bridge.StartPoint, bridge.EndPoint, bridge.BridgeWidth,
                bridge.IsIntact ? CellTerrain.BridgeIntact : CellTerrain.BridgeDestroyed);
        }

        private void OnCiviliansInfected(CityDistrict district, int count)
        {
            EvolutionManager?.AddInfectionBiomass(count);
            int newZombies = Mathf.Clamp(count, 1, 3);
            for (int i = 0; i < newZombies; i++)
            {
                Vector3 pos = district.transform.position + new Vector3(UnityEngine.Random.Range(-8f, 8f), 0f, UnityEngine.Random.Range(-8f, 8f));
                HordeManager?.SpawnZombie(ZombieKind.Runner, pos, EvolutionManager);
            }
            if (district.IsFallen)
            {
                MilestoneAnnouncement?.Invoke($"{district.DistrictName} ÜBERRANNT! Breed-Biomasse steigt!", Palette.UiDanger);
                RebuildZombieFlowFields();
            }
        }

        private void OnDistrictEvacuated(CityDistrict district) => RebuildZombieFlowFields();
        private void OnEvolutionTriggered(EvolutionInfo info)
        {
            Color col = info.Severity switch
            {
                EvolutionSeverity.RedApexCatastrophe => Palette.UiDanger,
                EvolutionSeverity.OrangeMutation => Palette.AlloyAccent,
                _ => Palette.EnergyAccent
            };
            MilestoneAnnouncement?.Invoke($"BREED-EVOLUTION: {info.Title} — {info.Description}", col);
            CommanderRadioQuote?.Invoke(LocalFaction.EvolutionQuote);
        }

        private void OnHiveDestroyed(OriginHive hive)
        {
            if (hive.IsPrimary)
            {
                GameLoop.Instance?.TriggerVictory("Ursprungs-Nest ausgelöscht! Der 1000m-Archipel 2120 ist gerettet.");
            }
            else
            {
                for (int pid = 0; pid < ActivePlayerCount; pid++)
                    Economies[pid].AddReclaim(1500f, 450f);
                MilestoneAnnouncement?.Invoke("Sporen-Nebennest zerstört! (+1500E / +450 Masse pro Commander)", Palette.CivilianAccent);
            }
        }

        private void CheckEndConditions()
        {
            bool anyCommanderAlive = false;
            for (int pid = 0; pid < ActivePlayerCount; pid++)
            {
                if (Commanders[pid] != null && Commanders[pid].IsAlive)
                {
                    anyCommanderAlive = true;
                    break;
                }
            }
            if (!anyCommanderAlive)
            {
                GameLoop.Instance?.TriggerDefeat(ActivePlayerCount > 1
                    ? "Alle Koop-ACU Commander wurden zerstört."
                    : "Dein ACU Commander wurde zerstört.");
                return;
            }

            bool anyDistrictStanding = false;
            for (int i = 0; i < Districts.Count; i++)
                if (!Districts[i].IsFallen) { anyDistrictStanding = true; break; }
            if (!anyDistrictStanding)
                GameLoop.Instance?.TriggerDefeat("Alle Insel-Städte fielen an die Breed.");
        }
    }
}
