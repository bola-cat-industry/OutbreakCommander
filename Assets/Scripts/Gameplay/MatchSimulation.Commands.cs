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
    /// <summary>Ausführung der Spielerbefehle (vom CommandBus). Jeder Befehl prüft, dass die Einheiten dem Absender gehören.</summary>
    public partial class MatchSimulation
    {
        /// <summary>Upper bound per factory; far above normal play, protects against command floods.</summary>
        private const int MaxProductionQueue = 60;

        private void ExecuteCommand(GameCommand cmd)
        {
            switch (cmd.Type)
            {
                case CommandType.MoveUnits: ExecuteMoveCommand(cmd); break;
                case CommandType.BuildStructure: ExecuteBuildCommand(cmd); break;
                case CommandType.MoveBlueprint: ExecuteMoveBlueprint(cmd); break;
                case CommandType.AttackTarget: ExecuteAttackTarget(cmd); break;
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
                case CommandType.AttackMove: ExecuteMoveCommand(cmd, attackMove: true); break;
                case CommandType.Patrol: ExecutePatrolCommand(cmd); break;
                case CommandType.StopUnits: ForEachOwnedUnit(cmd, u => u.StopAllOrders()); break;
                case CommandType.CancelUpgrade: ForEachOwnedUnit(cmd, u => u.CancelUpgrade()); break;
                case CommandType.ToggleRepeatProduction: ForEachOwnedUnit(cmd, u => { if (u.IsFactory) u.RepeatProduction = !u.RepeatProduction; }); break;
                case CommandType.ToggleAutoInterceptors: ForEachOwnedUnit(cmd, u => { if (u.IsAntiNuke || u.IsTacticalLauncher) u.AutoBuildInterceptors = !u.AutoBuildInterceptors; }); break;
                case CommandType.CancelBuildOrder: ForEachOwnedUnit(cmd, u => u.CancelBuildOrderAtIndex(cmd.ParamInt)); break;
                case CommandType.CancelAllBuildOrders: ExecuteCancelAllBuildOrders(cmd); break;
                case CommandType.CancelProduction: ForEachOwnedUnit(cmd, u => u.CancelProductionAtIndex(cmd.ParamInt)); break;
                case CommandType.LaunchTactical: ExecuteLaunchTacticalCommand(cmd); break;
                case CommandType.ShareResources: ExecuteShareResources(cmd); break;
                case CommandType.GiveUnits: ExecuteGiveUnits(cmd); break;
                case CommandType.ReclaimArea:
                    ForEachOwnedUnit(cmd, u => u.AssignAreaReclaim(cmd.WorldPosition, cmd.ParamInt / 10f));
                    if (cmd.PlayerId == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
                    break;
            }
        }

        /// <summary>Führt eine Aktion für alle Zieleinheiten aus, die dem Absender gehören.</summary>
        private void ForEachOwnedUnit(GameCommand cmd, Action<UnitActor> action)
        {
            if (cmd.TargetIds == null) return;
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u != null && u.IsAlive && u.PlayerId == pid) action(u);
            }
        }

        // Wiederverwendete Puffer für Formationsbefehle
        private readonly List<UnitActor> _formationUnits = new List<UnitActor>();
        private readonly List<(UnitActor unit, Vector3 target)> _formationSlots = new List<(UnitActor unit, Vector3 target)>();

        /// <summary>Eigene Einheiten des Befehls einsammeln und auf Formationsplätze verteilen.</summary>
        private List<(UnitActor unit, Vector3 target)> PlanFormation(GameCommand cmd, int pid)
        {
            _formationUnits.Clear();
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u != null && u.IsAlive && u.PlayerId == pid && !u.Stats.IsBuilding) _formationUnits.Add(u);
            }
            var type = (FormationType)Mathf.Clamp(cmd.ParamInt, 0, 2);
            FormationPlanner.Plan(_formationUnits, cmd.WorldPosition, cmd.FormationRight, type, _formationSlots);
            return _formationSlots;
        }

        private void ExecutePatrolCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            var slots = PlanFormation(cmd, pid);
            for (int i = 0; i < slots.Count; i++) slots[i].unit.IssuePatrol(slots[i].target);
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayUiClick();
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
            if (pausedCount > 0 || resumedCount > 0)
            {
                if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayUiClick();
                NotifyPlayer(pid, 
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
            if (scuttled > 0)
                NotifyPlayer(pid, $"Abgerissen — {totalReclaim:0} Masse (60%) als Trümmer bergbar (Reclaim)!", Palette.AlloyAccent);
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
                NotifyPlayer(pid, "Keine geladene Nuke-Rakete bereit!", Palette.UiWarning);
                return;
            }
            StrategicMissileManager.Instance?.LaunchPlayerNuke(silo, cmd.WorldPosition);
        }

        /// <summary>
        /// Bewegung oder Angriffsbewegung in Formation (Linie, Block, Keil in ParamInt). FormationRight ist die
        /// gezogene Linie (Rechts-Ziehen) oder null, dann richtet sich die Formation nach der Laufrichtung.
        /// Ausgewählte Fabriken bekommen stattdessen ihren Sammelpunkt gesetzt.
        /// </summary>
        private void ExecuteMoveCommand(GameCommand cmd, bool attackMove = false)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;

            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var b = FindUnitById(cmd.TargetIds[i]);
                if (b != null && b.PlayerId == pid && b.Stats.IsBuilding) b.IssueMove(cmd.WorldPosition, cmd.QueueShift);
            }

            var slots = PlanFormation(cmd, pid);
            for (int i = 0; i < slots.Count; i++)
                slots[i].unit.IssueMove(slots[i].target, cmd.QueueShift, attackMove);
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteBuildCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var fac = GetPlayerFaction(pid);
            var type = (UnitArchetype)(cmd.ParamInt & 0xFFFF);
            int autoTier = type == UnitArchetype.AlloyExtractor ? Mathf.Clamp((cmd.ParamInt >> 16) & 0xF, 0, 3) : 0;
            if (!UnitDefinitions.IsEngineerBuildable(type)) return; // only buildings and experimentals from engineers
            var excl = UnitDefinitions.GetExclusiveFaction(type);
            if (excl.HasValue && excl.Value != fac.Id)
            {
                NotifyPlayer(pid, $"{UnitDefinitions.Get(type).DisplayName} ist exklusiv für {FactionDefinitions.Get(excl.Value).Name}!", Palette.UiWarning);
                return;
            }
            var stats = UnitDefinitions.Get(type);
            int neededBuilderTier = Mathf.Max(stats.IsExperimental ? 3 : stats.TechTier, autoTier);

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
                NotifyPlayer(pid, $"Benötigt einen T{neededBuilderTier}-Techniker (oder aufgerüsteten ACU)!", Palette.UiWarning);
                return;
            }

            if (!TryResolveBuildSite(pid, type, cmd.WorldPosition, quiet: cmd.QueueShift, ignore: null, out Vector3 buildPos, out AlloyDeposit deposit))
                return;

            // Spawn as Blueprint (constructed: false) and queue onto selected builders!
            var blueprint = SpawnUnit(pid, type, buildPos, constructed: false, fac);
            blueprint.ClaimedDeposit = deposit;
            blueprint.SetPlanned(true);
            // Direkt T2/T3: nach dem Bau rüstet der Extraktor sich selbst auf (Techniker in der Nähe helfen mit)
            if (autoTier > 1) blueprint.AutoUpgradeToTier = autoTier;

            for (int i = 0; i < builders.Count; i++)
                builders[i].QueueBlueprint(blueprint, append: cmd.QueueShift);

            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
            CombatVfxManager.Instance?.SpawnBurst(blueprint.transform.position + Vector3.up, fac.AccentColor, 8, 5f, 0.6f);
        }

        /// <summary>
        /// Bauplatz prüfen und einrasten (Masse-Knoten, Wasser, Land, belegt). Meldet Fehler dem Spieler, außer <paramref name="quiet"/>.
        /// </summary>
        private bool TryResolveBuildSite(int pid, UnitArchetype type, Vector3 rawPos, bool quiet, UnitActor ignore, out Vector3 buildPos, out AlloyDeposit deposit)
        {
            var stats = UnitDefinitions.Get(type);
            buildPos = ComputeSnappedBuildPosition(type, rawPos, pid);
            deposit = null;
            var rule = UnitDefinitions.GetPlacementRule(type);

            if (rule == BuildingPlacementRule.MassDeposit)
            {
                deposit = FindNearestUnclaimedDeposit(buildPos, 16f);
                if (deposit == null)
                {
                    NotifyPlayer(pid, "Masse-Extraktoren gehen nur auf leuchtenden Masse-Knoten!", Palette.UiWarning);
                    return false;
                }
                buildPos = deposit.transform.position;
                // Erst belegen, wenn ein Techniker wirklich anfängt (siehe TryActivatePlannedBlueprint)
            }
            else if (rule == BuildingPlacementRule.WaterOnly)
            {
                bool waterOk = stats.RequiresCoastWater && type == UnitArchetype.NavalShipyard
                    ? MapGrid.IsCoastalWater(buildPos, 28f)
                    : MapGrid.IsNavigableWater(buildPos);
                if (!waterOk)
                {
                    NotifyPlayer(pid, type == UnitArchetype.TorpedoLauncher
                        ? "Torpedo-Werfer kann nur im Wasser gebaut werden!"
                        : "Marine-Werft muss im Küstenwasser nahe am Ufer gebaut werden!", Palette.UiWarning);
                    return false;
                }
            }
            else if (rule == BuildingPlacementRule.LandOrWater)
            {
                if (!MapGrid.IsWalkableGround(buildPos, amphibious: true))
                {
                    NotifyPlayer(pid, "Hier nicht baubar!", Palette.UiWarning);
                    return false;
                }
            }
            else if (!stats.IsAir && !stats.IsNaval && !MapGrid.IsWalkableGround(buildPos, amphibious: stats.IsAmphibious))
            {
                NotifyPlayer(pid, "Dieses Gebäude kann nur auf festem Land gebaut werden!", Palette.UiWarning);
                return false;
            }

            if (IsBuildFootprintBlocked(buildPos, stats.Radius, pid, ignore))
            {
                if (deposit != null) deposit.IsClaimed = false;
                if (!quiet)
                    NotifyPlayer(pid, "Bauplatz blockiert — Gebäude dürfen nicht aufeinander gebaut werden!", Palette.UiWarning);
                return false;
            }
            return true;
        }

        /// <summary>Art des Ziels beim Angriffsbefehl (steht in FormationRight.x).</summary>
        public const int AttackKindZombie = 1, AttackKindHive = 2, AttackKindStructure = 3;

        /// <summary>Ausgewählte Einheiten greifen genau dieses Ziel an (ParamInt = Ziel-ID bzw. Nest-Index).</summary>
        private void ExecuteAttackTarget(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null) return;
            int kind = Mathf.RoundToInt(cmd.FormationRight.x);
            Zombies.ZombieEntity zombie = null;
            Component structure = null;
            if (kind == AttackKindZombie) zombie = HordeManager?.FindZombieById(cmd.ParamInt);
            else if (kind == AttackKindHive && cmd.ParamInt >= 0 && cmd.ParamInt < Hives.Count) structure = Hives[cmd.ParamInt];
            else if (kind == AttackKindStructure) structure = FindBreedStructureById(cmd.ParamInt);
            if (zombie == null && structure == null) return;

            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || !u.IsAlive || u.PlayerId != pid || u.Stats.AttackDamage <= 0f) continue;
                // Nur wer das Ziel auch treffen kann (Panzer jagen keine Flieger, Flak greift keine Nester an)
                var mask = UnitDefinitions.GetTargetMask(u.Archetype);
                bool canHit = zombie != null ? Zombies.ZombieHordeManager.MaskHits(zombie, mask, MapGrid)
                                             : (mask & WeaponTargetMask.Ground) != 0;
                if (!canHit) continue;
                u.SetForcedTarget(zombie, structure);
            }
        }

        /// <summary>Geplantes, noch nicht begonnenes Gebäude an eine neue Stelle verschieben.</summary>
        private void ExecuteMoveBlueprint(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null || cmd.TargetIds.Length == 0) return;
            var bp = FindUnitById(cmd.TargetIds[0]);
            if (bp == null || !bp.IsAlive || !bp.IsPlanned || bp.PlayerId != pid) return;
            if (!TryResolveBuildSite(pid, bp.Archetype, cmd.WorldPosition, quiet: false, ignore: bp, out Vector3 pos, out AlloyDeposit deposit))
                return;
            bp.transform.position = pos;
            bp.ClaimedDeposit = deposit;
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void ExecuteQueueUnitCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var fac = GetPlayerFaction(pid);
            var type = (UnitArchetype)cmd.ParamInt;
            if (!UnitDefinitions.IsFactoryProducible(type)) return; // no buildings, experimentals or ACUs from factories
            var excl = UnitDefinitions.GetExclusiveFaction(type);
            if (excl.HasValue && excl.Value != fac.Id)
            {
                NotifyPlayer(pid, $"{UnitDefinitions.Get(type).DisplayName} ist exklusiv für {FactionDefinitions.Get(excl.Value).Name}!", Palette.UiWarning);
                return;
            }
            var stats = UnitDefinitions.Get(type);
            UnitArchetype neededFactory = UnitDefinitions.GetProducerFactory(type);

            UnitActor factory = null;
            if (cmd.TargetIds != null && cmd.TargetIds.Length > 0)
            {
                var c = FindUnitById(cmd.TargetIds[0]);
                // Ausdrücklich gewählte Fabrik darf auch noch im Bau sein: die Aufträge starten, sobald sie fertig ist
                if (c != null && c.IsAlive && c.PlayerId == pid && UnitDefinitions.CanFactoryProduce(c.Archetype, type) && c.UpgradeTier >= stats.TechTier)
                    factory = c;
            }
            if (factory == null)
            {
                for (int i = 0; i < Units.Count; i++)
                {
                    var u = Units[i];
                    if (u.PlayerId == pid && UnitDefinitions.CanFactoryProduce(u.Archetype, type) && u.IsConstructed && u.UpgradeTier >= stats.TechTier)
                    {
                        factory = u;
                        break;
                    }
                }
            }

            if (factory == null)
            {
                string factoryName = UnitDefinitions.IsEngineer(type) ? "Fabrik" : UnitDefinitions.Get(neededFactory).DisplayName;
                NotifyPlayer(pid, $"Benötigt eine Tech-{stats.TechTier} {factoryName}!", Palette.UiWarning);
                return;
            }

            if (factory.ProductionQueue.Count >= MaxProductionQueue)
            {
                NotifyPlayer(pid, $"Bauliste voll ({MaxProductionQueue} Aufträge).", Palette.UiWarning);
                return;
            }
            factory.ProductionQueue.Enqueue(type);
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayUiClick();
            if (!factory.IsConstructed && factory.ProductionQueue.Count == 1)
                NotifyPlayer(pid, "Auftrag vorgemerkt: startet, sobald die Fabrik fertig ist.", Palette.CivilianAccent);
        }

        private void ExecuteUpgradeStructureCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            if (cmd.TargetIds == null) return;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u != null && u.PlayerId == pid && u.StartStructureTierUpgrade())
                {
                    if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
                    NotifyPlayer(pid, $"{u.Stats.DisplayName} startet Upgrade auf Tech {u.UpgradeTier + 1} (Techniker können assisten!)", Palette.EnergyAccent);
                }
            }
        }

        private void ExecuteAcuSelfUpgrade(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var cmdr = Commanders[pid];
            if (cmdr == null || !cmdr.IsAlive) return;
            if (!Enum.IsDefined(typeof(AcuUpgradeType), cmd.ParamInt)) return;
            var upType = (AcuUpgradeType)cmd.ParamInt;
            if (cmdr.StartAcuUpgrade(upType))
            {
                if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayConfirmBlip();
                string name = upType switch
                {
                    AcuUpgradeType.EngineeringSuite => $"ACU Tech-Suite T{cmdr.AcuEngineeringTier + 1}",
                    AcuUpgradeType.HeavyWeapon => "ACU Schweres Geschütz",
                    _ => "ACU Persönlicher Kuppelschild"
                };
                NotifyPlayer(pid, $"{name} wird installiert (streamt Masse & Energie)...", GetPlayerFaction(pid).AccentColor);
            }
        }

        private void ExecuteAssistCommand(GameCommand cmd)
        {
            int pid = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            var target = FindUnitById(cmd.ParamInt);
            if (target == null || !target.IsAlive || cmd.TargetIds == null) return;
            // Fremde Baupläne, an denen noch niemand baut, kann man nicht unterstützen (man sieht sie auch nicht)
            if (target.IsPlanned && target.PlayerId != pid) return;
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
                    NotifyPlayer(pid, "Brücken-Sprengung benötigt 600 Energie & 120 Masse!", Palette.UiWarning);
                    return;
                }
                bridge.Detonate();
                HordeManager?.ApplySplashDamage(bridge.transform.position, 18f, 650f, EvolutionManager, Units);
                AnnounceToAll($"{bridge.DisplayName} GESPRENGT — Boden-Horde gestoppt!", Palette.AlloyAccent);
                CommanderRadioQuote?.Invoke(fac.BridgeBlownQuote);
            }
            else if (!detonate && !bridge.IsIntact)
            {
                if (!eco.TrySpendInstant(1200f, 350f))
                {
                    NotifyPlayer(pid, "Pontonbrücke benötigt 1200 Energie & 350 Masse!", Palette.UiWarning);
                    return;
                }
                bridge.Rebuild();
                AnnounceToAll($"{bridge.DisplayName} WIEDERAUFGEBAUT!", Palette.PlayerPrimary);
            }
        }

        private void ExecuteCommanderOvercharge(int playerId, Vector3 targetPos)
        {
            int pid = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            var cmdr = Commanders[pid];
            var eco = Economies[pid];
            var fac = GetPlayerFaction(pid);

            if (cmdr == null || !cmdr.IsAlive || _overchargeCooldowns[pid] > 0f) return;
            // Nur in Reichweite des Commanders (plus etwas Spielraum für den Klick)
            float reach = cmdr.EffectiveAttackRange + 15f;
            Vector3 toTarget = targetPos - cmdr.transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > reach * reach)
            {
                NotifyPlayer(pid, $"Overcharge: Ziel außer Reichweite ({reach:0} m)!", Palette.UiWarning);
                return;
            }
            float eCost = cmdr.AcuHasHeavyWeapon ? 1200f : 2000f;
            if (!eco.TrySpendInstant(eCost, 0f))
            {
                NotifyPlayer(pid, $"Overcharge benötigt {eCost:0} Energie im Speicher!", Palette.UiWarning);
                return;
            }

            _overchargeCooldowns[pid] = 6f;
            ProjectileVfx.Instance?.Spawn(WeaponKind.Overcharge, cmdr.GetMuzzlePosition(), targetPos + Vector3.up * 2f, 0f, true, fac.AccentColor);
            RecordShot(cmdr.UnitId, targetPos + Vector3.up * 2f, WeaponKind.Overcharge, 0f, true);
            if (pid == LocalPlayerId) SynthAudioManager.Instance?.PlayExplosion(0.95f);
            else SynthAudioManager.Instance?.PlayExplosion(0.95f, targetPos);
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
                    // Erst prüfen, dann bezahlen: evakuierte oder gefallene Bezirke kosten nichts
                    if (Districts[i].IsEvacuated || Districts[i].CiviliansAlive <= 0) return;
                    if (!eco.TrySpendInstant(1200f, 220f))
                    {
                        NotifyPlayer(pid, "Evakuierung benötigt 1200 Energie & 220 Masse!", Palette.UiWarning);
                        return;
                    }
                    if (Districts[i].TryEvacuate())
                    {
                        SynthAudioManager.Instance?.PlayBuildComplete();
                        AnnounceToAll($"{Districts[i].DistrictName} EVAKUIERT — Einwohner gesichert!", Palette.CivilianAccent);
                    }
                    break;
                }
            }
        }
    }
}
