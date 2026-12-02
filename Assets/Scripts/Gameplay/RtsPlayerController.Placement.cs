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
    /// <summary>Bauplatz-Vorschau: Geister-Gebäude, Formationslinie und Andock-Linien.</summary>
    public partial class RtsPlayerController
    {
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

        private void UpdatePlacementGhost(Mouse mouse)
        {
            if (_placementGhost == null) return;

            // Show red blast radius cursor ring during Nuke / Overcharge targeting!
            if ((IsNukeTargeting || IsOverchargeTargeting) && mouse != null)
            {
                _placementGhost.SetActive(false);
                if (StrategicCameraController.TryGetGroundPoint(mouse.position.ReadValue(), out var tPos) && _rangePreviewCircle != null && MatchSimulation.Instance != null)
                {
                    float r = IsTacticalTargeting ? MatchSimulation.TacticalSplash : (IsNukeTargeting ? StrategicMissileManager.PlayerNukeBlastRadius : 15f);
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

            if (valid && sim != null && sim.IsBuildFootprintBlocked(snapPos, stats.Radius, -1, _movingBlueprint))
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
                // Bei Radaren die Radarweite zeigen
                if (FogOfWar.EnabledThisMatch && FogOfWar.IsRadarBuilding(arch)) previewRadius = FogOfWar.RadarRange(arch, 1);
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
            bool placingPower = placing == UnitArchetype.PowerGenerator || placing == UnitArchetype.PowerGeneratorT2 || placing == UnitArchetype.PowerGeneratorT3 || placing == UnitArchetype.SolarSunCore;
            bool placingFab = placing == UnitArchetype.MassFabricatorT1 || placing == UnitArchetype.MassFabricatorT2 || placing == UnitArchetype.MassFabricatorT3;
            bool placingFactory = placing == UnitArchetype.LandFactory || placing == UnitArchetype.AirFactory || placing == UnitArchetype.NavalShipyard || placing == UnitArchetype.SupportCommandGate;
            bool placingTurret = placing == UnitArchetype.DefenseTurret || placing == UnitArchetype.AntiAirTurret || placing == UnitArchetype.TorpedoLauncher
                || placing == UnitArchetype.HeavyDefenseT2 || placing == UnitArchetype.FlakTurretT2 || placing == UnitArchetype.TorpedoDefenseT2
                || placing == UnitArchetype.ArtilleryT2 || placing == UnitArchetype.HeavyArtilleryT3 || placing == UnitArchetype.TacticalMissileLauncher
                || placing == UnitArchetype.SamLauncherT3 || placing == UnitArchetype.RavagerBunker || placing == UnitArchetype.SolarAegisTower
                || placing == UnitArchetype.ExpArtillery || placing == UnitArchetype.ExpOrbitalLance || placing == UnitArchetype.ExpHailstormArty;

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
    }
}
