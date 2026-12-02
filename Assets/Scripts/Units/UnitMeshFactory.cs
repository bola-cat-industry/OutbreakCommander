using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.Units
{
    /// <summary>
    /// Builds clean, faction-styled 2120 Low-Poly silhouettes for Land, Air, Naval, and Experimental units,
    /// plus Strategic Zoom tactical icons and shield domes.
    /// </summary>
    public static class UnitMeshFactory
    {
        public struct BuiltVisuals
        {
            public Transform ModelRoot;
            public Transform TurretRoot;
            public Transform ShieldVisual;
            public Transform SelectionRing;
            public Transform StrategicIcon;
            public Transform HealthBarFill;
        }

        /// <param name="teamPlayerId">Im Koop: Spieler, dessen Teamfarbe das Modell bekommt (-1 = Fraktionsfarben).
        /// So sehen auch zwei Spieler mit derselben Fraktion völlig verschieden aus.</param>
        /// <summary>Teamfarben-Materialien eines Spielers (Haupt-, Zweit- und Leuchtfarbe).</summary>
        public static void GetTeamMaterials(int playerId, out Material primary, out Material secondary, out Material glow)
        {
            Color t = Palette.TeamColor(playerId);
            Color sec = Color.Lerp(t, Color.black, 0.45f);
            Color gl = Color.Lerp(t, Color.white, 0.35f);
            primary = MaterialLibrary.GetLit($"Fac_Team{playerId}_Pri", t, 0.45f, 0.35f);
            secondary = MaterialLibrary.GetLit($"Fac_Team{playerId}_Sec", sec, 0.38f, 0.25f);
            glow = MaterialLibrary.GetLit($"Fac_Team{playerId}_Glow", gl, 0.6f, 0.1f, gl, 2.1f);
        }

        /// <summary>Modell nach Besitzerwechsel (Teilen im Koop) in die Teamfarbe des neuen Besitzers umfärben.</summary>
        public static void RecolorTeam(Transform root, int oldPlayerId, int newPlayerId)
        {
            if (root == null) return;
            GetTeamMaterials(oldPlayerId, out var op, out var os, out var og);
            GetTeamMaterials(newPlayerId, out var np, out var ns, out var ng);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == op) { mats[i] = np; changed = true; }
                    else if (mats[i] == os) { mats[i] = ns; changed = true; }
                    else if (mats[i] == og) { mats[i] = ng; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public static BuiltVisuals BuildUnitVisuals(Transform parent, UnitArchetype archetype, FactionConfig faction, int teamPlayerId = -1)
        {
            var stats = UnitDefinitions.Get(archetype);
            var modelRoot = new GameObject("ModelRoot").transform;
            modelRoot.SetParent(parent, false);

            string fk = faction.Id.ToString();
            Color priCol = faction.PrimaryColor, secCol = faction.SecondaryColor, glowCol = faction.AccentColor;
            Material primary, secondary, accentGlow;
            if (teamPlayerId >= 0)
            {
                GetTeamMaterials(teamPlayerId, out primary, out secondary, out accentGlow);
            }
            else
            {
                primary = MaterialLibrary.GetLit($"Fac_{fk}_Pri", priCol, 0.45f, 0.35f);
                secondary = MaterialLibrary.GetLit($"Fac_{fk}_Sec", secCol, 0.38f, 0.25f);
                accentGlow = MaterialLibrary.GetLit($"Fac_{fk}_Glow", glowCol, 0.6f, 0.1f, glowCol, 2.1f);
            }
            var dark = MaterialLibrary.GetLit("PlayerDark", Palette.PlayerDark, 0.3f, 0.45f);
            var energyGlow = MaterialLibrary.GetLit("EnergyGlow", Palette.EnergyAccent, 0.55f, 0.1f, Palette.EnergyAccent, 2.2f);
            var alloyGlow = MaterialLibrary.GetLit("AlloyGlow", Palette.AlloyAccent, 0.55f, 0.2f, Palette.AlloyAccent, 2.0f);

            Transform turretRoot = null;

            switch (archetype)
            {
                case UnitArchetype.Commander:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.7f, 0.9f, 0f), new Vector3(0.65f, 1.8f, 0.9f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.7f, 0.9f, 0f), new Vector3(0.65f, 1.8f, 0.9f), dark);
                    turretRoot = new GameObject("Torso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.15f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.2f, 1.6f, 1.6f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.05f, 0.1f), new Vector3(1.15f, 0.78f, 1.1f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.05f, 0.68f), new Vector3(0.9f, 0.26f, 0.15f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-1.4f, 0.1f, 0.6f), new Vector3(0.58f, 0.58f, 2.05f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(1.4f, 0.1f, 0.6f), new Vector3(0.58f, 0.58f, 2.05f), secondary);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 0.25f, -0.9f), Vector3.one * 0.9f, energyGlow);
                    break;

                case UnitArchetype.PowerGenerator:
                    // Compact 3m x 3m footprint -> exactly 3 fit flush on each side of a 9m x 9m Factory!
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.35f, 0f), new Vector3(2.6f, 0.7f, 2.6f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.45f, 0f), new Vector3(1.35f, 1.1f, 1.35f), energyGlow);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f;
                        Part(PrimitiveType.Cube, modelRoot, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.05f, 1.3f, Mathf.Sin(a * Mathf.Deg2Rad) * 1.05f), new Vector3(0.32f, 1.8f, 0.32f), secondary);
                    }
                    break;

                case UnitArchetype.PowerGeneratorT2:
                    // 6m x 6m footprint (2/3 factory width)
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(5.4f, 1.2f, 5.4f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-1.35f, 2.3f, 0f), new Vector3(1.8f, 1.8f, 1.8f), energyGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(1.35f, 2.3f, 0f), new Vector3(1.8f, 1.8f, 1.8f), energyGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 3.5f, 0f), new Vector3(5.2f, 0.55f, 2.4f), primary);
                    break;

                case UnitArchetype.PowerGeneratorT3:
                    // Massive 12m x 12m SupCom Fusion Reactor (larger & grander than a 9m x 9m Factory!)
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.9f, 0f), new Vector3(11.0f, 0.9f, 11.0f), dark);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 4.8f, 0f), Vector3.one * 5.6f, energyGlow);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f + 45f;
                        Part(PrimitiveType.Cube, modelRoot, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 4.2f, 4.0f, Mathf.Sin(a * Mathf.Deg2Rad) * 4.2f), new Vector3(1.25f, 6.8f, 1.25f), primary);
                    }
                    break;

                case UnitArchetype.MassStorage:
                    // Compact 3m x 3m footprint
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.4f, 0f), new Vector3(2.6f, 0.8f, 2.6f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-0.55f, 1.25f, -0.55f), new Vector3(0.85f, 0.65f, 0.85f), alloyGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0.55f, 1.25f, 0.55f), new Vector3(0.85f, 0.65f, 0.85f), alloyGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.15f, 0f), new Vector3(2.7f, 0.3f, 0.5f), secondary);
                    break;

                case UnitArchetype.EnergyStorage:
                    // Compact 3m x 3m footprint
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.4f, 0f), new Vector3(2.6f, 0.8f, 2.6f), dark);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 1.55f, 0f), Vector3.one * 1.65f, energyGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.55f, 0f), new Vector3(2.2f, 0.22f, 2.2f), primary);
                    break;

                case UnitArchetype.AlloyExtractor:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(2.8f, 0.5f, 2.8f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.55f, 0f), new Vector3(1.1f, 1.35f, 1.1f), alloyGlow);
                    turretRoot = new GameObject("DrillArms").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.5f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.8f, 0.4f, 0.55f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(0.55f, 0.4f, 2.8f), primary);
                    break;

                case UnitArchetype.LandFactory:
                    // True 9m x 9m SupCom Factory!
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(8.6f, 0.9f, 8.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-3.3f, 2.4f, 0f), new Vector3(1.7f, 3.8f, 7.6f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(3.3f, 2.4f, 0f), new Vector3(1.7f, 3.8f, 7.6f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 4.0f, -2.2f), new Vector3(8.4f, 1.0f, 3.2f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 4.65f, -2.2f), new Vector3(4.8f, 0.4f, 1.0f), accentGlow);
                    break;

                case UnitArchetype.AirFactory:
                    // True 9m x 9m Air Factory!
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.4f, 0f), new Vector3(8.8f, 0.4f, 8.8f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.75f, 0f), new Vector3(6.2f, 0.18f, 6.2f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-3.3f, 2.7f, -2.3f), new Vector3(1.4f, 4.8f, 1.8f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-3.3f, 5.2f, -2.3f), new Vector3(2.0f, 0.6f, 2.2f), accentGlow);
                    break;

                case UnitArchetype.NavalShipyard:
                    // True 9m x 9m Floating Drydock!
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-3.5f, 0.6f, 0f), new Vector3(1.6f, 1.4f, 8.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(3.5f, 0.6f, 0f), new Vector3(1.6f, 1.4f, 8.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 2.9f, -2.6f), new Vector3(8.6f, 0.8f, 1.8f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 3.5f, -2.6f), new Vector3(5.0f, 0.4f, 0.7f), accentGlow);
                    break;

                case UnitArchetype.DefenseTurret:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(2.4f, 0.65f, 2.4f), dark);
                    turretRoot = new GameObject("Turret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.6f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.5f, 0.9f, 1.5f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.32f, 0.05f, 1.15f), new Vector3(0.26f, 0.26f, 1.75f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.32f, 0.05f, 1.15f), new Vector3(0.26f, 0.26f, 1.75f), secondary);
                    break;

                case UnitArchetype.TacticalMissileDefense:
                case UnitArchetype.AntiAirTurret:
                    // Amphibious pontoon base + upward-angled twin Flak barrels (Land OR Water!)
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.35f, 0f), new Vector3(2.7f, 0.7f, 2.7f), dark);
                    turretRoot = new GameObject("FlakTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.4f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, Vector3.zero, new Vector3(1.4f, 0.7f, 1.4f), primary);
                    var bL = Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.42f, 0.8f, 0.55f), new Vector3(0.24f, 0.24f, 2.1f), energyGlow);
                    bL.localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    var bR = Part(PrimitiveType.Cube, turretRoot, new Vector3(0.42f, 0.8f, 0.55f), new Vector3(0.24f, 0.24f, 2.1f), energyGlow);
                    bR.localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    break;

                case UnitArchetype.TorpedoLauncher:
                    // Water-only aquatic buoy + twin glowing torpedo tubes
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.25f, 0f), new Vector3(2.8f, 0.45f, 2.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.9f, 0f), new Vector3(1.4f, 0.9f, 1.4f), accentGlow);
                    turretRoot = new GameObject("TorpTubes").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 0.45f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, new Vector3(-0.55f, 0f, 0.8f), new Vector3(0.42f, 1.1f, 0.42f), secondary).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, new Vector3(0.55f, 0f, 0.8f), new Vector3(0.42f, 1.1f, 0.42f), secondary).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;

                case UnitArchetype.NukeSilo:
                    // 6m x 6m Strategic Nuke Silo bunker with glowing hazard warhead inside hatch!
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(5.6f, 1.3f, 5.6f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.1f, 0f), new Vector3(3.4f, 0.4f, 3.4f), secondary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 2.3f, 0f), new Vector3(1.45f, 1.6f, 1.45f), primary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 4.1f, 0f), Vector3.one * 1.45f, MaterialLibrary.GetLit("NukeWarnMat", Palette.UiDanger, 0.7f, 0.1f, Palette.UiDanger, 2.6f));
                    break;

                case UnitArchetype.AntiNukeDefense:
                    // 6m x 6m Strategic Missile Defense dome & interceptor tubes
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(5.4f, 0.65f, 5.4f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.7f, 0f), new Vector3(3.2f, 1.3f, 3.2f), primary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-0.9f, 2.7f, 0f), new Vector3(0.6f, 1.1f, 0.6f), accentGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0.9f, 2.7f, 0f), new Vector3(0.6f, 1.1f, 0.6f), accentGlow);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 3.1f, 0f), Vector3.one * 1.6f, energyGlow);
                    break;

                case UnitArchetype.ExpArtillery:
                    // Monumental 9m x 9m T4 "Sonnenbrecher" Endgame Artillery Cannon!
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.9f, 0f), new Vector3(8.6f, 0.9f, 8.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 2.3f, 0f), new Vector3(5.6f, 1.8f, 5.6f), secondary);
                    turretRoot = new GameObject("SuperCannon").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 3.9f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(3.8f, 2.2f, 4.4f), primary);
                    var rail = Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 2.2f, 4.2f), new Vector3(1.1f, 1.1f, 8.8f), energyGlow);
                    rail.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                    break;

                case UnitArchetype.ShieldGenerator:
                case UnitArchetype.ShieldGeneratorT3:
                    float ss = archetype == UnitArchetype.ShieldGeneratorT3 ? 1.32f : 1.0f;
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(4.8f * ss, 0.55f, 4.8f * ss), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 2.2f * ss, 0f), new Vector3(1.5f * ss, 1.8f * ss, 1.5f * ss), secondary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 4.3f * ss, 0f), Vector3.one * (2.0f * ss), archetype == UnitArchetype.ShieldGeneratorT3 ? energyGlow : accentGlow);
                    break;

                case UnitArchetype.BioScanner:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(3.0f, 1.2f, 3.0f), dark);
                    turretRoot = new GameObject("RadarDish").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.6f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, new Vector3(0f, -0.5f, 0f), new Vector3(0.55f, 0.9f, 0.55f), secondary);
                    var dish = Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.55f, 0f), new Vector3(2.8f, 1.3f, 0.35f), primary);
                    dish.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 0.8f, 0.55f), Vector3.one * 0.55f, MaterialLibrary.GetLit("ScannerGlow", Palette.CivilianAccent, 0.5f, 0.1f, Palette.CivilianAccent, 2.2f));
                    break;

                case UnitArchetype.Pioneer:
                case UnitArchetype.EngineerT2:
                case UnitArchetype.EngineerT3:
                    float es = archetype == UnitArchetype.EngineerT3 ? 1.38f : (archetype == UnitArchetype.EngineerT2 ? 1.18f : 1.0f);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.55f * es, 0f), new Vector3(1.5f * es, 0.7f * es, 1.9f * es), archetype == UnitArchetype.EngineerT3 ? accentGlow : (archetype == UnitArchetype.EngineerT2 ? primary : alloyGlow));
                    turretRoot = new GameObject("Crane").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.05f * es, 0.1f);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.2f * es, 0.45f * es), new Vector3(0.55f * es, 0.48f * es, 1.45f * es), secondary);
                    break;

                case UnitArchetype.RifleSquad:
                    Vector3[] sq = { new Vector3(-0.6f, 0f, -0.35f), new Vector3(0.6f, 0f, -0.35f), new Vector3(0f, 0f, 0.5f) };
                    for (int i = 0; i < sq.Length; i++)
                    {
                        Part(PrimitiveType.Capsule, modelRoot, sq[i] + Vector3.up * 0.65f, new Vector3(0.45f, 0.55f, 0.45f), primary);
                        Part(PrimitiveType.Sphere, modelRoot, sq[i] + Vector3.up * 1.25f, Vector3.one * 0.36f, secondary);
                    }
                    break;

                case UnitArchetype.LightTank:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(1.9f, 0.7f, 2.5f), dark);
                    if (faction.GroundUnitsHoverWater)
                        Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.12f, 0f), new Vector3(2.3f, 0.1f, 2.8f), accentGlow);
                    turretRoot = new GameObject("Turret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.05f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.3f, 0.6f, 1.4f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.05f, 1.25f), new Vector3(0.26f, 0.26f, 1.85f), secondary);
                    break;

                case UnitArchetype.FlameTank:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(2.3f, 0.85f, 2.8f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-0.9f, 1.05f, -0.6f), new Vector3(0.55f, 0.7f, 0.55f), accentGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0.9f, 1.05f, -0.6f), new Vector3(0.55f, 0.7f, 0.55f), accentGlow);
                    turretRoot = new GameObject("Turret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.25f, 0.1f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.5f, 0.75f, 1.6f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0f, 1.3f), new Vector3(0.65f, 0.42f, 1.7f), accentGlow);
                    break;

                case UnitArchetype.SiegeMech:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.85f, 1.15f, 0f), new Vector3(0.75f, 2.2f, 1.0f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.85f, 1.15f, 0f), new Vector3(0.75f, 2.2f, 1.0f), dark);
                    turretRoot = new GameObject("Torso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.65f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.4f, 1.6f, 2.0f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-1.4f, 0.15f, 1.1f), new Vector3(0.55f, 0.55f, 2.4f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(1.4f, 0.15f, 1.1f), new Vector3(0.55f, 0.55f, 2.4f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.45f, 1.05f), new Vector3(1.1f, 0.3f, 0.2f), accentGlow);
                    break;

                case UnitArchetype.MobileArtillery:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(2.6f, 1.0f, 3.6f), dark);
                    turretRoot = new GameObject("GunMount").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.45f, -0.3f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.8f, 0.95f, 2.1f), secondary);
                    var barrel = Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.15f, 1.45f), new Vector3(0.52f, 0.52f, 3.6f), primary);
                    barrel.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                    break;

                // AIR UNITS
                case UnitArchetype.ScoutDrone:
                    modelRoot.localPosition = new Vector3(0f, 6.8f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(0.9f, 0.4f, 2.4f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0f, -0.3f), new Vector3(3.4f, 0.16f, 0.8f), secondary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 0f, 1.1f), Vector3.one * 0.45f, accentGlow);
                    break;

                case UnitArchetype.Gunship:
                    modelRoot.localPosition = new Vector3(0f, 6.5f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(1.5f, 0.85f, 3.2f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.1f, -0.2f), new Vector3(4.2f, 0.25f, 1.0f), secondary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-1.8f, 0.35f, -0.2f), new Vector3(1.2f, 0.12f, 1.2f), accentGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(1.8f, 0.35f, -0.2f), new Vector3(1.2f, 0.12f, 1.2f), accentGlow);
                    break;

                case UnitArchetype.PlasmaBomber:
                    modelRoot.localPosition = new Vector3(0f, 7.8f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(2.4f, 0.9f, 4.8f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.1f, -0.4f), new Vector3(6.8f, 0.3f, 2.0f), secondary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, -0.45f, 0.4f), Vector3.one * 1.1f, accentGlow);
                    break;

                // NAVAL / WATER UNITS
                case UnitArchetype.PatrolBoat:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.15f, 0f), new Vector3(1.9f, 0.8f, 4.4f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.75f, -0.4f), new Vector3(1.2f, 0.7f, 1.8f), secondary);
                    turretRoot = new GameObject("NavalTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 0.8f, 1.1f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(0.8f, 0.5f, 0.8f), dark);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.05f, 0.85f), new Vector3(0.24f, 0.24f, 1.4f), accentGlow);
                    break;

                case UnitArchetype.MissileFrigate:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.25f, 0f), new Vector3(2.6f, 1.1f, 6.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.1f, -0.8f), new Vector3(1.9f, 1.2f, 2.8f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.95f, -0.8f), new Vector3(1.0f, 0.7f, 1.1f), secondary);
                    turretRoot = new GameObject("MissilePod").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.15f, 1.8f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.4f, 0.8f, 1.5f), accentGlow);
                    break;

                case UnitArchetype.BattleCruiser:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.35f, 0f), new Vector3(3.8f, 1.4f, 10.2f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.55f, -1.2f), new Vector3(2.8f, 1.6f, 4.0f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 2.65f, -1.4f), new Vector3(1.6f, 1.0f, 1.8f), secondary);
                    turretRoot = new GameObject("MainBattery").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.45f, 2.4f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.0f, 0.9f, 2.2f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.45f, 0.1f, 2.0f), new Vector3(0.35f, 0.35f, 3.2f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.45f, 0.1f, 2.0f), new Vector3(0.35f, 0.35f, 3.2f), accentGlow);
                    break;

                // EXPERIMENTALS (T4)
                case UnitArchetype.ExpTitanAegis:
                    Vector2[] legs = { new Vector2(-2.1f, -1.7f), new Vector2(2.1f, -1.7f), new Vector2(-2.1f, 1.7f), new Vector2(2.1f, 1.7f) };
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Cube, modelRoot, new Vector3(legs[i].x, 1.8f, legs[i].y), new Vector3(1.1f, 3.6f, 1.2f), dark);
                    turretRoot = new GameObject("TitanHull").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 4.3f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(4.6f, 2.4f, 4.8f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.7f, -0.4f), new Vector3(2.8f, 1.2f, 2.8f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-2.6f, 0.2f, 2.2f), new Vector3(0.95f, 0.95f, 4.6f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(2.6f, 0.2f, 2.2f), new Vector3(0.95f, 0.95f, 4.6f), secondary);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 2.6f, -0.4f), Vector3.one * 1.45f, accentGlow);
                    break;

                case UnitArchetype.ExpArachnoKraken:
                    // 6-legged amphibious cyber spider walker!
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * 60f + 30f;
                        float rad = ang * Mathf.Deg2Rad;
                        var leg = Part(PrimitiveType.Cube, modelRoot, new Vector3(Mathf.Cos(rad) * 3.0f, 1.7f, Mathf.Sin(rad) * 3.0f), new Vector3(0.85f, 3.8f, 0.85f), dark);
                        leg.localRotation = Quaternion.Euler(0f, -ang, 22f);
                    }
                    turretRoot = new GameObject("SpiderCore").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 3.6f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, Vector3.zero, new Vector3(4.6f, 1.2f, 4.6f), primary);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 1.2f, 0f), Vector3.one * 2.2f, accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.3f, 2.6f), new Vector3(1.1f, 0.9f, 3.8f), secondary);
                    break;

                case UnitArchetype.ExpValkyrie:
                    // Solaris Celestial Halo Flying Saucer Carrier
                    modelRoot.localPosition = new Vector3(0f, 9.2f, 0f);
                    Part(PrimitiveType.Cylinder, modelRoot, Vector3.zero, new Vector3(9.6f, 0.7f, 9.6f), primary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(5.4f, 0.8f, 5.4f), secondary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, -0.6f, 0f), Vector3.one * 2.4f, accentGlow);
                    break;

                case UnitArchetype.ExpHellfire:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.1f, 0f), new Vector3(5.6f, 1.9f, 6.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-2.6f, 0.9f, 0f), new Vector3(1.1f, 1.5f, 7.4f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(2.6f, 0.9f, 0f), new Vector3(1.1f, 1.5f, 7.4f), secondary);
                    turretRoot = new GameObject("SuperCannon").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.75f, -0.4f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(3.8f, 1.8f, 4.2f), primary);
                    var b1 = Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.9f, 1.85f, 2.8f), new Vector3(0.85f, 0.85f, 6.4f), alloyGlow);
                    b1.localRotation = Quaternion.Euler(-26f, 0f, 0f);
                    var b2 = Part(PrimitiveType.Cube, turretRoot, new Vector3(0.9f, 1.85f, 2.8f), new Vector3(0.85f, 0.85f, 6.4f), alloyGlow);
                    b2.localRotation = Quaternion.Euler(-26f, 0f, 0f);
                    break;

                // --- v7.0 SUPCOM ROSTER & FACTION EXCLUSIVES ---
                case UnitArchetype.WallSegment:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.85f, 0f), new Vector3(2.85f, 1.7f, 1.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.6f, 0f), new Vector3(2.9f, 0.35f, 0.9f), secondary);
                    break;

                case UnitArchetype.MassFabricatorT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(2.7f, 0.9f, 2.7f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.5f, 0f), new Vector3(1.5f, 1.0f, 1.5f), alloyGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.9f, 0f), new Vector3(2.2f, 0.35f, 2.2f), primary);
                    break;

                case UnitArchetype.MassFabricatorT3:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(5.6f, 0.65f, 5.6f), dark);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 2.8f, 0f), Vector3.one * 2.8f, alloyGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 2.4f, 0f), new Vector3(5.0f, 0.6f, 1.2f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 2.4f, 0f), new Vector3(1.2f, 0.6f, 5.0f), primary);
                    break;

                case UnitArchetype.HeavyDefenseT2:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.7f, 0f), new Vector3(2.7f, 0.7f, 2.7f), dark);
                    turretRoot = new GameObject("HeavyTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.85f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.85f, 1.2f, 1.95f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.42f, 0.12f, 1.45f), new Vector3(0.32f, 0.32f, 2.4f), energyGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.42f, 0.12f, 1.45f), new Vector3(0.32f, 0.32f, 2.4f), energyGlow);
                    break;

                case UnitArchetype.ArtilleryT2:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(5.4f, 0.6f, 5.4f), dark);
                    turretRoot = new GameObject("HowitzerTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.8f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.8f, 1.5f, 3.0f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.4f, 2.2f), new Vector3(0.65f, 0.65f, 4.8f), primary).localRotation = Quaternion.Euler(-28f, 0f, 0f);
                    break;

                case UnitArchetype.TacticalMissileLauncher:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(5.2f, 1.1f, 5.2f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.6f, 0f), new Vector3(3.4f, 1.2f, 3.4f), secondary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-0.7f, 2.5f, 0f), new Vector3(0.7f, 1.2f, 0.7f), accentGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0.7f, 2.5f, 0f), new Vector3(0.7f, 1.2f, 0.7f), accentGlow);
                    break;

                case UnitArchetype.SamLauncherT3:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(5.0f, 0.55f, 5.0f), dark);
                    turretRoot = new GameObject("SamPod").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.7f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.4f, 1.2f, 2.2f), primary);
                    for (int s = -1; s <= 1; s++)
                        Part(PrimitiveType.Cube, turretRoot, new Vector3(s * 0.75f, 1.0f, 0.8f), new Vector3(0.42f, 0.42f, 2.5f), energyGlow).localRotation = Quaternion.Euler(-42f, 0f, 0f);
                    break;

                case UnitArchetype.SupportCommandGate:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(8.6f, 0.9f, 8.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-3.4f, 3.5f, 0f), new Vector3(1.5f, 5.8f, 2.0f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(3.4f, 3.5f, 0f), new Vector3(1.5f, 5.8f, 2.0f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 6.2f, 0f), new Vector3(8.2f, 1.1f, 2.0f), primary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 3.3f, 0f), new Vector3(4.6f, 0.16f, 4.6f), accentGlow).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;

                case UnitArchetype.SupportCommander:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.6f, 0.8f, 0f), new Vector3(0.55f, 1.6f, 0.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.6f, 0.8f, 0f), new Vector3(0.55f, 1.6f, 0.8f), dark);
                    turretRoot = new GameObject("SacuTorso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.9f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.9f, 1.4f, 1.4f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.9f, 0.05f), new Vector3(0.95f, 0.65f, 0.95f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-1.2f, 0.1f, 0.55f), new Vector3(0.5f, 0.5f, 1.9f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(1.2f, 0.1f, 0.55f), new Vector3(0.5f, 0.5f, 1.9f), secondary);
                    break;

                case UnitArchetype.MobileAntiAirT1:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(1.7f, 0.65f, 2.3f), dark);
                    turretRoot = new GameObject("MobileAaTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.0f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.2f, 0.6f, 1.2f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.32f, 0.55f, 0.5f), new Vector3(0.2f, 0.2f, 1.5f), energyGlow).localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.32f, 0.55f, 0.5f), new Vector3(0.2f, 0.2f, 1.5f), energyGlow).localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    break;

                case UnitArchetype.MobileArtilleryT1:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.7f, 2.4f), dark);
                    turretRoot = new GameObject("T1Arty").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.0f, -0.2f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.2f, 0.65f, 1.4f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.65f, 0.85f), new Vector3(0.34f, 0.34f, 2.1f), alloyGlow).localRotation = Quaternion.Euler(-32f, 0f, 0f);
                    break;

                case UnitArchetype.MobileShieldT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 0.75f, 2.8f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.2f, 0f), new Vector3(1.5f, 0.7f, 1.5f), primary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 2.0f, 0f), Vector3.one * 1.15f, energyGlow);
                    break;

                case UnitArchetype.MobileMissileT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 0.8f, 3.0f), dark);
                    turretRoot = new GameObject("MmlPod").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.3f, -0.2f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.8f, 0.9f, 2.0f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.65f, 0.4f), new Vector3(1.5f, 0.5f, 1.8f), accentGlow).localRotation = Quaternion.Euler(-30f, 0f, 0f);
                    break;

                case UnitArchetype.SniperBotT3:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.55f, 0.95f, 0f), new Vector3(0.45f, 1.8f, 0.7f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.55f, 0.95f, 0f), new Vector3(0.45f, 1.8f, 0.7f), dark);
                    turretRoot = new GameObject("SniperTorso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.1f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.5f, 1.0f, 1.6f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.45f, 0.1f, 1.8f), new Vector3(0.28f, 0.28f, 3.8f), energyGlow);
                    break;

                case UnitArchetype.T1Bomber:
                    modelRoot.localPosition = new Vector3(0f, 6.8f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(1.4f, 0.6f, 3.2f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.08f, -0.2f), new Vector3(4.6f, 0.2f, 1.3f), secondary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, -0.35f, 0.2f), Vector3.one * 0.7f, alloyGlow);
                    break;

                case UnitArchetype.AirSuperiorityT3:
                    modelRoot.localPosition = new Vector3(0f, 7.6f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(1.2f, 0.45f, 4.2f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.05f, -0.4f), new Vector3(4.8f, 0.18f, 1.2f), accentGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.8f, 0.4f, -1.6f), new Vector3(0.18f, 0.8f, 0.9f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.8f, 0.4f, -1.6f), new Vector3(0.18f, 0.8f, 0.9f), secondary);
                    break;

                case UnitArchetype.AttackSubmarineT1:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.0f, 0f), new Vector3(1.6f, 2.6f, 1.6f), dark).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.75f, 0.2f), new Vector3(0.7f, 0.9f, 1.5f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.25f, 0.2f), new Vector3(0.55f, 0.22f, 0.6f), accentGlow);
                    break;

                case UnitArchetype.DestroyerT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.3f, 0f), new Vector3(2.8f, 1.2f, 7.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.2f, -0.6f), new Vector3(2.0f, 1.2f, 3.0f), primary);
                    turretRoot = new GameObject("DestroyerBattery").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.3f, 2.0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.4f, 0.75f, 1.6f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.32f, 0.05f, 1.4f), new Vector3(0.25f, 0.25f, 2.2f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.32f, 0.05f, 1.4f), new Vector3(0.25f, 0.25f, 2.2f), accentGlow);
                    break;

                case UnitArchetype.RavagerBunker:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.7f, 0f), new Vector3(5.6f, 0.7f, 5.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.7f, 0f), new Vector3(4.2f, 1.4f, 4.2f), secondary);
                    turretRoot = new GameObject("RavagerGun").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.8f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.8f, 1.2f, 2.8f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.8f, 0f, 1.8f), new Vector3(0.55f, 0.45f, 2.8f), alloyGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.8f, 0f, 1.8f), new Vector3(0.55f, 0.45f, 2.8f), alloyGlow);
                    break;

                case UnitArchetype.ColossusTankT3:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.75f, 0f), new Vector3(3.4f, 1.2f, 4.4f), dark);
                    turretRoot = new GameObject("KolossTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.65f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.5f, 1.1f, 2.8f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.6f, 0.05f, 2.0f), new Vector3(0.45f, 0.45f, 3.2f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.6f, 0.05f, 2.0f), new Vector3(0.45f, 0.45f, 3.2f), accentGlow);
                    break;

                case UnitArchetype.NanoHiveStation:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(2.7f, 0.45f, 2.7f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 1.1f, 1.1f), secondary);
                    turretRoot = new GameObject("HiveSpire").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.7f, 0f);
                    Part(PrimitiveType.Sphere, turretRoot, Vector3.zero, Vector3.one * 1.25f, accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.4f, 0.35f, 0.35f), primary);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(0.35f, 0.35f, 2.4f), primary);
                    break;

                case UnitArchetype.ViperSpiderBot:
                    for (int legIdx = 0; legIdx < 4; legIdx++)
                    {
                        float a = legIdx * 90f + 45f;
                        var l = Part(PrimitiveType.Cube, modelRoot, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.35f, 0.8f, Mathf.Sin(a * Mathf.Deg2Rad) * 1.35f), new Vector3(0.4f, 1.8f, 0.4f), dark);
                        l.localRotation = Quaternion.Euler(0f, -a, 24f);
                    }
                    turretRoot = new GameObject("ViperHead").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.55f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, Vector3.zero, new Vector3(2.0f, 0.55f, 2.0f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.25f, 1.1f), new Vector3(0.45f, 0.4f, 1.9f), accentGlow);
                    break;

                case UnitArchetype.PrismHoverTank:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.22f, 0f), new Vector3(3.0f, 0.16f, 3.6f), accentGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(2.2f, 0.65f, 3.0f), primary);
                    turretRoot = new GameObject("SolarPrism").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.3f, 0f);
                    Part(PrimitiveType.Sphere, turretRoot, Vector3.zero, Vector3.one * 1.1f, energyGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.1f, 1.3f), new Vector3(0.4f, 0.4f, 2.2f), secondary);
                    break;

                case UnitArchetype.SolarSunCore:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.7f, 0f), new Vector3(8.6f, 0.7f, 8.6f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.5f, 0f), new Vector3(6.2f, 0.45f, 6.2f), primary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 4.8f, 0f), Vector3.one * 4.4f, energyGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 4.8f, 0f), new Vector3(7.4f, 0.35f, 7.4f), accentGlow);
                    for (int pIdx = 0; pIdx < 4; pIdx++)
                    {
                        float pa = pIdx * 90f;
                        Part(PrimitiveType.Cube, modelRoot, new Vector3(Mathf.Cos(pa * Mathf.Deg2Rad) * 3.4f, 3.5f, Mathf.Sin(pa * Mathf.Deg2Rad) * 3.4f), new Vector3(0.95f, 5.2f, 0.95f), secondary);
                    }
                    break;

                // ── v7.1 SupCom Complete Unit List Expansion ─────────────────────────────────────
                case UnitArchetype.MassFabricatorT1:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.35f, 0f), new Vector3(2.2f, 0.7f, 2.2f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.15f, 0f), new Vector3(1.25f, 0.75f, 1.25f), alloyGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.9f, 0f), new Vector3(1.5f, 0.28f, 0.55f), primary);
                    break;

                case UnitArchetype.FlakTurretT2:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(3.0f, 0.55f, 3.0f), dark);
                    turretRoot = new GameObject("FlakTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.4f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.8f, 0.95f, 1.8f), primary);
                    for (int fb = -1; fb <= 1; fb += 2)
                    {
                        var br = Part(PrimitiveType.Cube, turretRoot, new Vector3(fb * 0.45f, 0.55f, 0.95f), new Vector3(0.24f, 0.24f, 2.2f), accentGlow);
                        br.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                    }
                    break;

                case UnitArchetype.TorpedoDefenseT2:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(3.4f, 0.45f, 3.4f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.0f, 0f), new Vector3(2.2f, 0.75f, 2.2f), primary);
                    turretRoot = new GameObject("TorpArray").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.45f, 0f);
                    for (int tb = -1; tb <= 1; tb++)
                        Part(PrimitiveType.Cylinder, turretRoot, new Vector3(tb * 0.45f, 0f, 1.15f), new Vector3(0.32f, 0.9f, 0.32f), accentGlow).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;

                case UnitArchetype.HeavyArtilleryT3:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.7f, 0f), new Vector3(5.2f, 0.7f, 5.2f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.6f, 0f), new Vector3(3.8f, 1.1f, 3.8f), secondary);
                    turretRoot = new GameObject("HeavyArtyBarrel").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.55f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.3f, 1.25f, 2.6f), primary);
                    Part(PrimitiveType.Cylinder, turretRoot, new Vector3(0f, 1.2f, 2.2f), new Vector3(0.65f, 2.8f, 0.65f), alloyGlow).localRotation = Quaternion.Euler(52f, 0f, 0f);
                    break;

                case UnitArchetype.OmniRadarT3:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(4.0f, 0.5f, 4.0f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 2.2f, 0f), new Vector3(1.1f, 1.8f, 1.1f), secondary);
                    turretRoot = new GameObject("OmniDish").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 4.3f, 0f);
                    Part(PrimitiveType.Sphere, turretRoot, Vector3.zero, Vector3.one * 1.45f, energyGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.1f, 0f), new Vector3(4.4f, 0.25f, 0.65f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.1f, 0f), new Vector3(0.65f, 0.25f, 4.4f), primary);
                    break;

                case UnitArchetype.LandScoutT1:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(1.15f, 0.42f, 1.85f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.8f, -0.2f), new Vector3(0.65f, 0.35f, 0.8f), accentGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.15f, -0.45f), new Vector3(0.18f, 0.45f, 0.18f), energyGlow);
                    break;

                case UnitArchetype.HeavyTankT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 0.85f, 3.2f), dark);
                    turretRoot = new GameObject("HeavyTankTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.25f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.75f, 0.72f, 2.0f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.35f, 0.05f, 1.4f), new Vector3(0.3f, 0.3f, 2.2f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.35f, 0.05f, 1.4f), new Vector3(0.3f, 0.3f, 2.2f), accentGlow);
                    break;

                case UnitArchetype.GatlingBotT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.55f, 0.65f, 0f), new Vector3(0.48f, 1.3f, 0.65f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.55f, 0.65f, 0f), new Vector3(0.48f, 1.3f, 0.65f), dark);
                    turretRoot = new GameObject("GatlingTorso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.5f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.45f, 0.9f, 1.2f), primary);
                    Part(PrimitiveType.Cylinder, turretRoot, new Vector3(-0.95f, 0f, 0.85f), new Vector3(0.35f, 0.85f, 0.35f), accentGlow).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cylinder, turretRoot, new Vector3(0.95f, 0f, 0.85f), new Vector3(0.35f, 0.85f, 0.35f), accentGlow).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;

                case UnitArchetype.AmphibiousTankT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(2.45f, 0.65f, 3.1f), secondary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-1.15f, 0.42f, 0f), new Vector3(0.65f, 1.45f, 0.65f), dark).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(1.15f, 0.42f, 0f), new Vector3(0.65f, 1.45f, 0.65f), dark).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    turretRoot = new GameObject("AmphibTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.05f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.55f, 0.65f, 1.75f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.05f, 1.35f), new Vector3(0.36f, 0.32f, 1.9f), accentGlow);
                    break;

                case UnitArchetype.MobileFlakT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(2.15f, 0.72f, 2.75f), dark);
                    turretRoot = new GameObject("MobileFlakTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.15f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.45f, 0.65f, 1.55f), primary);
                    var mf1 = Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.35f, 0.4f, 0.8f), new Vector3(0.2f, 0.2f, 1.7f), energyGlow);
                    mf1.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                    var mf2 = Part(PrimitiveType.Cube, turretRoot, new Vector3(0.35f, 0.4f, 0.8f), new Vector3(0.2f, 0.2f, 1.7f), energyGlow);
                    mf2.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                    break;

                case UnitArchetype.MobileSamT3:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(2.6f, 0.85f, 3.6f), dark);
                    turretRoot = new GameObject("MobileSamPod").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.35f, -0.2f);
                    var samPod = Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.4f, 0f), new Vector3(2.1f, 0.95f, 2.0f), primary);
                    samPod.localRotation = Quaternion.Euler(-24f, 0f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.75f, 0.65f), new Vector3(1.75f, 0.35f, 0.4f), energyGlow);
                    break;

                case UnitArchetype.AirScoutT1:
                    modelRoot.localPosition = new Vector3(0f, 7.2f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(0.6f, 0.25f, 2.3f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.05f, -0.2f), new Vector3(2.8f, 0.1f, 0.7f), accentGlow);
                    break;

                case UnitArchetype.FighterBomberT2:
                    modelRoot.localPosition = new Vector3(0f, 7.6f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(1.1f, 0.42f, 3.6f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.05f, 0.1f), new Vector3(4.2f, 0.16f, 1.25f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, -0.25f, 0.3f), new Vector3(0.75f, 0.28f, 1.6f), accentGlow);
                    break;

                case UnitArchetype.TorpedoBomberT2:
                    modelRoot.localPosition = new Vector3(0f, 7.6f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(1.25f, 0.48f, 3.8f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.12f, -0.1f), new Vector3(4.5f, 0.16f, 1.15f), primary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, -0.35f, 0.2f), new Vector3(0.45f, 1.25f, 0.45f), energyGlow).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;

                case UnitArchetype.HeavyGunshipT3:
                    modelRoot.localPosition = new Vector3(0f, 8.6f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(2.1f, 0.95f, 5.2f), primary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-2.1f, 0.2f, 0.3f), new Vector3(1.65f, 0.25f, 1.65f), accentGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(2.1f, 0.2f, 0.3f), new Vector3(1.65f, 0.25f, 1.65f), accentGlow);
                    turretRoot = new GameObject("HeavyGunshipNose").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, -0.45f, 1.8f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(0.9f, 0.45f, 1.4f), energyGlow);
                    break;

                case UnitArchetype.ShieldBoatT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.35f, 0f), new Vector3(2.8f, 1.0f, 6.4f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.05f, 0f), new Vector3(1.8f, 0.8f, 3.2f), primary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 2.2f, 0f), Vector3.one * 1.75f, energyGlow);
                    break;

                case UnitArchetype.CruiserT2:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.4f, 0f), new Vector3(3.1f, 1.2f, 8.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.3f, -0.5f), new Vector3(2.1f, 1.15f, 3.6f), primary);
                    turretRoot = new GameObject("CruiserTurret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.55f, 2.2f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.6f, 0.85f, 1.8f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.1f, 1.4f), new Vector3(0.45f, 0.4f, 2.2f), energyGlow);
                    break;

                case UnitArchetype.BattleshipT3:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(4.6f, 1.6f, 12.6f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.9f, -1.0f), new Vector3(2.8f, 1.8f, 4.4f), primary);
                    turretRoot = new GameObject("BattleshipMain").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.9f, 3.2f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.4f, 1.1f, 2.6f), secondary);
                    for (int bb = -1; bb <= 1; bb++)
                        Part(PrimitiveType.Cube, turretRoot, new Vector3(bb * 0.55f, 0.1f, 2.0f), new Vector3(0.34f, 0.34f, 3.4f), accentGlow);
                    break;

                case UnitArchetype.MissileSubT3:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0f, 0f), new Vector3(2.4f, 4.5f, 2.4f), dark).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.1f, 0.6f), new Vector3(1.1f, 1.4f, 2.2f), primary);
                    for (int ms = -1; ms <= 1; ms++)
                        Part(PrimitiveType.Cylinder, modelRoot, new Vector3(ms * 0.55f, 0.9f, -1.6f), new Vector3(0.45f, 0.45f, 0.45f), energyGlow);
                    break;

                case UnitArchetype.SolarAegisTower:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(3.5f, 0.6f, 3.5f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.8f, 0f), new Vector3(2.0f, 1.2f, 2.0f), primary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 3.5f, 0f), Vector3.one * 1.45f, energyGlow);
                    turretRoot = new GameObject("AegisEmitter").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.5f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0f, 1.2f), new Vector3(0.45f, 0.45f, 2.1f), accentGlow);
                    break;

                case UnitArchetype.HeavyAssaultBotT3:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-1.0f, 1.1f, 0f), new Vector3(0.9f, 2.2f, 1.3f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(1.0f, 1.1f, 0f), new Vector3(0.9f, 2.2f, 1.3f), dark);
                    turretRoot = new GameObject("AssaultTorso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.55f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.8f, 1.6f, 2.4f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-1.55f, 0f, 1.3f), new Vector3(0.55f, 0.55f, 2.8f), accentGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(1.55f, 0f, 1.3f), new Vector3(0.55f, 0.55f, 2.8f), accentGlow);
                    break;

                case UnitArchetype.HeraldHoverBotT3:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.3f, 0f), new Vector3(3.4f, 0.25f, 3.4f), accentGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.75f, 1.2f, 0f), new Vector3(0.65f, 1.6f, 0.9f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.75f, 1.2f, 0f), new Vector3(0.65f, 1.6f, 0.9f), secondary);
                    turretRoot = new GameObject("HeroldTorso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.3f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.2f, 1.35f, 2.0f), primary);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 0.2f, 1.2f), Vector3.one * 0.95f, energyGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.1f, 2.0f), new Vector3(0.45f, 0.45f, 2.3f), accentGlow);
                    break;

                case UnitArchetype.ExpOrbitalLance:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.7f, 0f), new Vector3(8.2f, 0.7f, 8.2f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 2.4f, 0f), new Vector3(4.8f, 2.6f, 4.8f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 5.2f, 0f), new Vector3(1.2f, 3.8f, 1.2f), secondary);
                    turretRoot = new GameObject("Orbital-LanzeRelay").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 7.6f, 0f);
                    Part(PrimitiveType.Sphere, turretRoot, Vector3.zero, Vector3.one * 2.2f, energyGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0f, 0f), new Vector3(6.8f, 0.35f, 1.4f), accentGlow);
                    break;

                case UnitArchetype.ExpHailstormArty:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.65f, 0f), new Vector3(7.6f, 0.65f, 7.6f), dark);
                    turretRoot = new GameObject("HagelsturmBarrel").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.6f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(4.2f, 1.9f, 4.4f), primary);
                    for (int sc = -2; sc <= 2; sc++)
                    {
                        var sb = Part(PrimitiveType.Cylinder, turretRoot, new Vector3(sc * 0.65f, 1.3f, 2.6f), new Vector3(0.42f, 2.6f, 0.42f), alloyGlow);
                        sb.localRotation = Quaternion.Euler(48f, 0f, 0f);
                    }
                    break;
            }

            // Optional Shield Dome visual (also pre-built for ACU Commander self-upgrade!)
            Transform shieldVis = null;
            if (stats.MaxShield > 0f || archetype == UnitArchetype.Commander)
            {
                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(dome.GetComponent<Collider>());
                dome.name = "ShieldDome";
                dome.transform.SetParent(parent, false);
                float domeRadius = archetype == UnitArchetype.ShieldGeneratorT3 ? 42f
                    : (archetype == UnitArchetype.ShieldGenerator ? 26f
                    : (archetype == UnitArchetype.ShieldBoatT2 ? 24f
                    : (archetype == UnitArchetype.MobileShieldT2 ? 18f : stats.Radius * 2.0f)));
                dome.transform.localPosition = new Vector3(0f, stats.IsAir ? 9.0f : 1.4f, 0f);
                dome.transform.localScale = Vector3.one * domeRadius * 2f;
                bool areaDome = archetype == UnitArchetype.ShieldGenerator || archetype == UnitArchetype.ShieldGeneratorT3 || archetype == UnitArchetype.MobileShieldT2 || archetype == UnitArchetype.ShieldBoatT2;
                dome.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit($"Shield_{fk}_{archetype}", Palette.WithAlpha(Palette.PlayerPrimary, areaDome ? 0.14f : 0.11f), transparent: true);
                dome.SetActive(stats.MaxShield > 0f);
                shieldVis = dome.transform;
            }

            // Selection Ring
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(ring.GetComponent<Collider>());
            ring.name = "SelectionRing";
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            ring.transform.localScale = new Vector3(stats.Radius * 2.5f, 0.05f, stats.Radius * 2.5f);
            ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("SelectionRing", Palette.SelectionRing);
            ring.SetActive(false);

            // World-space mini health bar
            var hpBg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(hpBg.GetComponent<Collider>());
            hpBg.name = "HpBarBg";
            hpBg.transform.SetParent(parent, false);
            float barY = stats.IsAir ? 11.4f : (stats.TechTier >= 4 ? 7.8f : 4.2f);
            hpBg.transform.localPosition = new Vector3(0f, barY, 0f);
            hpBg.transform.localScale = new Vector3(stats.Radius * 2.0f, 0.22f, 0.22f);
            hpBg.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("HpBg", Palette.ShadowDeep);

            var hpFill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(hpFill.GetComponent<Collider>());
            hpFill.name = "HpBarFill";
            hpFill.transform.SetParent(hpBg.transform, false);
            hpFill.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            hpFill.transform.localScale = new Vector3(0.96f, 1.2f, 1.1f);
            hpFill.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("HpFill", Palette.CivilianAccent);

            var iconGo = new GameObject("StrategicIconUnused").transform;
            iconGo.SetParent(parent, false);
            iconGo.gameObject.SetActive(false);

            return new BuiltVisuals
            {
                ModelRoot = modelRoot,
                TurretRoot = turretRoot,
                ShieldVisual = shieldVis,
                SelectionRing = ring.transform,
                StrategicIcon = iconGo.transform,
                HealthBarFill = hpFill.transform
            };
        }

        private static Transform Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }
    }
}
