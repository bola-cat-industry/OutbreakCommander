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

            ObstacleMap.Rebuild(this);
            ObstacleMap.MarkCells(MapGrid, MapGrid.ObstacleCost, wallCost: 14, buildingCost: 6);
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
                int boost = Mathf.RoundToInt(DifficultySettings.Current.FallenCityBoost * 100f);
                AnnounceToAll($"{district.DistrictName} ÜBERRANNT — Breed +{boost}% stärker! Zurückerobern: Gebiet säubern und halten.", Palette.UiDanger);
                RebuildZombieFlowFields();
            }
        }

        private void OnDistrictEvacuated(CityDistrict district) => RebuildZombieFlowFields();

        /// <summary>60 s vor einer neuen Breed-Mutation: Banner und Ansage für alle.</summary>
        private void OnEvolutionWarning(EvolutionInfo next)
        {
            bool scanner = HasActiveBioScanner();
            string what = scanner ? $"{next.Title} — {next.Description}" : "Art unbekannt (Bio-Radar zeigt sie)";
            BannerToAll($"WARNUNG: NEUE BREED-MUTATION IN 60 s — {what}", Palette.UiWarning);
            PlayVoiceToAll("breed_warning");
        }

        /// <summary>
        /// Host, jeden Schritt: Rückeroberung gefallener Städte und Stärke der Breed
        /// (je überrannter Stadt + Bonus laut Schwierigkeit, Rückeroberung senkt ihn wieder).
        /// </summary>
        private void TickCityControl(float dt)
        {
            int fallen = 0;
            for (int i = 0; i < Districts.Count; i++)
            {
                var d = Districts[i];
                if (d == null || !d.IsFallen) continue;

                Vector3 c = d.transform.position;
                // bis zu 2 versprengte Zombies blockieren die Rückeroberung nicht
                bool zombies = HordeManager != null && HordeManager.CountZombiesNear(c, CityDistrict.RecaptureRadius) > 2;
                bool players = false;
                float r2 = CityDistrict.RecaptureRadius * CityDistrict.RecaptureRadius;
                for (int u = 0; u < Units.Count && !players; u++)
                {
                    var unit = Units[u];
                    if (unit == null || !unit.IsAlive || !unit.IsConstructed || unit.Stats.IsAir) continue;
                    Vector3 p = unit.transform.position;
                    players = (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z) <= r2;
                }

                if (!d.TickRecapture(dt, players, zombies)) fallen++;
            }

            if (HordeManager != null)
                HordeManager.CityCaptureMultiplier = 1f + DifficultySettings.Current.FallenCityBoost * fallen;
        }

        private void OnDistrictRecaptured(CityDistrict district)
        {
            AnnounceToAll($"{district.DistrictName} ZURÜCKEROBERT — die Breed wird schwächer!", Palette.CivilianAccent);
            RebuildZombieFlowFields();
        }
        private void OnEvolutionTriggered(EvolutionInfo info)
        {
            Color col = info.Severity switch
            {
                EvolutionSeverity.RedApexCatastrophe => Palette.UiDanger,
                EvolutionSeverity.PurpleOddity => Palette.Hex("#C77DFF"),
                EvolutionSeverity.OrangeMutation => Palette.AlloyAccent,
                _ => Palette.EnergyAccent
            };
            MilestoneAnnouncement?.Invoke($"BREED-EVOLUTION: {info.Title} — {info.Description}", col);
            SynthAudioManager.Instance?.PlayVoice("breed_mutation");
            OnEvolutionSideEffects(info);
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
                AnnounceToAll("Sporen-Nebennest zerstört! (+1500E / +450 Masse pro Commander)", Palette.CivilianAccent);
            }
        }

        private readonly bool[] _commanderWasAlive = new bool[MaxCoopPlayers];

        /// <summary>
        /// Verloren erst, wenn die ACUs ALLER Spieler zerstört sind. Gefallene Städte machen die Breed stärker,
        /// beenden das Spiel aber nicht. Fällt im Koop ein einzelner Commander, bekommen alle einen Hinweis.
        /// </summary>
        private void CheckEndConditions()
        {
            bool anyCommanderAlive = false;
            for (int pid = 0; pid < ActivePlayerCount; pid++)
            {
                bool alive = Commanders[pid] != null && Commanders[pid].IsAlive;
                if (_commanderWasAlive[pid] && !alive && ActivePlayerCount > 1)
                    AnnounceToAll($"COMMANDER {pid + 1} IST GEFALLEN — seine Truppen kämpfen weiter!", Palette.UiDanger);
                _commanderWasAlive[pid] = alive;
                anyCommanderAlive |= alive;
            }

            if (!anyCommanderAlive)
            {
                GameLoop.Instance?.TriggerDefeat(ActivePlayerCount > 1
                    ? "Alle Koop-ACU Commander wurden zerstört."
                    : "Dein ACU Commander wurde zerstört.");
            }
        }
    }
}
