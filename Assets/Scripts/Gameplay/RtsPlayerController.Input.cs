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
    /// <summary>Tastatur- und Maus-Eingabe: Hotkeys, Klicks, Rechtsklick-Kontextbefehle.</summary>
    public partial class RtsPlayerController
    {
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
                if (kb.fKey.wasPressedThisFrame) CycleFormation();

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
                else if (kb.nKey.wasPressedThisFrame && SelectedUnits.Exists(u => u != null && u.IsTacticalLauncher && u.MissileCount > 0)) BeginTacticalTargeting();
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
                    // Rechtsklick auf Feind = gezielter Angriff
                    if (TryRightClickAttack(screenPos))
                        return;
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

                        // Gezogene Linie = Breite und Ausrichtung der Formation; Klick ohne Ziehen = Laufrichtung
                        Vector3 center = dragDist > 3.0f ? (_rightDragStartWorld + curWorld) * 0.5f : _rightDragStartWorld;
                        Vector3 drag = dragDist > 3.0f ? curWorld - _rightDragStartWorld : Vector3.zero;
                        SubmitFormationOrder(CommandType.MoveUnits, center, drag, queueHeld);
                    }
                }
            }

            if (_reclaimDragActive)
            {
                if (StrategicCameraController.TryGetGroundPoint(screenPos, out var recNow))
                    _reclaimDragRadius = Vector2.Distance(new Vector2(recNow.x, recNow.z), new Vector2(_reclaimDragStart.x, _reclaimDragStart.z));
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    _reclaimDragActive = false;
                    SubmitReclaimRelease();
                    return;
                }
            }

            // Left-click: Overcharge / Attack-Move / Patrol / Build Blueprint (or Drag-to-Build Line!) / Selection
            if (mouse.leftButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (IsNukeTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var nukePos))
                    {
                        MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
                        {
                            PlayerId = MatchSimulation.LocalPlayerId,
                            Type = IsTacticalTargeting ? CommandType.LaunchTactical : CommandType.LaunchNuke,
                            TargetIds = GetSelectedIds(),
                            WorldPosition = nukePos
                        });
                        IsNukeTargeting = false;
                        IsTacticalTargeting = false;
                        if (_rangePreviewCircle != null) _rangePreviewCircle.enabled = false;
                    }
                    return;
                }

                if (IsOverchargeTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var targetPos))
                    {
                        MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
                        SubmitFormationOrder(CommandType.AttackMove, amPos, Vector3.zero, queueHeld);
                        SynthAudioManager.Instance?.PlayUiClick();
                        if (!queueHeld) IsAttackMoveTargeting = false;
                    }
                    return;
                }

                if (IsPatrolTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var patPos))
                    {
                        SubmitFormationOrder(CommandType.Patrol, patPos, Vector3.zero, false);
                        IsPatrolTargeting = false;
                    }
                    return;
                }

                if (IsMoveTargeting)
                {
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var movePos))
                    {
                        SubmitFormationOrder(CommandType.MoveUnits, movePos, Vector3.zero, queueHeld);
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
                        if (friendly != null && friendly.IsAlive && friendly.PlayerId >= 0
                            && !(SelectedUnits.Count == 1 && SelectedUnits[0] == friendly))
                        {
                            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
                            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
                    // Start eines Bergebereichs: Loslassen entscheidet (Klick = einzelnes Objekt bzw. 22 m, Ziehen = Kreis)
                    if (StrategicCameraController.TryGetGroundPoint(screenPos, out var recStart))
                    {
                        _reclaimDragActive = true;
                        _reclaimDragStart = recStart;
                        _reclaimDragQueue = queueHeld;
                        _reclaimClickedProp = null;
                        var cam = Camera.main;
                        if (cam != null && Physics.Raycast(cam.ScreenPointToRay(screenPos), out var recHit, 2400f))
                            _reclaimClickedProp = recHit.collider.GetComponentInParent<ReclaimableProp>();
                        if (_reclaimClickedProp == null) _reclaimClickedProp = PickPropAt(screenPos);
                    }
                    return;
                }

                if (PendingBuildArchetype.HasValue)
                {
                    if (StrategicCameraController.TryGetTerrainPoint(screenPos, out var rawBuildPos))
                    {
                        var sim = MatchSimulation.Instance;
                        Vector3 snappedPos = sim != null ? sim.ComputeSnappedBuildPosition(PendingBuildArchetype.Value, rawBuildPos) : rawBuildPos;

                        // Geplantes Gebäude wird verschoben (Shift + Klick darauf): neue Stelle setzen, fertig
                        if (_movingBlueprint != null)
                        {
                            if (_movingBlueprint.IsAlive && _movingBlueprint.IsPlanned)
                                sim?.SubmitLocalCommand(new GameCommand
                                {
                                    PlayerId = MatchSimulation.LocalPlayerId,
                                    Type = CommandType.MoveBlueprint,
                                    TargetIds = new[] { _movingBlueprint.UnitId },
                                    WorldPosition = snappedPos
                                });
                            CancelModes();
                            return;
                        }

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

                // Shift + Klick auf einen eigenen, noch nicht begonnenen Bauplan: aufnehmen und verschieben
                if (IsShiftHeld)
                {
                    var plan = PickUnitAt(screenPos, ownOnly: true);
                    if (plan != null && plan.IsPlanned)
                    {
                        CancelModes();
                        PendingBuildArchetype = plan.Archetype;
                        _movingBlueprint = plan;
                        GameHudController.Instance?.ShowNotice("Bauplan verschieben: neue Stelle anklicken (Rechtsklick bricht ab).", Palette.CivilianAccent);
                        SynthAudioManager.Instance?.PlayUiClick();
                        return;
                    }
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
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.BuildStructure,
                TargetIds = GetSelectedIds(),
                WorldPosition = buildPos,
                // Untere 16 Bit: Gebäudetyp, darüber die gewünschte Endstufe (direkt T2/T3-Masse-Extraktor)
                ParamInt = (int)arch | (Mathf.Clamp(PendingBuildTier, 0, 3) << 16),
                QueueShift = queueChain
            });
        }

        private bool TryRightClickContextOrder(Vector2 screenPos, bool queueHeld)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screenPos);
            bool rayHit = Physics.Raycast(ray, out var hit, 2400f);

            var friendly = PickUnitAt(screenPos, ownOnly: false);

            // Doppel-Rechtsklick auf eigenen T2/T3-Masse-Extraktor: 4 Massespeicher drumherum bauen
            if (friendly != null && friendly.Archetype == UnitArchetype.AlloyExtractor && friendly.PlayerId == MatchSimulation.LocalPlayerId
                && friendly.IsConstructed && friendly.UpgradeTier >= 2)
            {
                bool isDouble = _lastRightClickedUnit == friendly && (Time.unscaledTime - _lastRightClickTime) < 0.4f;
                _lastRightClickedUnit = friendly;
                _lastRightClickTime = Time.unscaledTime;
                if (isDouble)
                {
                    _recentBuilders = SelectedUnits.FindAll(u => u != null && u.IsAlive && u.IsBuilderUnit);
                    _recentBuildersTime = Time.unscaledTime;
                    QueueMassStoragesAround(MatchSimulation.Instance, friendly);
                    return true;
                }
            }

            if (friendly != null && friendly.IsAlive && friendly.PlayerId >= 0
                && !(SelectedUnits.Count == 1 && SelectedUnits[0] == friendly))
            {
                bool assistable = !friendly.IsConstructed || friendly.IsFactory || friendly.IsUpgrading || friendly.IsMissileBuilding || friendly.IsBuilderUnit;
                if (assistable)
                {
                    MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
                    MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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

            var prop = rayHit ? hit.collider.GetComponentInParent<ReclaimableProp>() : null;
            if (prop == null) prop = PickPropAt(screenPos);
            if (prop != null && !prop.IsDepleted)
            {
                MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
    }
}
