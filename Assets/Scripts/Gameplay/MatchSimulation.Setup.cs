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
    /// <summary>Match-Start (Solo/Koop), Spieler-Startplätze und Erzeugen/Entfernen von Einheiten.</summary>
    public partial class MatchSimulation
    {
        public void SelectFactionAndDeploy(FactionId factionId)
        {
            IsNetworkClientOnly = false;
            LocalPlayerId = 0;
            ActivePlayerCount = 1;
            for (int i = 0; i < MaxCoopPlayers; i++) PlayerFactions[i] = factionId;
            UnitActor.ShowTeamColors = false;
            UnitActor.LocalViewerId = 0;
            FactionDefinitions.SelectedFaction = factionId;
            PlayerStartSpots[0] = StartLocations.Clamp(StartLocations.SelectedIndex);
            FogOfWar.EnabledThisMatch = GameSettings.FogOfWar;
            FogOfWar.Ensure();

            ClearAllPlayerUnits();
            for (int i = 0; i < MaxCoopPlayers; i++)
                Economies[i] = new PlayerEconomy(i);

            // Ausbruch neu auslosen, damit er nie auf der gewählten Startinsel liegt.
            var boot = BattlefieldBootstrap.Instance;
            if (boot != null)
            {
                boot.SpawnBreedOutbreakByRegionIndex(boot.PickOutbreakRegionIndexFor(PlayerStartSpots, 1), spawnGuardZombies: true);
                EvolutionManager?.Initialize();
            }

            SpawnFactionStartingForces(FactionDefinitions.Get(factionId));

            GameLoop.Instance?.StartMatch();
            StrategicCameraController.Instance?.FocusOn(PlayerSpawnPoint, 68f);
            RtsPlayerController.Instance?.SelectCommander();

            CommanderRadioQuote?.Invoke(LocalFaction.DeployQuote);
            Notice?.Invoke($"BREED-AUSBRUCH AUF {OutbreakIslandName.ToUpper()} — Baue T1 Masse, Energie & Fabrik mit deinem ACU!", Palette.HiveCore);
        }

        public void ConfigureCoopMatch(int localPlayerId, int playerCount, FactionId[] factions, int[] startSpots, int outbreakRegionIndex, bool isClientOnly, bool fogOfWar)
        {
            FogOfWar.EnabledThisMatch = fogOfWar;
            FogOfWar.Ensure();
            IsNetworkClientOnly = isClientOnly;
            LocalPlayerId = Mathf.Clamp(localPlayerId, 0, MaxCoopPlayers - 1);
            ActivePlayerCount = Mathf.Clamp(playerCount, 1, MaxCoopPlayers);
            UnitActor.ShowTeamColors = ActivePlayerCount > 1;
            UnitActor.LocalViewerId = LocalPlayerId;
            for (int i = 0; i < MaxCoopPlayers; i++)
            {
                PlayerFactions[i] = (factions != null && i < factions.Length) ? factions[i] : FactionId.Directorate;
                PlayerStartSpots[i] = StartLocations.Clamp((startSpots != null && i < startSpots.Length) ? startSpots[i] : i);
                Economies[i] = new PlayerEconomy(i);
            }
            FactionDefinitions.SelectedFaction = PlayerFactions[LocalPlayerId];

            ClearAllPlayerUnits();
            BattlefieldBootstrap.Instance?.SpawnBreedOutbreakByRegionIndex(outbreakRegionIndex, spawnGuardZombies: !isClientOnly);
            EvolutionManager?.Initialize();

            PlayerSpawnPoint = GetPlayerSpawnPoint(LocalPlayerId);

            if (!isClientOnly)
            {
                for (int pid = 0; pid < ActivePlayerCount; pid++)
                {
                    Vector3 sp = GetPlayerSpawnPoint(pid);
                    SpawnUnit(pid, UnitArchetype.Commander, sp, constructed: true, GetPlayerFaction(pid));
                }
                RebuildZombieFlowFields();
                RtsPlayerController.Instance?.SelectCommander();
            }
            else
            {
                _clientPendingInitialSelect = true;
            }

            GameLoop.Instance?.StartMatch();
            StrategicCameraController.Instance?.FocusOn(PlayerSpawnPoint, 68f);

            CommanderRadioQuote?.Invoke(LocalFaction.DeployQuote);
            Notice?.Invoke($"KOOP-EINSATZ ({ActivePlayerCount} COMMANDER) AUF {OutbreakIslandName.ToUpper()}!", LocalFaction.AccentColor);
        }

        /// <summary>
        /// Kartenwechsel im Titel/in der Lobby: Einheiten, Breed-Gebäude, Zombies, Bürger und alle Weltlisten leeren.
        /// Die GameObjects der Welt selbst zerstört der Bootstrap (gemeinsamer World-Knoten).
        /// </summary>
        public void ClearWorldForMapChange()
        {
            ClearAllPlayerUnits();
            for (int i = 0; i < BreedStructures.Count; i++)
                if (BreedStructures[i] != null) Destroy(BreedStructures[i].gameObject);
            BreedStructures.Clear();
            HordeManager?.ClearAllZombies();
            CivilianCrowd?.ClearAll();
            Bridges.Clear();
            Districts.Clear();
            AlloyDeposits.Clear();
            Hives.Clear();
            Reclaimables.Clear();
        }

        private void ClearAllPlayerUnits()
        {
            for (int i = 0; i < Units.Count; i++)
            {
                if (Units[i] != null)
                {
                    if (Units[i].ClaimedDeposit != null) Units[i].ClaimedDeposit.IsClaimed = false;
                    Destroy(Units[i].gameObject);
                }
            }
            Units.Clear();
            _unitsById.Clear();
            for (int i = 0; i < Commanders.Length; i++) Commanders[i] = null;
            _nextUnitId = 1;
        }

        /// <summary>
        /// True Supreme Commander Start: You land with ONLY your T1 ACU Commander!
        /// Use your ACU to build T1 Mass Extractors, T1 Power Generators, Storages, and your first T1 Factory.
        /// </summary>
        public void SpawnFactionStartingForces(FactionConfig faction)
        {
            Vector3 sp = GetPlayerSpawnPoint(LocalPlayerId);
            PlayerSpawnPoint = sp;
            SpawnUnit(LocalPlayerId, UnitArchetype.Commander, sp, constructed: true, faction);
            RebuildZombieFlowFields();
        }

        public UnitActor SpawnUnit(int playerId, UnitArchetype archetype, Vector3 position, bool constructed, FactionConfig? overrideFaction = null)
        {
            return SpawnUnitWithId(_nextUnitId++, playerId, archetype, position, constructed, overrideFaction);
        }

        public UnitActor SpawnUnitWithId(int unitId, int playerId, UnitArchetype archetype, Vector3 position, bool constructed, FactionConfig? overrideFaction = null)
        {
            if (unitId >= _nextUnitId) _nextUnitId = unitId + 1;
            var fac = overrideFaction ?? GetPlayerFaction(playerId);
            var stats = UnitDefinitions.Get(archetype);
            bool sitOnWater = stats.IsNaval || (UnitDefinitions.GetPlacementRule(archetype) == BuildingPlacementRule.LandOrWater && MapGrid.IsNavigableWater(position));
            position.y = MapGrid.SampleSurfaceY(position, sitOnWater);

            var go = new GameObject($"{archetype}_{unitId}");
            go.transform.SetParent(transform, false);
            var actor = go.AddComponent<UnitActor>();
            actor.Initialize(unitId, playerId, archetype, fac, position, constructed);
            Units.Add(actor);
            _unitsById[unitId] = actor;

            int clampedPid = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            if (archetype == UnitArchetype.Commander)
                Commanders[clampedPid] = actor;

            return actor;
        }

        public void RemoveClientUnitAt(int index)
        {
            var u = Units[index];
            if (u != null)
            {
                if (u.ClaimedDeposit != null) u.ClaimedDeposit.IsClaimed = false;
                Destroy(u.gameObject);
                _unitsById.Remove(u.UnitId);
            }
            Units.RemoveAt(index);
        }

        public void SelectClientCommanderIfPending()
        {
            if (_clientPendingInitialSelect && LocalCommander != null && LocalCommander.IsAlive)
            {
                _clientPendingInitialSelect = false;
                RtsPlayerController.Instance?.SelectCommander();
            }
        }
    }
}
