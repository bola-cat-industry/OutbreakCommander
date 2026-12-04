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
    /// <summary>Befehle an die ausgewählten Einheiten (von HUD und Hotkeys aufgerufen).</summary>
    public partial class RtsPlayerController
    {
        public void CancelSelectedUpgrades()
        {
            SubmitForSelection(CommandType.CancelUpgrade);
        }

        // Bergebereich per Ziehen (siehe Input + Kreis-Vorschau in RangeRings)
        private bool _reclaimDragActive;
        private Vector3 _reclaimDragStart;
        private float _reclaimDragRadius;
        private bool _reclaimDragQueue;
        private ReclaimableProp _reclaimClickedProp;

        public bool IsReclaimAreaDragging => _reclaimDragActive;
        public Vector3 ReclaimAreaCenter => _reclaimDragStart;
        public float ReclaimAreaPreviewRadius => _reclaimDragRadius > 4f ? _reclaimDragRadius : 22f;

        private void SubmitReclaimRelease()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            if (_reclaimDragRadius <= 4f && _reclaimClickedProp != null)
            {
                // Klick direkt auf ein Objekt: nur dieses einsammeln
                sim.SubmitLocalCommand(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.ReclaimNearest,
                    TargetIds = GetSelectedIds(),
                    WorldPosition = _reclaimClickedProp.transform.position,
                    QueueShift = _reclaimDragQueue
                });
            }
            else
            {
                float radius = _reclaimDragRadius > 4f ? Mathf.Min(_reclaimDragRadius, 90f) : 22f;
                sim.SubmitLocalCommand(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.ReclaimArea,
                    TargetIds = GetSelectedIds(),
                    WorldPosition = _reclaimDragStart,
                    ParamInt = Mathf.RoundToInt(radius * 10f)
                });
                GameHudController.Instance?.ShowNotice($"Techniker sammeln alles im Umkreis von {radius:0} m ein.", Palette.AlloyAccent);
            }
            _reclaimDragRadius = 0f;
            if (!_reclaimDragQueue) IsReclaimTargeting = false;
        }

        public void CycleFormation() => SetFormation((FormationType)(((int)Formation + 1) % 3));

        public void SetFormation(FormationType type)
        {
            Formation = type;
            SynthAudioManager.Instance?.PlayUiClick();
            // Nur lokal anzeigen (über die Simulation würde der Host es an alle Mitspieler senden)
            GameHudController.Instance?.ShowNotice($"Formation: {FormationPlanner.DisplayName(Formation)} [F]", Palette.SelectionRing);
        }

        public void ToggleAutoInterceptors()
        {
            SubmitForSelection(CommandType.ToggleAutoInterceptors);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void CancelBuildOrder(UnitActor builder, int index)
        {
            SubmitForUnit(CommandType.CancelBuildOrder, builder, index);
        }

        /// <summary>Alle geplanten/nicht begonnenen Bauaufträge der ausgewählten Techniker auf einmal verwerfen.</summary>
        public void CancelAllBuildOrdersOfSelection()
        {
            SubmitForSelection(CommandType.CancelAllBuildOrders);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void CancelProduction(UnitActor factory, int index)
        {
            SubmitForUnit(CommandType.CancelProduction, factory, index);
        }

        /// <summary>Bewegung, Angriffsbewegung oder Patrouille der Auswahl in der aktuellen Formation.</summary>
        public void SubmitFormationOrder(CommandType type, Vector3 center, Vector3 dragVector, bool queue)
        {
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = type,
                TargetIds = GetSelectedIds(),
                WorldPosition = center,
                FormationRight = dragVector,
                ParamInt = (int)Formation,
                QueueShift = queue
            });
        }

        // Alle Änderungen an Einheiten laufen als Befehl über die Simulation (im Koop über den Host),
        // nie direkt am lokalen Objekt – sonst sieht der Host sie nicht.
        private void SubmitForSelection(CommandType type, int param = 0)
        {
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = type,
                TargetIds = GetSelectedIds(),
                ParamInt = param
            });
        }

        private void SubmitForUnit(CommandType type, UnitActor unit, int param)
        {
            if (unit == null) return;
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = type,
                TargetIds = new[] { unit.UnitId },
                ParamInt = param
            });
        }

        /// <summary>Gewünschte Endstufe beim Platzieren (z. B. Masse-Extraktor direkt als T2/T3). 0 = normal.</summary>
        public int PendingBuildTier { get; private set; }

        /// <summary>Bauplan, der gerade verschoben wird (Shift + Klick darauf).</summary>
        private UnitActor _movingBlueprint;

        public void BeginBuildPlacement(UnitArchetype archetype) => BeginBuildPlacement(archetype, 0);

        public void BeginBuildPlacement(UnitArchetype archetype, int autoTier)
        {
            CancelModes();
            PendingBuildArchetype = archetype;
            PendingBuildTier = autoTier;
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

        /// <summary>Taktische Rakete zielen (nutzt den Zielmodus der Nuke, schickt aber LaunchTactical).</summary>
        public bool IsTacticalTargeting { get; private set; }

        public void BeginTacticalTargeting()
        {
            CancelModes();
            IsNukeTargeting = true;
            IsTacticalTargeting = true;
            SynthAudioManager.Instance?.PlayUiClick();
        }

        /// <summary>Teilen (Koop): Masse/Energie an Spieler schicken.</summary>
        public void ShareResourcesWith(int playerId, float mass, float energy)
        {
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.ShareResources,
                ParamInt = playerId,
                WorldPosition = new Vector3(mass, energy, 0f)
            });
            SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        /// <summary>Teilen (Koop): ausgewählte Einheiten außer ACU übergeben.</summary>
        public void GiveSelectedUnitsTo(int playerId)
        {
            var ids = SelectedUnits.FindAll(u => u != null && u.IsAlive && u.Archetype != UnitArchetype.Commander).ConvertAll(u => u.UnitId).ToArray();
            if (ids.Length == 0)
            {
                GameHudController.Instance?.ShowNotice("Erst Einheiten auswählen (der ACU kann nicht übergeben werden).", Palette.UiWarning);
                return;
            }
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.GiveUnits,
                TargetIds = ids,
                ParamInt = playerId
            });
            SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        public void BuildMissileWithSelected()
        {
            if (SelectedUnits.Count == 0) return;
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.TogglePauseUnit,
                TargetIds = GetSelectedIds()
            });
        }

        public string GetActiveModeBannerText()
        {
            if (IsTacticalTargeting) return "TAKTISCHE RAKETE: ZIEL WÄHLEN (175 m) · RECHTS/ESC = ABBRECHEN";
            if (IsNukeTargeting) return "NUKE-ZIEL WÄHLEN (LINKSKLICK) · RECHTS/ESC = ABBRECHEN";
            if (IsOverchargeTargeting) return "OVERCHARGE-ZIEL WÄHLEN (LINKSKLICK) · RECHTS/ESC = ABBRECHEN";
            if (IsAttackMoveTargeting) return "ANGRIFFSBEWEGUNG [A]: ZIEL KLICKEN (+SHIFT FÜR KETTE)";
            if (IsMoveTargeting) return "BEWEGUNG [M]: ZIELPUNKT KLICKEN (+SHIFT FÜR KETTE)";
            if (IsPatrolTargeting) return "PATROUILLE [P]: PATROUILLEN-PUNKT KLICKEN";
            if (IsAssistTargeting) return "ASSIST / GUARD [I]: ACU, TECHNIKER, FABRIK ODER BAUSTELLE ANKLICKEN!";
            if (IsRepairTargeting) return "REPARATUR [R]: BESCHÄDIGTES OBJEKT ANKLICKEN!";
            if (IsReclaimTargeting) return "EINSAMMELN [E]: OBJEKT KLICKEN · KREIS ZIEHEN = ALLES IM BEREICH · NOCHMAL E = NÄCHSTES";
            return string.Empty;
        }

        public void StopSelectedUnits()
        {
            SubmitForSelection(CommandType.StopUnits);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void ScuttleSelectedUnits()
        {
            if (SelectedUnits.Count == 0) return;
            bool anyScuttleable = SelectedUnits.Exists(u => u != null && u.IsAlive && u.Archetype != UnitArchetype.Commander);
            if (!anyScuttleable) return;
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.ScuttleUnit,
                TargetIds = GetSelectedIds()
            });
        }

        public void CancelModes()
        {
            PendingBuildArchetype = null;
            PendingBuildTier = 0;
            _movingBlueprint = null;
            _placedInBuildChain = false;
            IsOverchargeTargeting = false;
            IsNukeTargeting = false;
            IsTacticalTargeting = false;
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

        public void QueueUnitFromSelectedFactory(UnitArchetype archetype)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            int count = IsQueueModifierHeld(Keyboard.current) ? 5 : 1;
            int[] ids = SelectedUnits.Count > 0 ? new[] { SelectedUnits[0].UnitId } : null;
            for (int c = 0; c < count; c++)
            {
                sim.SubmitLocalCommand(new GameCommand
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
            sim.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.UpgradeStructure,
                TargetIds = ids
            });
        }

        public void TriggerAcuUpgrade(AcuUpgradeType type)
        {
            MatchSimulation.Instance?.SubmitLocalCommand(new GameCommand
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
            sim.SubmitLocalCommand(new GameCommand
            {
                PlayerId = MatchSimulation.LocalPlayerId,
                Type = CommandType.ReclaimNearest,
                TargetIds = GetSelectedIds(),
                WorldPosition = SelectedUnits[0].transform.position
            });
        }

        public void ToggleFactoryRepeat()
        {
            SubmitForSelection(CommandType.ToggleRepeatProduction);
            SynthAudioManager.Instance?.PlayUiClick();
        }

        public void ToggleSelectedBridge()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null || SelectedBridge == null) return;
            sim.SubmitLocalCommand(new GameCommand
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
            sim.SubmitLocalCommand(new GameCommand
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
    }
}
