using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.Units
{
    /// <summary>
    /// Builds clean, distinct multi-part Low-Poly 3D silhouettes + Strategic Zoom tactical icon quads
    /// strictly from Palette colors (zero Default-Material, readable filled flat black).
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

        public static BuiltVisuals BuildUnitVisuals(Transform parent, UnitArchetype archetype)
        {
            var stats = UnitDefinitions.Get(archetype);
            var modelRoot = new GameObject("ModelRoot").transform;
            modelRoot.SetParent(parent, false);

            var primary = MaterialLibrary.GetLit("PlayerPrimary", Palette.PlayerPrimary, 0.42f, 0.35f);
            var secondary = MaterialLibrary.GetLit("PlayerSecondary", Palette.PlayerSecondary, 0.35f, 0.25f);
            var dark = MaterialLibrary.GetLit("PlayerDark", Palette.PlayerDark, 0.3f, 0.45f);
            var energyGlow = MaterialLibrary.GetLit("EnergyGlow", Palette.EnergyAccent, 0.55f, 0.1f, Palette.EnergyAccent, 2.2f);
            var alloyGlow = MaterialLibrary.GetLit("AlloyGlow", Palette.AlloyAccent, 0.55f, 0.2f, Palette.AlloyAccent, 2.0f);
            var cyanGlow = MaterialLibrary.GetLit("CyanGlow", Palette.PlayerPrimary, 0.6f, 0.1f, Palette.PlayerPrimary, 2.4f);

            Transform turretRoot = null;

            switch (archetype)
            {
                case UnitArchetype.Commander:
                    // Hero ACU Bipedal Armored Mech silhouette
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-0.7f, 0.9f, 0f), new Vector3(0.65f, 1.8f, 0.9f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0.7f, 0.9f, 0f), new Vector3(0.65f, 1.8f, 0.9f), dark);
                    turretRoot = new GameObject("Torso").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.15f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(2.1f, 1.55f, 1.5f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.05f, 0.1f), new Vector3(1.1f, 0.75f, 1.05f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.05f, 0.66f), new Vector3(0.85f, 0.25f, 0.15f), cyanGlow);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-1.35f, 0.1f, 0.55f), new Vector3(0.55f, 0.55f, 1.95f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(1.35f, 0.1f, 0.55f), new Vector3(0.55f, 0.55f, 1.95f), secondary);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 0.2f, -0.85f), Vector3.one * 0.85f, energyGlow);
                    break;

                case UnitArchetype.PowerGenerator:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.45f, 0f), new Vector3(3.6f, 0.9f, 3.6f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.85f, 0f), new Vector3(1.8f, 1.4f, 1.8f), energyGlow);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f;
                        Part(PrimitiveType.Cube, modelRoot, new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.45f, 1.7f, Mathf.Sin(a * Mathf.Deg2Rad) * 1.45f), new Vector3(0.45f, 2.4f, 0.45f), secondary);
                    }
                    break;

                case UnitArchetype.AlloyExtractor:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(3.8f, 0.55f, 3.8f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.8f, 0f), new Vector3(1.4f, 1.6f, 1.4f), alloyGlow);
                    turretRoot = new GameObject("DrillArms").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 2.9f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(3.6f, 0.45f, 0.7f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(0.7f, 0.45f, 3.6f), primary);
                    break;

                case UnitArchetype.LandFactory:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.4f, 0f), new Vector3(6.2f, 0.8f, 6.2f), dark);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(-2.3f, 2.1f, 0f), new Vector3(1.3f, 3.2f, 5.4f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(2.3f, 2.1f, 0f), new Vector3(1.3f, 3.2f, 5.4f), secondary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 3.4f, -1.6f), new Vector3(6.0f, 0.9f, 2.4f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 3.95f, -1.6f), new Vector3(3.2f, 0.35f, 0.8f), cyanGlow);
                    break;

                case UnitArchetype.DefenseTurret:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.75f, 0f), new Vector3(2.5f, 0.75f, 2.5f), dark);
                    turretRoot = new GameObject("Turret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.75f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.6f, 0.95f, 1.6f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-0.35f, 0.05f, 1.25f), new Vector3(0.28f, 0.28f, 1.85f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0.35f, 0.05f, 1.25f), new Vector3(0.28f, 0.28f, 1.85f), secondary);
                    break;

                case UnitArchetype.ShieldGenerator:
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(3.6f, 0.5f, 3.6f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0f, 1.9f, 0f), new Vector3(1.2f, 1.5f, 1.2f), secondary);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, 3.7f, 0f), Vector3.one * 1.6f, cyanGlow);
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
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.55f, 0f), new Vector3(1.5f, 0.7f, 1.9f), alloyGlow);
                    turretRoot = new GameObject("Crane").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.05f, 0.1f);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.2f, 0.45f), new Vector3(0.5f, 0.45f, 1.35f), secondary);
                    break;

                case UnitArchetype.RifleSquad:
                    // 3-trooper tactical squad silhouette
                    Vector3[] sq = { new Vector3(-0.6f, 0f, -0.35f), new Vector3(0.6f, 0f, -0.35f), new Vector3(0f, 0f, 0.5f) };
                    for (int i = 0; i < sq.Length; i++)
                    {
                        Part(PrimitiveType.Capsule, modelRoot, sq[i] + Vector3.up * 0.65f, new Vector3(0.45f, 0.55f, 0.45f), primary);
                        Part(PrimitiveType.Sphere, modelRoot, sq[i] + Vector3.up * 1.25f, Vector3.one * 0.36f, secondary);
                    }
                    break;

                case UnitArchetype.LightTank:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.5f, 0f), new Vector3(1.9f, 0.7f, 2.5f), dark);
                    turretRoot = new GameObject("Turret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.05f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.3f, 0.6f, 1.4f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.05f, 1.25f), new Vector3(0.26f, 0.26f, 1.85f), secondary);
                    break;

                case UnitArchetype.FlameTank:
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.6f, 0f), new Vector3(2.3f, 0.85f, 2.8f), dark);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-0.9f, 1.05f, -0.6f), new Vector3(0.55f, 0.7f, 0.55f), alloyGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(0.9f, 1.05f, -0.6f), new Vector3(0.55f, 0.7f, 0.55f), alloyGlow);
                    turretRoot = new GameObject("Turret").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 1.25f, 0.1f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(1.5f, 0.75f, 1.6f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0f, 1.3f), new Vector3(0.65f, 0.42f, 1.7f), alloyGlow);
                    break;

                case UnitArchetype.Gunship:
                    modelRoot.localPosition = new Vector3(0f, 6.2f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(1.5f, 0.85f, 3.2f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.1f, -0.2f), new Vector3(4.2f, 0.25f, 1.0f), secondary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-1.8f, 0.35f, -0.2f), new Vector3(1.2f, 0.12f, 1.2f), cyanGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(1.8f, 0.35f, -0.2f), new Vector3(1.2f, 0.12f, 1.2f), cyanGlow);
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
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 0.45f, 1.05f), new Vector3(1.1f, 0.3f, 0.2f), cyanGlow);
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

                case UnitArchetype.ExpTitanAegis:
                    // Colossal 4-legged Experimental Fortress Mech
                    Vector2[] legs = { new Vector2(-2.1f, -1.7f), new Vector2(2.1f, -1.7f), new Vector2(-2.1f, 1.7f), new Vector2(2.1f, 1.7f) };
                    for (int i = 0; i < 4; i++)
                    {
                        Part(PrimitiveType.Cube, modelRoot, new Vector3(legs[i].x, 1.8f, legs[i].y), new Vector3(1.1f, 3.6f, 1.2f), dark);
                    }
                    turretRoot = new GameObject("TitanHull").transform;
                    turretRoot.SetParent(modelRoot, false);
                    turretRoot.localPosition = new Vector3(0f, 4.3f, 0f);
                    Part(PrimitiveType.Cube, turretRoot, Vector3.zero, new Vector3(4.6f, 2.4f, 4.8f), primary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(0f, 1.7f, -0.4f), new Vector3(2.8f, 1.2f, 2.8f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(-2.6f, 0.2f, 2.2f), new Vector3(0.95f, 0.95f, 4.6f), secondary);
                    Part(PrimitiveType.Cube, turretRoot, new Vector3(2.6f, 0.2f, 2.2f), new Vector3(0.95f, 0.95f, 4.6f), secondary);
                    Part(PrimitiveType.Sphere, turretRoot, new Vector3(0f, 2.6f, -0.4f), Vector3.one * 1.45f, cyanGlow);
                    break;

                case UnitArchetype.ExpValkyrie:
                    // Massive Experimental Flying Carrier
                    modelRoot.localPosition = new Vector3(0f, 8.8f, 0f);
                    Part(PrimitiveType.Cube, modelRoot, Vector3.zero, new Vector3(3.6f, 1.4f, 7.6f), primary);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 0.2f, -0.5f), new Vector3(9.4f, 0.55f, 2.6f), secondary);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(-3.8f, 0.45f, -0.5f), new Vector3(2.5f, 0.25f, 2.5f), cyanGlow);
                    Part(PrimitiveType.Cylinder, modelRoot, new Vector3(3.8f, 0.45f, -0.5f), new Vector3(2.5f, 0.25f, 2.5f), cyanGlow);
                    Part(PrimitiveType.Cube, modelRoot, new Vector3(0f, 1.0f, 1.5f), new Vector3(1.8f, 0.8f, 2.4f), dark);
                    Part(PrimitiveType.Sphere, modelRoot, new Vector3(0f, -0.8f, 1.0f), Vector3.one * 1.3f, energyGlow);
                    break;

                case UnitArchetype.ExpHellfire:
                    // Gigantic Experimental Siege Artillery Platform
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
            }

            // Optional Shield Dome visual
            Transform shieldVis = null;
            if (stats.MaxShield > 0f)
            {
                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(dome.GetComponent<Collider>());
                dome.name = "ShieldDome";
                dome.transform.SetParent(parent, false);
                float domeRadius = archetype == UnitArchetype.ShieldGenerator ? 10.5f : stats.Radius * 1.9f;
                dome.transform.localPosition = new Vector3(0f, stats.IsAir ? 8.8f : 1.0f, 0f);
                dome.transform.localScale = Vector3.one * domeRadius * 2f;
                dome.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("ShieldDome", Palette.ShieldCyan, transparent: true);
                shieldVis = dome.transform;
            }

            // Selection Ring
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(ring.GetComponent<Collider>());
            ring.name = "SelectionRing";
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            ring.transform.localScale = new Vector3(stats.Radius * 2.5f, 0.05f, stats.Radius * 2.5f);
            ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("SelectionRing", Palette.SelectionRing);
            ring.SetActive(false);

            // World-space mini health bar above unit
            var hpBg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(hpBg.GetComponent<Collider>());
            hpBg.name = "HpBarBg";
            hpBg.transform.SetParent(parent, false);
            float barY = stats.IsAir ? 11.2f : (stats.TechTier >= 4 ? 7.8f : 4.2f);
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

            // Supreme Commander Strategic Zoom Tactical Icon
            var iconGo = GameObject.CreatePrimitive(stats.IsBuilding ? PrimitiveType.Cube : PrimitiveType.Cylinder);
            Object.Destroy(iconGo.GetComponent<Collider>());
            iconGo.name = "StrategicIcon";
            iconGo.transform.SetParent(parent, false);
            iconGo.transform.localPosition = new Vector3(0f, 12.5f, 0f);
            float iconSize = stats.TechTier >= 4 ? 7.5f : (archetype == UnitArchetype.Commander ? 6.2f : (stats.IsBuilding ? 4.4f : 3.4f));
            iconGo.transform.localScale = new Vector3(iconSize, 0.35f, iconSize);
            if (archetype == UnitArchetype.Commander || stats.TechTier >= 4)
            {
                iconGo.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }

            Color iconColor = archetype == UnitArchetype.PowerGenerator ? Palette.EnergyAccent
                : archetype == UnitArchetype.AlloyExtractor ? Palette.AlloyAccent
                : stats.TechTier >= 4 ? Palette.SelectionRing
                : Palette.PlayerPrimary;
            iconGo.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit($"Icon_{archetype}", iconColor);
            iconGo.SetActive(false);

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
