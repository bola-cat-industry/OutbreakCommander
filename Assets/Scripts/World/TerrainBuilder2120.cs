using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.World
{
    /// <summary>
    /// Generates a true 1000m x 1000m Unity 3D Terrain Archipelago with organic rolling hills,
    /// sandy coastlines, rocky cliffs, deep ocean water, 3D pine/canopy forests, and reclaimable rocks
    /// inspired by classic Supreme Commander maps (e.g. Seton's Clutch / Finn's Revenge).
    /// </summary>
    public static class TerrainBuilder2120
    {
        public const float MapSize = 1000f;
        public const float MaxTerrainHeight = 36f;
        public const float WaterLevel = 6.0f;

        public readonly struct IslandRegion
        {
            public readonly string Name;
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly bool CanSpawnOutbreak;
            public readonly int Civilians;

            public IslandRegion(string name, Vector2 center, float radius, bool canSpawnOutbreak, int civilians)
            {
                Name = name;
                Center = center;
                Radius = radius;
                CanSpawnOutbreak = canSpawnOutbreak;
                Civilians = civilians;
            }
        }

        private readonly struct ContinentLobe
        {
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly float HeightBoost;

            public ContinentLobe(Vector2 center, float radius, float heightBoost = 0f)
            {
                Center = center;
                Radius = radius;
                HeightBoost = heightBoost;
            }
        }

        // Major Continental Regions (1000m x 1000m Seton's-Clutch-inspired Continental Map!)
        public static readonly IslandRegion[] Regions =
        {
            // Fixed Safe Player Start Continent (Huge Southwest Mainland!)
            new IslandRegion("Kommando-Kontinent", new Vector2(-315f, -300f), 175f, false, 0),
            // Huge Central Heartland Metropolis
            new IslandRegion("Neo-Zentrum 2120", new Vector2(-15f, -10f), 160f, false, 160),
            // Large North Peninsula
            new IslandRegion("Nord-Hafen Arkologie", new Vector2(-245f, 290f), 150f, true, 110),
            // Large South-East Peninsula
            new IslandRegion("Süd-Hygiene-Park", new Vector2(265f, -285f), 150f, true, 105),
            // Huge Northeast Quarantine Continent (>= 560m safe distance from player!)
            new IslandRegion("Ost-Quarantäne-Kontinent", new Vector2(290f, 275f), 170f, true, 120),
            // Strategic East Ocean Naval/Air Atoll
            new IslandRegion("Solaris-Außenatoll", new Vector2(405f, -15f), 82f, true, 75)
        };

        // Secondary overlapping landmass lobes to sculpt authentic broad continents, bays, and peninsulas
        private static readonly ContinentLobe[] ExtraLobes =
        {
            // Southwest Player Continent broad plains & headland
            new ContinentLobe(new Vector2(-375f, -150f), 115f, 1.0f),
            new ContinentLobe(new Vector2(-160f, -355f), 118f, 0.8f),
            new ContinentLobe(new Vector2(-235f, -210f), 96f, 0.4f),
            // Central Heartland extensions
            new ContinentLobe(new Vector2(-110f, 75f), 95f, 1.2f),
            new ContinentLobe(new Vector2(105f, -100f), 98f, 1.0f),
            // North Peninsula extension
            new ContinentLobe(new Vector2(-105f, 330f), 112f, 1.1f),
            // South-East Peninsula extension
            new ContinentLobe(new Vector2(340f, -155f), 110f, 1.0f),
            // Northeast Quarantine Continent broad mainland
            new ContinentLobe(new Vector2(150f, 340f), 118f, 1.2f),
            new ContinentLobe(new Vector2(370f, 145f), 115f, 1.1f)
        };

        /// <summary>
        /// Landbrücken (v8.9, SupCom-Stil): breite Landstreifen verbinden die äußeren Kontinente zu einem Ring.
        /// Truppen können über Land vorrücken; das Binnenmeer um Neo-Zentrum bleibt für Flotten und wird
        /// weiter von den Seebrücken überspannt. Jeder Eintrag ist eine Strecke von A nach B mit halber Breite.
        /// </summary>
        public static readonly (Vector2 a, Vector2 b, float halfWidth)[] LandCorridors =
        {
            // West: Kommando-Kontinent ↔ Nord-Hafen
            (new Vector2(-390f, -150f), new Vector2(-412f, 40f), 44f),
            (new Vector2(-412f, 40f), new Vector2(-300f, 250f), 44f),
            // Süd: Kommando-Kontinent ↔ Süd-Hygiene-Park
            (new Vector2(-170f, -378f), new Vector2(40f, -405f), 42f),
            (new Vector2(40f, -405f), new Vector2(230f, -320f), 42f),
            // Nord: Nord-Hafen ↔ Ost-Quarantäne
            (new Vector2(-120f, 360f), new Vector2(40f, 408f), 42f),
            (new Vector2(40f, 408f), new Vector2(170f, 360f), 42f),
            // Ost: Süd-Hygiene-Park ↔ Solaris-Atoll ↔ Ost-Quarantäne
            (new Vector2(330f, -175f), new Vector2(405f, -60f), 40f),
            (new Vector2(405f, 40f), new Vector2(375f, 160f), 40f)
        };

        public static Terrain BuildArchipelagoTerrain(Transform parent, MapGrid grid, List<ReclaimableProp> reclaimOut)
        {
            int res = 257;
            var td = new TerrainData
            {
                heightmapResolution = res,
                size = new Vector3(MapSize, MaxTerrainHeight, MapSize),
                alphamapResolution = 256
            };

            float[,] heights = new float[res, res];

            for (int z = 0; z < res; z++)
            {
                float wz = ((float)z / (res - 1) - 0.5f) * MapSize;
                for (int x = 0; x < res; x++)
                {
                    float wx = ((float)x / (res - 1) - 0.5f) * MapSize;
                    float hMeters = EvaluateHeight(wx, wz);
                    heights[z, x] = Mathf.Clamp01(hMeters / MaxTerrainHeight);
                }
            }
            td.SetHeights(0, 0, heights);

            // 4 Procedural Terrain Layers (Sand, Lush Forest Grass, Rocky Cliff, Urban Slate)
            td.terrainLayers = new[]
            {
                MakeLayer("SandLayer", Palette.BeachSand, 0.05f, 18f),
                MakeLayer("GrassLayer", Palette.GroundPark, 0.08f, 24f),
                MakeLayer("CliffLayer", Palette.BuildingRoof, 0.10f, 16f),
                MakeLayer("UrbanLayer", Palette.GroundUrban, 0.04f, 20f)
            };

            int aRes = td.alphamapResolution;
            float[,,] alpha = new float[aRes, aRes, 4];
            for (int z = 0; z < aRes; z++)
            {
                float wz = ((float)z / (aRes - 1) - 0.5f) * MapSize;
                for (int x = 0; x < aRes; x++)
                {
                    float wx = ((float)x / (aRes - 1) - 0.5f) * MapSize;
                    float h = EvaluateHeight(wx, wz);

                    float wSand = 0f, wGrass = 0f, wCliff = 0f, wUrban = 0f;
                    if (h < WaterLevel + 1.8f)
                    {
                        wSand = 1f;
                    }
                    else if (h > 16.5f)
                    {
                        wCliff = 1f;
                    }
                    else if (IsNearCityCenter(wx, wz))
                    {
                        wUrban = 0.85f;
                        wGrass = 0.15f;
                    }
                    else
                    {
                        float blend = Mathf.InverseLerp(WaterLevel + 1.8f, WaterLevel + 4.2f, h);
                        wSand = 1f - blend;
                        wGrass = blend;
                    }

                    float sum = wSand + wGrass + wCliff + wUrban;
                    alpha[z, x, 0] = wSand / sum;
                    alpha[z, x, 1] = wGrass / sum;
                    alpha[z, x, 2] = wCliff / sum;
                    alpha[z, x, 3] = wUrban / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);

            var terrainGo = Terrain.CreateTerrainGameObject(td);
            terrainGo.name = "Archipelago3DTerrain";
            terrainGo.transform.SetParent(parent, false);
            terrainGo.transform.position = new Vector3(-MapSize * 0.5f, 0f, -MapSize * 0.5f);

            var terrain = terrainGo.GetComponent<Terrain>();
            var baseTerrainMat = Resources.Load<Material>("Materials/BaseTerrain");
            if (baseTerrainMat != null) terrain.materialTemplate = baseTerrainMat;

            // Expansive Ocean Water Plane at WaterLevel (1200m x 1200m)
            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(ocean.GetComponent<Collider>());
            ocean.name = "OceanSurface";
            ocean.transform.SetParent(parent, false);
            ocean.transform.position = new Vector3(0f, WaterLevel, 0f);
            ocean.transform.localScale = new Vector3(120f, 1f, 120f);
            ocean.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("OceanSurfaceMat", Palette.OceanDeep, 0.84f, 0.22f);

            grid.AttachTerrain(terrain);
            grid.BakeFromTerrainHeight();

            PopulateForestsAndRocks(parent, terrain, reclaimOut);
            return terrain;
        }

        private static float EvaluateHeight(float wx, float wz)
        {
            float maxIsland = 1.2f; // deep seafloor
            float n1 = Mathf.PerlinNoise((wx + 1200f) * 0.0085f, (wz + 1200f) * 0.0085f);
            float n2 = Mathf.PerlinNoise((wx + 2800f) * 0.022f, (wz + 2800f) * 0.022f);

            for (int i = 0; i < Regions.Length; i++)
            {
                var r = Regions[i];
                float d = Vector2.Distance(new Vector2(wx, wz), r.Center);
                float warpedRadius = r.Radius * (0.88f + n1 * 0.24f);
                if (d < warpedRadius * 1.2f)
                {
                    float t = Mathf.Clamp01(1f - (d / warpedRadius));
                    float plateau = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.6f));
                    float baseElev = WaterLevel + 2.8f * plateau;
                    float hillFactor = Mathf.SmoothStep(0.22f, 0.72f, d / r.Radius) * plateau;
                    float hills = (n2 * 6.8f + n1 * 3.8f) * hillFactor;
                    float h = Mathf.Lerp(1.5f, baseElev + hills, Mathf.SmoothStep(0f, 1f, t * 3.0f));
                    if (h > maxIsland) maxIsland = h;
                }
            }

            for (int i = 0; i < ExtraLobes.Length; i++)
            {
                var lobe = ExtraLobes[i];
                float d = Vector2.Distance(new Vector2(wx, wz), lobe.Center);
                float warpedRadius = lobe.Radius * (0.86f + n1 * 0.26f);
                if (d < warpedRadius * 1.2f)
                {
                    float t = Mathf.Clamp01(1f - (d / warpedRadius));
                    float plateau = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.5f));
                    float baseElev = WaterLevel + (2.7f + lobe.HeightBoost) * plateau;
                    float hills = (n2 * 5.2f + n1 * 3.0f) * plateau;
                    float h = Mathf.Lerp(1.5f, baseElev + hills, Mathf.SmoothStep(0f, 1f, t * 3.0f));
                    if (h > maxIsland) maxIsland = h;
                }
            }

            for (int i = 0; i < LandCorridors.Length; i++)
            {
                var c = LandCorridors[i];
                Vector2 p = new Vector2(wx, wz);
                Vector2 ab = c.b - c.a;
                float t01 = Mathf.Clamp01(Vector2.Dot(p - c.a, ab) / Mathf.Max(1f, ab.sqrMagnitude));
                float d = Vector2.Distance(p, c.a + ab * t01);
                float warped = c.halfWidth * (0.80f + n1 * 0.40f);
                if (d < warped * 1.2f)
                {
                    float t = Mathf.Clamp01(1f - d / warped);
                    float plateau = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2.4f));
                    float baseElev = WaterLevel + 2.9f * plateau;
                    float hills = (n2 * 4.6f + n1 * 2.6f) * plateau;
                    float h = Mathf.Lerp(1.5f, baseElev + hills, Mathf.SmoothStep(0f, 1f, t * 3.0f));
                    if (h > maxIsland) maxIsland = h;
                }
            }

            return maxIsland;
        }

        private static bool IsNearCityCenter(float wx, float wz)
        {
            for (int i = 0; i < Regions.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(wx, wz), Regions[i].Center);
                if (d < (i == 0 ? 36f : 30f)) return true;
            }
            return false;
        }

        private static void PopulateForestsAndRocks(Transform parent, Terrain terrain, List<ReclaimableProp> reclaimOut)
        {
            var natureRoot = new GameObject("ForestsAndRocks").transform;
            natureRoot.SetParent(parent, false);

            var trunkMat = MaterialLibrary.GetLit("TreeTrunk", Palette.Hex("#544032"), 0.15f, 0f);
            var leafDarkMat = MaterialLibrary.GetLit("TreeLeafDark", Palette.Hex("#26593F"), 0.22f, 0f);
            var leafLightMat = MaterialLibrary.GetLit("TreeLeafLight", Palette.Hex("#387852"), 0.25f, 0f);
            var rockMat = MaterialLibrary.GetLit("MassRock", Palette.Hex("#5E6775"), 0.2f, 0.25f);

            var rng = new System.Random(2120);

            for (int i = 0; i < Regions.Length; i++)
            {
                var r = Regions[i];

                // 3-4 lush forest groves per island (around 45 trees per island = ~260 trees!)
                int groves = i == 5 ? 2 : 4;
                for (int g = 0; g < groves; g++)
                {
                    float gAng = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float gDist = r.Radius * (0.42f + (float)rng.NextDouble() * 0.34f);
                    Vector2 groveCenter = r.Center + new Vector2(Mathf.Cos(gAng) * gDist, Mathf.Sin(gAng) * gDist);

                    int treesInGrove = 10 + rng.Next(6);
                    for (int t = 0; t < treesInGrove; t++)
                    {
                        float tx = groveCenter.x + (float)(rng.NextDouble() * 30.0 - 15.0);
                        float tz = groveCenter.y + (float)(rng.NextDouble() * 30.0 - 15.0);
                        if (IsNearCityCenter(tx, tz)) continue;

                        float ty = terrain.SampleHeight(new Vector3(tx, 0f, tz));
                        if (ty < WaterLevel + 1.5f) continue;

                        float s = 0.85f + (float)rng.NextDouble() * 0.75f;
                        var tree = new GameObject($"Tree_{i}_{g}_{t}");
                        tree.transform.SetParent(natureRoot, false);
                        tree.transform.position = new Vector3(tx, ty, tz);
                        tree.transform.localScale = Vector3.one * s;

                        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Object.Destroy(trunk.GetComponent<Collider>());
                        trunk.transform.SetParent(tree.transform, false);
                        trunk.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                        trunk.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f);
                        trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                        var crown1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.Destroy(crown1.GetComponent<Collider>());
                        crown1.transform.SetParent(tree.transform, false);
                        crown1.transform.localPosition = new Vector3(0f, 3.3f, 0f);
                        crown1.transform.localScale = new Vector3(2.4f, 2.2f, 2.4f);
                        crown1.GetComponent<Renderer>().sharedMaterial = (t % 2 == 0) ? leafDarkMat : leafLightMat;

                        var crown2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.Destroy(crown2.GetComponent<Collider>());
                        crown2.transform.SetParent(tree.transform, false);
                        crown2.transform.localPosition = new Vector3(0f, 4.7f, 0f);
                        crown2.transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
                        crown2.GetComponent<Renderer>().sharedMaterial = leafLightMat;

                        var col = tree.AddComponent<SphereCollider>();
                        col.center = new Vector3(0f, 2.4f, 0f);
                        col.radius = 1.6f;

                        var prop = tree.AddComponent<ReclaimableProp>();
                        prop.Initialize(ReclaimKind.Tree, massValue: 6f, energyValue: 35f);
                        reclaimOut.Add(prop);
                    }
                }

                // 14 Reclaimable Mass Boulders per island (~84 rocks!)
                for (int k = 0; k < 14; k++)
                {
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    float dist = r.Radius * (0.34f + (float)rng.NextDouble() * 0.48f);
                    float rx = r.Center.x + Mathf.Cos(ang) * dist;
                    float rz = r.Center.y + Mathf.Sin(ang) * dist;
                    float ry = terrain.SampleHeight(new Vector3(rx, 0f, rz));
                    if (ry < WaterLevel + 0.9f) continue;

                    var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rock.name = $"MassRock_{i}_{k}";
                    rock.transform.SetParent(natureRoot, false);
                    rock.transform.position = new Vector3(rx, ry + 0.55f, rz);
                    rock.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 25f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 25f);
                    float rs = 1.2f + (float)rng.NextDouble() * 1.4f;
                    rock.transform.localScale = new Vector3(rs * 1.2f, rs * 0.85f, rs);
                    rock.GetComponent<Renderer>().sharedMaterial = rockMat;

                    var prop = rock.AddComponent<ReclaimableProp>();
                    prop.Initialize(ReclaimKind.Rock, massValue: 45f, energyValue: 0f);
                    reclaimOut.Add(prop);
                }
            }
            PopulateCorridorForests(natureRoot, terrain, reclaimOut, rng, trunkMat, leafDarkMat, leafLightMat);
        }

        private static void PopulateCorridorForests(Transform natureRoot, Terrain terrain, List<ReclaimableProp> reclaimOut, System.Random rng,
            Material trunkMat, Material leafDarkMat, Material leafLightMat)
        {
            for (int i = 0; i < LandCorridors.Length; i++)
            {
                var c = LandCorridors[i];
                for (int g = 0; g < 2; g++)
                {
                    Vector2 center = Vector2.Lerp(c.a, c.b, 0.3f + 0.4f * g) + new Vector2((float)rng.NextDouble() * 30f - 15f, (float)rng.NextDouble() * 30f - 15f);
                    int trees = 8 + rng.Next(5);
                    for (int t = 0; t < trees; t++)
                    {
                        float tx = center.x + (float)(rng.NextDouble() * 26.0 - 13.0);
                        float tz = center.y + (float)(rng.NextDouble() * 26.0 - 13.0);
                        float ty = terrain.SampleHeight(new Vector3(tx, 0f, tz));
                        if (ty < WaterLevel + 1.5f) continue;
                        float sc = 0.85f + (float)rng.NextDouble() * 0.7f;
                        var tree = new GameObject($"CorridorTree_{i}_{g}_{t}");
                        tree.transform.SetParent(natureRoot, false);
                        tree.transform.position = new Vector3(tx, ty, tz);
                        tree.transform.localScale = Vector3.one * sc;
                        void Part(PrimitiveType pt, Vector3 lp, Vector3 ls, Material m)
                        {
                            var go = GameObject.CreatePrimitive(pt);
                            Object.Destroy(go.GetComponent<Collider>());
                            go.transform.SetParent(tree.transform, false);
                            go.transform.localPosition = lp;
                            go.transform.localScale = ls;
                            go.GetComponent<Renderer>().sharedMaterial = m;
                        }
                        Part(PrimitiveType.Cylinder, new Vector3(0f, 1.4f, 0f), new Vector3(0.45f, 1.4f, 0.45f), trunkMat);
                        Part(PrimitiveType.Sphere, new Vector3(0f, 3.3f, 0f), new Vector3(2.4f, 2.2f, 2.4f), t % 2 == 0 ? leafDarkMat : leafLightMat);
                        Part(PrimitiveType.Sphere, new Vector3(0f, 4.7f, 0f), new Vector3(1.5f, 1.5f, 1.5f), leafLightMat);
                        var col = tree.AddComponent<SphereCollider>();
                        col.center = new Vector3(0f, 2.4f, 0f);
                        col.radius = 1.6f;
                        var prop = tree.AddComponent<ReclaimableProp>();
                        prop.Initialize(ReclaimKind.Tree, massValue: 6f, energyValue: 35f);
                        reclaimOut.Add(prop);
                    }
                }
            }
        }

        private static TerrainLayer MakeLayer(string name, Color baseColor, float noiseStrength, float tileSize)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, true);
            var rng = new System.Random(name.GetHashCode());
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float v = (float)(rng.NextDouble() * 2.0 - 1.0) * noiseStrength;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseColor.r + v),
                        Mathf.Clamp01(baseColor.g + v),
                        Mathf.Clamp01(baseColor.b + v),
                        1f));
                }
            }
            tex.Apply();
            return new TerrainLayer
            {
                name = name,
                diffuseTexture = tex,
                tileSize = new Vector2(tileSize, tileSize)
            };
        }
    }
}
