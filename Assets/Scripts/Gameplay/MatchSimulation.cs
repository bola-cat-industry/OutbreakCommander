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
    /// <summary>
    /// Authentic Supreme Commander 2120 Simulation:
    /// - Start with T1 ACU Commander only (builds T1 structures)
    /// - Individual Factory Upgrades (T1 -> T2 -> T3) unlocking T1/T2/T3 Engineers & Units
    /// - T3 Engineers & T3-upgraded ACU build T4 Experimentals directly on terrain
    /// - ACU Self-Upgrades (Engineering Suite T2/T3, Heavy Weapon, Personal Shield)
    /// - True Build Power (NO self-building blueprints without an ACU/Engineer beaming!) + Assist + Reclaim
    /// - Mass & Energy Storages, Adjacency Bonuses (+50% Mass with 4 storages!), and real Energy Stall!
    /// </summary>
    public class MatchSimulation : MonoBehaviour
    {
        public static MatchSimulation Instance { get; private set; }

        public const int MaxCoopPlayers = 4;
        public static int LocalPlayerId { get; set; } = 0;

        public CommandBus CommandBus { get; private set; }
        public MapGrid MapGrid { get; private set; }
        public PlayerEconomy[] Economies { get; private set; }
        public readonly FactionId[] PlayerFactions = new FactionId[MaxCoopPlayers];
        public readonly UnitActor[] Commanders = new UnitActor[MaxCoopPlayers];
        public int ActivePlayerCount { get; private set; } = 1;
        public bool IsNetworkClientOnly { get; set; }

        public PlayerEconomy LocalEconomy => Economies[Mathf.Clamp(LocalPlayerId, 0, MaxCoopPlayers - 1)];
        public FactionConfig LocalFaction => GetPlayerFaction(LocalPlayerId);
        public UnitActor LocalCommander => Commanders[Mathf.Clamp(LocalPlayerId, 0, MaxCoopPlayers - 1)];

        public float OverchargeCooldown { get; private set; }
        public string OutbreakIslandName { get; set; } = "Unbekannte Insel";
        public Vector3 PlayerSpawnPoint { get; set; } = new Vector3(-185f, 8.6f, -165f);

        public readonly List<UnitActor> Units = new List<UnitActor>();
        /// <summary>Schnelle Suche nach UnitId (Netzwerk-Snapshots fragen das für jede Einheit 12× pro Sekunde ab).</summary>
        private readonly Dictionary<int, UnitActor> _unitsById = new Dictionary<int, UnitActor>();
        public readonly List<BridgeStructure> Bridges = new List<BridgeStructure>();
        public readonly List<AlloyDeposit> AlloyDeposits = new List<AlloyDeposit>();
        public readonly List<CityDistrict> Districts = new List<CityDistrict>();
        public readonly List<OriginHive> Hives = new List<OriginHive>();
        public readonly List<ReclaimableProp> Reclaimables = new List<ReclaimableProp>();

        public ZombieEvolutionManager EvolutionManager { get; private set; }
        public ZombieHordeManager HordeManager { get; private set; }
        public CivilianCrowdManager CivilianCrowd { get; private set; }

        private int _nextUnitId = 1;
        private float _flowRefreshTimer;
        private float _titleDemoTimer;
        private bool _clientPendingInitialSelect;

        public event Action<string, Color> MilestoneAnnouncement;
        public event Action<string> CommanderRadioQuote;
        public event Action<GameCommand> NetworkCommandSubmitted;

        /// <summary>Startplatz je Spieler (Index in <see cref="StartLocations.All"/>).</summary>
        public readonly int[] PlayerStartSpots = new int[MaxCoopPlayers];

        private void Awake()
        {
            Instance = this;
            LocalPlayerId = 0;
            ActivePlayerCount = 1;
            IsNetworkClientOnly = false;
            for (int i = 0; i < MaxCoopPlayers; i++)
            {
                PlayerFactions[i] = FactionDefinitions.SelectedFaction;
                PlayerStartSpots[i] = StartLocations.Clamp(i);
            }
            PlayerStartSpots[0] = StartLocations.Clamp(StartLocations.SelectedIndex);

            CommandBus = new CommandBus();
            CommandBus.CommandExecuted += ExecuteCommand;

            Economies = new PlayerEconomy[MaxCoopPlayers];
            for (int i = 0; i < MaxCoopPlayers; i++)
                Economies[i] = new PlayerEconomy(i);

            // 1000m x 1000m 3D Continental World (250 x 250 cells at 4m)
            MapGrid = new MapGrid(250, 250, 4f, TerrainBuilder2120.WaterLevel);
        }

        public FactionConfig GetPlayerFaction(int playerId)
        {
            int idx = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            return FactionDefinitions.Get(PlayerFactions[idx]);
        }

        public Vector3 GetPlayerSpawnPoint(int playerId)
        {
            int idx = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            Vector2 p = StartLocations.Get(PlayerStartSpots[idx]).Position;
            return new Vector3(p.x, MapGrid.SampleSurfaceY(new Vector3(p.x, 0f, p.y), false), p.y);
        }

        public void SubmitLocalCommand(GameCommand cmd)
        {
            cmd.PlayerId = LocalPlayerId;
            if (IsNetworkClientOnly)
                NetworkCommandSubmitted?.Invoke(cmd);
            else
                CommandBus.Submit(cmd);
        }

        public void AttachZombieSystems(ZombieEvolutionManager evo, ZombieHordeManager horde, CivilianCrowdManager crowd = null)
        {
            EvolutionManager = evo;
            HordeManager = horde;
            CivilianCrowd = crowd;
            EvolutionManager.Initialize();
            EvolutionManager.EvolutionTriggered += OnEvolutionTriggered;
        }

        public void RegisterBridge(BridgeStructure bridge)
        {
            Bridges.Add(bridge);
            bridge.BridgeStateChanged += OnBridgeStateChanged;
            ApplyBridgeTerrain(bridge);
        }

        public void RegisterDistrict(CityDistrict district)
        {
            Districts.Add(district);
            district.CiviliansInfected += OnCiviliansInfected;
            district.DistrictEvacuated += OnDistrictEvacuated;
            CivilianCrowd?.SpawnCitizensForDistrict(district, MapGrid, 14);
        }

        public void RegisterHive(OriginHive hive)
        {
            Hives.Add(hive);
            hive.HiveDestroyed += OnHiveDestroyed;
        }

        public void SelectFactionAndDeploy(FactionId factionId)
        {
            IsNetworkClientOnly = false;
            LocalPlayerId = 0;
            ActivePlayerCount = 1;
            for (int i = 0; i < MaxCoopPlayers; i++) PlayerFactions[i] = factionId;
            FactionDefinitions.SelectedFaction = factionId;
            PlayerStartSpots[0] = StartLocations.Clamp(StartLocations.SelectedIndex);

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
            MilestoneAnnouncement?.Invoke($"BREED-AUSBRUCH AUF {OutbreakIslandName.ToUpper()} — Baue T1 Masse, Energie & Fabrik mit deinem ACU!", Palette.HiveCore);
        }

        public void ConfigureCoopMatch(int localPlayerId, int playerCount, FactionId[] factions, int[] startSpots, int outbreakRegionIndex, bool isClientOnly)
        {
            IsNetworkClientOnly = isClientOnly;
            LocalPlayerId = Mathf.Clamp(localPlayerId, 0, MaxCoopPlayers - 1);
            ActivePlayerCount = Mathf.Clamp(playerCount, 1, MaxCoopPlayers);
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
            MilestoneAnnouncement?.Invoke($"KOOP-EINSATZ ({ActivePlayerCount} COMMANDER) AUF {OutbreakIslandName.ToUpper()}!", LocalFaction.AccentColor);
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

        public int TotalCiviliansAlive
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Districts.Count; i++) sum += Districts[i].CiviliansAlive;
                return sum;
            }
        }

        public int TotalCiviliansMax
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Districts.Count; i++) sum += Districts[i].MaxCivilians;
                return sum;
            }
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

        public void TriggerExternalMilestone(string msg, Color col) => MilestoneAnnouncement?.Invoke(msg, col);

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            if (loop.State == GameState.Title)
            {
                _titleDemoTimer -= Time.unscaledDeltaTime;
                if (_titleDemoTimer <= 0f && OriginHive.Primary != null)
                {
                    _titleDemoTimer = 0.75f;
                    Vector3 p = OriginHive.Primary.transform.position + new Vector3(UnityEngine.Random.Range(-18f, 18f), 2f, UnityEngine.Random.Range(-18f, 18f));
                    CombatVfxManager.Instance?.SpawnBurst(p, UnityEngine.Random.value > 0.45f ? Palette.HiveCore : Palette.ZombieMutant, 8, 10f, 1.1f);
                }
                return;
            }

            if (loop.State != GameState.Playing) return;

            float dt = Time.deltaTime;
            if (OverchargeCooldown > 0f) OverchargeCooldown = Mathf.Max(0f, OverchargeCooldown - dt);

            if (IsNetworkClientOnly)
            {
                HordeManager?.TickClientVisuals(dt);
                CivilianCrowd?.TickCitizens(dt, MapGrid, HordeManager?.ActiveZombies, Units, HordeManager, EvolutionManager);
                SelectClientCommanderIfPending();
                return;
            }

            CommandBus.ProcessPending();
            TickEconomyAndUnits(dt);

            EvolutionManager?.TickEvolution(dt);
            HordeManager?.TickHorde(dt, MapGrid, EvolutionManager, Hives, Units, Districts);
            CivilianCrowd?.TickCitizens(dt, MapGrid, HordeManager?.ActiveZombies, Units, HordeManager, EvolutionManager);
            StrategicMissileManager.Instance?.TickStrategicMissiles(dt, this);

            _flowRefreshTimer -= dt;
            if (_flowRefreshTimer <= 0f)
            {
                _flowRefreshTimer = 5.0f;
                RebuildZombieFlowFields();
            }

            CheckEndConditions();
        }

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
            var newlyProduced = new List<(int playerId, UnitArchetype type, Vector3 spawnPos, Vector3 rallyPos)>();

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

        public float GetAssistingBuildPower(UnitActor target)
        {
            float total = 0f;
            for (int i = 0; i < Units.Count; i++)
            {
                var b = Units[i];
                if (b != null && b.IsActivelyBeamingTarget(target))
                    total += b.EffectiveBuildPower;
            }
            return total;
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

        private void ExecuteCommand(GameCommand cmd)
        {
            switch (cmd.Type)
            {
                case CommandType.MoveUnits: ExecuteMoveCommand(cmd); break;
                case CommandType.BuildStructure: ExecuteBuildCommand(cmd); break;
                case CommandType.QueueUnit: ExecuteQueueUnitCommand(cmd); break;
                case CommandType.UpgradeStructure: ExecuteUpgradeStructureCommand(cmd); break;
                case CommandType.AcuSelfUpgrade: ExecuteAcuSelfUpgrade(cmd); break;
                case CommandType.AssistUnit: ExecuteAssistCommand(cmd); break;
                case CommandType.ReclaimNearest: ExecuteReclaimCommand(cmd); break;
                case CommandType.DetonateBridge: ExecuteBridgeCommand(cmd.PlayerId, cmd.ParamInt, detonate: true); break;
                case CommandType.RebuildBridge: ExecuteBridgeCommand(cmd.PlayerId, cmd.ParamInt, detonate: false); break;
                case CommandType.CommanderOvercharge: ExecuteCommanderOvercharge(cmd.PlayerId, cmd.WorldPosition); break;
                case CommandType.EvacuateDistrict: ExecuteEvacuateDistrict(cmd.PlayerId, cmd.ParamInt); break;
                case CommandType.BuildMissile: ExecuteBuildMissileCommand(cmd); break;
                case CommandType.LaunchNuke: ExecuteLaunchNukeCommand(cmd); break;
                case CommandType.ScuttleUnit: ExecuteScuttleCommand(cmd); break;
                case CommandType.RepairUnit: ExecuteRepairCommand(cmd); break;
                case CommandType.TogglePauseUnit: ExecuteTogglePauseCommand(cmd); break;
            }
        }

        private void ExecuteRepairCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var target = FindUnitById(cmd.ParamInt);
            if (target == null || !target.IsAlive || cmd.TargetIds == null) return;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var b = FindUnitById(cmd.TargetIds[i]);
                if (b != null && b.IsBuilderUnit && b.PlayerId == pid)
                    b.AssignRepair(target, cmd.QueueShift);
            }
            SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteTogglePauseCommand(GameCommand cmd)
        {
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            int pausedCount = 0;
            int resumedCount = 0;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || !u.IsAlive || u.PlayerId != pid) continue;
                u.IsPaused = !u.IsPaused;
                if (u.IsPaused) pausedCount++;
                else resumedCount++;
            }
            if ((pausedCount > 0 || resumedCount > 0) && pid == LocalPlayerId)
            {
                SynthAudioManager.Instance?.PlayUiClick();
                MilestoneAnnouncement?.Invoke(
                    pausedCount >= resumedCount ? "Bau / Produktion pausiert [Z]" : "Bau / Produktion fortgesetzt [Z]",
                    pausedCount >= resumedCount ? Palette.UiWarning : Palette.CivilianAccent);
            }
        }

        private void ExecuteScuttleCommand(GameCommand cmd)
        {
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            int scuttled = 0;
            float totalReclaim = 0f;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || !u.IsAlive || u.PlayerId != pid || u.Archetype == UnitArchetype.Commander) continue;
                totalReclaim += Mathf.Round(u.InvestedMassEstimate * 0.60f);
                u.Scuttle();
                scuttled++;
            }
            if (scuttled > 0 && pid == LocalPlayerId)
                MilestoneAnnouncement?.Invoke($"Abgerissen — {totalReclaim:0} Masse (60%) als Trümmer bergbar (Reclaim)!", Palette.AlloyAccent);
        }

        private void ExecuteBuildMissileCommand(GameCommand cmd)
        {
            if (cmd.TargetIds == null) return;
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u != null && u.PlayerId == pid && u.IsMissileBuilding && u.IsConstructed)
                    u.QueueMissileBuild();
            }
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayUiClick();
        }

        private void ExecuteLaunchNukeCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            UnitActor silo = null;
            if (cmd.TargetIds != null && cmd.TargetIds.Length > 0)
            {
                var c = FindUnitById(cmd.TargetIds[0]);
                if (c != null && c.PlayerId == pid && c.IsNukeSilo && c.IsConstructed && c.MissileCount > 0) silo = c;
            }
            if (silo == null)
            {
                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u != null && u.IsAlive && u.PlayerId == pid && u.IsNukeSilo && u.IsConstructed && u.MissileCount > 0)
                    {
                        silo = u;
                        break;
                    }
                }
            }
            if (silo == null || !silo.ConsumeMissile())
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Keine geladene Nuke-Rakete bereit!", Palette.UiWarning);
                return;
            }
            StrategicMissileManager.Instance?.LaunchPlayerNuke(silo, cmd.WorldPosition);
        }

        private void ExecuteMoveCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            Vector3 right = cmd.FormationRight.sqrMagnitude > 0.01f ? cmd.FormationRight.normalized : Vector3.forward;
            int count = cmd.TargetIds.Length;
            float spacing = 3.8f;

            for (int i = 0; i < count; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || u.PlayerId != pid) continue;
                float offset = (i - (count - 1) * 0.5f) * spacing;
                u.IssueMove(cmd.WorldPosition + right * offset, cmd.QueueShift);
            }
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteBuildCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var fac = GetPlayerFaction(pid);
            var type = (UnitArchetype)cmd.ParamInt;
            var excl = UnitDefinitions.GetExclusiveFaction(type);
            if (excl.HasValue && excl.Value != fac.Id)
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke($"{UnitDefinitions.Get(type).DisplayName} ist exklusiv für {FactionDefinitions.Get(excl.Value).Name}!", Palette.UiWarning);
                return;
            }
            var stats = UnitDefinitions.Get(type);
            int neededBuilderTier = stats.IsExperimental ? 3 : stats.TechTier;

            // Collect assigned builders with sufficient Tech Tier!
            var builders = new List<UnitActor>();
            if (cmd.TargetIds != null)
            {
                for (int i = 0; i < cmd.TargetIds.Length; i++)
                {
                    var b = FindUnitById(cmd.TargetIds[i]);
                    if (b != null && b.IsAlive && b.IsConstructed && b.PlayerId == pid && b.EffectiveBuilderTier >= neededBuilderTier)
                        builders.Add(b);
                }
            }
            if (builders.Count == 0)
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke($"Benötigt einen T{neededBuilderTier}-Techniker (oder aufgerüsteten ACU)!", Palette.UiWarning);
                return;
            }

            Vector3 buildPos = ComputeSnappedBuildPosition(type, cmd.WorldPosition);
            AlloyDeposit deposit = null;
            var rule = UnitDefinitions.GetPlacementRule(type);

            if (rule == BuildingPlacementRule.MassDeposit)
            {
                deposit = FindNearestUnclaimedDeposit(buildPos, 16f);
                if (deposit == null)
                {
                    if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Masse-Extraktoren gehen nur auf leuchtenden Masse-Knoten!", Palette.UiWarning);
                    return;
                }
                buildPos = deposit.transform.position;
                deposit.IsClaimed = true;
            }
            else if (rule == BuildingPlacementRule.WaterOnly)
            {
                bool waterOk = stats.RequiresCoastWater && type == UnitArchetype.NavalShipyard
                    ? MapGrid.IsCoastalWater(buildPos, 28f)
                    : MapGrid.IsNavigableWater(buildPos);
                if (!waterOk)
                {
                    if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke(type == UnitArchetype.TorpedoLauncher
                        ? "Torpedo-Werfer kann nur im Wasser gebaut werden!"
                        : "Marine-Werft muss im Küstenwasser nahe am Ufer gebaut werden!", Palette.UiWarning);
                    return;
                }
            }
            else if (rule == BuildingPlacementRule.LandOrWater)
            {
                if (!MapGrid.IsWalkableGround(buildPos, amphibious: true))
                {
                    if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Hier nicht baubar!", Palette.UiWarning);
                    return;
                }
            }
            else if (!stats.IsAir && !stats.IsNaval && !MapGrid.IsWalkableGround(buildPos, amphibious: stats.IsAmphibious))
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Dieses Gebäude kann nur auf festem Land gebaut werden!", Palette.UiWarning);
                return;
            }

            if (IsBuildFootprintBlocked(buildPos, stats.Radius))
            {
                if (deposit != null) deposit.IsClaimed = false;
                if (pid == LocalPlayerId && !cmd.QueueShift)
                    MilestoneAnnouncement?.Invoke("Bauplatz blockiert — Gebäude dürfen nicht aufeinander gebaut werden!", Palette.UiWarning);
                return;
            }

            // Spawn as Blueprint (constructed: false) and queue onto selected builders!
            var blueprint = SpawnUnit(pid, type, buildPos, constructed: false, fac);
            blueprint.ClaimedDeposit = deposit;

            for (int i = 0; i < builders.Count; i++)
                builders[i].QueueBlueprint(blueprint, append: cmd.QueueShift);

            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
            CombatVfxManager.Instance?.SpawnBurst(blueprint.transform.position + Vector3.up, fac.AccentColor, 8, 5f, 0.6f);
        }

        private void ExecuteQueueUnitCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var fac = GetPlayerFaction(pid);
            var type = (UnitArchetype)cmd.ParamInt;
            var excl = UnitDefinitions.GetExclusiveFaction(type);
            if (excl.HasValue && excl.Value != fac.Id)
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke($"{UnitDefinitions.Get(type).DisplayName} ist exklusiv für {FactionDefinitions.Get(excl.Value).Name}!", Palette.UiWarning);
                return;
            }
            var stats = UnitDefinitions.Get(type);
            UnitArchetype neededFactory = UnitDefinitions.GetProducerFactory(type);

            UnitActor factory = null;
            if (cmd.TargetIds != null && cmd.TargetIds.Length > 0)
            {
                var c = FindUnitById(cmd.TargetIds[0]);
                if (c != null && c.PlayerId == pid && c.Archetype == neededFactory && c.IsConstructed && c.UpgradeTier >= stats.TechTier)
                    factory = c;
            }
            if (factory == null)
            {
                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u.PlayerId == pid && u.Archetype == neededFactory && u.IsConstructed && u.UpgradeTier >= stats.TechTier)
                    {
                        factory = u;
                        break;
                    }
                }
            }

            if (factory == null)
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke($"Benötigt eine Tech-{stats.TechTier} {UnitDefinitions.Get(neededFactory).DisplayName}!", Palette.UiWarning);
                return;
            }

            factory.ProductionQueue.Enqueue(type);
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayUiClick();
        }

        private void ExecuteUpgradeStructureCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null) return;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u != null && u.PlayerId == pid && u.StartStructureTierUpgrade() && pid == LocalPlayerId)
                {
                    SynthAudioManager.Instance?.PlayConfirmBlip();
                    MilestoneAnnouncement?.Invoke($"{u.Stats.DisplayName} startet Upgrade auf Tech {u.UpgradeTier + 1} (Techniker können assisten!)", Palette.EnergyAccent);
                }
            }
        }

        private void ExecuteAcuSelfUpgrade(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var cmdr = Commanders[pid];
            if (cmdr == null || !cmdr.IsAlive) return;
            var upType = (AcuUpgradeType)cmd.ParamInt;
            if (cmdr.StartAcuUpgrade(upType) && pid == LocalPlayerId)
            {
                SynthAudioManager.Instance?.PlayConfirmBlip();
                string name = upType switch
                {
                    AcuUpgradeType.EngineeringSuite => $"ACU Tech-Suite T{cmdr.AcuEngineeringTier + 1}",
                    AcuUpgradeType.HeavyWeapon => "ACU Schweres Geschütz",
                    _ => "ACU Persönlicher Kuppelschild"
                };
                MilestoneAnnouncement?.Invoke($"{name} wird installiert (streamt Masse & Energie)...", GetPlayerFaction(pid).AccentColor);
            }
        }

        private void ExecuteAssistCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var target = FindUnitById(cmd.ParamInt);
            if (target == null || !target.IsAlive || cmd.TargetIds == null) return;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var b = FindUnitById(cmd.TargetIds[i]);
                if (b != null && b.IsAlive && b.PlayerId == pid && !b.Stats.IsBuilding && b != target)
                    b.AssignAssist(target, cmd.QueueShift);
            }
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteReclaimCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var prop = FindNearestReclaimable(cmd.WorldPosition, 45f);
            if (prop == null || cmd.TargetIds == null) return;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var b = FindUnitById(cmd.TargetIds[i]);
                if (b != null && b.PlayerId == pid && b.Stats.CanBuild && !b.Stats.IsBuilding)
                    b.AssignReclaim(prop, cmd.QueueShift);
            }
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteBridgeCommand(int playerId, int bridgeId, bool detonate)
        {
            int pid = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            var eco = Economies[pid];
            var fac = GetPlayerFaction(pid);

            BridgeStructure bridge = null;
            for (int i = 0; i < Bridges.Count; i++)
                if (Bridges[i].BridgeId == bridgeId) { bridge = Bridges[i]; break; }
            if (bridge == null) return;

            if (detonate && bridge.IsIntact)
            {
                if (!eco.TrySpendInstant(600f, 120f))
                {
                    if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Brücken-Sprengung benötigt 600 Energie & 120 Masse!", Palette.UiWarning);
                    return;
                }
                bridge.Detonate();
                HordeManager?.ApplySplashDamage(bridge.transform.position, 18f, 650f, EvolutionManager, Units);
                MilestoneAnnouncement?.Invoke($"{bridge.DisplayName} GESPRENGT — Boden-Horde gestoppt!", Palette.AlloyAccent);
                CommanderRadioQuote?.Invoke(fac.BridgeBlownQuote);
            }
            else if (!detonate && !bridge.IsIntact)
            {
                if (!eco.TrySpendInstant(1200f, 350f))
                {
                    if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Pontonbrücke benötigt 1200 Energie & 350 Masse!", Palette.UiWarning);
                    return;
                }
                bridge.Rebuild();
                MilestoneAnnouncement?.Invoke($"{bridge.DisplayName} WIEDERAUFGEBAUT!", Palette.PlayerPrimary);
            }
        }

        private void ExecuteCommanderOvercharge(int playerId, Vector3 targetPos)
        {
            int pid = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            var cmdr = Commanders[pid];
            var eco = Economies[pid];
            var fac = GetPlayerFaction(pid);

            if (cmdr == null || !cmdr.IsAlive || OverchargeCooldown > 0f) return;
            float eCost = cmdr.AcuHasHeavyWeapon ? 1200f : 2000f;
            if (!eco.TrySpendInstant(eCost, 0f))
            {
                if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke($"Overcharge benötigt {eCost:0} Energie im Speicher!", Palette.UiWarning);
                return;
            }

            if (pid == LocalPlayerId) OverchargeCooldown = 6f;
            CombatVfxManager.Instance?.SpawnTracer(cmdr.GetMuzzlePosition(), targetPos + Vector3.up * 2f, fac.AccentColor, 0.9f, 0.25f);
            CombatVfxManager.Instance?.SpawnBridgeExplosion(targetPos);
            SynthAudioManager.Instance?.PlayExplosion(0.95f);
            if (pid == LocalPlayerId) StrategicCameraController.Instance?.TriggerShake(1.6f);

            HordeManager?.ApplySplashDamage(targetPos, 15f, cmdr.AcuHasHeavyWeapon ? 620f : 420f, EvolutionManager, Units, cmdr);
            var hive = FindNearestHive(targetPos, 15f);
            if (hive != null) hive.TakeDamage(380f);
        }

        private void ExecuteEvacuateDistrict(int playerId, int districtId)
        {
            int pid = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            var eco = Economies[pid];

            for (int i = 0; i < Districts.Count; i++)
            {
                if (Districts[i].DistrictId == districtId)
                {
                    if (!eco.TrySpendInstant(1200f, 220f))
                    {
                        if (pid == LocalPlayerId) MilestoneAnnouncement?.Invoke("Evakuierung benötigt 1200 Energie & 220 Masse!", Palette.UiWarning);
                        return;
                    }
                    if (Districts[i].TryEvacuate())
                    {
                        SynthAudioManager.Instance?.PlayBuildComplete();
                        MilestoneAnnouncement?.Invoke($"{Districts[i].DistrictName} EVAKUIERT — Einwohner gesichert!", Palette.CivilianAccent);
                    }
                    break;
                }
            }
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

        public UnitActor FindUnitById(int id)
        {
            return _unitsById.TryGetValue(id, out var u) && u != null ? u : null;
        }

        public bool IsBuildFootprintBlocked(Vector3 buildPos, float radius)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.Stats.IsBuilding) continue;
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
            bool placingPower = placing == UnitArchetype.PowerGenerator || placing == UnitArchetype.PowerGeneratorT2 || placing == UnitArchetype.PowerGeneratorT3 || placing == UnitArchetype.SolarParagonCore;
            bool placingFab = placing == UnitArchetype.MassFabricatorT1 || placing == UnitArchetype.MassFabricatorT2 || placing == UnitArchetype.MassFabricatorT3;
            bool placingFactory = placing == UnitArchetype.LandFactory || placing == UnitArchetype.AirFactory || placing == UnitArchetype.NavalShipyard || placing == UnitArchetype.SupportCommandGate;
            bool placingShield = placing == UnitArchetype.ShieldGenerator || placing == UnitArchetype.ShieldGeneratorT3 || placing == UnitArchetype.SolarAegisTower;
            bool placingTurret = placing == UnitArchetype.DefenseTurret || placing == UnitArchetype.AntiAirTurret || placing == UnitArchetype.TorpedoLauncher
                || placing == UnitArchetype.HeavyDefenseT2 || placing == UnitArchetype.FlakTurretT2 || placing == UnitArchetype.TorpedoDefenseT2
                || placing == UnitArchetype.ArtilleryT2 || placing == UnitArchetype.HeavyArtilleryT3 || placing == UnitArchetype.TacticalMissileLauncher
                || placing == UnitArchetype.SamLauncherT3 || placing == UnitArchetype.RavagerBunker || placing == UnitArchetype.SolarAegisTower
                || placing == UnitArchetype.ExpArtillery || placing == UnitArchetype.ExpNovaxCenter || placing == UnitArchetype.ExpScathisArty;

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

        public void CollectAdjacencySnapSlots(UnitArchetype placing, Vector3 cursorWorld, List<Vector3> outSlots, out UnitActor anchorBuilding)
        {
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
                if (IsPlacementTerrainValid(placing, candidate) && !IsBuildFootprintBlocked(candidate, r))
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

        private readonly List<Vector3> _snapTemp = new List<Vector3>(16);

        public Vector3 ComputeSnappedBuildPosition(UnitArchetype placing, Vector3 rawWorldPos)
        {
            var rule = UnitDefinitions.GetPlacementRule(placing);
            if (rule == BuildingPlacementRule.MassDeposit)
            {
                var dep = FindNearestUnclaimedDeposit(rawWorldPos, 16f);
                if (dep != null) return dep.transform.position;
            }

            CollectAdjacencySnapSlots(placing, rawWorldPos, _snapTemp, out _);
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

        private OriginHive FindNearestHive(Vector3 pos, float maxDist)
        {
            OriginHive best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < Hives.Count; i++)
            {
                var h = Hives[i];
                if (h == null || !h.IsAlive) continue;
                float sqr = (h.transform.position - pos).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = h; }
            }
            return best;
        }
    }
}
