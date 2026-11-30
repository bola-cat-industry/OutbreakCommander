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
    /// Authoritative 2120 Match Simulation: 3 Playable Human Factions, 4-Player Co-op CommandBus,
    /// Land/Air/Naval Factories, Physical Nano-Beam Building & Assist, Bridge Demolitions,
    /// Random Breed Outbreak, Extreme Evolutions, and Indie Commander Radio Callouts.
    /// </summary>
    public class MatchSimulation : MonoBehaviour
    {
        public static MatchSimulation Instance { get; private set; }

        public const int MaxCoopPlayers = 4;
        public const int LocalPlayerId = 0;

        public CommandBus CommandBus { get; private set; }
        public MapGrid MapGrid { get; private set; }
        public PlayerEconomy[] Economies { get; private set; }
        public PlayerEconomy LocalEconomy => Economies[LocalPlayerId];
        public FactionConfig LocalFaction => FactionDefinitions.Current;

        public int UnlockedTechTier { get; private set; } = 1;
        public float OverchargeCooldown { get; private set; }
        public string OutbreakIslandName { get; set; } = "Unbekannte Insel";
        public Vector3 PlayerSpawnPoint { get; set; } = new Vector3(-68f, 0f, -54f);

        public readonly List<UnitActor> Units = new List<UnitActor>();
        public readonly List<BridgeStructure> Bridges = new List<BridgeStructure>();
        public readonly List<AlloyDeposit> AlloyDeposits = new List<AlloyDeposit>();
        public readonly List<CityDistrict> Districts = new List<CityDistrict>();
        public readonly List<OriginHive> Hives = new List<OriginHive>();

        public UnitActor LocalCommander { get; private set; }
        public ZombieEvolutionManager EvolutionManager { get; private set; }
        public ZombieHordeManager HordeManager { get; private set; }

        private int _nextUnitId = 1;
        private float _flowRefreshTimer;
        private float _titleDemoTimer;

        public event Action<string, Color> MilestoneAnnouncement;
        public event Action<string> CommanderRadioQuote;

        private void Awake()
        {
            Instance = this;
            CommandBus = new CommandBus();
            CommandBus.CommandExecuted += ExecuteCommand;

            Economies = new PlayerEconomy[MaxCoopPlayers];
            for (int i = 0; i < MaxCoopPlayers; i++)
                Economies[i] = new PlayerEconomy(i);

            MapGrid = new MapGrid(110, 110, 2f); // 220m x 220m Island Archipelago
        }

        public void AttachZombieSystems(ZombieEvolutionManager evo, ZombieHordeManager horde)
        {
            EvolutionManager = evo;
            HordeManager = horde;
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
        }

        public void RegisterHive(OriginHive hive)
        {
            Hives.Add(hive);
            hive.HiveDestroyed += OnHiveDestroyed;
        }

        public void SelectFactionAndDeploy(FactionId factionId)
        {
            FactionDefinitions.SelectedFaction = factionId;
            ClearAllPlayerUnits();
            SpawnFactionStartingForces(FactionDefinitions.Get(factionId));

            GameLoop.Instance?.StartMatch();
            StrategicCameraController.Instance?.FocusOn(PlayerSpawnPoint + new Vector3(10f, 0f, 8f), 54f);
            CommanderRadioQuote?.Invoke(LocalFaction.DeployQuote);
            MilestoneAnnouncement?.Invoke($"BREED-AUSBRUCH GEMELDET: {OutbreakIslandName.ToUpper()} — Aufklärung starten!", Palette.HiveCore);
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
            LocalCommander = null;
        }

        public void SpawnFactionStartingForces(FactionConfig faction)
        {
            Vector3 sp = PlayerSpawnPoint;

            // Fixed Spawn ACU Commander
            SpawnUnit(LocalPlayerId, UnitArchetype.Commander, sp, constructed: true, faction);

            // Starting Economy + 3 Domain Starters (Power, Alloy Extractor, Land Factory, Naval Patrol Boat, Air Scout!)
            SpawnUnit(LocalPlayerId, UnitArchetype.PowerGenerator, sp + new Vector3(-9f, 0f, -6f), constructed: true, faction);

            var dep = FindNearestUnclaimedDeposit(sp, 32f);
            if (dep != null)
            {
                dep.IsClaimed = true;
                var mex = SpawnUnit(LocalPlayerId, UnitArchetype.AlloyExtractor, dep.transform.position, constructed: true, faction);
                mex.ClaimedDeposit = dep;
            }

            SpawnUnit(LocalPlayerId, UnitArchetype.LandFactory, sp + new Vector3(9f, 0f, -8f), constructed: true, faction);
            SpawnUnit(LocalPlayerId, UnitArchetype.DefenseTurret, sp + new Vector3(16f, 0f, 8f), constructed: true, faction);
            SpawnUnit(LocalPlayerId, UnitArchetype.Pioneer, sp + new Vector3(6f, 0f, 5f), constructed: true, faction);
            SpawnUnit(LocalPlayerId, UnitArchetype.LightTank, sp + new Vector3(13f, 0f, 2f), constructed: true, faction);
            SpawnUnit(LocalPlayerId, UnitArchetype.ScoutDrone, sp + new Vector3(4f, 0f, 12f), constructed: true, faction);

            // Starting Naval Shipyard on the home coast + 1 Patrol Boat!
            Vector3 coastPos = FindNearestCoastalSpot(sp + new Vector3(20f, 0f, -22f));
            SpawnUnit(LocalPlayerId, UnitArchetype.NavalShipyard, coastPos, constructed: true, faction);
            SpawnUnit(LocalPlayerId, UnitArchetype.PatrolBoat, coastPos + new Vector3(8f, 0f, 0f), constructed: true, faction);

            RebuildZombieFlowFields();
        }

        public UnitActor SpawnUnit(int playerId, UnitArchetype archetype, Vector3 position, bool constructed, FactionConfig? overrideFaction = null)
        {
            var fac = overrideFaction ?? LocalFaction;
            var go = new GameObject($"{archetype}_{_nextUnitId}");
            go.transform.SetParent(transform, false);
            var actor = go.AddComponent<UnitActor>();
            actor.Initialize(_nextUnitId++, playerId, archetype, fac, position, constructed);
            Units.Add(actor);

            if (playerId == LocalPlayerId && archetype == UnitArchetype.Commander)
                LocalCommander = actor;

            return actor;
        }

        public bool HasActiveBioScanner(int playerId = LocalPlayerId)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.IsAlive && u.IsConstructed && u.PlayerId == playerId && u.Archetype == UnitArchetype.BioScanner)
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
            if (LocalCommander != null && LocalCommander.IsAlive)
                goals.Add(LocalCommander.transform.position);
            if (goals.Count == 0)
                goals.Add(PlayerSpawnPoint);

            MapGrid.RebuildFlowFields(goals);
        }

        public void UpgradeGlobalTechTier()
        {
            if (UnlockedTechTier >= 3) return;
            float eCost = UnlockedTechTier == 1 ? 500f : 1100f;
            float aCost = UnlockedTechTier == 1 ? 260f : 540f;
            if (!LocalEconomy.TrySpendInstant(eCost, aCost))
            {
                MilestoneAnnouncement?.Invoke($"Benötigt {eCost:0} Energie & {aCost:0} Legierung für Tech {UnlockedTechTier + 1}", Palette.UiWarning);
                return;
            }

            UnlockedTechTier++;
            SynthAudioManager.Instance?.PlayMilestoneSting(true);
            if (LocalCommander != null)
                CombatVfxManager.Instance?.SpawnMilestoneBurst(LocalCommander.transform.position, LocalFaction.AccentColor);

            string label = UnlockedTechTier == 2
                ? "TECH 2 FREIGESCHALTET: Horden-Brecher, Gunships, Raketen-Fregatten & Schilde!"
                : $"TECH 3 & EXPERIMENTAL FREIGESCHALTET: {LocalFaction.ExperimentalName}, Schlachtkreuzer & Bomber!";
            MilestoneAnnouncement?.Invoke(label, Palette.EnergyAccent);
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            // Live Outbreak backdrop effects on the Title Screen!
            if (loop.State == GameState.Title)
            {
                _titleDemoTimer -= Time.unscaledDeltaTime;
                if (_titleDemoTimer <= 0f && OriginHive.Primary != null)
                {
                    _titleDemoTimer = 0.75f;
                    Vector3 p = OriginHive.Primary.transform.position + new Vector3(UnityEngine.Random.Range(-14f, 14f), 1.5f, UnityEngine.Random.Range(-14f, 14f));
                    CombatVfxManager.Instance?.SpawnBurst(p, UnityEngine.Random.value > 0.45f ? Palette.HiveCore : Palette.ZombieMutant, 8, 9f, 1.0f);
                }
                return;
            }

            if (loop.State != GameState.Playing) return;

            float dt = Time.deltaTime;
            if (OverchargeCooldown > 0f) OverchargeCooldown = Mathf.Max(0f, OverchargeCooldown - dt);

            CommandBus.ProcessPending();
            TickEconomyAndUnits(dt);

            EvolutionManager?.TickEvolution(dt);
            HordeManager?.TickHorde(dt, MapGrid, EvolutionManager, Hives, Units, Districts);

            _flowRefreshTimer -= dt;
            if (_flowRefreshTimer <= 0f)
            {
                _flowRefreshTimer = 4.0f;
                RebuildZombieFlowFields();
            }

            CheckEndConditions();
        }

        private void TickEconomyAndUnits(float dt)
        {
            var eco = LocalEconomy;
            float civBonusEnergy = 0f;
            float prodSpeedBonus = 0f;
            for (int i = 0; i < Districts.Count; i++)
            {
                civBonusEnergy += Districts[i].EnergySupportPerSec * LocalFaction.CivilianBonusMultiplier;
                prodSpeedBonus += Districts[i].ProductionSpeedBonus;
            }

            float evoEnergyMult = EvolutionManager != null ? EvolutionManager.EnergyDampenMultiplier : 1f;
            int powerCount = 0;
            int alloyCount = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed) continue;
                if (u.Archetype == UnitArchetype.PowerGenerator) powerCount++;
                if (u.Archetype == UnitArchetype.AlloyExtractor) alloyCount++;
            }

            eco.BeginTick(14f * LocalFaction.EnergyIncomeMultiplier, 3f, civBonusEnergy, powerCount * 240f, alloyCount * 140f);

            // 1. Register incomes & streaming demands
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive) continue;

                if (u.IsConstructed)
                {
                    eco.RegisterIncome(u.EffectiveEnergyIncome * evoEnergyMult, u.EffectiveAlloyIncome);
                    if (u.Stats.EnergyUpkeep > 0f)
                        eco.RegisterDemand(u.Stats.EnergyUpkeep, 0f);

                    if (u.IsFactory && u.ProductionQueue.Count > 0)
                    {
                        var nextStats = UnitDefinitions.Get(u.ProductionQueue.Peek());
                        float adjDiscount = HasAdjacentPowerGenerator(u.transform.position) ? 0.85f : 1f;
                        eco.RegisterDemand(
                            (nextStats.EnergyCost / nextStats.BuildTime) * adjDiscount,
                            nextStats.AlloyCost / nextStats.BuildTime);
                    }
                }
                else
                {
                    float rate = GetNanoBuildRateMultiplier(u);
                    if (rate > 0.01f)
                    {
                        eco.RegisterDemand((u.Stats.EnergyCost / u.Stats.BuildTime) * rate, (u.Stats.AlloyCost / u.Stats.BuildTime) * rate);
                    }
                }
            }

            eco.CompleteTick(dt);

            // 2. Advance physical Nano-Beam construction, production, movement & combat
            var newlyProduced = new List<(UnitArchetype type, Vector3 spawnPos, Vector3 rallyPos)>();

            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive)
                {
                    if (u != null) Destroy(u.gameObject);
                    Units.RemoveAt(i);
                    continue;
                }

                if (!u.IsConstructed)
                {
                    float rate = GetNanoBuildRateMultiplier(u);
                    if (rate > 0.01f)
                        u.AdvanceConstruction(dt, eco.Efficiency, rate * LocalFaction.BuildSpeedMultiplier);
                }

                u.TickUnit(dt, MapGrid, out bool produced, out var producedType, eco.Efficiency, prodSpeedBonus);
                if (produced)
                {
                    Vector3 offset = u.Archetype == UnitArchetype.NavalShipyard
                        ? new Vector3(0f, 0f, 6.5f)
                        : new Vector3(5.0f, 0f, UnityEngine.Random.Range(-2.5f, 2.5f));
                    newlyProduced.Add((producedType, u.transform.position + offset, u.RallyPoint));
                }

                if (u.IsReadyToFire) TryUnitFire(u);
            }

            for (int i = 0; i < newlyProduced.Count; i++)
            {
                var item = newlyProduced[i];
                var spawned = SpawnUnit(LocalPlayerId, item.type, item.spawnPos, constructed: true);
                spawned.IssueMove(item.rallyPos, queueShift: false);
                SynthAudioManager.Instance?.PlayBuildComplete();

                if (UnitDefinitions.Get(item.type).TechTier >= 4)
                {
                    CombatVfxManager.Instance?.SpawnMilestoneBurst(spawned.transform.position, LocalFaction.AccentColor);
                    MilestoneAnnouncement?.Invoke($"EXPERIMENTAL EINGETROFFEN: {spawned.Stats.DisplayName}!", LocalFaction.AccentColor);
                    CommanderRadioQuote?.Invoke(LocalFaction.ExperimentalQuote);
                }
            }
        }

        /// <summary>
        /// True SupCom Nano-Beam build rate: scales with how many ACUs/Pioneers are actively beaming this structure.
        /// Falls back to slow remote nano-drone trickle (0.25x) if all engineers are far away so builds never soft-lock.
        /// </summary>
        private float GetNanoBuildRateMultiplier(UnitActor structure)
        {
            int activeBuilders = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var b = Units[i];
                if (b != null && b.IsActivelyBeamingTarget(structure))
                    activeBuilders++;
            }
            return activeBuilders > 0 ? (1f + (activeBuilders - 1) * 0.65f) : 0.28f;
        }

        private void TryUnitFire(UnitActor u)
        {
            float range = u.EffectiveAttackRange;
            var zombieTarget = HordeManager?.FindNearestZombie(u.transform.position, range);
            OriginHive hiveTarget = zombieTarget == null ? FindNearestHive(u.transform.position, range + 5f) : null;

            if (zombieTarget == null && hiveTarget == null) return;
            if (u.Stats.ShotEnergyCost > 0f && !LocalEconomy.TrySpendInstant(u.Stats.ShotEnergyCost, 0f))
                return;

            Vector3 targetPos = zombieTarget != null ? zombieTarget.Position + Vector3.up * 1.1f : hiveTarget.transform.position + Vector3.up * 3.5f;
            u.AimAndRecordFire(targetPos);

            float dmg = u.EffectiveAttackDamage;
            if (zombieTarget != null)
            {
                if (u.Stats.SplashRadius > 0.5f)
                    HordeManager.ApplySplashDamage(zombieTarget.Position, u.Stats.SplashRadius, dmg, EvolutionManager, Units, u);
                else
                    HordeManager.DamageZombie(zombieTarget, dmg, EvolutionManager, Units, u);
            }
            else if (hiveTarget != null)
            {
                hiveTarget.TakeDamage(dmg);
                if (u.Stats.SplashRadius > 0.5f)
                    HordeManager?.ApplySplashDamage(hiveTarget.transform.position, u.Stats.SplashRadius, dmg * 0.6f, EvolutionManager, Units, u);
            }

            Color beamColor = u.Archetype == UnitArchetype.FlameTank || u.Archetype == UnitArchetype.ExpHellfire ? Palette.AlloyAccent
                : (u.Stats.TechTier >= 4 ? LocalFaction.AccentColor : Palette.EnergyAccent);
            float beamWidth = u.Stats.TechTier >= 4 ? 0.58f : (u.Stats.TechTier == 3 ? 0.34f : 0.18f);

            CombatVfxManager.Instance?.SpawnTracer(u.GetMuzzlePosition(), targetPos, beamColor, beamWidth, 0.12f);
            if (u.Stats.SplashRadius >= 3.5f)
                CombatVfxManager.Instance?.SpawnBurst(targetPos, beamColor, 10, 9f, 1.1f);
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
                case CommandType.DetonateBridge: ExecuteBridgeCommand(cmd.ParamInt, detonate: true); break;
                case CommandType.RebuildBridge: ExecuteBridgeCommand(cmd.ParamInt, detonate: false); break;
                case CommandType.CommanderOvercharge: ExecuteCommanderOvercharge(cmd.WorldPosition); break;
                case CommandType.EvacuateDistrict: ExecuteEvacuateDistrict(cmd.ParamInt); break;
            }
        }

        private void ExecuteMoveCommand(GameCommand cmd)
        {
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            Vector3 right = cmd.FormationRight.sqrMagnitude > 0.01f ? cmd.FormationRight.normalized : Vector3.forward;
            int count = cmd.TargetIds.Length;
            float spacing = 3.4f;

            for (int i = 0; i < count; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null) continue;
                float offset = (i - (count - 1) * 0.5f) * spacing;
                u.IssueMove(cmd.WorldPosition + right * offset, cmd.QueueShift);
            }
            SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteBuildCommand(GameCommand cmd)
        {
            var type = (UnitArchetype)cmd.ParamInt;
            var stats = UnitDefinitions.Get(type);
            if (stats.TechTier > UnlockedTechTier)
            {
                MilestoneAnnouncement?.Invoke($"Benötigt Tech {stats.TechTier}!", Palette.UiWarning);
                return;
            }

            // Grid-snap build coordinates (2m SupCom grid!)
            Vector3 buildPos = new Vector3(Mathf.Round(cmd.WorldPosition.x * 0.5f) * 2f, 0f, Mathf.Round(cmd.WorldPosition.z * 0.5f) * 2f);
            AlloyDeposit deposit = null;

            if (stats.RequiresAlloyDeposit)
            {
                deposit = FindNearestUnclaimedDeposit(buildPos, 12f);
                if (deposit == null)
                {
                    MilestoneAnnouncement?.Invoke("Legierungs-Extraktoren gehen nur auf leuchtenden Rohstoff-Knoten!", Palette.UiWarning);
                    return;
                }
                buildPos = deposit.transform.position;
                deposit.IsClaimed = true;
            }
            else if (stats.RequiresCoastWater)
            {
                if (!MapGrid.IsCoastalWater(buildPos, 12f))
                {
                    MilestoneAnnouncement?.Invoke("Marine-Werft muss im Küstenwasser direkt am Ufer platziert werden!", Palette.UiWarning);
                    return;
                }
            }
            else if (!MapGrid.IsWalkableGround(buildPos, amphibious: false))
            {
                MilestoneAnnouncement?.Invoke("Land-Gebäude können nicht im tiefen Meer gebaut werden!", Palette.UiWarning);
                return;
            }

            var building = SpawnUnit(cmd.PlayerId, type, buildPos, constructed: false);
            building.ClaimedDeposit = deposit;

            // Assign nearby Commander / Pioneers to physically Nano-Beam build it!
            AssignBuildersTo(building);

            SynthAudioManager.Instance?.PlayConfirmBlip();
            CombatVfxManager.Instance?.SpawnBurst(buildPos + Vector3.up, LocalFaction.AccentColor, 8, 5f, 0.6f);
        }

        private void AssignBuildersTo(UnitActor structure)
        {
            int assigned = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || u.Stats.IsBuilding || !u.Stats.CanBuild) continue;
                if (u.BuildAssistTarget == null || !u.BuildAssistTarget.IsAlive || u.BuildAssistTarget.IsConstructed)
                {
                    u.AssignBuildTarget(structure);
                    assigned++;
                    if (assigned >= 2) break;
                }
            }
        }

        private void ExecuteQueueUnitCommand(GameCommand cmd)
        {
            var type = (UnitArchetype)cmd.ParamInt;
            var stats = UnitDefinitions.Get(type);
            int requiredTier = stats.TechTier >= 4 ? 3 : stats.TechTier;
            if (requiredTier > UnlockedTechTier)
            {
                MilestoneAnnouncement?.Invoke($"Zuerst Tech {requiredTier} freischalten!", Palette.UiWarning);
                return;
            }

            // Route Land -> LandFactory, Air -> AirFactory, Naval -> NavalShipyard!
            UnitArchetype neededFactory = UnitDefinitions.GetProducerFactory(type);
            UnitActor factory = null;

            if (cmd.TargetIds != null && cmd.TargetIds.Length > 0)
            {
                var candidate = FindUnitById(cmd.TargetIds[0]);
                if (candidate != null && candidate.Archetype == neededFactory && candidate.IsConstructed)
                    factory = candidate;
            }
            if (factory == null)
            {
                for (int i = 0; i < Units.Count; i++)
                {
                    if (Units[i].Archetype == neededFactory && Units[i].IsConstructed)
                    {
                        factory = Units[i];
                        break;
                    }
                }
            }

            if (factory == null)
            {
                string facName = UnitDefinitions.Get(neededFactory).DisplayName;
                MilestoneAnnouncement?.Invoke($"Baue zuerst eine {facName}!", Palette.UiWarning);
                return;
            }

            factory.ProductionQueue.Enqueue(type);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        private void ExecuteUpgradeStructureCommand(GameCommand cmd)
        {
            if (cmd.TargetIds == null) return;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || !u.CanUpgradeTier()) continue;
                u.GetUpgradeCost(out float eCost, out float aCost);
                if (LocalEconomy.TrySpendInstant(eCost, aCost))
                    u.ApplyTierUpgrade();
                else
                    MilestoneAnnouncement?.Invoke($"Benötigt {eCost:0}E / {aCost:0}A für Upgrade von {u.Stats.DisplayName}", Palette.UiWarning);
            }
        }

        private void ExecuteBridgeCommand(int bridgeId, bool detonate)
        {
            BridgeStructure bridge = null;
            for (int i = 0; i < Bridges.Count; i++)
                if (Bridges[i].BridgeId == bridgeId) { bridge = Bridges[i]; break; }
            if (bridge == null) return;

            if (detonate && bridge.IsIntact)
            {
                if (!LocalEconomy.TrySpendInstant(120f, 35f))
                {
                    MilestoneAnnouncement?.Invoke("Brücken-Sprengung benötigt 120 Energie & 35 Legierung!", Palette.UiWarning);
                    return;
                }
                bridge.Detonate();
                HordeManager?.ApplySplashDamage(bridge.transform.position, 11f, 550f, EvolutionManager, Units);
                MilestoneAnnouncement?.Invoke($"{bridge.DisplayName} GESPRENGT — Boden-Horde umgeleitet!", Palette.AlloyAccent);
                CommanderRadioQuote?.Invoke(LocalFaction.BridgeBlownQuote);
            }
            else if (!detonate && !bridge.IsIntact)
            {
                if (!LocalEconomy.TrySpendInstant(220f, 120f))
                {
                    MilestoneAnnouncement?.Invoke("Pontonbrücke benötigt 220 Energie & 120 Legierung!", Palette.UiWarning);
                    return;
                }
                bridge.Rebuild();
                MilestoneAnnouncement?.Invoke($"{bridge.DisplayName} WIEDERAUFGEBAUT — Offensive frei!", Palette.PlayerPrimary);
            }
        }

        private void ExecuteCommanderOvercharge(Vector3 targetPos)
        {
            if (LocalCommander == null || !LocalCommander.IsAlive || OverchargeCooldown > 0f) return;
            if (!LocalEconomy.TrySpendInstant(220f, 0f))
            {
                MilestoneAnnouncement?.Invoke("Overcharge benötigt 220 Energie!", Palette.UiWarning);
                return;
            }

            OverchargeCooldown = 8f;
            CombatVfxManager.Instance?.SpawnTracer(LocalCommander.GetMuzzlePosition(), targetPos + Vector3.up, LocalFaction.AccentColor, 0.85f, 0.25f);
            CombatVfxManager.Instance?.SpawnBridgeExplosion(targetPos);
            SynthAudioManager.Instance?.PlayExplosion(0.9f);
            StrategicCameraController.Instance?.TriggerShake(1.6f);

            HordeManager?.ApplySplashDamage(targetPos, 12f, 380f, EvolutionManager, Units, LocalCommander);
            var hive = FindNearestHive(targetPos, 12f);
            if (hive != null) hive.TakeDamage(320f);
        }

        private void ExecuteEvacuateDistrict(int districtId)
        {
            for (int i = 0; i < Districts.Count; i++)
            {
                if (Districts[i].DistrictId == districtId)
                {
                    if (!LocalEconomy.TrySpendInstant(180f, 60f))
                    {
                        MilestoneAnnouncement?.Invoke("Luft-Evakuierung benötigt 180 Energie & 60 Legierung!", Palette.UiWarning);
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
            var b = bridge.Footprint;
            MapGrid.SetRectTerrain(
                b.min.x, b.max.x, b.min.z, b.max.z,
                bridge.IsIntact ? CellTerrain.BridgeIntact : CellTerrain.BridgeDestroyed);
        }

        private void OnCiviliansInfected(CityDistrict district, int count)
        {
            EvolutionManager?.AddInfectionBiomass(count);
            int newZombies = Mathf.Clamp(count, 1, 3);
            for (int i = 0; i < newZombies; i++)
            {
                Vector3 pos = district.transform.position + new Vector3(UnityEngine.Random.Range(-6f, 6f), 0f, UnityEngine.Random.Range(-6f, 6f));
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
                GameLoop.Instance?.TriggerVictory("Ursprungs-Nest ausgelöscht! Der Archipel 2120 ist gerettet.");
            }
            else
            {
                LocalEconomy.AddReclaim(280f, 200f);
                MilestoneAnnouncement?.Invoke("Sporen-Nebennest zerstört! (+280E / +200A geborgen)", Palette.CivilianAccent);
            }
        }

        private void CheckEndConditions()
        {
            if (LocalCommander == null || !LocalCommander.IsAlive)
            {
                GameLoop.Instance?.TriggerDefeat("Dein ACU Commander wurde zerstört.");
                return;
            }

            bool anyDistrictStanding = false;
            for (int i = 0; i < Districts.Count; i++)
            {
                if (!Districts[i].IsFallen) { anyDistrictStanding = true; break; }
            }
            if (!anyDistrictStanding)
            {
                GameLoop.Instance?.TriggerDefeat("Alle Insel-Städte fielen an die Breed.");
            }
        }

        public UnitActor FindUnitById(int id)
        {
            for (int i = 0; i < Units.Count; i++)
                if (Units[i] != null && Units[i].UnitId == id) return Units[i];
            return null;
        }

        public AlloyDeposit FindNearestUnclaimedDeposit(Vector3 pos, float maxDist)
        {
            AlloyDeposit best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < AlloyDeposits.Count; i++)
            {
                var d = AlloyDeposits[i];
                if (d == null || d.IsClaimed) continue;
                float sqr = (d.transform.position - pos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = d;
                }
            }
            return best;
        }

        public Vector3 FindNearestCoastalSpot(Vector3 near)
        {
            for (int r = 0; r <= 24; r += 2)
            {
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * (Mathf.PI * 2f / 16f);
                    Vector3 test = near + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    if (MapGrid.IsCoastalWater(test, 8f))
                        return test;
                }
            }
            return near;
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
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = h;
                }
            }
            return best;
        }

        private bool HasAdjacentPowerGenerator(Vector3 pos)
        {
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (u != null && u.IsAlive && u.IsConstructed && u.Archetype == UnitArchetype.PowerGenerator)
                    if ((u.transform.position - pos).sqrMagnitude <= 144f) return true;
            }
            return false;
        }
    }
}
