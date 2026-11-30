using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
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
        public bool IsBoxSelecting { get; private set; }
        public Vector2 BoxStartScreen { get; private set; }
        public Vector2 BoxCurrentScreen { get; private set; }

        private bool _isRightDragging;
        private Vector3 _rightDragStartWorld;
        private GameObject _placementGhost;
        private Renderer _ghostRenderer;
        private LineRenderer _formationPreviewLine;

        private void Awake()
        {
            Instance = this;
            CreatePlacementGhost();
            CreateFormationPreviewLine();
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

        public void BeginBuildPlacement(UnitArchetype archetype)
        {
            IsOverchargeTargeting = false;
            PendingBuildArchetype = archetype;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void BeginOverchargeTargeting()
        {
            PendingBuildArchetype = null;
            IsOverchargeTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void CancelModes()
        {
            PendingBuildArchetype = null;
            IsOverchargeTargeting = false;
            if (_placementGhost != null) _placementGhost.SetActive(false);
        }

        public void SelectCommander()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || sim.LocalCommander == null || !sim.LocalCommander.IsAlive) return;
            ClearSelection();
            AddSelected(sim.LocalCommander);
            StrategicCameraController.Instance?.FocusOn(sim.LocalCommander.transform.position, 64f);
        }

        public void SelectIdleEngineer()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.IsIdleEngineer && u.Archetype != UnitArchetype.Commander)
                {
                    ClearSelection();
                    AddSelected(u);
                    StrategicCameraController.Instance?.FocusOn(u.transform.position, 56f);
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }
            }
            SelectCommander();
        }

        public void QueueUnitFromSelectedFactory(UnitArchetype archetype)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            int[] ids = SelectedUnits.Count > 0 ? new[] { SelectedUnits[0].UnitId } : null;
            sim.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.QueueUnit,
                TargetIds = ids,
                ParamInt = (int)archetype
            });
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
                if (PendingBuildArchetype.HasValue || IsOverchargeTargeting) CancelModes();
                else if (loop.State == GameState.Playing || loop.State == GameState.Paused) loop.TogglePause();
            }

            if (loop.State != GameState.Playing)
            {
                if (_placementGhost != null) _placementGhost.SetActive(false);
                _formationPreviewLine.enabled = false;
                IsBoxSelecting = false;
                return;
            }

            PruneDeadSelections();
            HandleHotkeys(kb);
            HandleMouse(mouse, kb);
            UpdatePlacementGhost(mouse);
        }

        private void HandleHotkeys(Keyboard kb)
        {
            if (kb == null) return;
            if (kb.tabKey.wasPressedThisFrame) SelectCommander();
            if (kb.periodKey.wasPressedThisFrame) SelectIdleEngineer();
            if (kb.oKey.wasPressedThisFrame) BeginOverchargeTargeting();
            if (kb.rKey.wasPressedThisFrame) ReclaimNearestWithSelected();
            if (kb.uKey.wasPressedThisFrame) UpgradeSelectedStructures();
            if (kb.bKey.wasPressedThisFrame && SelectedBridge != null) ToggleSelectedBridge();

            int bTier = GetHighestSelectedBuilderTier();
            if (bTier >= 1)
            {
                if (kb.digit1Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.AlloyExtractor);
                if (kb.digit2Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.PowerGenerator);
                if (kb.digit3Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.MassStorage);
                if (kb.digit4Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.EnergyStorage);
                if (kb.digit5Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.LandFactory);
                if (kb.digit6Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.AirFactory);
                if (kb.digit7Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.NavalShipyard);
                if (kb.digit8Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.DefenseTurret);
            }
        }

        private void HandleMouse(Mouse mouse, Keyboard kb)
        {
            if (mouse == null) return;
            Vector2 screenPos = mouse.position.ReadValue();
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);

            // Right-click: cancel mode, Assist blueprint/factory, Reclaim tree/rock, or Move/Formation!
            if (mouse.rightButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (PendingBuildArchetype.HasValue || IsOverchargeTargeting)
                {
                    CancelModes();
                    return;
                }

                if (SelectedUnits.Count > 0)
                {
                    // Check direct right-click on friendly Blueprint/Factory (Assist) or Tree/Rock (Reclaim)!
                    if (GetHighestSelectedBuilderTier() > 0 && TryRightClickContextOrder(screenPos))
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
                        _formationPreviewLine.SetPosition(0, _rightDragStartWorld + Vector3.up * 0.6f);
                        _formationPreviewLine.SetPosition(1, curWorld + Vector3.up * 0.6f);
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
                            QueueShift = shiftHeld
                        });
                    }
                }
            }

            // Left-click: Overcharge / Build Blueprint / Selection
            if (mouse.leftButton.wasPressedThisFrame && !pointerOverUi)
            {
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

                if (PendingBuildArchetype.HasValue)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var buildPos))
                    {
                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.BuildStructure,
                            TargetIds = GetSelectedIds(),
                            WorldPosition = buildPos,
                            ParamInt = (int)PendingBuildArchetype.Value,
                            QueueShift = shiftHeld
                        });
                        if (!shiftHeld) CancelModes();
                    }
                    return;
                }

                IsBoxSelecting = true;
                BoxStartScreen = screenPos;
                BoxCurrentScreen = screenPos;
            }

            if (IsBoxSelecting)
            {
                BoxCurrentScreen = screenPos;
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    IsBoxSelecting = false;
                    if (Vector2.Distance(BoxStartScreen, BoxCurrentScreen) < 10f)
                        SelectSingleAt(screenPos, shiftHeld);
                    else
                        SelectInBox(BoxStartScreen, BoxCurrentScreen, shiftHeld);
                }
            }
        }

        private bool TryRightClickContextOrder(Vector2 screenPos)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out var hit, 1600f)) return false;

            var friendly = hit.collider.GetComponentInParent<UnitActor>();
            if (friendly != null && friendly.IsAlive && (!friendly.IsConstructed || friendly.IsFactory || friendly.IsUpgrading))
            {
                MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.AssistUnit,
                    TargetIds = GetSelectedIds(),
                    ParamInt = friendly.UnitId
                });
                return true;
            }

            var prop = hit.collider.GetComponentInParent<ReclaimableProp>();
            if (prop != null && !prop.IsDepleted)
            {
                MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.ReclaimNearest,
                    TargetIds = GetSelectedIds(),
                    WorldPosition = prop.transform.position
                });
                return true;
            }

            return false;
        }

        private void UpdatePlacementGhost(Mouse mouse)
        {
            if (_placementGhost == null) return;
            if (!PendingBuildArchetype.HasValue || mouse == null)
            {
                _placementGhost.SetActive(false);
                return;
            }

            if (!StrategicCameraController.TryGetGroundPoint(mouse.position.ReadValue(), out var worldPos))
            {
                _placementGhost.SetActive(false);
                return;
            }

            var sim = MatchSimulation.Instance;
            var stats = UnitDefinitions.Get(PendingBuildArchetype.Value);
            bool valid = true;
            Vector3 snapPos = new Vector3(Mathf.Round(worldPos.x * 0.5f) * 2f, worldPos.y, Mathf.Round(worldPos.z * 0.5f) * 2f);

            if (stats.RequiresAlloyDeposit)
            {
                var dep = sim != null ? sim.FindNearestUnclaimedDeposit(snapPos, 16f) : null;
                if (dep != null) snapPos = dep.transform.position;
                else valid = false;
            }
            else if (stats.RequiresCoastWater)
            {
                if (sim != null)
                {
                    snapPos.y = sim.MapGrid.WaterLevel;
                    if (!sim.MapGrid.IsCoastalWater(snapPos, 24f)) valid = false;
                }
            }
            else if (sim != null)
            {
                snapPos.y = sim.MapGrid.SampleSurfaceY(snapPos, false);
                if (!stats.IsAir && !stats.IsNaval && !sim.MapGrid.IsWalkableGround(snapPos, amphibious: stats.IsAmphibious))
                    valid = false;
            }

            _placementGhost.SetActive(true);
            _placementGhost.transform.position = snapPos + Vector3.up * 1.4f;
            _placementGhost.transform.localScale = new Vector3(stats.Radius * 2f, 2.4f, stats.Radius * 2f);
            _ghostRenderer.sharedMaterial = valid
                ? MaterialLibrary.GetUnlit("GhostValid", Palette.WithAlpha(Palette.CivilianAccent, 0.48f), transparent: true)
                : MaterialLibrary.GetUnlit("GhostInvalid", Palette.WithAlpha(Palette.UiDanger, 0.52f), transparent: true);
        }

        private void SelectSingleAt(Vector2 screenPos, bool additive)
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (!additive) ClearSelection();

            var ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, 1600f))
            {
                var unit = hit.collider.GetComponentInParent<UnitActor>();
                if (unit != null && unit.IsAlive && unit.PlayerId == MatchSimulation.LocalPlayerId)
                {
                    AddSelected(unit);
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }

                var bridge = hit.collider.GetComponentInParent<BridgeStructure>();
                if (bridge != null) { SelectedBridge = bridge; SynthAudioManager.Instance?.PlayUiClick(); return; }

                var district = hit.collider.GetComponentInParent<CityDistrict>();
                if (district != null) { SelectedDistrict = district; SynthAudioManager.Instance?.PlayUiClick(); return; }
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
