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
    /// Authoritative match simulation driving up to 4 player economies (Co-op ready),
    /// CommandBus processing, T1-T3 tech progression, streaming construction, combat,
    /// bridge demolitions, civilian protection, and random zombie evolutions.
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

        public int UnlockedTechTier { get; private set; } = 1; // 1 -> 2 -> 3 (T3 also unlocks Experimentals)
        public float OverchargeCooldown { get; private set; }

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

        public event Action<string, Color> MilestoneAnnouncement;

        private void Awake()
        {
            Instance = this;
            CommandBus = new CommandBus();
            CommandBus.CommandExecuted += ExecuteCommand;

            Economies = new PlayerEconomy[MaxCoopPlayers];
            for (int i = 0; i < MaxCoopPlayers; i++)
                Economies[i] = new PlayerEconomy(i);

            MapGrid = new MapGrid(96, 96, 2f); // 192m x 192m battlefield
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

        public UnitActor SpawnUnit(int playerId, UnitArchetype archetype, Vector3 position, bool constructed)
        {
            var go = new GameObject($"{archetype}_{_nextUnitId}");
            go.transform.SetParent(transform, false);
            var actor = go.AddComponent<UnitActor>();
            actor.Initialize(_nextUnitId++, playerId, archetype, position, constructed);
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
                goals.Add(new Vector3(-56f, 0f, 0f));

            MapGrid.RebuildFlowFields(goals);
        }

        public void UpgradeGlobalTechTier()
        {
            if (UnlockedTechTier >= 3) return;
            float eCost = UnlockedTechTier == 1 ? 500f : 1100f;
            float aCost = UnlockedTechTier == 1 ? 260f : 540f;
            if (!LocalEconomy.TrySpendInstant(eCost, aCost))
            {
                MilestoneAnnouncement?.Invoke($"Need {eCost:0} Energy & {aCost:0} Alloy for Tech {UnlockedTechTier + 1}", Palette.UiWarning);
                return;
            }

            UnlockedTechTier++;
            SynthAudioManager.Instance?.PlayMilestoneSting(true);
            if (LocalCommander != null)
                CombatVfxManager.Instance?.SpawnMilestoneBurst(LocalCommander.transform.position, Palette.EnergyAccent);

            string label = UnlockedTechTier == 2
                ? "TECH 2 UNLOCKED: Flame Tanks, Gunships & Shield Domes!"
                : "TECH 3 & EXPERIMENTALS UNLOCKED: Titan Aegis, Valkyrie & Hellfire!";
            MilestoneAnnouncement?.Invoke(label, Palette.EnergyAccent);
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null || loop.State != GameState.Playing) return;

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
                civBonusEnergy += Districts[i].EnergySupportPerSec;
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

            eco.BeginTick(12f, 2f, civBonusEnergy, powerCount * 220f, alloyCount * 120f);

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

                    if (u.Archetype == UnitArchetype.LandFactory && u.ProductionQueue.Count > 0)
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
                    eco.RegisterDemand(u.Stats.EnergyCost / u.Stats.BuildTime, u.Stats.AlloyCost / u.Stats.BuildTime);
                }
            }

            eco.CompleteTick(dt);

            // 2. Advance construction, production, movement & combat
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
                    u.AdvanceConstruction(dt, eco.Efficiency);
                }

                u.TickUnit(dt, MapGrid, out bool produced, out var producedType, eco.Efficiency, prodSpeedBonus);
                if (produced)
                {
                    newlyProduced.Add((producedType, u.transform.position + new Vector3(4.5f, 0f, UnityEngine.Random.Range(-2f, 2f)), u.RallyPoint));
                }

                // Auto-fire at zombies or enemy hives
                if (u.IsReadyToFire)
                {
                    TryUnitFire(u);
                }
            }

            for (int i = 0; i < newlyProduced.Count; i++)
            {
                var item = newlyProduced[i];
                var spawned = SpawnUnit(LocalPlayerId, item.type, item.spawnPos, constructed: true);
                spawned.IssueMove(item.rallyPos, queueShift: false);
                SynthAudioManager.Instance?.PlayBuildComplete();

                if (UnitDefinitions.Get(item.type).TechTier >= 4)
                {
                    CombatVfxManager.Instance?.SpawnMilestoneBurst(spawned.transform.position, Palette.SelectionRing);
                    MilestoneAnnouncement?.Invoke($"EXPERIMENTAL DEPLOYED: {spawned.Stats.DisplayName}!", Palette.SelectionRing);
                }
            }
        }

        private void TryUnitFire(UnitActor u)
        {
            float range = u.EffectiveAttackRange;
            var zombieTarget = HordeManager?.FindNearestZombie(u.transform.position, range);
            OriginHive hiveTarget = zombieTarget == null ? FindNearestHive(u.transform.position, range + 5f) : null;

            if (zombieTarget == null && hiveTarget == null) return;

            // Heavy artillery / Experimental Hellfire checks energy per shot
            if (u.Stats.ShotEnergyCost > 0f && !LocalEconomy.TrySpendInstant(u.Stats.ShotEnergyCost, 0f))
                return;

            Vector3 targetPos = zombieTarget != null ? zombieTarget.Position + Vector3.up * 1.1f : hiveTarget.transform.position + Vector3.up * 3.5f;
            u.AimAndRecordFire(targetPos);

            float dmg = u.EffectiveAttackDamage;
            if (zombieTarget != null)
            {
                if (u.Stats.SplashRadius > 0.5f)
                    HordeManager.ApplySplashDamage(zombieTarget.Position, u.Stats.SplashRadius, dmg, EvolutionManager, Units);
                else
                    HordeManager.DamageZombie(zombieTarget, dmg, EvolutionManager, Units);
            }
            else if (hiveTarget != null)
            {
                hiveTarget.TakeDamage(dmg);
                if (u.Stats.SplashRadius > 0.5f)
                    HordeManager?.ApplySplashDamage(hiveTarget.transform.position, u.Stats.SplashRadius, dmg * 0.6f, EvolutionManager, Units);
            }

            Color beamColor = u.Archetype == UnitArchetype.FlameTank || u.Archetype == UnitArchetype.ExpHellfire ? Palette.AlloyAccent
                : (u.Stats.TechTier >= 4 ? Palette.SelectionRing : Palette.EnergyAccent);
            float beamWidth = u.Stats.TechTier >= 4 ? 0.55f : (u.Stats.TechTier == 3 ? 0.34f : 0.18f);

            CombatVfxManager.Instance?.SpawnTracer(u.GetMuzzlePosition(), targetPos, beamColor, beamWidth, 0.12f);
            if (u.Stats.SplashRadius >= 3.5f)
            {
                CombatVfxManager.Instance?.SpawnBurst(targetPos, beamColor, 10, 9f, 1.1f);
            }
            SynthAudioManager.Instance?.PlayShot(u.Stats.TechTier >= 3);
        }

        private void ExecuteCommand(GameCommand cmd)
        {
            switch (cmd.Type)
            {
                case CommandType.MoveUnits:
                    ExecuteMoveCommand(cmd);
                    break;

                case CommandType.BuildStructure:
                    ExecuteBuildCommand(cmd);
                    break;

                case CommandType.QueueUnit:
                    ExecuteQueueUnitCommand(cmd);
                    break;

                case CommandType.UpgradeStructure:
                    ExecuteUpgradeStructureCommand(cmd);
                    break;

                case CommandType.DetonateBridge:
                    ExecuteBridgeCommand(cmd.ParamInt, detonate: true);
                    break;

                case CommandType.RebuildBridge:
                    ExecuteBridgeCommand(cmd.ParamInt, detonate: false);
                    break;

                case CommandType.CommanderOvercharge:
                    ExecuteCommanderOvercharge(cmd.WorldPosition);
                    break;

                case CommandType.EvacuateDistrict:
                    ExecuteEvacuateDistrict(cmd.ParamInt);
                    break;
            }
        }

        private void ExecuteMoveCommand(GameCommand cmd)
        {
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            Vector3 right = cmd.FormationRight.sqrMagnitude > 0.01f ? cmd.FormationRight.normalized : Vector3.forward;
            int count = cmd.TargetIds.Length;
            float spacing = 3.2f;

            for (int i = 0; i < count; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null) continue;
                float offset = (i - (count - 1) * 0.5f) * spacing;
                Vector3 slot = cmd.WorldPosition + right * offset;
                u.IssueMove(slot, cmd.QueueShift);
            }
            SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteBuildCommand(GameCommand cmd)
        {
            var type = (UnitArchetype)cmd.ParamInt;
            var stats = UnitDefinitions.Get(type);
            if (stats.TechTier > UnlockedTechTier)
            {
                MilestoneAnnouncement?.Invoke($"Requires Tech {stats.TechTier}!", Palette.UiWarning);
                return;
            }

            Vector3 buildPos = cmd.WorldPosition;
            AlloyDeposit deposit = null;

            if (stats.RequiresAlloyDeposit)
            {
                deposit = FindNearestUnclaimedDeposit(buildPos, 10f);
                if (deposit == null)
                {
                    MilestoneAnnouncement?.Invoke("Alloy Extractors can only be built on glowing Alloy Deposits!", Palette.UiWarning);
                    return;
                }
                buildPos = deposit.transform.position;
                deposit.IsClaimed = true;
            }
            else if (!MapGrid.IsWalkableGround(buildPos, amphibious: false))
            {
                MilestoneAnnouncement?.Invoke("Cannot construct in river water!", Palette.UiWarning);
                return;
            }

            var building = SpawnUnit(cmd.PlayerId, type, buildPos, constructed: false);
            building.ClaimedDeposit = deposit;
            SynthAudioManager.Instance?.PlayConfirmBlip();
            CombatVfxManager.Instance?.SpawnBurst(buildPos + Vector3.up, Palette.PlayerPrimary, 8, 5f, 0.6f);
        }

        private void ExecuteQueueUnitCommand(GameCommand cmd)
        {
            var type = (UnitArchetype)cmd.ParamInt;
            var stats = UnitDefinitions.Get(type);
            int requiredTier = stats.TechTier >= 4 ? 3 : stats.TechTier;
            if (requiredTier > UnlockedTechTier)
            {
                MilestoneAnnouncement?.Invoke($"Upgrade to Tech {requiredTier} first!", Palette.UiWarning);
                return;
            }

            UnitActor factory = null;
            if (cmd.TargetIds != null && cmd.TargetIds.Length > 0)
            {
                var candidate = FindUnitById(cmd.TargetIds[0]);
                if (candidate != null && candidate.Archetype == UnitArchetype.LandFactory && candidate.IsConstructed)
                    factory = candidate;
            }
            if (factory == null)
            {
                for (int i = 0; i < Units.Count; i++)
                {
                    if (Units[i].Archetype == UnitArchetype.LandFactory && Units[i].IsConstructed)
                    {
                        factory = Units[i];
                        break;
                    }
                }
            }

            if (factory == null)
            {
                MilestoneAnnouncement?.Invoke("Build a War Factory first!", Palette.UiWarning);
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
                {
                    u.ApplyTierUpgrade();
                }
                else
                {
                    MilestoneAnnouncement?.Invoke($"Need {eCost:0}E / {aCost:0}A to upgrade {u.Stats.DisplayName}", Palette.UiWarning);
                }
            }
        }

        private void ExecuteBridgeCommand(int bridgeId, bool detonate)
        {
            BridgeStructure bridge = null;
            for (int i = 0; i < Bridges.Count; i++)
            {
                if (Bridges[i].BridgeId == bridgeId) { bridge = Bridges[i]; break; }
            }
            if (bridge == null) return;

            if (detonate && bridge.IsIntact)
            {
                if (!LocalEconomy.TrySpendInstant(120f, 35f))
                {
                    MilestoneAnnouncement?.Invoke("Need 120 Energy & 35 Alloy for C4 Bridge Demolition!", Palette.UiWarning);
                    return;
                }
                bridge.Detonate();
                // Kill zombies standing right on the blown bridge!
                HordeManager?.ApplySplashDamage(bridge.transform.position, 10f, 500f, EvolutionManager, Units);
                MilestoneAnnouncement?.Invoke($"{bridge.DisplayName} DEMOLISHED — Horde rerouting!", Palette.AlloyAccent);
            }
            else if (!detonate && !bridge.IsIntact)
            {
                if (!LocalEconomy.TrySpendInstant(220f, 120f))
                {
                    MilestoneAnnouncement?.Invoke("Need 220 Energy & 120 Alloy to rebuild Pontoon Bridge!", Palette.UiWarning);
                    return;
                }
                bridge.Rebuild();
                MilestoneAnnouncement?.Invoke($"{bridge.DisplayName} REBUILT — Ground offensive open!", Palette.PlayerPrimary);
            }
        }

        private void ExecuteCommanderOvercharge(Vector3 targetPos)
        {
            if (LocalCommander == null || !LocalCommander.IsAlive) return;
            if (OverchargeCooldown > 0f) return;
            if (!LocalEconomy.TrySpendInstant(220f, 0f))
            {
                MilestoneAnnouncement?.Invoke("Overcharge requires 220 Energy!", Palette.UiWarning);
                return;
            }

            OverchargeCooldown = 8f;
            CombatVfxManager.Instance?.SpawnTracer(LocalCommander.GetMuzzlePosition(), targetPos + Vector3.up, Palette.SelectionRing, 0.85f, 0.25f);
            CombatVfxManager.Instance?.SpawnBridgeExplosion(targetPos);
            SynthAudioManager.Instance?.PlayExplosion(0.9f);
            StrategicCameraController.Instance?.TriggerShake(1.6f);

            HordeManager?.ApplySplashDamage(targetPos, 11f, 340f, EvolutionManager, Units);
            var hive = FindNearestHive(targetPos, 11f);
            if (hive != null) hive.TakeDamage(280f);
        }

        private void ExecuteEvacuateDistrict(int districtId)
        {
            for (int i = 0; i < Districts.Count; i++)
            {
                if (Districts[i].DistrictId == districtId)
                {
                    if (!LocalEconomy.TrySpendInstant(180f, 60f))
                    {
                        MilestoneAnnouncement?.Invoke("Air Evacuation needs 180 Energy & 60 Alloy!", Palette.UiWarning);
                        return;
                    }
                    if (Districts[i].TryEvacuate())
                    {
                        SynthAudioManager.Instance?.PlayBuildComplete();
                        MilestoneAnnouncement?.Invoke($"{Districts[i].DistrictName} EVACUATED — Civilians secured!", Palette.CivilianAccent);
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
            // Spawn extra infected zombies directly in the breached city district!
            int newZombies = Mathf.Clamp(count, 1, 3);
            for (int i = 0; i < newZombies; i++)
            {
                Vector3 pos = district.transform.position + new Vector3(UnityEngine.Random.Range(-6f, 6f), 0f, UnityEngine.Random.Range(-6f, 6f));
                HordeManager?.SpawnZombie(ZombieKind.Runner, pos, EvolutionManager);
            }

            if (district.IsFallen)
            {
                MilestoneAnnouncement?.Invoke($"{district.DistrictName} OVERRUN! Hive Biomass surging!", Palette.UiDanger);
                RebuildZombieFlowFields();
            }
        }

        private void OnDistrictEvacuated(CityDistrict district)
        {
            RebuildZombieFlowFields();
        }

        private void OnEvolutionTriggered(EvolutionInfo info)
        {
            Color col = info.Severity switch
            {
                EvolutionSeverity.RedApexCatastrophe => Palette.UiDanger,
                EvolutionSeverity.OrangeMutation => Palette.AlloyAccent,
                _ => Palette.EnergyAccent
            };
            MilestoneAnnouncement?.Invoke($"ZOMBIE EVOLUTION: {info.Title} — {info.Description}", col);
        }

        private void OnHiveDestroyed(OriginHive hive)
        {
            if (hive.IsPrimary)
            {
                GameLoop.Instance?.TriggerVictory("Origin Hive purged! The city is saved.");
            }
            else
            {
                LocalEconomy.AddReclaim(250f, 180f);
                MilestoneAnnouncement?.Invoke("Forward Spore Nest destroyed! (+250E / +180A salvaged)", Palette.CivilianAccent);
            }
        }

        private void CheckEndConditions()
        {
            if (LocalCommander == null || !LocalCommander.IsAlive)
            {
                GameLoop.Instance?.TriggerDefeat("Your ACU Commander was destroyed.");
                return;
            }

            bool anyDistrictStanding = false;
            for (int i = 0; i < Districts.Count; i++)
            {
                if (!Districts[i].IsFallen) { anyDistrictStanding = true; break; }
            }
            if (!anyDistrictStanding)
            {
                GameLoop.Instance?.TriggerDefeat("All City Sectors fell to the infection.");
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
                {
                    if ((u.transform.position - pos).sqrMagnitude <= 144f) return true;
                }
            }
            return false;
        }
    }
}
