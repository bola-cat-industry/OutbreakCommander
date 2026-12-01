using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.UI;
using OutbreakCommander.Units;
using OutbreakCommander.World;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Authentic Supreme Commander RTS Input Controller:
    /// - Left-click / Box select; Tab = ACU; Period (.) = Idle Engineer
    /// - Right-click on Blueprint or Factory with Engineers = Assist (Nano-Beam!)
    /// - Right-click on 3D Tree or Mass Rock with Engineers = Reclaim!
    /// - Right-click-drag on terrain = SupCom Line Formation; Shift = Queue waypoints / Build chains
    /// - Placement ghost conforms to 3D Terrain height & snaps to Mass Deposits / Coastal Water
    /// </summary>
    public class RtsPlayerController : MonoBehaviour
    {
        public static RtsPlayerController Instance { get; private set; }

        public readonly List<UnitActor> SelectedUnits = new List<UnitActor>();
        public BridgeStructure SelectedBridge { get; private set; }
        public CityDistrict SelectedDistrict { get; private set; }

        public UnitArchetype? PendingBuildArchetype { get; private set; }
        public bool IsOverchargeTargeting { get; private set; }
        public bool IsNukeTargeting { get; private set; }
        public bool IsAttackMoveTargeting { get; private set; }
        public bool IsPatrolTargeting { get; private set; }
        public bool IsMoveTargeting { get; private set; }
        public bool IsAssistTargeting { get; private set; }
        public bool IsReclaimTargeting { get; private set; }
        public bool IsRepairTargeting { get; private set; }
        public bool IsBoxSelecting { get; private set; }
        public Vector2 BoxStartScreen { get; private set; }
        public Vector2 BoxCurrentScreen { get; private set; }

        private bool _isRightDragging;
        private Vector3 _rightDragStartWorld;
        private bool _isBuildLineDragging;
        private bool _buildLineQueueHeld;
        private bool _placedInBuildChain;
        private Vector3 _buildLineStartWorld;
        private GameObject _placementGhost;
        private Renderer _ghostRenderer;
        private LineRenderer _formationPreviewLine;
        private LineRenderer _rangePreviewCircle;
        private readonly List<LineRenderer> _adjacencyPreviewLines = new List<LineRenderer>(6);
        private readonly List<LineRenderer> _adjacencySlotOutlines = new List<LineRenderer>(12);
        private readonly List<Vector3> _tempSnapSlots = new List<Vector3>(16);

        private readonly Dictionary<int, List<UnitActor>> _controlGroups = new Dictionary<int, List<UnitActor>>();
        private int _idleEngCycleIndex;
        private int _idleFacCycleIndex;
        private float _lastClickTime;
        private UnitActor _lastClickedUnit;

        public static bool IsShiftHeld
        {
            get
            {
                var kb = Keyboard.current;
                return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            }
        }

        public static bool IsQueueModifierHeld(Keyboard kb)
        {
            if (kb == null) return false;
            return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed
                || kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed
                || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;
        }

        private void Awake()
        {
            Instance = this;
            CreatePlacementGhost();
            CreateFormationPreviewLine();
            CreateAdjacencyPreviewLine();
        }

        private void CreatePlacementGhost()
        {
            _placementGhost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(_placementGhost.GetComponent<Collider>());
            _placementGhost.name = "BuildPlacementGhost";
            _placementGhost.transform.SetParent(transform, false);
            _placementGhost.transform.localScale = new Vector3(4.5f, 2.4f, 4.5f);
            _ghostRenderer = _placementGhost.GetComponent<Renderer>();
            _ghostRenderer.sharedMaterial = MaterialLibrary.GetUnlit("GhostValid", Palette.WithAlpha(Palette.CivilianAccent, 0.48f), transparent: true);
            _placementGhost.SetActive(false);
        }

        private void CreateFormationPreviewLine()
        {
            var go = new GameObject("FormationPreviewLine");
            go.transform.SetParent(transform, false);
            _formationPreviewLine = go.AddComponent<LineRenderer>();
            _formationPreviewLine.positionCount = 2;
            _formationPreviewLine.startWidth = 0.4f;
            _formationPreviewLine.endWidth = 0.4f;
            _formationPreviewLine.sharedMaterial = MaterialLibrary.GetParticleMaterial("FormLine", Palette.SelectionRing);
            _formationPreviewLine.startColor = Palette.SelectionRing;
            _formationPreviewLine.endColor = Palette.SelectionRing;
            _formationPreviewLine.enabled = false;
        }

        private void CreateAdjacencyPreviewLine()
        {
            var rGo = new GameObject("RangePreviewCircle");
            rGo.transform.SetParent(transform, false);
            _rangePreviewCircle = rGo.AddComponent<LineRenderer>();
            _rangePreviewCircle.useWorldSpace = true;
            _rangePreviewCircle.loop = true;
            _rangePreviewCircle.positionCount = 48;
            _rangePreviewCircle.startWidth = 0.45f;
            _rangePreviewCircle.endWidth = 0.45f;
            _rangePreviewCircle.sharedMaterial = MaterialLibrary.GetParticleMaterial("RangeCircleMat", Palette.PlayerPrimary);
            _rangePreviewCircle.enabled = false;

            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject($"AdjacencyPreviewLine_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.55f;
                lr.endWidth = 0.55f;
                lr.sharedMaterial = MaterialLibrary.GetParticleMaterial("AdjLine", Palette.CivilianAccent);
                lr.enabled = false;
                _adjacencyPreviewLines.Add(lr);
            }

            for (int i = 0; i < 12; i++)
            {
                var sGo = new GameObject($"AdjSlotOutline_{i}");
                sGo.transform.SetParent(transform, false);
                var slr = sGo.AddComponent<LineRenderer>();
                slr.useWorldSpace = true;
                slr.loop = true;
                slr.positionCount = 4;
                slr.startWidth = 0.24f;
                slr.endWidth = 0.24f;
                slr.sharedMaterial = MaterialLibrary.GetParticleMaterial("AdjSlotMat", Palette.CivilianAccent);
                slr.enabled = false;
                _adjacencySlotOutlines.Add(slr);
            }
        }

        private void HideAdjacencyLines()
        {
            for (int i = 0; i < _adjacencyPreviewLines.Count; i++)
                if (_adjacencyPreviewLines[i] != null) _adjacencyPreviewLines[i].enabled = false;
            for (int i = 0; i < _adjacencySlotOutlines.Count; i++)
                if (_adjacencySlotOutlines[i] != null) _adjacencySlotOutlines[i].enabled = false;
            if (_rangePreviewCircle != null) _rangePreviewCircle.enabled = false;
        }

        public void CancelSelectedUpgrades()
        {
            for (int i = 0; i < SelectedUnits.Count; i++)
                SelectedUnits[i]?.CancelUpgrade();
        }

        public void BeginBuildPlacement(UnitArchetype archetype)
        {
            CancelModes();
            PendingBuildArchetype = archetype;
            _placedInBuildChain = false;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginOverchargeTargeting()
        {
            CancelModes();
            IsOverchargeTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginNukeTargeting()
        {
            CancelModes();
            IsNukeTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BuildMissileWithSelected()
        {
            if (SelectedUnits.Count == 0) return;
            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.BuildMissile,
                TargetIds = GetSelectedIds()
            });
        }

        public void BeginAttackMoveMode()
        {
            CancelModes();
            IsAttackMoveTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginPatrolMode()
        {
            CancelModes();
            IsPatrolTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginMoveMode()
        {
            CancelModes();
            IsMoveTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginAssistMode()
        {
            CancelModes();
            IsAssistTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginReclaimMode()
        {
            CancelModes();
            IsReclaimTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginRepairMode()
        {
            CancelModes();
            IsRepairTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void TogglePauseSelectedUnits()
        {
            if (SelectedUnits.Count == 0) return;
            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.TogglePauseUnit,
                TargetIds = GetSelectedIds()
            });
        }

        public string GetActiveModeBannerText()
        {
            if (IsNukeTargeting) return "NUKE-ZIEL WÄHLEN (LINKSKLICK) · RECHTS/ESC = ABBRECHEN";
            if (IsOverchargeTargeting) return "OVERCHARGE-ZIEL WÄHLEN (LINKSKLICK) · RECHTS/ESC = ABBRECHEN";
            if (IsAttackMoveTargeting) return "ANGRIFFSBEWEGUNG [A]: ZIEL KLICKEN (+SHIFT FÜR KETTE)";
            if (IsMoveTargeting) return "BEWEGUNG [M]: ZIELPUNKT KLICKEN (+SHIFT FÜR KETTE)";
            if (IsPatrolTargeting) return "PATROUILLE [P]: PATROUILLEN-PUNKT KLICKEN";
            if (IsAssistTargeting) return "ASSIST / GUARD [I]: ACU, TECHNIKER, FABRIK ODER BAUSTELLE ANKLICKEN!";
            if (IsRepairTargeting) return "REPARATUR [R]: BESCHÄDIGTES OBJEKT ANKLICKEN!";
            if (IsReclaimTargeting) return "RECLAIM [E]: BAUM, FELS ODER TRÜMMER KLICKEN (NOCHMAL E = NÄCHSTES!)";
            return string.Empty;
        }

        public void StopSelectedUnits()
        {
            for (int i = 0; i < SelectedUnits.Count; i++)
                SelectedUnits[i]?.StopAllOrders();
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void ScuttleSelectedUnits()
        {
            if (SelectedUnits.Count == 0) return;
            bool anyScuttleable = SelectedUnits.Exists(u => u != null && u.IsAlive && u.Archetype != UnitArchetype.Commander);
            if (!anyScuttleable) return;
            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.ScuttleUnit,
                TargetIds = GetSelectedIds()
            });
        }

        public void CancelModes()
        {
            PendingBuildArchetype = null;
            _placedInBuildChain = false;
            IsOverchargeTargeting = false;
            IsNukeTargeting = false;
            IsAttackMoveTargeting = false;
            IsPatrolTargeting = false;
            IsMoveTargeting = false;
            IsAssistTargeting = false;
            IsReclaimTargeting = false;
            IsRepairTargeting = false;
            _isBuildLineDragging = false;
            if (_placementGhost != null) _placementGhost.SetActive(false);
            HideAdjacencyLines();
            if (_formationPreviewLine != null) _formationPreviewLine.enabled = false;
        }

        public void SelectCommander()
        {
            CancelModes();
            var sim = MatchSimulation.Instance;
            if (sim == null || sim.LocalCommander == null || !sim.LocalCommander.IsAlive) return;
            ClearSelection();
            AddSelected(sim.LocalCommander);
            StrategicCameraController.Instance?.FocusOn(sim.LocalCommander.transform.position, 68f);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public int CountIdleEngineers()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return 0;
            int count = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsIdleEngineer && u.Archetype != UnitArchetype.Commander) count++;
            }
            return count;
        }

        public int CountIdleFactories()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return 0;
            int count = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsIdleFactory) count++;
            }
            return count;
        }

        public void SelectIdleEngineer()
        {
            CancelModes();
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var idle = new List<UnitActor>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsIdleEngineer && u.Archetype != UnitArchetype.Commander) idle.Add(u);
            }
            if (idle.Count > 0)
            {
                var pick = idle[_idleEngCycleIndex % idle.Count];
                _idleEngCycleIndex++;
                ClearSelection();
                AddSelected(pick);
                StrategicCameraController.Instance?.FocusOn(pick.transform.position, 58f);
                SynthAudioManager.Instance?.PlayUiClick();
                return;
            }
            SelectCommander();
        }

        public void SelectIdleFactory()
        {
            CancelModes();
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var idle = new List<UnitActor>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsIdleFactory) idle.Add(u);
            }
            if (idle.Count > 0)
            {
                var pick = idle[_idleFacCycleIndex % idle.Count];
                _idleFacCycleIndex++;
                ClearSelection();
                AddSelected(pick);
                StrategicCameraController.Instance?.FocusOn(pick.transform.position, 64f);
                SynthAudioManager.Instance?.PlayUiClick();
            }
        }

        public void SelectAllCombatUnits()
        {
            CancelModes();
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            ClearSelection();
            Vector3 avg = Vector3.zero;
            int count = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsAlive && u.IsConstructed && u.PlayerId == MatchSimulation.LocalPlayerId && !u.Stats.IsBuilding && !u.Stats.CanBuild && u.Stats.AttackDamage > 0f)
                {
                    AddSelected(u);
                    avg += u.transform.position;
                    count++;
                }
            }
            if (count > 0)
            {
                StrategicCameraController.Instance?.FocusOn(avg / count, 95f);
                SynthAudioManager.Instance?.PlayUiClick();
            }
            else
            {
                SelectCommander();
            }
        }

        private int SelectUnitsWhere(System.Predicate<UnitActor> predicate, bool focusAverage = true)
        {
            CancelModes();
            var sim = MatchSimulation.Instance;
            if (sim == null) return 0;
            var matches = new List<UnitActor>();
            Vector3 avg = Vector3.zero;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsAlive && u.IsConstructed && u.PlayerId == MatchSimulation.LocalPlayerId && predicate(u))
                {
                    matches.Add(u);
                    avg += u.transform.position;
                }
            }
            if (matches.Count == 0) return 0;
            ClearSelection();
            for (int i = 0; i < matches.Count; i++) AddSelected(matches[i]);
            if (focusAverage)
                StrategicCameraController.Instance?.FocusOn(avg / matches.Count, 85f);
            SynthAudioManager.Instance?.PlayUiClick();
            return matches.Count;
        }

        public int SelectAllAirUnits() => SelectUnitsWhere(u => u.Stats.IsAir && !u.Stats.IsBuilding);

        public int SelectAllLandUnits() => SelectUnitsWhere(u => !u.Stats.IsBuilding && !u.Stats.IsAir && !u.Stats.IsNaval && !u.Stats.CanBuild && u.Stats.AttackDamage > 0f);

        public int SelectAllNavalUnits() => SelectUnitsWhere(u => u.Stats.IsNaval && !u.Stats.IsBuilding);

        public int SelectAllEngineers() => SelectUnitsWhere(u => u.Stats.CanBuild && !u.Stats.IsBuilding && u.Archetype != UnitArchetype.Commander);

        public int SelectAllOnScreenUnits()
        {
            var cam = Camera.main;
            if (cam == null) return 0;
            return SelectUnitsWhere(u =>
            {
                if (u.Stats.IsBuilding) return false;
                Vector3 vp = cam.WorldToViewportPoint(u.transform.position);
                return vp.z > 0f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
            }, focusAverage: false);
        }

        public void FilterSelectionToArchetype(UnitArchetype archetype, bool removeInstead)
        {
            if (removeInstead)
            {
                for (int i = SelectedUnits.Count - 1; i >= 0; i--)
                {
                    if (SelectedUnits[i].Archetype == archetype)
                    {
                        SelectedUnits[i].SetSelected(false);
                        SelectedUnits.RemoveAt(i);
                    }
                }
            }
            else
            {
                for (int i = SelectedUnits.Count - 1; i >= 0; i--)
                {
                    if (SelectedUnits[i].Archetype != archetype)
                    {
                        SelectedUnits[i].SetSelected(false);
                        SelectedUnits.RemoveAt(i);
                    }
                }
            }
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void QueueUnitFromSelectedFactory(UnitArchetype archetype)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            int count = IsQueueModifierHeld(Keyboard.current) ? 5 : 1;
            int[] ids = SelectedUnits.Count > 0 ? new[] { SelectedUnits[0].UnitId } : null;
            for (int c = 0; c < count; c++)
            {
                sim.CommandBus.Submit(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.QueueUnit,
                    TargetIds = ids,
                    ParamInt = (int)archetype
                });
            }
        }

        public void UpgradeSelectedStructures()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || SelectedUnits.Count == 0) return;
            var ids = GetSelectedIds();
            sim.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.UpgradeStructure,
                TargetIds = ids
            });
        }

        public void TriggerAcuUpgrade(AcuUpgradeType type)
        {
            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.AcuSelfUpgrade,
                ParamInt = (int)type
            });
        }

        public void ReclaimNearestWithSelected()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || SelectedUnits.Count == 0) return;
            sim.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.ReclaimNearest,
                TargetIds = GetSelectedIds(),
                WorldPosition = SelectedUnits[0].transform.position
            });
        }

        public void ToggleFactoryRepeat()
        {
            for (int i = 0; i < SelectedUnits.Count; i++)
            {
                if (SelectedUnits[i].IsFactory)
                    SelectedUnits[i].RepeatProduction = !SelectedUnits[i].RepeatProduction;
            }
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void ToggleSelectedBridge()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || SelectedBridge == null) return;
            sim.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = SelectedBridge.IsIntact ? CommandType.DetonateBridge : CommandType.RebuildBridge,
                ParamInt = SelectedBridge.BridgeId
            });
        }

        public void EvacuateSelectedDistrict()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || SelectedDistrict == null) return;
            sim.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.EvacuateDistrict,
                ParamInt = SelectedDistrict.DistrictId
            });
        }

        public int GetHighestSelectedBuilderTier()
        {
            int best = 0;
            for (int i = 0; i < SelectedUnits.Count; i++)
                if (SelectedUnits[i] != null && SelectedUnits[i].IsAlive && !SelectedUnits[i].Stats.IsBuilding)
                    best = Mathf.Max(best, SelectedUnits[i].EffectiveBuilderTier);
            return best;
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (loop.State == GameState.Title)
            {
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                    MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
                return;
            }

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (GameHudController.Instance != null && GameHudController.Instance.IsControlsHelpOpen)
                    GameHudController.Instance.CloseControlsHelp();
                else if (PendingBuildArchetype.HasValue || IsOverchargeTargeting || IsNukeTargeting || IsAttackMoveTargeting || IsPatrolTargeting
                    || IsMoveTargeting || IsAssistTargeting || IsReclaimTargeting || IsRepairTargeting)
                    CancelModes();
                else if (loop.State == GameState.Playing || loop.State == GameState.Paused)
                    loop.TogglePause();
            }

            if (kb != null && kb.f1Key.wasPressedThisFrame && (loop.State == GameState.Playing || loop.State == GameState.Paused))
                GameHudController.Instance?.ToggleControlsHelp();

            if (loop.State != GameState.Playing)
            {
                if (_placementGhost != null) _placementGhost.SetActive(false);
                if (_formationPreviewLine != null) _formationPreviewLine.enabled = false;
                HideAdjacencyLines();
                IsBoxSelecting = false;
                return;
            }

            PruneDeadSelections();

            // Auto-exit chained Shift/Ctrl/Cmd placement when the modifier key is released (SupCom UX!)
            if (PendingBuildArchetype.HasValue && _placedInBuildChain && !_isBuildLineDragging && !IsQueueModifierHeld(kb))
                CancelModes();

            HandleHotkeys(kb);
            HandleMouse(mouse, kb);
            UpdatePlacementGhost(mouse);
        }

        private void HandleHotkeys(Keyboard kb)
        {
            if (kb == null) return;
            bool ctrlOrCmd = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed;

            // SupCom Ctrl/Cmd hotkeys (domain selections, Self-Destruct Ctrl+K, Control Groups 0..9)
            if (ctrlOrCmd)
            {
                if (kb.kKey.wasPressedThisFrame && SelectedUnits.Exists(u => u != null && u.IsAlive && u.Archetype != UnitArchetype.Commander))
                { ScuttleSelectedUnits(); return; }
                if (kb.aKey.wasPressedThisFrame) { SelectAllAirUnits(); return; }
                if (kb.lKey.wasPressedThisFrame) { SelectAllLandUnits(); return; }
                if (kb.sKey.wasPressedThisFrame) { SelectAllNavalUnits(); return; }
                if (kb.bKey.wasPressedThisFrame) { SelectAllEngineers(); return; }
                if (kb.cKey.wasPressedThisFrame) { SelectAllOnScreenUnits(); return; }
                if (kb.xKey.wasPressedThisFrame) { SelectAllCombatUnits(); return; }
            }
            else
            {
                // Selection shortcuts (Alt+, / , for ACU, Alt+. / Shift+. / . for Idle Eng, / Idle Fac, Tab Army)
                if (kb.commaKey.wasPressedThisFrame || kb.homeKey.wasPressedThisFrame) SelectCommander();
                if (kb.periodKey.wasPressedThisFrame) SelectIdleEngineer();
                if (kb.slashKey.wasPressedThisFrame) SelectIdleFactory();
                if (kb.tabKey.wasPressedThisFrame) SelectAllCombatUnits();

                // Camera unit tracking (SupCom T)
                if (kb.tKey.wasPressedThisFrame && SelectedUnits.Count > 0)
                    StrategicCameraController.Instance?.ToggleTrackTransform(SelectedUnits[0].transform);

                // Authentic SupCom Unit Order Hotkeys
                if (kb.aKey.wasPressedThisFrame && SelectedUnits.Count > 0) BeginAttackMoveMode();
                if (kb.mKey.wasPressedThisFrame && SelectedUnits.Count > 0) BeginMoveMode();
                if ((kb.sKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame) && SelectedUnits.Count > 0) StopSelectedUnits();
                if (kb.pKey.wasPressedThisFrame && SelectedUnits.Count > 0) BeginPatrolMode();
                if (kb.iKey.wasPressedThisFrame && SelectedUnits.Count > 0) BeginAssistMode();
                if (kb.eKey.wasPressedThisFrame)
                {
                    if (IsReclaimTargeting) { ReclaimNearestWithSelected(); CancelModes(); }
                    else if (GetHighestSelectedBuilderTier() > 0) BeginReclaimMode();
                }
                if (kb.rKey.wasPressedThisFrame)
                {
                    if (SelectedUnits.Count > 0 && SelectedUnits[0].IsFactory) ToggleFactoryRepeat();
                    else if (GetHighestSelectedBuilderTier() > 0) BeginRepairMode();
                }
                if (kb.zKey.wasPressedThisFrame && SelectedUnits.Count > 0) TogglePauseSelectedUnits();
                if (kb.oKey.wasPressedThisFrame) BeginOverchargeTargeting();
                if (kb.nKey.wasPressedThisFrame && SelectedUnits.Exists(u => u != null && u.IsNukeSilo && u.MissileCount > 0)) BeginNukeTargeting();
                if (kb.uKey.wasPressedThisFrame) UpgradeSelectedStructures();
                if (kb.bKey.wasPressedThisFrame && SelectedBridge != null) ToggleSelectedBridge();
                if ((kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                    && SelectedUnits.Exists(u => u != null && u.IsAlive && u.Archetype != UnitArchetype.Commander))
                    ScuttleSelectedUnits();
            }

            // Control Groups: Ctrl/Cmd + 0..9 saves group; pressing 0..9 recalls group if assigned (else builder build hotkey!)
            Key[] digitKeys = { kb.digit1Key.keyCode, kb.digit2Key.keyCode, kb.digit3Key.keyCode, kb.digit4Key.keyCode, kb.digit5Key.keyCode, kb.digit6Key.keyCode, kb.digit7Key.keyCode, kb.digit8Key.keyCode, kb.digit9Key.keyCode, kb.digit0Key.keyCode };
            for (int g = 0; g < digitKeys.Length; g++)
            {
                if (!kb[digitKeys[g]].wasPressedThisFrame) continue;
                int groupNum = g == 9 ? 0 : g + 1;
                if (ctrlOrCmd && SelectedUnits.Count > 0)
                {
                    _controlGroups[groupNum] = new List<UnitActor>(SelectedUnits);
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }
                if (_controlGroups.TryGetValue(groupNum, out var grp) && grp.Count > 0)
                {
                    grp.RemoveAll(u => u == null || !u.IsAlive);
                    if (grp.Count > 0)
                    {
                        ClearSelection();
                        Vector3 center = Vector3.zero;
                        for (int k = 0; k < grp.Count; k++) { AddSelected(grp[k]); center += grp[k].transform.position; }
                        StrategicCameraController.Instance?.FocusOn(center / grp.Count, 85f);
                        SynthAudioManager.Instance?.PlayUiClick();
                        return;
                    }
                }

                // Fallback: Builder structure hotkeys 1..8 when no control group is assigned to that digit
                if (!ctrlOrCmd && groupNum >= 1 && GetHighestSelectedBuilderTier() >= 1)
                {
                    UnitArchetype? arch = groupNum switch
                    {
                        1 => UnitArchetype.AlloyExtractor,
                        2 => UnitArchetype.PowerGenerator,
                        3 => UnitArchetype.MassStorage,
                        4 => UnitArchetype.EnergyStorage,
                        5 => UnitArchetype.LandFactory,
                        6 => UnitArchetype.AirFactory,
                        7 => UnitArchetype.NavalShipyard,
                        8 => UnitArchetype.DefenseTurret,
                        _ => null
                    };
                    if (arch.HasValue) BeginBuildPlacement(arch.Value);
                }
            }
        }

        private void HandleMouse(Mouse mouse, Keyboard kb)
        {
            if (mouse == null) return;
            Vector2 screenPos = mouse.position.ReadValue();
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool queueHeld = IsQueueModifierHeld(kb);

            // Right-click: cancel mode, Assist blueprint/builder/factory, Repair damaged friendly, Reclaim tree/rock/wreckage, or Move/Formation!
            if (mouse.rightButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (PendingBuildArchetype.HasValue || IsOverchargeTargeting || IsNukeTargeting || IsAttackMoveTargeting || IsPatrolTargeting
                    || IsMoveTargeting || IsAssistTargeting || IsReclaimTargeting || IsRepairTargeting)
                {
                    CancelModes();
                    return;
                }

                if (SelectedUnits.Count > 0)
                {
                    if (GetHighestSelectedBuilderTier() > 0 && TryRightClickContextOrder(screenPos, queueHeld))
                        return;

                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var worldPos))
                    {
                        _isRightDragging = true;
                        _rightDragStartWorld = worldPos;
                    }
                }
            }

            if (_isRightDragging)
            {
                if (StrategicCameraController.TryGetGroundPoint(screenPos, out var curWorld))
                {
                    float dragDist = Vector3.Distance(_rightDragStartWorld, curWorld);
                    if (dragDist > 3.0f)
                    {
                        _formationPreviewLine.enabled = true;
                        _formationPreviewLine.startColor = Palette.SelectionRing;
                        _formationPreviewLine.endColor = Palette.SelectionRing;
                        _formationPreviewLine.SetPosition(0, _rightDragStartWorld + Vector3.up * 0.9f);
                        _formationPreviewLine.SetPosition(1, curWorld + Vector3.up * 0.9f);
                    }
                    else
                    {
                        _formationPreviewLine.enabled = false;
                    }

                    if (mouse.rightButton.wasReleasedThisFrame)
                    {
                        _isRightDragging = false;
                        _formationPreviewLine.enabled = false;

                        Vector3 center = dragDist > 3.0f ? (_rightDragStartWorld + curWorld) * 0.5f : _rightDragStartWorld;
                        Vector3 formRight = dragDist > 3.0f ? (curWorld - _rightDragStartWorld).normalized : Vector3.forward;

                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.MoveUnits,
                            TargetIds = GetSelectedIds(),
                            WorldPosition = center,
                            FormationRight = formRight,
                            QueueShift = queueHeld
                        });
                    }
                }
            }

            // Left-click: Overcharge / Attack-Move / Patrol / Build Blueprint (or Drag-to-Build Line!) / Selection
            if (mouse.leftButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (IsNukeTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var nukePos))
                    {
                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.LaunchNuke,
                            TargetIds = GetSelectedIds(),
                            WorldPosition = nukePos
                        });
                        IsNukeTargeting = false;
                        if (_rangePreviewCircle != null) _rangePreviewCircle.enabled = false;
                    }
                    return;
                }

                if (IsOverchargeTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var targetPos))
                    {
                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.CommanderOvercharge,
                            WorldPosition = targetPos
                        });
                        IsOverchargeTargeting = false;
                    }
                    return;
                }

                if (IsAttackMoveTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var amPos))
                    {
                        for (int i = 0; i < SelectedUnits.Count; i++)
                            SelectedUnits[i]?.IssueMove(amPos, queueHeld, attackMove: true);
                        SynthAudioManager.Instance?.PlayUiClick();
                        if (!queueHeld) IsAttackMoveTargeting = false;
                    }
                    return;
                }

                if (IsPatrolTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var patPos))
                    {
                        for (int i = 0; i < SelectedUnits.Count; i++)
                            SelectedUnits[i]?.IssuePatrol(patPos);
                        SynthAudioManager.Instance?.PlayUiClick();
                        IsPatrolTargeting = false;
                    }
                    return;
                }

                if (IsMoveTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var movePos))
                    {
                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.MoveUnits,
                            TargetIds = GetSelectedIds(),
                            WorldPosition = movePos,
                            FormationRight = Vector3.forward,
                            QueueShift = queueHeld
                        });
                        if (!queueHeld) IsMoveTargeting = false;
                    }
                    return;
                }

                if (IsAssistTargeting)
                {
                    var cam = Camera.main;
                    if (cam != null && Physics.Raycast(cam.ScreenPointToRay(screenPos), out var assistHit, 2400f))
                    {
                        var friendly = assistHit.collider.GetComponentInParent<UnitActor>();
                        if (friendly != null && friendly.IsAlive && friendly.PlayerId == MatchSimulation.LocalPlayerId
                            && !(SelectedUnits.Count == 1 && SelectedUnits[0] == friendly))
                        {
                            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                            {
                                PlayerId = MatchSimulation.LocalPlayerId,
                                Type = CommandType.AssistUnit,
                                TargetIds = GetSelectedIds(),
                                ParamInt = friendly.UnitId,
                                QueueShift = queueHeld
                            });
                            if (!queueHeld) IsAssistTargeting = false;
                        }
                    }
                    return;
                }

                if (IsRepairTargeting)
                {
                    var cam = Camera.main;
                    if (cam != null && Physics.Raycast(cam.ScreenPointToRay(screenPos), out var repHit, 2400f))
                    {
                        var friendly = repHit.collider.GetComponentInParent<UnitActor>();
                        if (friendly != null && friendly.IsAlive && friendly.PlayerId == MatchSimulation.LocalPlayerId)
                        {
                            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                            {
                                PlayerId = MatchSimulation.LocalPlayerId,
                                Type = CommandType.RepairUnit,
                                TargetIds = GetSelectedIds(),
                                ParamInt = friendly.UnitId,
                                QueueShift = queueHeld
                            });
                            if (!queueHeld) IsRepairTargeting = false;
                        }
                    }
                    return;
                }

                if (IsReclaimTargeting)
                {
                    var cam = Camera.main;
                    Vector3 recPos = Vector3.zero;
                    bool hasPos = false;
                    if (cam != null && Physics.Raycast(cam.ScreenPointToRay(screenPos), out var recHit, 2400f))
                    {
                        var prop = recHit.collider.GetComponentInParent<ReclaimableProp>();
                        recPos = prop != null ? prop.transform.position : recHit.point;
                        hasPos = true;
                    }
                    else if (StrategicCameraController.TryGetGroundPoint(screenPos, out recPos))
                    {
                        hasPos = true;
                    }
                    if (hasPos)
                    {
                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.ReclaimNearest,
                            TargetIds = GetSelectedIds(),
                            WorldPosition = recPos,
                            QueueShift = queueHeld
                        });
                        if (!queueHeld) IsReclaimTargeting = false;
                    }
                    return;
                }

                if (PendingBuildArchetype.HasValue)
                {
                    if (StrategicCameraController.TryGetTerrainPoint(screenPos, out var rawBuildPos))
                    {
                        var sim = MatchSimulation.Instance;
                        Vector3 snappedPos = sim != null ? sim.ComputeSnappedBuildPosition(PendingBuildArchetype.Value, rawBuildPos) : rawBuildPos;
                        var stats = UnitDefinitions.Get(PendingBuildArchetype.Value);
                        if (!stats.RequiresAlloyDeposit && !stats.RequiresCoastWater)
                        {
                            _isBuildLineDragging = true;
                            _buildLineQueueHeld = queueHeld;
                            _buildLineStartWorld = snappedPos;
                        }
                        else
                        {
                            SubmitSingleBuild(PendingBuildArchetype.Value, snappedPos, queueHeld);
                            if (!queueHeld) CancelModes();
                        }
                    }
                    return;
                }

                IsBoxSelecting = true;
                BoxStartScreen = screenPos;
                BoxCurrentScreen = screenPos;
            }

            // Drag-to-Build Line (SupCom row placement!)
            if (_isBuildLineDragging && PendingBuildArchetype.HasValue)
            {
                if (StrategicCameraController.TryGetTerrainPoint(screenPos, out var curBuildWorld))
                {
                    float dist = Vector3.Distance(_buildLineStartWorld, curBuildWorld);
                    if (dist > 7.5f)
                    {
                        _formationPreviewLine.enabled = true;
                        _formationPreviewLine.startColor = Palette.EnergyAccent;
                        _formationPreviewLine.endColor = Palette.CivilianAccent;
                        _formationPreviewLine.SetPosition(0, _buildLineStartWorld + Vector3.up * 1.1f);
                        _formationPreviewLine.SetPosition(1, curBuildWorld + Vector3.up * 1.1f);
                    }
                    else
                    {
                        _formationPreviewLine.enabled = false;
                    }

                    if (mouse.leftButton.wasReleasedThisFrame)
                    {
                        _isBuildLineDragging = false;
                        _formationPreviewLine.enabled = false;
                        bool keepChaining = queueHeld || _buildLineQueueHeld;
                        var arch = PendingBuildArchetype.Value;
                        var stats = UnitDefinitions.Get(arch);
                        float spacing = Mathf.Max(3.0f, stats.Radius * 2.0f);
                        int count = dist >= spacing ? Mathf.Clamp(Mathf.FloorToInt(dist / spacing) + 1, 1, 10) : 1;

                        for (int k = 0; k < count; k++)
                        {
                            float t = count > 1 ? (float)k / (count - 1) : 0f;
                            Vector3 rawPos = Vector3.Lerp(_buildLineStartWorld, curBuildWorld, t);
                            Vector3 finalPos = count == 1 && MatchSimulation.Instance != null
                                ? MatchSimulation.Instance.ComputeSnappedBuildPosition(arch, rawPos)
                                : rawPos;
                            SubmitSingleBuild(arch, finalPos, keepChaining || k > 0);
                        }
                        if (!keepChaining) CancelModes();
                    }
                }
            }

            if (IsBoxSelecting)
            {
                BoxCurrentScreen = screenPos;
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    IsBoxSelecting = false;
                    if (Vector2.Distance(BoxStartScreen, BoxCurrentScreen) < 10f)
                        SelectSingleAt(screenPos, queueHeld);
                    else
                        SelectInBox(BoxStartScreen, BoxCurrentScreen, queueHeld);
                }
            }
        }

        private void SubmitSingleBuild(UnitArchetype arch, Vector3 buildPos, bool queueChain)
        {
            if (queueChain) _placedInBuildChain = true;
            MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.BuildStructure,
                TargetIds = GetSelectedIds(),
                WorldPosition = buildPos,
                ParamInt = (int)arch,
                QueueShift = queueChain
            });
        }

        private bool TryRightClickContextOrder(Vector2 screenPos, bool queueHeld)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, 2400f)) return false;

            var friendly = hit.collider.GetComponentInParent<UnitActor>();
            if (friendly != null && friendly.IsAlive && friendly.PlayerId == MatchSimulation.LocalPlayerId
                && !(SelectedUnits.Count == 1 && SelectedUnits[0] == friendly))
            {
                bool assistable = !friendly.IsConstructed || friendly.IsFactory || friendly.IsUpgrading || friendly.IsMissileBuilding || friendly.IsBuilderUnit;
                if (assistable)
                {
                    MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                    {
                        PlayerId = MatchSimulation.LocalPlayerId,
                        Type = CommandType.AssistUnit,
                        TargetIds = GetSelectedIds(),
                        ParamInt = friendly.UnitId,
                        QueueShift = queueHeld
                    });
                    return true;
                }

                if (friendly.CurrentHp < friendly.MaxHp - 0.5f)
                {
                    MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                    {
                        PlayerId = MatchSimulation.LocalPlayerId,
                        Type = CommandType.RepairUnit,
                        TargetIds = GetSelectedIds(),
                        ParamInt = friendly.UnitId,
                        QueueShift = queueHeld
                    });
                    return true;
                }
            }

            var prop = hit.collider.GetComponentInParent<ReclaimableProp>();
            if (prop != null && !prop.IsDepleted)
            {
                MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.ReclaimNearest,
                    TargetIds = GetSelectedIds(),
                    WorldPosition = prop.transform.position,
                    QueueShift = queueHeld
                });
                return true;
            }

            return false;
        }

        private void UpdatePlacementGhost(Mouse mouse)
        {
            if (_placementGhost == null) return;

            // Show red blast radius cursor ring during Nuke / Overcharge targeting!
            if ((IsNukeTargeting || IsOverchargeTargeting) && mouse != null)
            {
                _placementGhost.SetActive(false);
                if (StrategicCameraController.TryGetGroundPoint(mouse.position.ReadValue(), out var tPos) && _rangePreviewCircle != null && MatchSimulation.Instance != null)
                {
                    float r = IsNukeTargeting ? StrategicMissileManager.PlayerNukeBlastRadius : 15f;
                    _rangePreviewCircle.enabled = true;
                    Color rCol = IsNukeTargeting ? Palette.UiDanger : Palette.EnergyAccent;
                    _rangePreviewCircle.startColor = rCol;
                    _rangePreviewCircle.endColor = rCol;
                    int segs = _rangePreviewCircle.positionCount;
                    for (int s = 0; s < segs; s++)
                    {
                        float ang = (s / (float)segs) * Mathf.PI * 2f;
                        float px = tPos.x + Mathf.Cos(ang) * r;
                        float pz = tPos.z + Mathf.Sin(ang) * r;
                        float py = MatchSimulation.Instance.MapGrid.SampleSurfaceY(new Vector3(px, 0f, pz), false) + 0.7f;
                        _rangePreviewCircle.SetPosition(s, new Vector3(px, py, pz));
                    }
                }
                return;
            }

            if (!PendingBuildArchetype.HasValue || mouse == null)
            {
                _placementGhost.SetActive(false);
                HideAdjacencyLines();
                return;
            }

            if (!StrategicCameraController.TryGetTerrainPoint(mouse.position.ReadValue(), out var worldPos))
            {
                _placementGhost.SetActive(false);
                return;
            }

            var sim = MatchSimulation.Instance;
            var arch = PendingBuildArchetype.Value;
            var stats = UnitDefinitions.Get(arch);
            var rule = UnitDefinitions.GetPlacementRule(arch);
            bool valid = true;
            Vector3 snapPos = sim != null
                ? sim.ComputeSnappedBuildPosition(arch, worldPos)
                : new Vector3(Mathf.Round(worldPos.x / 1.5f) * 1.5f, worldPos.y, Mathf.Round(worldPos.z / 1.5f) * 1.5f);

            if (rule == BuildingPlacementRule.MassDeposit)
            {
                var dep = sim != null ? sim.FindNearestUnclaimedDeposit(snapPos, 16f) : null;
                if (dep != null) snapPos = dep.transform.position;
                else valid = false;
            }
            else if (rule == BuildingPlacementRule.WaterOnly)
            {
                if (sim != null)
                {
                    snapPos.y = sim.MapGrid.WaterLevel;
                    bool waterOk = arch == UnitArchetype.NavalShipyard
                        ? sim.MapGrid.IsCoastalWater(snapPos, 28f)
                        : sim.MapGrid.IsNavigableWater(snapPos);
                    if (!waterOk) valid = false;
                }
            }
            else if (rule == BuildingPlacementRule.LandOrWater)
            {
                if (sim != null)
                {
                    bool inWater = sim.MapGrid.IsNavigableWater(snapPos);
                    snapPos.y = sim.MapGrid.SampleSurfaceY(snapPos, inWater);
                    valid = sim.MapGrid.IsWalkableGround(snapPos, amphibious: true);
                }
            }
            else if (sim != null)
            {
                snapPos.y = sim.MapGrid.SampleSurfaceY(snapPos, false);
                if (!stats.IsAir && !stats.IsNaval && !sim.MapGrid.IsWalkableGround(snapPos, amphibious: stats.IsAmphibious))
                    valid = false;
            }

            if (valid && sim != null && sim.IsBuildFootprintBlocked(snapPos, stats.Radius))
                valid = false;

            _placementGhost.SetActive(true);
            _placementGhost.transform.position = snapPos + Vector3.up * 1.4f;
            _placementGhost.transform.localScale = new Vector3(stats.Radius * 2f, 2.4f, stats.Radius * 2f);
            _ghostRenderer.sharedMaterial = valid
                ? MaterialLibrary.GetUnlit("GhostValid", Palette.WithAlpha(Palette.CivilianAccent, 0.48f), transparent: true)
                : MaterialLibrary.GetUnlit("GhostInvalid", Palette.WithAlpha(Palette.UiDanger, 0.52f), transparent: true);

            // Multi-Link SupCom Adjacency Preview Lines + Glowing Ground Snap Slot Outlines!
            HideAdjacencyLines();
            if (sim != null)
            {
                sim.CollectAdjacencySnapSlots(arch, worldPos, _tempSnapSlots, out var anchorBuilding);
                Color slotColor = Palette.WithAlpha(Palette.CivilianAccent, 0.72f);
                float half = stats.Radius * 0.92f;
                for (int s = 0; s < _tempSnapSlots.Count && s < _adjacencySlotOutlines.Count; s++)
                {
                    Vector3 sp = _tempSnapSlots[s];
                    float y = sp.y + 0.45f;
                    var slr = _adjacencySlotOutlines[s];
                    slr.enabled = true;
                    slr.startColor = slotColor;
                    slr.endColor = slotColor;
                    slr.SetPosition(0, new Vector3(sp.x - half, y, sp.z - half));
                    slr.SetPosition(1, new Vector3(sp.x + half, y, sp.z - half));
                    slr.SetPosition(2, new Vector3(sp.x + half, y, sp.z + half));
                    slr.SetPosition(3, new Vector3(sp.x - half, y, sp.z + half));
                }
            }

            if (valid && sim != null)
            {
                // Range / Shield Dome / Engineering Aura Preview Circle on the ground!
                float previewRadius = arch == UnitArchetype.ShieldGeneratorT3 ? 42f
                    : (arch == UnitArchetype.ShieldGenerator ? 26f
                    : (arch == UnitArchetype.AntiNukeDefense || arch == UnitArchetype.OmniRadarT3 ? 90f
                    : (arch == UnitArchetype.NanoHiveStation ? 36f
                    : (stats.AttackRange > 1f ? stats.AttackRange : 0f))));
                if (previewRadius > 1f && _rangePreviewCircle != null)
                {
                    _rangePreviewCircle.enabled = true;
                    Color rCol = (arch == UnitArchetype.ShieldGenerator || arch == UnitArchetype.ShieldGeneratorT3 || arch == UnitArchetype.AntiNukeDefense || arch == UnitArchetype.SolarAegisTower)
                        ? Palette.PlayerPrimary
                        : (arch == UnitArchetype.NanoHiveStation || arch == UnitArchetype.OmniRadarT3 ? Palette.CivilianAccent
                        : (arch == UnitArchetype.AntiAirTurret || arch == UnitArchetype.FlakTurretT2 || arch == UnitArchetype.SamLauncherT3 ? Palette.EnergyAccent
                        : (arch == UnitArchetype.TorpedoLauncher || arch == UnitArchetype.TorpedoDefenseT2 ? Palette.BuildingGlass : Palette.UiDanger)));
                    _rangePreviewCircle.startColor = rCol;
                    _rangePreviewCircle.endColor = rCol;
                    int segs = _rangePreviewCircle.positionCount;
                    for (int s = 0; s < segs; s++)
                    {
                        float ang = (s / (float)segs) * Mathf.PI * 2f;
                        float px = snapPos.x + Mathf.Cos(ang) * previewRadius;
                        float pz = snapPos.z + Mathf.Sin(ang) * previewRadius;
                        float py = sim.MapGrid.SampleSurfaceY(new Vector3(px, 0f, pz), false) + 0.6f;
                        _rangePreviewCircle.SetPosition(s, new Vector3(px, py, pz));
                    }
                }

                int used = 0;
                for (int i = 0; i < sim.Units.Count && used < _adjacencyPreviewLines.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u == null || !u.IsAlive || !u.Stats.IsBuilding) continue;
                    float d = Vector2.Distance(new Vector2(u.transform.position.x, u.transform.position.z), new Vector2(snapPos.x, snapPos.z));
                    if (d > 16f) continue;

                    if (TryGetAdjacencyLinkColor(arch, u, out var linkCol))
                    {
                        var lr = _adjacencyPreviewLines[used++];
                        lr.enabled = true;
                        lr.startColor = linkCol;
                        lr.endColor = linkCol;
                        lr.SetPosition(0, snapPos + Vector3.up * 2.1f);
                        lr.SetPosition(1, u.transform.position + Vector3.up * 2.1f);
                    }
                }
            }
        }

        private static bool TryGetAdjacencyLinkColor(UnitArchetype placing, UnitActor neighbor, out Color col)
        {
            bool placingPower = placing == UnitArchetype.PowerGenerator || placing == UnitArchetype.PowerGeneratorT2 || placing == UnitArchetype.PowerGeneratorT3 || placing == UnitArchetype.SolarParagonCore;
            bool placingFab = placing == UnitArchetype.MassFabricatorT1 || placing == UnitArchetype.MassFabricatorT2 || placing == UnitArchetype.MassFabricatorT3;
            bool placingFactory = placing == UnitArchetype.LandFactory || placing == UnitArchetype.AirFactory || placing == UnitArchetype.NavalShipyard || placing == UnitArchetype.SupportCommandGate;
            bool placingTurret = placing == UnitArchetype.DefenseTurret || placing == UnitArchetype.AntiAirTurret || placing == UnitArchetype.TorpedoLauncher
                || placing == UnitArchetype.HeavyDefenseT2 || placing == UnitArchetype.FlakTurretT2 || placing == UnitArchetype.TorpedoDefenseT2
                || placing == UnitArchetype.ArtilleryT2 || placing == UnitArchetype.HeavyArtilleryT3 || placing == UnitArchetype.TacticalMissileLauncher
                || placing == UnitArchetype.SamLauncherT3 || placing == UnitArchetype.RavagerBunker || placing == UnitArchetype.SolarAegisTower
                || placing == UnitArchetype.ExpArtillery || placing == UnitArchetype.ExpNovaxCenter || placing == UnitArchetype.ExpScathisArty;

            // Mass Storage <-> Mass Extractor, Fabricator or Factory
            if (placing == UnitArchetype.MassStorage && (neighbor.Archetype == UnitArchetype.AlloyExtractor || neighbor.IsFactory || neighbor.IsMassFabricator))
            { col = Palette.CivilianAccent; return true; }
            if (placing == UnitArchetype.AlloyExtractor && (neighbor.Archetype == UnitArchetype.MassStorage || neighbor.IsFactory))
            { col = Palette.CivilianAccent; return true; }
            if (placingFab && neighbor.Archetype == UnitArchetype.MassStorage)
            { col = Palette.CivilianAccent; return true; }
            if (placingFab && (neighbor.IsPowerGenerator || neighbor.Archetype == UnitArchetype.EnergyStorage))
            { col = Palette.EnergyAccent; return true; }

            // Energy Storage <-> Power Generator, Fabricator, Factory or Shield
            if (placing == UnitArchetype.EnergyStorage && (neighbor.IsPowerGenerator || neighbor.IsFactory || neighbor.IsAreaShieldGenerator || neighbor.IsMassFabricator))
            { col = Palette.EnergyAccent; return true; }
            if (placingPower && (neighbor.Archetype == UnitArchetype.EnergyStorage || neighbor.IsFactory || neighbor.IsAreaShieldGenerator || neighbor.IsDefenseTurret || neighbor.IsMassFabricator))
            { col = Palette.EnergyAccent; return true; }

            // Factory <-> Power/Mass buildings
            if (placingFactory && (neighbor.IsPowerGenerator || neighbor.Archetype == UnitArchetype.EnergyStorage))
            { col = Palette.EnergyAccent; return true; }
            if (placingFactory && (neighbor.Archetype == UnitArchetype.AlloyExtractor || neighbor.Archetype == UnitArchetype.MassStorage))
            { col = Palette.CivilianAccent; return true; }

            // Turret / Shield <-> Power Generator
            if ((placingTurret || placing == UnitArchetype.ShieldGenerator || placing == UnitArchetype.ShieldGeneratorT3) && neighbor.IsPowerGenerator)
            { col = Palette.PlayerPrimary; return true; }

            col = Palette.CivilianAccent;
            return false;
        }

        private void SelectSingleAt(Vector2 screenPos, bool additive)
        {
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null) return;
            if (!additive) ClearSelection();

            var ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, 2400f))
            {
                var unit = hit.collider.GetComponentInParent<UnitActor>();
                if (unit != null && unit.IsAlive && unit.PlayerId == MatchSimulation.LocalPlayerId)
                {
                    // Double-click selects all visible units of the same Archetype (SupCom classic!)
                    bool isDoubleClick = _lastClickedUnit == unit && (Time.unscaledTime - _lastClickTime) < 0.35f;
                    _lastClickedUnit = unit;
                    _lastClickTime = Time.unscaledTime;

                    if (isDoubleClick && sim != null)
                    {
                        for (int i = 0; i < sim.Units.Count; i++)
                        {
                            var u = sim.Units[i];
                            if (u == null || !u.IsAlive || u.PlayerId != MatchSimulation.LocalPlayerId || u.Archetype != unit.Archetype) continue;
                            Vector3 vp = cam.WorldToViewportPoint(u.transform.position);
                            if (vp.z > 0f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f)
                                AddSelected(u);
                        }
                    }
                    else
                    {
                        AddSelected(unit);
                    }
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }

                var bridge = hit.collider.GetComponentInParent<BridgeStructure>();
                if (bridge != null) { SelectedBridge = bridge; SynthAudioManager.Instance?.PlayUiClick(); return; }

                var district = hit.collider.GetComponentInParent<CityDistrict>();
                if (district != null) { SelectedDistrict = district; SynthAudioManager.Instance?.PlayUiClick(); return; }
            }

            // 2D Screen-Space Strategic Icon Fallback Selection (makes zoomed-out SupCom Icons clickable!)
            if (sim != null)
            {
                UnitActor iconPick = null;
                float bestDistSqr = 22f * 22f;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u == null || !u.IsAlive || u.PlayerId != MatchSimulation.LocalPlayerId) continue;
                    Vector3 sp = cam.WorldToScreenPoint(u.transform.position + Vector3.up * 2f);
                    if (sp.z <= 0f) continue;
                    float dSqr = (new Vector2(sp.x, sp.y) - screenPos).sqrMagnitude;
                    if (dSqr < bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        iconPick = u;
                    }
                }
                if (iconPick != null)
                {
                    AddSelected(iconPick);
                    SynthAudioManager.Instance?.PlayUiClick();
                }
            }
        }

        private void SelectInBox(Vector2 start, Vector2 end, bool additive)
        {
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null) return;
            if (!additive) ClearSelection();

            Rect rect = Rect.MinMaxRect(Mathf.Min(start.x, end.x), Mathf.Min(start.y, end.y), Mathf.Max(start.x, end.x), Mathf.Max(start.y, end.y));
            bool foundMobile = false;
            var candidates = new List<UnitActor>();

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || u.PlayerId != MatchSimulation.LocalPlayerId) continue;
                Vector3 sp = cam.WorldToScreenPoint(u.transform.position);
                if (sp.z > 0f && rect.Contains(new Vector2(sp.x, sp.y)))
                {
                    candidates.Add(u);
                    if (!u.Stats.IsBuilding) foundMobile = true;
                }
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                if (foundMobile && candidates[i].Stats.IsBuilding) continue;
                AddSelected(candidates[i]);
            }

            if (SelectedUnits.Count > 0) SynthAudioManager.Instance?.PlayUiClick();
        }

        private int[] GetSelectedIds()
        {
            var ids = new int[SelectedUnits.Count];
            for (int i = 0; i < SelectedUnits.Count; i++) ids[i] = SelectedUnits[i].UnitId;
            return ids;
        }

        private void ClearSelection()
        {
            for (int i = 0; i < SelectedUnits.Count; i++)
                if (SelectedUnits[i] != null) SelectedUnits[i].SetSelected(false);
            SelectedUnits.Clear();
            SelectedBridge = null;
            SelectedDistrict = null;
        }

        private void AddSelected(UnitActor unit)
        {
            if (unit == null || SelectedUnits.Contains(unit)) return;
            SelectedUnits.Add(unit);
            unit.SetSelected(true);
        }

        private void PruneDeadSelections()
        {
            for (int i = SelectedUnits.Count - 1; i >= 0; i--)
                if (SelectedUnits[i] == null || !SelectedUnits[i].IsAlive) SelectedUnits.RemoveAt(i);
        }
    }
}
