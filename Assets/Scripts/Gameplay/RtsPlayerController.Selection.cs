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
    /// <summary>Auswahl von Einheiten: Klick, Rahmen, Schnellwahl (ACU, Techniker, Fabriken, Armee) und Filter.</summary>
    public partial class RtsPlayerController
    {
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
                if (u != null && u.PlayerId == MatchSimulation.LocalPlayerId && u.IsIdleEngineer && u.Archetype != UnitArchetype.Commander) count++;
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
                if (u != null && u.PlayerId == MatchSimulation.LocalPlayerId && u.IsIdleFactory) count++;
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
                if (u != null && u.PlayerId == MatchSimulation.LocalPlayerId && u.IsIdleEngineer && u.Archetype != UnitArchetype.Commander) idle.Add(u);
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

        /// <summary>
        /// Knopf "TECHNIKER FREI": wählt alle untätigen eigenen Techniker auf einmal (Kamera zum ersten).
        /// Sind genau diese schon ausgewählt, springt ein weiterer Klick zum nächsten einzelnen Techniker.
        /// </summary>
        public void SelectAllIdleEngineers()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var idle = new List<UnitActor>();
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u != null && u.PlayerId == MatchSimulation.LocalPlayerId && u.IsIdleEngineer && u.Archetype != UnitArchetype.Commander) idle.Add(u);
            }
            if (idle.Count == 0) { SelectCommander(); return; }

            bool alreadyAll = SelectedUnits.Count == idle.Count && idle.TrueForAll(u => SelectedUnits.Contains(u));
            if (alreadyAll && idle.Count > 1) { SelectIdleEngineer(); return; }

            CancelModes();
            ClearSelection();
            for (int i = 0; i < idle.Count; i++) AddSelected(idle[i]);
            StrategicCameraController.Instance?.FocusOn(idle[0].transform.position, 70f);
            SynthAudioManager.Instance?.PlayUiClick();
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
                if (u != null && u.PlayerId == MatchSimulation.LocalPlayerId && u.IsIdleFactory) idle.Add(u);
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

        private List<UnitActor> _recentBuilders = new List<UnitActor>();
        private float _recentBuildersTime = -99f;

        /// <summary>
        /// Baut 4 Massespeicher direkt an den Seiten eines Extraktors (+12,5 % Masse je Speicher durch Nachbarschaft).
        /// Bauen tun die zuvor ausgewählten Techniker, sonst der nächste freie eigene Techniker bzw. der ACU.
        /// </summary>
        private void QueueMassStoragesAround(MatchSimulation sim, UnitActor mex)
        {
            var builders = Time.unscaledTime - _recentBuildersTime < 4f
                ? _recentBuilders.FindAll(b => b != null && b.IsAlive)
                : new List<UnitActor>();
            if (builders.Count == 0)
            {
                UnitActor best = null;
                float bestScore = float.MaxValue;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var b = sim.Units[i];
                    if (b == null || !b.IsAlive || !b.IsBuilderUnit || b.PlayerId != MatchSimulation.LocalPlayerId) continue;
                    float score = (b.transform.position - mex.transform.position).sqrMagnitude * (b.IsIdleEngineer ? 1f : 4f);
                    if (score < bestScore) { bestScore = score; best = b; }
                }
                if (best != null) builders.Add(best);
            }
            if (builders.Count == 0)
            {
                GameHudController.Instance?.ShowNotice("Kein Techniker verfügbar für die Massespeicher.", Palette.UiWarning);
                return;
            }

            var ids = builders.ConvertAll(b => b.UnitId).ToArray();
            float offset = mex.Stats.Radius + UnitDefinitions.Get(UnitArchetype.MassStorage).Radius;
            Vector3 c = mex.transform.position;
            Vector3[] slots = { c + new Vector3(offset, 0f, 0f), c + new Vector3(-offset, 0f, 0f), c + new Vector3(0f, 0f, offset), c + new Vector3(0f, 0f, -offset) };
            for (int k = 0; k < slots.Length; k++)
            {
                sim.SubmitLocalCommand(new GameCommand
                {
                    PlayerId = MatchSimulation.LocalPlayerId,
                    Type = CommandType.BuildStructure,
                    TargetIds = ids,
                    ParamInt = (int)UnitArchetype.MassStorage,
                    WorldPosition = slots[k],
                    QueueShift = true // alle 4 nacheinander; belegte Seiten meldet der Host still
                });
            }
            GameHudController.Instance?.ShowNotice("4 Massespeicher um den Extraktor geplant (+50 % Masse).", Palette.CivilianAccent);
            SynthAudioManager.Instance?.PlayConfirmBlip();
        }

        private void SelectSingleAt(Vector2 screenPos, bool additive)
        {
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null) return;

            // Vor dem Klick ausgewählte Techniker merken (für den Masse-Speicher-Doppelklick)
            var buildersBefore = SelectedUnits.FindAll(u => u != null && u.IsAlive && u.IsBuilderUnit);
            if (buildersBefore.Count > 0)
            {
                _recentBuilders = buildersBefore;
                _recentBuildersTime = Time.unscaledTime;
            }

            if (!additive) ClearSelection();

            var ray = cam.ScreenPointToRay(screenPos);
            bool rayHit = Physics.Raycast(ray, out var hit, 2400f);
            {
                // Einheit unter dem Mauszeiger: großzügige Fangzone, kleine Gebäude (Masse!) und Einheiten zuerst
                var unit = PickUnitAt(screenPos, ownOnly: true);
                if (unit != null)
                {
                    // Double-click selects all visible units of the same Archetype (SupCom classic!)
                    bool isDoubleClick = _lastClickedUnit == unit && (Time.unscaledTime - _lastClickTime) < 0.35f;
                    _lastClickedUnit = unit;
                    _lastClickTime = Time.unscaledTime;

                    // Doppelklick auf eigenen T2/T3-Masse-Extraktor: 4 Massespeicher drumherum bauen
                    if (isDoubleClick && sim != null && unit.Archetype == UnitArchetype.AlloyExtractor && unit.IsConstructed && unit.UpgradeTier >= 2)
                    {
                        AddSelected(unit);
                        QueueMassStoragesAround(sim, unit);
                        return;
                    }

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

                if (rayHit)
                {
                    var bridge = hit.collider.GetComponentInParent<BridgeStructure>();
                    if (bridge != null) { SelectedBridge = bridge; SynthAudioManager.Instance?.PlayUiClick(); return; }

                    var district = hit.collider.GetComponentInParent<CityDistrict>();
                    if (district != null) { SelectedDistrict = district; SynthAudioManager.Instance?.PlayUiClick(); return; }
                }
            }
        }

        /// <summary>
        /// Einheit an dieser Bildschirmstelle. Jede Einheit hat eine Fangzone aus ihrer Bildschirmgröße (mindestens
        /// 18 px, in der Draufsicht so groß wie das Icon). Treffer per Strahl auf das Modell zählen zuerst.
        /// Bei Überlappung gewinnt, wer näher an seiner Mitte getroffen wurde; Einheiten vor Gebäuden.
        /// </summary>
        public UnitActor PickUnitAt(Vector2 screenPos, bool ownOnly)
        {
            var cam = Camera.main;
            var sim = MatchSimulation.Instance;
            if (cam == null || sim == null) return null;

            bool iconMode = StrategicCameraController.Instance != null && StrategicCameraController.Instance.IsStrategicIconMode;
            float minPick = iconMode ? 16f : 18f;
            UnitActor best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || !u.IsVisibleToLocalPlayer) continue;
                if (ownOnly ? u.PlayerId != MatchSimulation.LocalPlayerId : u.PlayerId < 0) continue;
                if (u.IsPlanned && u.PlayerId != MatchSimulation.LocalPlayerId) continue;
                Vector3 wp = u.transform.position + Vector3.up * (u.Stats.IsAir ? 6f : 1f);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;
                Vector3 edge = cam.WorldToScreenPoint(wp + cam.transform.right * Mathf.Max(1f, u.Stats.Radius));
                float pick = Mathf.Max(minPick, Vector2.Distance(new Vector2(sp.x, sp.y), new Vector2(edge.x, edge.y)) * 1.15f);
                float d = Vector2.Distance(new Vector2(sp.x, sp.y), screenPos);
                if (d > pick) continue;
                float score = d / pick + (u.Stats.IsBuilding ? 0.25f : 0f);
                if (score < bestScore) { bestScore = score; best = u; }
            }
            if (best != null) return best;

            // Großes Modell, Klick weit weg von der Mitte (z. B. Rand einer Fabrik): Strahl entscheidet
            var ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, 2400f))
            {
                var unit = hit.collider.GetComponentInParent<UnitActor>();
                if (unit != null && unit.IsAlive && (ownOnly ? unit.PlayerId == MatchSimulation.LocalPlayerId : unit.PlayerId >= 0))
                    return unit;
            }
            return null;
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
                if (!u.IsVisibleToLocalPlayer) continue;
                // Flieger auf Flughöhe messen; kleiner Rand, damit Einheiten am Rahmen mitgenommen werden
                Vector3 sp = cam.WorldToScreenPoint(u.transform.position + Vector3.up * (u.Stats.IsAir ? 6f : 1f));
                Rect grown = new Rect(rect.x - 6f, rect.y - 6f, rect.width + 12f, rect.height + 12f);
                if (sp.z > 0f && grown.Contains(new Vector2(sp.x, sp.y)))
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
                if (SelectedUnits[i] == null || !SelectedUnits[i].IsAlive || SelectedUnits[i].PlayerId != MatchSimulation.LocalPlayerId) SelectedUnits.RemoveAt(i);
        }
    }
}
