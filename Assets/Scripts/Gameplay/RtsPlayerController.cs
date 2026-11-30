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
    /// Supreme-Commander-style RTS input controller (Unity Input System).
    /// Supports left-drag box selection, right-drag line formations, Shift-queued waypoints,
    /// building placement ghost with Alloy Deposit snapping, Bridge C4 demolition / pontoon rebuild,
    /// and Commander Overcharge targeting.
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
            _placementGhost.transform.localScale = new Vector3(4.2f, 2.2f, 4.2f);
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
            _formationPreviewLine.startWidth = 0.35f;
            _formationPreviewLine.endWidth = 0.35f;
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
            StrategicCameraController.Instance?.FocusOn(sim.LocalCommander.transform.position, 44f);
        }

        public void QueueUnitFromDeck(UnitArchetype archetype)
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
            var ids = new int[SelectedUnits.Count];
            for (int i = 0; i < SelectedUnits.Count; i++) ids[i] = SelectedUnits[i].UnitId;
            sim.CommandBus.Submit(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.UpgradeStructure,
                TargetIds = ids
            });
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

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (loop.State == GameState.Title)
            {
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
                }
                return;
            }

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (PendingBuildArchetype.HasValue || IsOverchargeTargeting)
                {
                    CancelModes();
                }
                else if (loop.State == GameState.Playing || loop.State == GameState.Paused)
                {
                    loop.TogglePause();
                }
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
            if (kb.digit1Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.PowerGenerator);
            if (kb.digit2Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.AlloyExtractor);
            if (kb.digit3Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.LandFactory);
            if (kb.digit4Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.AirFactory);
            if (kb.digit5Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.NavalShipyard);
            if (kb.digit6Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.DefenseTurret);
            if (kb.digit7Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.ShieldGenerator);
            if (kb.digit8Key.wasPressedThisFrame) BeginBuildPlacement(UnitArchetype.BioScanner);
            if (kb.oKey.wasPressedThisFrame) BeginOverchargeTargeting();
            if (kb.uKey.wasPressedThisFrame) UpgradeSelectedStructures();
            if (kb.bKey.wasPressedThisFrame && SelectedBridge != null) ToggleSelectedBridge();
        }

        private void HandleMouse(Mouse mouse, Keyboard kb)
        {
            if (mouse == null) return;
            Vector2 screenPos = mouse.position.ReadValue();
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);

            // Right-click cancels placement/overcharge or issues SupCom formation move
            if (mouse.rightButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (PendingBuildArchetype.HasValue || IsOverchargeTargeting)
                {
                    CancelModes();
                    return;
                }

                if (SelectedUnits.Count > 0 && StrategicCameraController.TryGetGroundPoint(screenPos, out var worldPos))
                {
                    _isRightDragging = true;
                    _rightDragStartWorld = worldPos;
                }
            }

            if (_isRightDragging)
            {
                if (StrategicCameraController.TryGetGroundPoint(screenPos, out var curWorld))
                {
                    float dragDist = Vector3.Distance(_rightDragStartWorld, curWorld);
                    if (dragDist > 2.5f)
                    {
                        _formationPreviewLine.enabled = true;
                        _formationPreviewLine.SetPosition(0, _rightDragStartWorld + Vector3.up * 0.45f);
                        _formationPreviewLine.SetPosition(1, curWorld + Vector3.up * 0.45f);
                    }
                    else
                    {
                        _formationPreviewLine.enabled = false;
                    }

                    if (mouse.rightButton.wasReleasedThisFrame)
                    {
                        _isRightDragging = false;
                        _formationPreviewLine.enabled = false;

                        Vector3 center = dragDist > 2.5f ? (_rightDragStartWorld + curWorld) * 0.5f : _rightDragStartWorld;
                        Vector3 formRight = dragDist > 2.5f ? (curWorld - _rightDragStartWorld).normalized : Vector3.forward;

                        var ids = new int[SelectedUnits.Count];
                        for (int i = 0; i < SelectedUnits.Count; i++) ids[i] = SelectedUnits[i].UnitId;

                        MatchSimulation.Instance?.CommandBus.Submit(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = CommandType.MoveUnits,
                            TargetIds = ids,
                            WorldPosition = center,
                            FormationRight = formRight,
                            QueueShift = shiftHeld
                        });
                    }
                }
            }

            // Left-click: Build / Overcharge / Selection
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
                            WorldPosition = buildPos,
                            ParamInt = (int)PendingBuildArchetype.Value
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
            // Grid-snap preview to 2m SupCom build grid
            Vector3 snapPos = new Vector3(Mathf.Round(worldPos.x * 0.5f) * 2f, 0f, Mathf.Round(worldPos.z * 0.5f) * 2f);

            if (stats.RequiresAlloyDeposit)
            {
                var dep = sim != null ? sim.FindNearestUnclaimedDeposit(snapPos, 12f) : null;
                if (dep != null) snapPos = dep.transform.position;
                else valid = false;
            }
            else if (stats.RequiresCoastWater)
            {
                if (sim != null && !sim.MapGrid.IsCoastalWater(snapPos, 12f))
                    valid = false;
            }
            else if (sim != null && !sim.MapGrid.IsWalkableGround(snapPos, amphibious: false))
            {
                valid = false;
            }

            _placementGhost.SetActive(true);
            _placementGhost.transform.position = snapPos + Vector3.up * 1.1f;
            _placementGhost.transform.localScale = new Vector3(stats.Radius * 2f, 2.2f, stats.Radius * 2f);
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
            if (Physics.Raycast(ray, out var hit, 950f))
            {
                var unit = hit.collider.GetComponentInParent<UnitActor>();
                if (unit != null && unit.IsAlive && unit.PlayerId == MatchSimulation.LocalPlayerId)
                {
                    AddSelected(unit);
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }

                var bridge = hit.collider.GetComponentInParent<BridgeStructure>();
                if (bridge != null)
                {
                    SelectedBridge = bridge;
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }

                var district = hit.collider.GetComponentInParent<CityDistrict>();
                if (district != null)
                {
                    SelectedDistrict = district;
                    SynthAudioManager.Instance?.PlayUiClick();
                    return;
                }
            }
        }

        private void SelectInBox(Vector2 start, Vector2 end, bool additive)
        {
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null) return;

            if (!additive) ClearSelection();

            Rect rect = Rect.MinMaxRect(
                Mathf.Min(start.x, end.x),
                Mathf.Min(start.y, end.y),
                Mathf.Max(start.x, end.x),
                Mathf.Max(start.y, end.y));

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

            // Like SupCom: box-selecting prefers mobile combat units if any are in the box
            for (int i = 0; i < candidates.Count; i++)
            {
                if (foundMobile && candidates[i].Stats.IsBuilding) continue;
                AddSelected(candidates[i]);
            }

            if (SelectedUnits.Count > 0)
                SynthAudioManager.Instance?.PlayUiClick();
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
            {
                if (SelectedUnits[i] == null || !SelectedUnits[i].IsAlive)
                    SelectedUnits.RemoveAt(i);
            }
        }
    }
}
